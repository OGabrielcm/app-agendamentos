using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

// Nomes de tabela e coluna nas consultas montadas vêm só das listas fixas abaixo ou do catálogo do PostgreSQL;
// o usuário entra sempre como parâmetro.
#pragma warning disable EF1002

namespace Agendamentos.Api.Privacy;

/// <summary>
/// Exclusão de conta pessoal pelo administrador (contrato de 11/11/2026). Apaga os dados da conta numa única
/// transação, anonimiza a linha do usuário que os ciclos pagos referenciam e grava o registro do pedido.
/// </summary>
public sealed class AccountErasureService(IDbContextFactory<AppDbContext> contexts, TimeProvider clock, AgendaClock agenda)
{
    public const int RequestWindowDays = 15;
    public const string ErasedName = "Conta excluída";
    public const string ErasedDomain = "conta-excluida.invalid";
    internal const string ErasureSetting = "app.account_erasure_user";

    private sealed record Category(string Name, string Table, string Where);

    // Ordem de apagamento: filhos antes dos pais. {0} é o usuário; os nomes vêm só desta lista.
    private static readonly Category[] Deleted =
    [
        new("caixa_local", "LocalInboxEntries", "\"JobId\" IN (SELECT \"Id\" FROM \"NotificationJobs\" WHERE \"PersonalOwnerId\" = @u)"),
        new("notificacoes", "NotificationJobs", "\"PersonalOwnerId\" = @u"),
        new("recebimentos", "ManualBookingReceipts", "\"PersonalOwnerId\" = @u"),
        new("retratos_financeiros", "BookingFinancialSnapshots", "\"PersonalOwnerId\" = @u"),
        new("propostas", "PropostasMudancaAtendimento", "\"PersonalOwnerId\" = @u"),
        new("reservas", "AgendamentosContextuais", "\"PersonalOwnerId\" = @u"),
        new("membros_mesclagem", "CustomerIdentityMergeMember", "\"ReviewId\" IN (SELECT \"Id\" FROM \"RevisoesClientesSemelhantes\" WHERE \"PersonalOwnerId\" = @u)"),
        new("revisoes_clientes", "RevisoesClientesSemelhantes", "\"PersonalOwnerId\" = @u"),
        new("clientes", "ClientesContextuais", "\"PersonalOwnerId\" = @u"),
        new("servicos", "ServicosContextuais", "\"PersonalOwnerId\" = @u"),
        new("pagamentos_despesa", "PersonalExpensePayments", "\"PersonalOwnerId\" = @u"),
        new("despesas", "PersonalExpenses", "\"PersonalOwnerId\" = @u"),
        new("bloqueios", "BloqueiosHorario", "\"OwnerId\" = @u"),
        new("expediente", "HorariosAtendimento", "\"UserId\" = @u"),
        new("preferencias_agenda", "ConfiguracoesAgendaParticular", "\"UserId\" = @u"),
        new("configuracao_pagamento", "ProfessionalPaymentSettings", "\"UserId\" = @u"),
        new("perfil_profissional", "PerfisProfissionais", "\"UserId\" = @u"),
        new("capturas_email", "AccountMessageCaptures", "\"AttemptId\" IN (SELECT a.\"Id\" FROM \"AccountMessageAttempts\" AS a JOIN \"AccountMessageJobs\" AS j ON j.\"Id\" = a.\"JobId\" WHERE j.\"UserId\" = @u)"),
        new("tentativas_email", "AccountMessageAttempts", "\"JobId\" IN (SELECT \"Id\" FROM \"AccountMessageJobs\" WHERE \"UserId\" = @u)"),
        new("mensagens_email", "AccountMessageJobs", "\"UserId\" = @u"),
        new("links_acesso", "AccountLinks", "\"UserId\" = @u"),
        new("sessoes", "BrowserSessions", "\"UserId\" = @u"),
        new("auditoria", "AuditEvents", "(\"ActorId\" = @u OR \"ResourceId\" = @u) AND \"Action\" NOT LIKE 'AssinaturaPessoal.%'"),
        new("identidade_claims", "AspNetUserClaims", "\"UserId\" = @u"),
        new("identidade_logins", "AspNetUserLogins", "\"UserId\" = @u"),
        new("identidade_tokens", "AspNetUserTokens", "\"UserId\" = @u"),
        new("identidade_papeis", "AspNetUserRoles", "\"UserId\" = @u"),
    ];

    private static readonly Category[] Kept =
    [
        new("ciclos_pagos", "SubscriptionPaidCycles", "\"PersonalOwnerId\" = @u"),
        new("comandos_ciclos_pagos", "PersonalPaidCycleCommands", "\"UserId\" = @u"),
        new("anulacoes_ciclos_pagos", "PersonalPaidCycleAnnulments", "\"UserId\" = @u"),
    ];

    // Referências ao usuário que podem sobrar depois da exclusão (tabela, coluna).
    private static readonly HashSet<(string Table, string Column)> AllowedReferences =
    [
        ("SubscriptionPaidCycles", "PersonalOwnerId"),
        ("PersonalPaidCycleCommands", "UserId"),
        ("PersonalPaidCycleAnnulments", "UserId"),
        ("AccountErasureRecords", "UserId"),
    ];

    private sealed record Command(Guid CommandId, DateOnly RequestedOn, string Email, bool RefundHandled,
        string? DelayReason, string Hash);

    public async Task<AccountErasurePreviewDto> PreviewAsync(PersonalExportCredential credential, Guid userId,
        CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await AuthorizeAsync(db, credential, false, ct);
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == userId, ct)
            ?? throw BusinessException.NotFound();
        var now = Truncate(clock.GetUtcNow());
        var erased = await db.Set<AccountErasureRecord>().AsNoTracking().AnyAsync(x => x.UserId == userId, ct);
        var active = await ActivePaidCycleAsync(db, userId, now, ct);
        var blockers = erased ? [Blocker(AlreadyErased())] : await BlockersAsync(db, credential, user, now, ct);
        var result = new AccountErasurePreviewDto(user.Id, user.Nome, user.Email, CompanyPaidCyclePayload.Format(now), erased,
            active is null ? null : CompanyPaidCyclePayload.Format(active.EndsAtUtc),
            await CountAsync(db, Deleted, userId, ct), await CountAsync(db, Kept, userId, ct), blockers);
        await transaction.CommitAsync(ct);
        return result;
    }

    public async Task<AccountErasureCommandDto> CommandAsync(PersonalExportCredential credential, Guid userId,
        Guid commandId, CancellationToken ct)
    {
        if (commandId == Guid.Empty) throw BusinessException.Invalid();
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await AuthorizeAsync(db, credential, false, ct);
        var record = await db.Set<AccountErasureRecord>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.ActorId == credential.Actor && x.CommandId == commandId, ct);
        await transaction.CommitAsync(ct);
        return record is null || record.UserId != userId
            ? new(commandId, "NotFound", null)
            : new(commandId, "Erased", Map(record));
    }

    public async Task<AccountErasureResultDto> EraseAsync(PersonalExportCredential credential, Guid userId,
        EraseAccountInput input, CancellationToken ct)
    {
        var command = Validate(userId, input);
        for (var attempt = 0; ; attempt++)
        {
            try { return await EraseOnceAsync(credential, userId, command, ct); }
            catch (Exception error) when (attempt < 2 && Concurrent(error)) { }
            catch (Exception error) when (Concurrent(error))
            {
                throw Conflict("EXCLUSAO_OCUPADA",
                    "A conta está sendo usada neste momento. Tente de novo em instantes; o mesmo pedido não é aplicado duas vezes.");
            }
        }
    }

    private async Task<AccountErasureResultDto> EraseOnceAsync(PersonalExportCredential credential, Guid userId,
        Command command, CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '5s'", ct);
        await AuthorizeAsync(db, credential, true, ct);

        var own = await db.Set<AccountErasureRecord>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.ActorId == credential.Actor && x.CommandId == command.CommandId, ct);
        if (own is not null)
        {
            if (own.UserId != userId || own.PayloadHash != command.Hash) throw Conflict("COMANDO_REUTILIZADO",
                "A chave já foi usada com dados diferentes.");
            await transaction.CommitAsync(ct);
            return Map(own);
        }

        var locked = await db.Database.SqlQuery<int>(
            $"SELECT 1 AS \"Value\" FROM \"AspNetUsers\" WHERE \"Id\" = {userId} FOR UPDATE").ToListAsync(ct);
        if (locked.Count == 0) throw BusinessException.NotFound();
        if (await db.Set<AccountErasureRecord>().AnyAsync(x => x.UserId == userId, ct)) throw AlreadyErased();
        var user = await db.Users.AsNoTracking().SingleAsync(x => x.Id == userId, ct);
        var now = Truncate(clock.GetUtcNow());

        if (!string.Equals(user.Email, command.Email, StringComparison.OrdinalIgnoreCase))
            throw Conflict("EMAIL_NAO_CONFERE", "O e-mail informado não é o e-mail atual da conta.");
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now, agenda.Zone));
        if (command.RequestedOn > today || (today.DayNumber - command.RequestedOn.DayNumber > RequestWindowDays &&
                command.DelayReason is null))
            throw Conflict("PRAZO_DO_PEDIDO",
                $"A data do pedido não pode estar no futuro. Depois de {RequestWindowDays} dias, explique o motivo do atraso.");
        var blockers = await BlockersAsync(db, credential, user, now, ct);
        if (blockers.Count > 0) throw Conflict(blockers[0].Code, blockers[0].Message);
        if (await ActivePaidCycleAsync(db, userId, now, ct) is not null && !command.RefundHandled)
            throw Conflict("DEVOLUCAO_NAO_CONFIRMADA",
                "A conta tem plano pago vigente. Confirme que a devolução proporcional foi tratada.");

        var deleted = await CountAsync(db, Deleted, userId, ct);
        var kept = await CountAsync(db, Kept, userId, ct);

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT set_config({ErasureSetting}, {userId.ToString("D")}, true)", ct);
        // Tarefas de e-mail em envio apontam para a tentativa atual; solte o vínculo antes de apagar a cadeia.
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "AccountMessageJobs" SET "Status" = 'Cancelled', "CurrentAttemptId" = NULL, "LeaseUntilUtc" = NULL
            WHERE "UserId" = {userId} AND "Status" IN ('Queued', 'Sending')
            """, ct);
        foreach (var category in Deleted)
            await db.Database.ExecuteSqlRawAsync(
                $"DELETE FROM \"{category.Table}\" WHERE {category.Where}", [new NpgsqlParameter("u", userId)], ct);

        var anonymous = $"excluida-{userId:N}@{ErasedDomain}";
        var updated = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "AspNetUsers" SET
                "Nome" = {ErasedName}, "UserName" = {anonymous}, "NormalizedUserName" = {anonymous.ToUpperInvariant()},
                "Email" = {anonymous}, "NormalizedEmail" = {anonymous.ToUpperInvariant()}, "EmailConfirmed" = false,
                "PasswordHash" = NULL, "SecurityStamp" = {Guid.NewGuid().ToString("N")},
                "ConcurrencyStamp" = {Guid.NewGuid().ToString("D")}, "PhoneNumber" = NULL, "PhoneNumberConfirmed" = false,
                "TwoFactorEnabled" = false, "LockoutEnabled" = true, "LockoutEnd" = '9999-12-31T00:00:00Z',
                "AccessFailedCount" = 0, "AccessEnabled" = false, "CanManageUsers" = false,
                "PendingInvitation" = false, "PrivacyAcceptedAtUtc" = NULL, "PrivacyNoticeVersion" = NULL
            WHERE "Id" = {userId} AND NOT "PendingSignup"
            """, ct);
        if (updated != 1) throw Incomplete();

        var record = new AccountErasureRecord
        {
            UserId = userId,
            ActorId = credential.Actor,
            CommandId = command.CommandId,
            PayloadHash = command.Hash,
            RequestedOn = command.RequestedOn,
            CompletedAtUtc = now,
            RequesterEmail = user.Email!,
            DelayReason = command.DelayReason,
            Summary = JsonSerializer.Serialize(new Summary(deleted, kept), SummaryJson)
        };
        db.Set<AccountErasureRecord>().Add(record);
        db.AuditEvents.Add(new AuditEvent
        {
            ActorId = credential.Actor,
            ResourceId = record.Id,
            Action = AccountErasureAuditActions.Erased,
            OccurredAt = now
        });
        await db.SaveChangesAsync(ct);

        await VerifyNothingLeftAsync(db, userId, ct);
        await FinalCheckAsync(credential, ct);
        await transaction.CommitAsync(ct);
        return Map(record);
    }

    private static async Task VerifyNothingLeftAsync(AppDbContext db, Guid userId, CancellationToken ct)
    {
        if ((await CountAsync(db, Deleted, userId, ct)).Any(x => x.Count != 0)) throw Incomplete();
        var references = new List<(string Table, string Column)>();
        await using (var command = db.Database.GetDbConnection().CreateCommand())
        {
            command.Transaction = db.Database.CurrentTransaction!.GetDbTransaction();
            command.CommandText = """
                SELECT relation.relname, column_name.attname
                FROM pg_constraint AS constraint_row
                JOIN pg_class AS relation ON relation.oid = constraint_row.conrelid
                JOIN pg_namespace AS ns ON ns.oid = relation.relnamespace AND ns.nspname = 'public'
                JOIN pg_attribute AS column_name ON column_name.attrelid = relation.oid
                    AND column_name.attnum = constraint_row.conkey[1]
                WHERE constraint_row.contype = 'f' AND constraint_row.confrelid = '"AspNetUsers"'::regclass
                    AND cardinality(constraint_row.conkey) = 1
                ORDER BY 1, 2
                """;
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct)) references.Add((reader.GetString(0), reader.GetString(1)));
        }
        foreach (var (table, column) in references.Where(x => !AllowedReferences.Contains(x)))
        {
            var left = await db.Database.SqlQueryRaw<bool>(
                $"SELECT EXISTS (SELECT 1 FROM \"{table}\" WHERE \"{column}\" = @u) AS \"Value\"",
                new NpgsqlParameter("u", userId)).SingleAsync(ct);
            if (left) throw Incomplete();
        }
        if (await db.AuditEvents.AnyAsync(x => (x.ActorId == userId || x.ResourceId == userId) &&
                !x.Action.StartsWith("AssinaturaPessoal."), ct)) throw Incomplete();
    }

    private static async Task<List<AccountErasureBlockerDto>> BlockersAsync(AppDbContext db,
        PersonalExportCredential credential, Models.Usuario user, DateTime now, CancellationToken ct)
    {
        var blockers = new List<AccountErasureBlockerDto>();
        if (user.Id == credential.Actor)
            blockers.Add(new("CONTA_PROPRIA", "Você não pode excluir a sua própria conta por aqui."));
        if (user.CanManageUsers)
            blockers.Add(new("CONTA_ADMINISTRADORA", "Retire a permissão de administração antes de excluir esta conta."));
        if (user.PendingSignup)
            blockers.Add(new("CADASTRO_PENDENTE", "Cadastros não confirmados são apagados automaticamente em 7 dias."));
        if (await db.Empresas.AnyAsync(x => x.ProprietarioId == user.Id, ct) ||
            await db.VinculosEmpresa.AnyAsync(x => x.UsuarioId == user.Id, ct) ||
            await db.CompanyInvitations.AnyAsync(x => x.InviteeId == user.Id, ct))
            blockers.Add(new("CONTA_COM_EMPRESA", "Contas com empresa, vínculo ou convite de empresa ainda não podem ser excluídas por aqui."));
        if (await db.Set<AccountErasureRecord>().AnyAsync(x => x.ActorId == user.Id, ct) ||
            await db.Set<PersonalPaidCycleCommand>().AnyAsync(x => x.ActorId == user.Id, ct) ||
            await db.Set<PersonalPaidCycleAnnulment>().AnyAsync(x => x.ActorId == user.Id, ct) ||
            await db.Set<CompanyPaidCycleCommand>().AnyAsync(x => x.ActorId == user.Id, ct) ||
            await db.Set<CompanyPaidCycleAnnulment>().AnyAsync(x => x.ActorId == user.Id, ct))
            blockers.Add(new("CONTA_COM_HISTORICO_ADMINISTRATIVO",
                "A conta registrou pagamentos ou exclusões como administradora; esse histórico precisa ser preservado."));
        if (await db.ContextBookings.AnyAsync(x => x.PersonalOwnerId == user.Id &&
                x.Status == Contexts.ContextBookingStatus.Agendado && x.EndsAtUtc > now, ct))
            blockers.Add(new("ATENDIMENTOS_FUTUROS", "A conta tem atendimentos futuros. Peça para cancelá-los ou concluí-los antes."));
        if (await db.BookingChangeProposals.AnyAsync(x => x.PersonalOwnerId == user.Id &&
                x.Status == Contexts.BookingProposalStatus.Pending, ct))
            blockers.Add(new("PROPOSTAS_PENDENTES", "A conta tem propostas de remarcação pendentes."));
        return blockers;
    }

    private static async Task<SubscriptionPaidCycle?> ActivePaidCycleAsync(AppDbContext db, Guid userId, DateTime now,
        CancellationToken ct) => PlanEntitlementService.Active(await db.Set<SubscriptionPaidCycle>().AsNoTracking()
            .Where(x => x.PersonalOwnerId == userId).ToArrayAsync(ct), now);

    private static async Task<List<AccountErasureCountDto>> CountAsync(AppDbContext db, IEnumerable<Category> categories,
        Guid userId, CancellationToken ct)
    {
        var counts = new List<AccountErasureCountDto>();
        foreach (var category in categories)
            counts.Add(new(category.Name, await db.Database.SqlQueryRaw<long>(
                $"SELECT count(*) AS \"Value\" FROM \"{category.Table}\" WHERE {category.Where}",
                new NpgsqlParameter("u", userId)).SingleAsync(ct)));
        return counts;
    }

    private async Task AuthorizeAsync(AppDbContext db, PersonalExportCredential credential, bool lockRows,
        CancellationToken ct)
    {
        if (lockRows)
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM \"AspNetUsers\" WHERE \"Id\" = {credential.Actor} FOR SHARE", ct);
            if (credential.SessionId is Guid session)
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT 1 FROM \"BrowserSessions\" WHERE \"Id\" = {session} FOR SHARE", ct);
        }
        await credential.VerifyAsync(db, clock, ct);
        if (!credential.CanManageUsers || !await db.Users.AsNoTracking().AnyAsync(x => x.Id == credential.Actor &&
                x.CanManageUsers && x.AccessEnabled && !x.PendingInvitation, ct))
            throw BusinessException.Forbidden();
    }

    private async Task FinalCheckAsync(PersonalExportCredential credential, CancellationToken ct)
    {
        await using var fresh = await contexts.CreateDbContextAsync(ct);
        await AuthorizeAsync(fresh, credential, false, ct);
        ct.ThrowIfCancellationRequested();
    }

    private static Command Validate(Guid userId, EraseAccountInput input)
    {
        if (input.CommandId is not Guid commandId || commandId == Guid.Empty ||
            !DateOnly.TryParseExact(input.RequestedOn, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var requestedOn) ||
            input.EmailConfirmation is not string email || email.Trim().Length is < 3 or > 256 ||
            input.PaidCycleRefundHandled is not bool refund)
            throw BusinessException.Invalid();
        string? delay = null;
        if (input.DelayReason is not null)
            delay = CompanyPaidCyclePayload.AnnulmentReason(input.DelayReason) ?? throw BusinessException.Invalid();
        email = email.Trim();
        var canonical = string.Join('\n', "account-erasure-v1", userId.ToString("D"),
            requestedOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), email.ToUpperInvariant(),
            refund ? "1" : "0", delay ?? "");
        return new(commandId, requestedOn, email, refund, delay,
            Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))));
    }

    private static AccountErasureResultDto Map(AccountErasureRecord record)
    {
        var summary = JsonSerializer.Deserialize<Summary>(record.Summary, SummaryJson)!;
        return new(record.UserId, record.CommandId, record.RequestedOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            CompanyPaidCyclePayload.Format(record.CompletedAtUtc), record.RequesterEmail, record.DelayReason,
            summary.Deleted, summary.Kept);
    }

    private sealed record Summary(List<AccountErasureCountDto> Deleted, List<AccountErasureCountDto> Kept);

    private static readonly JsonSerializerOptions SummaryJson = new(JsonSerializerDefaults.Web);

    public static Task<bool> ErasedAsync(AppDbContext db, Guid userId, CancellationToken ct) =>
        db.Set<AccountErasureRecord>().AnyAsync(x => x.UserId == userId, ct);

    public static BusinessException Erased() => Conflict("CONTA_EXCLUIDA", "Esta conta foi excluída e não pode ser alterada.");

    private static AccountErasureBlockerDto Blocker(BusinessException error) => new(error.Code, error.Message);

    private static DateTime Truncate(DateTimeOffset instant) =>
        new(instant.UtcTicks - instant.UtcTicks % 10, DateTimeKind.Utc);

    private static BusinessException AlreadyErased() => Conflict("CONTA_JA_EXCLUIDA", "Esta conta já foi excluída.");

    private static BusinessException Incomplete() => new(500, "EXCLUSAO_INCOMPLETA",
        "A exclusão não pôde apagar todos os dados e foi desfeita. Nada foi alterado.");

    private static BusinessException Conflict(string code, string message) => new(409, code, message);

    private static bool Concurrent(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
            if (current is PostgresException postgres && postgres.SqlState is PostgresErrorCodes.SerializationFailure or
                PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.LockNotAvailable or PostgresErrorCodes.UniqueViolation)
                return true;
        return false;
    }
}

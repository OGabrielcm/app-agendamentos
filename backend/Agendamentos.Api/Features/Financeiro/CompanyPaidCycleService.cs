using System.Buffers;
using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agendamentos.Api.Finance;

public static partial class CompanyPaidCyclePayload
{
    public static string Format(DateTime instant) =>
        instant.ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", CultureInfo.InvariantCulture);

    public static string RegistrationHash(Guid companyId, DateTime startsAtUtc, DateTime endsAtUtc,
        int spaceLimit, string evidenceReference) => Hash(string.Join('\n', "a2-paid-cycle-command-v1",
            companyId.ToString("D"), Format(startsAtUtc), Format(endsAtUtc),
            spaceLimit.ToString(CultureInfo.InvariantCulture), evidenceReference));

    public static string AnnulmentHash(Guid companyId, Guid cycleId, string reason) =>
        Hash(string.Join('\n', "a2-paid-cycle-annulment-v1", companyId.ToString("D"), cycleId.ToString("D"), reason));

    public static string PersonalRegistrationHash(Guid userId, DateTime startsAtUtc, DateTime endsAtUtc,
        string evidenceReference) => Hash(string.Join('\n', "personal-paid-cycle-command-v1",
            userId.ToString("D"), Format(startsAtUtc), Format(endsAtUtc), evidenceReference));

    public static string PersonalAnnulmentHash(Guid userId, Guid cycleId, string reason) =>
        Hash(string.Join('\n', "personal-paid-cycle-annulment-v1", userId.ToString("D"), cycleId.ToString("D"), reason));

    internal static string? AnnulmentReason(string? value)
    {
        if (value is null) return null;
        var span = value.AsSpan();
        for (var index = 0; index < span.Length;)
        {
            if (Rune.DecodeFromUtf16(span[index..], out var rune, out var consumed) != OperationStatus.Done ||
                Rune.IsControl(rune) || Rune.GetUnicodeCategory(rune) is UnicodeCategory.LineSeparator or
                    UnicodeCategory.ParagraphSeparator) return null;
            index += consumed;
        }
        var reason = value.Trim();
        var length = 0;
        foreach (var _ in reason.EnumerateRunes()) length++;
        return length is < 10 or > 500 ? null : reason;
    }

    internal static DateTime? ParseInstant(string? value)
    {
        if (value is null) return null;
        var match = InstantPattern().Match(value);
        if (!match.Success) return null;
        int Part(int group) => int.Parse(match.Groups[group].Value, NumberStyles.None, CultureInfo.InvariantCulture);
        if (Part(1) is < 2020 or > 2099) return null;
        DateTime instant;
        try { instant = new DateTime(Part(1), Part(2), Part(3), Part(4), Part(5), Part(6), DateTimeKind.Utc); }
        catch (ArgumentOutOfRangeException) { return null; }
        var fraction = match.Groups[7].Value;
        return fraction.Length == 0 ? instant : instant.AddTicks(
            long.Parse(fraction.PadRight(7, '0'), NumberStyles.None, CultureInfo.InvariantCulture));
    }

    internal static bool ValidEvidence(string? value) => value is not null && EvidencePattern().IsMatch(value);

    private static string Hash(string canonical) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));

    [GeneratedRegex("^([0-9]{4})-([0-9]{2})-([0-9]{2})T([0-9]{2}):([0-9]{2}):([0-9]{2})(?:\\.([0-9]{1,6}))?Z\\z", RegexOptions.CultureInvariant)]
    private static partial Regex InstantPattern();

    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._-]{0,149}\\z", RegexOptions.CultureInvariant)]
    private static partial Regex EvidencePattern();
}

public sealed class CompanyPaidCycleService(IDbContextFactory<AppDbContext> contexts, TimeProvider clock)
{
    private static readonly TimeSpan Backdating = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan Advance = TimeSpan.FromDays(90);
    private static readonly TimeSpan MinimumDuration = TimeSpan.FromDays(1);
    private static readonly TimeSpan MaximumDuration = TimeSpan.FromDays(366);
    private const int PageSize = 100;

    private sealed record Registration(Guid CommandId, DateTime StartsAtUtc, DateTime EndsAtUtc, int SpaceLimit,
        string EvidenceReference, string Hash);
    private sealed record Annulment(Guid CommandId, string Reason, string Hash);
    private sealed record OwnCommand(CompanyPaidCycleCommand? Registration, CompanyPaidCycleAnnulment? Annulment);

    public async Task<CompanyPaidCycleListDto> ListAsync(PersonalExportCredential credential, Guid companyId,
        CancellationToken ct)
    {
        CompanyPaidCycleListDto result;
        await using (var db = await contexts.CreateDbContextAsync(ct))
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct))
        {
            await AuthorizeAsync(db, credential, false, ct);
            var company = await db.Empresas.AsNoTracking().Where(x => x.Id == companyId)
                .Select(x => new { x.Id, x.Nome }).SingleOrDefaultAsync(ct) ?? throw BusinessException.NotFound();
            var now = Truncate(clock.GetUtcNow());
            var cycles = await db.Set<SubscriptionPaidCycle>().IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.CompanyId == companyId).OrderByDescending(x => x.StartsAtUtc).ThenByDescending(x => x.Id)
                .Take(PageSize + 1).ToListAsync(ct);
            var hasMore = cycles.Count > PageSize;
            if (hasMore) cycles.RemoveAt(PageSize);
            var ids = cycles.Select(x => x.Id).ToArray();
            var annulments = await db.Set<CompanyPaidCycleAnnulment>().AsNoTracking()
                .Where(x => x.CompanyId == companyId && ids.Contains(x.CycleId)).ToDictionaryAsync(x => x.CycleId, ct);
            var active = await db.Set<SubscriptionPaidCycle>().AsNoTracking()
                .Where(x => x.CompanyId == companyId && x.StartsAtUtc <= now && x.EndsAtUtc > now)
                .Select(x => (Guid?)x.Id).SingleOrDefaultAsync(ct);
            result = new(company.Id, company.Nome, CompanyPaidCyclePayload.Format(now), active,
                cycles.Select(x => Map(x, annulments.GetValueOrDefault(x.Id))).ToArray(), hasMore);
            await transaction.CommitAsync(ct);
        }
        await FinalCheckAsync(credential, ct);
        return result;
    }

    public async Task<CompanyPaidCycleCommandDto> CommandAsync(PersonalExportCredential credential, Guid companyId,
        Guid commandId, CancellationToken ct)
    {
        if (commandId == Guid.Empty) throw BusinessException.Invalid();
        CompanyPaidCycleCommandDto result;
        await using (var db = await contexts.CreateDbContextAsync(ct))
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct))
        {
            await AuthorizeAsync(db, credential, false, ct);
            if (!await db.Empresas.AsNoTracking().AnyAsync(x => x.Id == companyId, ct)) throw BusinessException.NotFound();
            var own = await OwnCommandAsync(db, credential.Actor, commandId, ct);
            result = own?.Registration is { } registration && registration.CompanyId == companyId
                ? new(commandId, "Applied", await MapAsync(db, registration.CycleId, ct))
                : own?.Annulment is { } annulment && annulment.CompanyId == companyId
                    ? new(commandId, "Annulled", await MapAsync(db, annulment.CycleId, ct))
                    : new(commandId, "NotFound", null);
            await transaction.CommitAsync(ct);
        }
        await FinalCheckAsync(credential, ct);
        return result;
    }

    public async Task<CompanyPaidCycleDto> RegisterAsync(PersonalExportCredential credential, Guid companyId,
        RegisterCompanyPaidCycleInput input, CancellationToken ct)
    {
        var command = ValidateRegistration(companyId, input);
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            await AuthorizeAsync(db, credential, true, ct);
            await LockCompanyAsync(db, companyId, ct);
            var own = await OwnCommandAsync(db, credential.Actor, command.CommandId, ct);
            if (own is not null)
            {
                var replay = await ReplayRegistrationAsync(db, own, companyId, command, ct);
                await FinalCheckAsync(credential, ct);
                await transaction.CommitAsync(ct);
                return replay;
            }
            var now = Truncate(clock.GetUtcNow());
            if (command.StartsAtUtc < now - Backdating || command.StartsAtUtc > now + Advance) throw IntervalInvalid();
            if (command.StartsAtUtc > now)
            {
                var active = PlanEntitlementService.Active(await PlanEntitlementPolicy.CompanyCyclesAsync(db, companyId, ct), now);
                if (active is null || active.EndsAtUtc != command.StartsAtUtc)
                    throw BusinessException.Conflict("PAID_CYCLE_FUTURE_START_NOT_ADJACENT",
                        "Um início futuro só é aceito como renovação que começa exatamente no fim do ciclo vigente.");
            }
            if (await EvidenceUsedAsync(db, command.EvidenceReference, ct)) throw EvidenceDuplicate();
            if (await OverlapsAsync(db, companyId, command, ct)) throw Overlap();
            var cycle = new SubscriptionPaidCycle
            {
                CompanyId = companyId,
                SpaceLimit = command.SpaceLimit,
                StartsAtUtc = command.StartsAtUtc,
                EndsAtUtc = command.EndsAtUtc,
                RecordedAtUtc = now,
                Origin = PaidCycleOrigin.ApprovedPayment,
                EvidenceReference = command.EvidenceReference
            };
            db.Set<SubscriptionPaidCycle>().Add(cycle);
            db.Set<CompanyPaidCycleCommand>().Add(new CompanyPaidCycleCommand
            {
                ActorId = credential.Actor,
                CommandId = command.CommandId,
                CompanyId = companyId,
                CycleId = cycle.Id,
                PayloadHash = command.Hash,
                RecordedAtUtc = now
            });
            db.AuditEvents.Add(new AuditEvent
            {
                ActorId = credential.Actor,
                EmpresaId = companyId,
                ResourceId = cycle.Id,
                Action = CompanyPaidCycleAuditActions.Registered,
                OccurredAt = now
            });
            await db.SaveChangesAsync(ct);
            var result = await MapAsync(db, cycle.Id, ct);
            await FinalCheckAsync(credential, ct);
            await transaction.CommitAsync(ct);
            return result;
        }
        catch (Exception error) when (Concurrent(error))
        {
            await transaction.DisposeAsync();
            return await ReconcileRegistrationAsync(credential, companyId, command, ct);
        }
    }

    public async Task<CompanyPaidCycleDto> AnnulAsync(PersonalExportCredential credential, Guid companyId,
        Guid cycleId, AnnulCompanyPaidCycleInput input, CancellationToken ct)
    {
        var command = ValidateAnnulment(companyId, cycleId, input);
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            await AuthorizeAsync(db, credential, true, ct);
            await LockCompanyAsync(db, companyId, ct);
            var own = await OwnCommandAsync(db, credential.Actor, command.CommandId, ct);
            if (own is not null)
            {
                var replay = await ReplayAnnulmentAsync(db, own, companyId, cycleId, command, ct);
                await FinalCheckAsync(credential, ct);
                await transaction.CommitAsync(ct);
                return replay;
            }
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM \"SubscriptionPaidCycles\" WHERE \"Id\" = {cycleId} AND \"CompanyId\" = {companyId} FOR NO KEY UPDATE", ct);
            var cycle = await db.Set<SubscriptionPaidCycle>().IgnoreQueryFilters().AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == cycleId && x.CompanyId == companyId, ct) ?? throw BusinessException.NotFound();
            if (cycle.Origin != PaidCycleOrigin.ApprovedPayment)
                throw BusinessException.Conflict("PAID_CYCLE_NOT_ANNULLABLE", "Este ciclo não pode ser anulado por esta área.");
            if (cycle.AnnulmentId is not null) throw AlreadyAnnulled();
            var now = Truncate(clock.GetUtcNow());
            if (cycle.RecordedAtUtc > now) throw Retry();
            var annulment = new CompanyPaidCycleAnnulment
            {
                CycleId = cycleId,
                CompanyId = companyId,
                ActorId = credential.Actor,
                CommandId = command.CommandId,
                Reason = command.Reason,
                PayloadHash = command.Hash,
                AnnulledAtUtc = now
            };
            db.Set<CompanyPaidCycleAnnulment>().Add(annulment);
            db.AuditEvents.Add(new AuditEvent
            {
                ActorId = credential.Actor,
                EmpresaId = companyId,
                ResourceId = cycleId,
                Action = CompanyPaidCycleAuditActions.Annulled,
                Reason = command.Reason,
                OccurredAt = now
            });
            await db.SaveChangesAsync(ct);
            var marked = await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE \"SubscriptionPaidCycles\" SET \"AnnulmentId\" = {annulment.Id} WHERE \"Id\" = {cycleId} AND \"AnnulmentId\" IS NULL", ct);
            if (marked != 1) throw new InvalidOperationException("O ciclo pago não pôde receber a marcação de anulação.");
            var result = await MapAsync(db, cycleId, ct);
            await FinalCheckAsync(credential, ct);
            await transaction.CommitAsync(ct);
            return result;
        }
        catch (Exception error) when (Concurrent(error))
        {
            await transaction.DisposeAsync();
            return await ReconcileAnnulmentAsync(credential, companyId, cycleId, command, ct);
        }
    }

    private async Task<CompanyPaidCycleDto> ReconcileRegistrationAsync(PersonalExportCredential credential,
        Guid companyId, Registration command, CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        await AuthorizeAsync(db, credential, true, ct);
        await LockCompanyAsync(db, companyId, ct);
        var own = await OwnCommandAsync(db, credential.Actor, command.CommandId, ct);
        if (own is null)
        {
            if (await EvidenceUsedAsync(db, command.EvidenceReference, ct)) throw EvidenceDuplicate();
            if (await OverlapsAsync(db, companyId, command, ct)) throw Overlap();
            throw Retry();
        }
        var replay = await ReplayRegistrationAsync(db, own, companyId, command, ct);
        await FinalCheckAsync(credential, ct);
        await transaction.CommitAsync(ct);
        return replay;
    }

    private async Task<CompanyPaidCycleDto> ReconcileAnnulmentAsync(PersonalExportCredential credential,
        Guid companyId, Guid cycleId, Annulment command, CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        await AuthorizeAsync(db, credential, true, ct);
        await LockCompanyAsync(db, companyId, ct);
        var own = await OwnCommandAsync(db, credential.Actor, command.CommandId, ct);
        if (own is null)
        {
            if (await db.Set<SubscriptionPaidCycle>().IgnoreQueryFilters().AnyAsync(x =>
                    x.Id == cycleId && x.CompanyId == companyId && x.AnnulmentId != null, ct)) throw AlreadyAnnulled();
            throw Retry();
        }
        var replay = await ReplayAnnulmentAsync(db, own, companyId, cycleId, command, ct);
        await FinalCheckAsync(credential, ct);
        await transaction.CommitAsync(ct);
        return replay;
    }

    private static async Task<CompanyPaidCycleDto> ReplayRegistrationAsync(AppDbContext db, OwnCommand own,
        Guid companyId, Registration command, CancellationToken ct)
    {
        if (own.Registration is not { } registration || registration.CompanyId != companyId ||
            registration.PayloadHash != command.Hash) throw Mismatch();
        return await MapAsync(db, registration.CycleId, ct);
    }

    private static async Task<CompanyPaidCycleDto> ReplayAnnulmentAsync(AppDbContext db, OwnCommand own,
        Guid companyId, Guid cycleId, Annulment command, CancellationToken ct)
    {
        if (own.Annulment is not { } annulment || annulment.CompanyId != companyId || annulment.CycleId != cycleId ||
            annulment.PayloadHash != command.Hash) throw Mismatch();
        return await MapAsync(db, annulment.CycleId, ct);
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

    private static async Task LockCompanyAsync(AppDbContext db, Guid companyId, CancellationToken ct)
    {
        var found = await db.Database.SqlQuery<int>(
            $"SELECT 1 AS \"Value\" FROM \"Empresas\" WHERE \"Id\" = {companyId} FOR NO KEY UPDATE").ToListAsync(ct);
        if (found.Count == 0) throw BusinessException.NotFound();
    }

    private static async Task<OwnCommand?> OwnCommandAsync(AppDbContext db, Guid actor, Guid commandId, CancellationToken ct)
    {
        var registration = await db.Set<CompanyPaidCycleCommand>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.ActorId == actor && x.CommandId == commandId, ct);
        var annulment = await db.Set<CompanyPaidCycleAnnulment>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.ActorId == actor && x.CommandId == commandId, ct);
        return registration is null && annulment is null ? null : new(registration, annulment);
    }

    private static Task<bool> EvidenceUsedAsync(AppDbContext db, string evidence, CancellationToken ct) =>
        db.Set<SubscriptionPaidCycle>().AnyAsync(x => x.Origin == PaidCycleOrigin.ApprovedPayment &&
            x.EvidenceReference == evidence, ct);

    private static Task<bool> OverlapsAsync(AppDbContext db, Guid companyId, Registration command, CancellationToken ct) =>
        db.Set<SubscriptionPaidCycle>().AnyAsync(x => x.CompanyId == companyId &&
            x.StartsAtUtc < command.EndsAtUtc && x.EndsAtUtc > command.StartsAtUtc, ct);

    private static async Task<CompanyPaidCycleDto> MapAsync(AppDbContext db, Guid cycleId, CancellationToken ct)
    {
        var cycle = await db.Set<SubscriptionPaidCycle>().IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == cycleId, ct);
        var annulment = cycle.AnnulmentId is null ? null : await db.Set<CompanyPaidCycleAnnulment>().AsNoTracking()
            .SingleAsync(x => x.CycleId == cycleId && x.Id == cycle.AnnulmentId, ct);
        return Map(cycle, annulment);
    }

    private static CompanyPaidCycleDto Map(SubscriptionPaidCycle cycle, CompanyPaidCycleAnnulment? annulment) => new(
        cycle.Id, cycle.CompanyId!.Value, CompanyPaidCyclePayload.Format(cycle.StartsAtUtc),
        CompanyPaidCyclePayload.Format(cycle.EndsAtUtc), cycle.SpaceLimit!.Value, cycle.Origin.ToString(),
        CompanyPaidCyclePayload.Format(cycle.RecordedAtUtc), annulment is null ? null
            : new(CompanyPaidCyclePayload.Format(annulment.AnnulledAtUtc), annulment.Reason));

    private static Registration ValidateRegistration(Guid companyId, RegisterCompanyPaidCycleInput input)
    {
        if (input.CommandId is not Guid commandId || commandId == Guid.Empty ||
            CompanyPaidCyclePayload.ParseInstant(input.StartsAtUtc) is not DateTime start ||
            CompanyPaidCyclePayload.ParseInstant(input.EndsAtUtc) is not DateTime end ||
            input.SpaceLimit is not (5 or 10 or 20) || !CompanyPaidCyclePayload.ValidEvidence(input.EvidenceReference))
            throw BusinessException.Invalid();
        var duration = end - start;
        if (duration < MinimumDuration || duration > MaximumDuration) throw IntervalInvalid();
        var evidence = input.EvidenceReference!;
        return new(commandId, start, end, input.SpaceLimit.Value, evidence,
            CompanyPaidCyclePayload.RegistrationHash(companyId, start, end, input.SpaceLimit.Value, evidence));
    }

    private static Annulment ValidateAnnulment(Guid companyId, Guid cycleId, AnnulCompanyPaidCycleInput input)
    {
        if (input.CommandId is not Guid commandId || commandId == Guid.Empty || input.Reason is null)
            throw BusinessException.Invalid();
        var span = input.Reason.AsSpan();
        for (var index = 0; index < span.Length;)
        {
            if (Rune.DecodeFromUtf16(span[index..], out var rune, out var consumed) != OperationStatus.Done ||
                Rune.IsControl(rune) || Rune.GetUnicodeCategory(rune) is UnicodeCategory.LineSeparator or
                    UnicodeCategory.ParagraphSeparator) throw BusinessException.Invalid();
            index += consumed;
        }
        var reason = input.Reason.Trim();
        var length = 0;
        foreach (var _ in reason.EnumerateRunes()) length++;
        if (length is < 10 or > 500) throw BusinessException.Invalid();
        return new(commandId, reason, CompanyPaidCyclePayload.AnnulmentHash(companyId, cycleId, reason));
    }

    private static DateTime Truncate(DateTimeOffset instant) =>
        new(instant.UtcTicks - instant.UtcTicks % 10, DateTimeKind.Utc);

    private static BusinessException IntervalInvalid() => new(400, "CYCLE_INTERVAL_INVALID",
        "O período deve durar de 1 a 366 dias e começar entre 15 minutos atrás e 90 dias à frente.");

    private static BusinessException EvidenceDuplicate() => BusinessException.Conflict("PAID_CYCLE_EVIDENCE_DUPLICATE",
        "A referência do pagamento já está registrada em um ciclo válido.");

    private static BusinessException Overlap() => BusinessException.Conflict("PAID_CYCLE_OVERLAP",
        "O período informado coincide com outro ciclo válido da empresa.");

    private static BusinessException AlreadyAnnulled() => BusinessException.Conflict("PAID_CYCLE_ALREADY_ANNULLED",
        "Este ciclo já foi anulado.");

    private static BusinessException Mismatch() => BusinessException.Conflict("PAID_CYCLE_COMMAND_MISMATCH",
        "A chave já foi usada com dados ou operação diferentes.");

    private static BusinessException Retry() => BusinessException.Conflict("PAID_CYCLE_CONCURRENCY_RETRY",
        "Os ciclos da empresa mudaram ao mesmo tempo. Consulte o registro antes de tentar novamente.");

    private static bool Concurrent(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
            if (current is PostgresException postgres && postgres.SqlState is PostgresErrorCodes.SerializationFailure or
                PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ExclusionViolation)
                return true;
        return false;
    }
}

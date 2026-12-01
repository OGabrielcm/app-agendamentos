using System.Data;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agendamentos.Api.Finance;

public sealed class PersonalPaidCycleService(IDbContextFactory<AppDbContext> contexts, TimeProvider clock)
{
    private static readonly TimeSpan Backdating = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan Advance = TimeSpan.FromDays(90);
    private static readonly TimeSpan MinimumDuration = TimeSpan.FromDays(1);
    private static readonly TimeSpan MaximumDuration = TimeSpan.FromDays(366);
    private const int PageSize = 100;

    private sealed record Registration(Guid CommandId, DateTime StartsAtUtc, DateTime EndsAtUtc,
        string EvidenceReference, string Hash);
    private sealed record Annulment(Guid CommandId, string Reason, string Hash);
    private sealed record OwnCommand(PersonalPaidCycleCommand? Registration, PersonalPaidCycleAnnulment? Annulment);

    public async Task<PersonalPaidCycleListDto> ListAsync(PersonalExportCredential credential, Guid userId,
        CancellationToken ct)
    {
        PersonalPaidCycleListDto result;
        await using (var db = await contexts.CreateDbContextAsync(ct))
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct))
        {
            await AuthorizeAsync(db, credential, false, ct);
            var user = await db.Users.AsNoTracking().Where(x => x.Id == userId && !x.PendingSignup)
                .Select(x => new { x.Id, x.Nome, x.Email }).SingleOrDefaultAsync(ct) ?? throw BusinessException.NotFound();
            var now = Truncate(clock.GetUtcNow());
            var cycles = await db.Set<SubscriptionPaidCycle>().IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.PersonalOwnerId == userId).OrderByDescending(x => x.StartsAtUtc).ThenByDescending(x => x.Id)
                .Take(PageSize + 1).ToListAsync(ct);
            var hasMore = cycles.Count > PageSize;
            if (hasMore) cycles.RemoveAt(PageSize);
            var ids = cycles.Select(x => x.Id).ToArray();
            var annulments = await db.Set<PersonalPaidCycleAnnulment>().AsNoTracking()
                .Where(x => x.UserId == userId && ids.Contains(x.CycleId)).ToDictionaryAsync(x => x.CycleId, ct);
            var active = await db.Set<SubscriptionPaidCycle>().AsNoTracking()
                .Where(x => x.PersonalOwnerId == userId && x.StartsAtUtc <= now && x.EndsAtUtc > now)
                .Select(x => (Guid?)x.Id).SingleOrDefaultAsync(ct);
            result = new(user.Id, user.Nome, user.Email, CompanyPaidCyclePayload.Format(now), active,
                cycles.Select(x => Map(x, annulments.GetValueOrDefault(x.Id))).ToArray(), hasMore);
            await transaction.CommitAsync(ct);
        }
        await FinalCheckAsync(credential, ct);
        return result;
    }

    public async Task<PersonalPaidCycleCommandDto> CommandAsync(PersonalExportCredential credential, Guid userId,
        Guid commandId, CancellationToken ct)
    {
        if (commandId == Guid.Empty) throw BusinessException.Invalid();
        PersonalPaidCycleCommandDto result;
        await using (var db = await contexts.CreateDbContextAsync(ct))
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct))
        {
            await AuthorizeAsync(db, credential, false, ct);
            if (!await db.Users.AsNoTracking().AnyAsync(x => x.Id == userId && !x.PendingSignup, ct))
                throw BusinessException.NotFound();
            var own = await OwnCommandAsync(db, credential.Actor, commandId, ct);
            result = own?.Registration is { } registration && registration.UserId == userId
                ? new(commandId, "Applied", await MapAsync(db, registration.CycleId, ct))
                : own?.Annulment is { } annulment && annulment.UserId == userId
                    ? new(commandId, "Annulled", await MapAsync(db, annulment.CycleId, ct))
                    : new(commandId, "NotFound", null);
            await transaction.CommitAsync(ct);
        }
        await FinalCheckAsync(credential, ct);
        return result;
    }

    public async Task<PersonalPaidCycleDto> RegisterAsync(PersonalExportCredential credential, Guid userId,
        RegisterPersonalPaidCycleInput input, CancellationToken ct)
    {
        var command = ValidateRegistration(userId, input);
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            await AuthorizeAsync(db, credential, true, ct);
            await LockUserAsync(db, userId, ct);
            var own = await OwnCommandAsync(db, credential.Actor, command.CommandId, ct);
            if (own is null && await Privacy.AccountErasureService.ErasedAsync(db, userId, ct))
                throw Privacy.AccountErasureService.Erased();
            if (own is not null)
            {
                var replay = await ReplayRegistrationAsync(db, own, userId, command, ct);
                await FinalCheckAsync(credential, ct);
                await transaction.CommitAsync(ct);
                return replay;
            }
            var now = Truncate(clock.GetUtcNow());
            if (command.StartsAtUtc < now - Backdating || command.StartsAtUtc > now + Advance) throw IntervalInvalid();
            if (command.StartsAtUtc > now)
            {
                var active = PlanEntitlementService.Active(await db.Set<SubscriptionPaidCycle>().AsNoTracking()
                    .Where(x => x.PersonalOwnerId == userId).ToArrayAsync(ct), now);
                if (active is null || active.EndsAtUtc != command.StartsAtUtc)
                    throw BusinessException.Conflict("PAID_CYCLE_FUTURE_START_NOT_ADJACENT",
                        "Um início futuro só é aceito como renovação que começa exatamente no fim do ciclo vigente.");
            }
            if (await EvidenceUsedAsync(db, command.EvidenceReference, ct)) throw EvidenceDuplicate();
            if (await OverlapsAsync(db, userId, command, ct)) throw Overlap();
            var cycle = new SubscriptionPaidCycle
            {
                PersonalOwnerId = userId,
                StartsAtUtc = command.StartsAtUtc,
                EndsAtUtc = command.EndsAtUtc,
                RecordedAtUtc = now,
                Origin = PaidCycleOrigin.ApprovedPayment,
                EvidenceReference = command.EvidenceReference
            };
            db.Set<SubscriptionPaidCycle>().Add(cycle);
            db.Set<PersonalPaidCycleCommand>().Add(new PersonalPaidCycleCommand
            {
                ActorId = credential.Actor,
                CommandId = command.CommandId,
                UserId = userId,
                CycleId = cycle.Id,
                PayloadHash = command.Hash,
                RecordedAtUtc = now
            });
            db.AuditEvents.Add(new AuditEvent
            {
                ActorId = credential.Actor,
                ResourceId = cycle.Id,
                Action = PersonalPaidCycleAuditActions.Registered,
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
            return await ReconcileRegistrationAsync(credential, userId, command, ct);
        }
    }

    public async Task<PersonalPaidCycleDto> AnnulAsync(PersonalExportCredential credential, Guid userId,
        Guid cycleId, AnnulPersonalPaidCycleInput input, CancellationToken ct)
    {
        var command = ValidateAnnulment(userId, cycleId, input);
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            await AuthorizeAsync(db, credential, true, ct);
            await LockUserAsync(db, userId, ct);
            var own = await OwnCommandAsync(db, credential.Actor, command.CommandId, ct);
            if (own is not null)
            {
                var replay = await ReplayAnnulmentAsync(db, own, userId, cycleId, command, ct);
                await FinalCheckAsync(credential, ct);
                await transaction.CommitAsync(ct);
                return replay;
            }
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM \"SubscriptionPaidCycles\" WHERE \"Id\" = {cycleId} AND \"PersonalOwnerId\" = {userId} FOR NO KEY UPDATE", ct);
            var cycle = await db.Set<SubscriptionPaidCycle>().IgnoreQueryFilters().AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == cycleId && x.PersonalOwnerId == userId, ct) ?? throw BusinessException.NotFound();
            if (cycle.Origin != PaidCycleOrigin.ApprovedPayment)
                throw BusinessException.Conflict("PAID_CYCLE_NOT_ANNULLABLE", "Este ciclo não pode ser anulado por esta área.");
            if (cycle.AnnulmentId is not null) throw AlreadyAnnulled();
            var now = Truncate(clock.GetUtcNow());
            if (cycle.RecordedAtUtc > now) throw Retry();
            var annulment = new PersonalPaidCycleAnnulment
            {
                CycleId = cycleId,
                UserId = userId,
                ActorId = credential.Actor,
                CommandId = command.CommandId,
                Reason = command.Reason,
                PayloadHash = command.Hash,
                AnnulledAtUtc = now
            };
            db.Set<PersonalPaidCycleAnnulment>().Add(annulment);
            db.AuditEvents.Add(new AuditEvent
            {
                ActorId = credential.Actor,
                ResourceId = cycleId,
                Action = PersonalPaidCycleAuditActions.Annulled,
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
            return await ReconcileAnnulmentAsync(credential, userId, cycleId, command, ct);
        }
    }

    private async Task<PersonalPaidCycleDto> ReconcileRegistrationAsync(PersonalExportCredential credential,
        Guid userId, Registration command, CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        await AuthorizeAsync(db, credential, true, ct);
        await LockUserAsync(db, userId, ct);
        var own = await OwnCommandAsync(db, credential.Actor, command.CommandId, ct);
        if (own is null)
        {
            if (await EvidenceUsedAsync(db, command.EvidenceReference, ct)) throw EvidenceDuplicate();
            if (await OverlapsAsync(db, userId, command, ct)) throw Overlap();
            throw Retry();
        }
        var replay = await ReplayRegistrationAsync(db, own, userId, command, ct);
        await FinalCheckAsync(credential, ct);
        await transaction.CommitAsync(ct);
        return replay;
    }

    private async Task<PersonalPaidCycleDto> ReconcileAnnulmentAsync(PersonalExportCredential credential,
        Guid userId, Guid cycleId, Annulment command, CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        await AuthorizeAsync(db, credential, true, ct);
        await LockUserAsync(db, userId, ct);
        var own = await OwnCommandAsync(db, credential.Actor, command.CommandId, ct);
        if (own is null)
        {
            if (await db.Set<SubscriptionPaidCycle>().IgnoreQueryFilters().AnyAsync(x =>
                    x.Id == cycleId && x.PersonalOwnerId == userId && x.AnnulmentId != null, ct)) throw AlreadyAnnulled();
            throw Retry();
        }
        var replay = await ReplayAnnulmentAsync(db, own, userId, cycleId, command, ct);
        await FinalCheckAsync(credential, ct);
        await transaction.CommitAsync(ct);
        return replay;
    }

    private static async Task<PersonalPaidCycleDto> ReplayRegistrationAsync(AppDbContext db, OwnCommand own,
        Guid userId, Registration command, CancellationToken ct)
    {
        if (own.Registration is not { } registration || registration.UserId != userId ||
            registration.PayloadHash != command.Hash) throw Mismatch();
        return await MapAsync(db, registration.CycleId, ct);
    }

    private static async Task<PersonalPaidCycleDto> ReplayAnnulmentAsync(AppDbContext db, OwnCommand own,
        Guid userId, Guid cycleId, Annulment command, CancellationToken ct)
    {
        if (own.Annulment is not { } annulment || annulment.UserId != userId || annulment.CycleId != cycleId ||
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

    private static async Task LockUserAsync(AppDbContext db, Guid userId, CancellationToken ct)
    {
        var found = await db.Database.SqlQuery<int>(
            $"SELECT 1 AS \"Value\" FROM \"AspNetUsers\" WHERE \"Id\" = {userId} AND NOT \"PendingSignup\" FOR NO KEY UPDATE").ToListAsync(ct);
        if (found.Count == 0) throw BusinessException.NotFound();
    }

    private static async Task<OwnCommand?> OwnCommandAsync(AppDbContext db, Guid actor, Guid commandId, CancellationToken ct)
    {
        var registration = await db.Set<PersonalPaidCycleCommand>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.ActorId == actor && x.CommandId == commandId, ct);
        var annulment = await db.Set<PersonalPaidCycleAnnulment>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.ActorId == actor && x.CommandId == commandId, ct);
        return registration is null && annulment is null ? null : new(registration, annulment);
    }

    private static Task<bool> EvidenceUsedAsync(AppDbContext db, string evidence, CancellationToken ct) =>
        db.Set<SubscriptionPaidCycle>().AnyAsync(x => x.Origin == PaidCycleOrigin.ApprovedPayment &&
            x.EvidenceReference == evidence, ct);

    private static Task<bool> OverlapsAsync(AppDbContext db, Guid userId, Registration command, CancellationToken ct) =>
        db.Set<SubscriptionPaidCycle>().AnyAsync(x => x.PersonalOwnerId == userId &&
            x.StartsAtUtc < command.EndsAtUtc && x.EndsAtUtc > command.StartsAtUtc, ct);

    private static async Task<PersonalPaidCycleDto> MapAsync(AppDbContext db, Guid cycleId, CancellationToken ct)
    {
        var cycle = await db.Set<SubscriptionPaidCycle>().IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == cycleId, ct);
        var annulment = cycle.AnnulmentId is null ? null : await db.Set<PersonalPaidCycleAnnulment>().AsNoTracking()
            .SingleAsync(x => x.CycleId == cycleId && x.Id == cycle.AnnulmentId, ct);
        return Map(cycle, annulment);
    }

    private static PersonalPaidCycleDto Map(SubscriptionPaidCycle cycle, PersonalPaidCycleAnnulment? annulment) => new(
        cycle.Id, cycle.PersonalOwnerId!.Value, CompanyPaidCyclePayload.Format(cycle.StartsAtUtc),
        CompanyPaidCyclePayload.Format(cycle.EndsAtUtc), cycle.Origin.ToString(),
        CompanyPaidCyclePayload.Format(cycle.RecordedAtUtc), annulment is null ? null
            : new(CompanyPaidCyclePayload.Format(annulment.AnnulledAtUtc), annulment.Reason));

    private static Registration ValidateRegistration(Guid userId, RegisterPersonalPaidCycleInput input)
    {
        if (input.CommandId is not Guid commandId || commandId == Guid.Empty ||
            CompanyPaidCyclePayload.ParseInstant(input.StartsAtUtc) is not DateTime start ||
            CompanyPaidCyclePayload.ParseInstant(input.EndsAtUtc) is not DateTime end ||
            !CompanyPaidCyclePayload.ValidEvidence(input.EvidenceReference))
            throw BusinessException.Invalid();
        var duration = end - start;
        if (duration < MinimumDuration || duration > MaximumDuration) throw IntervalInvalid();
        var evidence = input.EvidenceReference!;
        return new(commandId, start, end, evidence,
            CompanyPaidCyclePayload.PersonalRegistrationHash(userId, start, end, evidence));
    }

    private static Annulment ValidateAnnulment(Guid userId, Guid cycleId, AnnulPersonalPaidCycleInput input)
    {
        if (input.CommandId is not Guid commandId || commandId == Guid.Empty ||
            CompanyPaidCyclePayload.AnnulmentReason(input.Reason) is not string reason)
            throw BusinessException.Invalid();
        return new(commandId, reason, CompanyPaidCyclePayload.PersonalAnnulmentHash(userId, cycleId, reason));
    }

    private static DateTime Truncate(DateTimeOffset instant) =>
        new(instant.UtcTicks - instant.UtcTicks % 10, DateTimeKind.Utc);

    private static BusinessException IntervalInvalid() => new(400, "CYCLE_INTERVAL_INVALID",
        "O período deve durar de 1 a 366 dias e começar entre 15 minutos atrás e 90 dias à frente.");

    private static BusinessException EvidenceDuplicate() => BusinessException.Conflict("PAID_CYCLE_EVIDENCE_DUPLICATE",
        "A referência do pagamento já está registrada em um ciclo válido.");

    private static BusinessException Overlap() => BusinessException.Conflict("PAID_CYCLE_OVERLAP",
        "O período informado coincide com outro ciclo válido desta conta.");

    private static BusinessException AlreadyAnnulled() => BusinessException.Conflict("PAID_CYCLE_ALREADY_ANNULLED",
        "Este ciclo já foi anulado.");

    private static BusinessException Mismatch() => BusinessException.Conflict("PAID_CYCLE_COMMAND_MISMATCH",
        "A chave já foi usada com dados ou operação diferentes.");

    private static BusinessException Retry() => BusinessException.Conflict("PAID_CYCLE_CONCURRENCY_RETRY",
        "Os ciclos da conta mudaram ao mesmo tempo. Consulte o registro antes de tentar novamente.");

    private static bool Concurrent(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
            if (current is PostgresException postgres && postgres.SqlState is PostgresErrorCodes.SerializationFailure or
                PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ExclusionViolation)
                return true;
        return false;
    }
}

using System.ComponentModel.DataAnnotations;
using System.Data;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agendamentos.Api.Communications;

public sealed record NotificationDto(Guid Id, Guid? BookingId, string CustomerName,
    string RecipientEmail, string Kind, string Status, DateTime DueAtUtc,
    DateTime? CapturedAtUtc, int AttemptCount, int ManualRetryCount,
    string Subject, string Body, string? FailureCode, bool CanCorrectRecipient = false);
public sealed record NotificationPage(IReadOnlyList<NotificationDto> Items, int Total, int Page);
public sealed record CorrectNotificationRecipientInput([Required, EmailAddress] string Email);

public sealed class NotificationManagementService(AppDbContext db, CompanyService companies,
    TimeProvider clock)
{
    public Task<NotificationPage> PersonalListAsync(Guid actor, int page, string? status, CancellationToken ct) =>
        ListAsync(db.NotificationJobs.Where(x => x.PersonalOwnerId == actor &&
            x.Customer.PersonalOwnerId == actor), page, status, true, ct);

    public async Task<NotificationPage> CompanyListAsync(Guid actor, Guid companyId,
        int page, string? status, CancellationToken ct)
    {
        await CompanyAccess(actor, companyId, false, ct);
        var canCorrect = await companies.HasPermissionAsync(actor, companyId, FuncoesEmpresa.ClientesGerir, ct);
        return await ListAsync(db.NotificationJobs.Where(x => x.CompanyId == companyId &&
            x.Customer.CompanyId == companyId), page, status, canCorrect, ct);
    }

    public Task<NotificationDto> PersonalRetryAsync(Guid actor, Guid id, CancellationToken ct) =>
        RetryAsync(actor, null, id, ct);

    public Task<NotificationDto> CompanyRetryAsync(Guid actor, Guid companyId, Guid id, CancellationToken ct) =>
        RetryAsync(actor, companyId, id, ct);

    public Task<NotificationDto> PersonalCorrectAsync(Guid actor, Guid id,
        CorrectNotificationRecipientInput input, CancellationToken ct) =>
        CorrectAsync(actor, null, id, input, ct);

    public Task<NotificationDto> CompanyCorrectAsync(Guid actor, Guid companyId, Guid id,
        CorrectNotificationRecipientInput input, CancellationToken ct) =>
        CorrectAsync(actor, companyId, id, input, ct);

    private static async Task<NotificationPage> ListAsync(IQueryable<NotificationJob> query,
        int page, string? status, bool canCorrect, CancellationToken ct)
    {
        if (page is < 1 or > 10000) throw BusinessException.Invalid();
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<NotificationStatus>(status, true, out var selected) ||
                !Enum.IsDefined(selected) || !string.Equals(selected.ToString(), status, StringComparison.OrdinalIgnoreCase))
                throw BusinessException.Invalid();
            query = query.Where(x => x.Status == selected);
        }
        var total = await query.CountAsync(ct);
        var jobs = await query.AsNoTracking().Include(x => x.Customer)
            .OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
            .Skip((page - 1) * 25).Take(25).ToListAsync(ct);
        return new(jobs.Select(job => Map(job, canCorrect)).ToArray(), total, page);
    }

    private async Task<NotificationDto> RetryAsync(Guid actor, Guid? companyId, Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            await Access(actor, companyId, false, ct);
            var job = await Job(companyId, actor, id, ct);
            if (job.Status != NotificationStatus.Failed)
                throw new BusinessException(409, "REENVIO_INDISPONIVEL", "Somente uma falha persistente pode ser reenviada.");
            Reset(job);
            Audit(actor, job.CompanyId, "Comunicacao.ReenvioSolicitado", id);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Map(job, companyId is null || await companies.HasPermissionAsync(actor,
                companyId.Value, FuncoesEmpresa.ClientesGerir, ct));
        }
        catch (Exception error) when (Concurrent(error))
        {
            throw Conflict();
        }
    }

    private async Task<NotificationDto> CorrectAsync(Guid actor, Guid? companyId, Guid id,
        CorrectNotificationRecipientInput input, CancellationToken ct)
    {
        var email = InputText.Required(input.Email, 256);
        if (!new EmailAddressAttribute().IsValid(email)) throw BusinessException.Invalid();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            await Access(actor, companyId, true, ct);
            var job = await Job(companyId, actor, id, ct);
            if (job.Status != NotificationStatus.Failed)
                throw new BusinessException(409, "CORRECAO_INDISPONIVEL", "Corrija uma mensagem com falha persistente.");
            var customer = job.Customer;
            customer.Email = email;
            var pending = await db.NotificationJobs.Where(x => x.CustomerId == customer.Id &&
                (x.Status == NotificationStatus.Queued || x.Status == NotificationStatus.Failed)).ToListAsync(ct);
            foreach (var item in pending) item.RecipientEmail = email;
            Reset(job);
            Audit(actor, job.CompanyId, "Comunicacao.DestinatarioCorrigido", customer.Id);
            Audit(actor, job.CompanyId, "Comunicacao.ReenvioSolicitado", id);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Map(job, true);
        }
        catch (Exception error) when (Concurrent(error))
        {
            throw Conflict();
        }
    }

    private void Reset(NotificationJob job)
    {
        job.Status = NotificationStatus.Queued;
        job.NextAttemptAtUtc = clock.GetUtcNow().UtcDateTime;
        job.AttemptCount = 0;
        job.ManualRetryCount++;
        job.FailureCode = null;
    }

    private async Task<NotificationJob> Job(Guid? companyId, Guid actor, Guid id, CancellationToken ct) =>
        await db.NotificationJobs.Include(x => x.Customer)
            .Where(x => x.Id == id && (companyId.HasValue
                ? x.CompanyId == companyId && x.Customer.CompanyId == companyId
                : x.PersonalOwnerId == actor && x.Customer.PersonalOwnerId == actor))
            .SingleOrDefaultAsync(ct) ?? throw BusinessException.NotFound();

    private Task Access(Guid actor, Guid? companyId, bool correcting, CancellationToken ct) =>
        companyId is Guid company ? CompanyAccess(actor, company, correcting, ct) : PersonalAccess(actor, ct);

    private async Task PersonalAccess(Guid actor, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(x => x.Id == actor && x.AccessEnabled && !x.PendingInvitation, ct))
            throw BusinessException.NotFound();
    }

    private async Task CompanyAccess(Guid actor, Guid companyId, bool correcting, CancellationToken ct)
    {
        if (!await companies.HasPermissionAsync(actor, companyId, FuncoesEmpresa.AgendaGerir, ct) ||
            correcting && !await companies.HasPermissionAsync(actor, companyId, FuncoesEmpresa.ClientesGerir, ct))
            throw BusinessException.NotFound();
    }

    private void Audit(Guid actor, Guid? companyId, string action, Guid resourceId) => db.AuditEvents.Add(new AuditEvent
    {
        ActorId = actor,
        EmpresaId = companyId,
        Action = action,
        ResourceId = resourceId,
        OccurredAt = clock.GetUtcNow().UtcDateTime
    });

    private static NotificationDto Map(NotificationJob job, bool canCorrect) =>
        new(job.Id, job.BookingId, job.Customer.Name, job.RecipientEmail, job.Kind.ToString(),
            job.Status.ToString(), job.DueAtUtc, job.CapturedAtUtc, job.AttemptCount,
            job.ManualRetryCount, job.Subject, job.Body, job.FailureCode, canCorrect);

    private static bool Concurrent(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
        {
            if (current is DbUpdateConcurrencyException) return true;
            if (current is PostgresException postgres)
                return postgres.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected;
        }
        return false;
    }

    private static BusinessException Conflict() =>
        new(409, "CONCORRENCIA_REPETIR", "A comunicação mudou ao mesmo tempo. Atualize e tente novamente.");
}

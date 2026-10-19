using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agendamentos.Api.Contexts;

public sealed record CustomerDuplicateReviewItem(Guid Id, string Status, DateTime CreatedAtUtc,
    DateTime? DecidedAtUtc, bool EmailMatches, bool MobileMatches,
    ContextCustomerDto FirstCustomer, ContextCustomerDto SecondCustomer, string ReviewFingerprint,
    Guid? SurvivorCustomerId, Guid? NameSourceCustomerId, Guid? EmailSourceCustomerId,
    Guid? MobileSourceCustomerId, Guid? ActiveSourceCustomerId);
public sealed record CustomerDuplicateReviewPage(IReadOnlyList<CustomerDuplicateReviewItem> Items, string? NextCursor);
public sealed record ConfirmDifferentCustomersInput(string? Fingerprint);

public sealed partial class CustomerDuplicateReviewService(AppDbContext db, CompanyService companies, TimeProvider clock)
{
    public async Task DetectAsync(ContextCustomer customer, Guid actor, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("A detecção precisa participar da transação do cadastro.");
        if (customer.Id == Guid.Empty || actor == Guid.Empty ||
            (customer.PersonalOwnerId is null) == (customer.CompanyId is null) ||
            customer.PersonalOwnerId is Guid owner && owner != actor)
            throw BusinessException.Invalid();
        var email = customer.Email.Trim().ToLowerInvariant();
        var mobile = customer.Mobile.Trim();
        var candidates = await db.ContextCustomers.AsNoTracking().Where(x => x.Id != customer.Id &&
                x.PersonalOwnerId == customer.PersonalOwnerId && x.CompanyId == customer.CompanyId &&
                !db.CustomerIdentityMergeMembers.Any(m => m.CustomerId == x.Id &&
                    m.Role == CustomerIdentityMergeRole.Source) &&
                (x.Email.Trim().ToLower() == email || x.Mobile.Trim() == mobile))
            .Select(x => new
            {
                x.Id,
                EmailMatches = x.Email.Trim().ToLower() == email,
                MobileMatches = x.Mobile.Trim() == mobile
            }).ToListAsync(ct);
        var existing = await Scoped(customer.PersonalOwnerId, customer.CompanyId).AsNoTracking()
            .Where(x => x.FirstCustomerId == customer.Id || x.SecondCustomerId == customer.Id)
            .Select(x => new { x.FirstCustomerId, x.SecondCustomerId }).ToListAsync(ct);
        var reviewedIds = existing.Select(x => x.FirstCustomerId == customer.Id ? x.SecondCustomerId : x.FirstCustomerId)
            .ToHashSet();
        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var candidate in candidates)
        {
            if (reviewedIds.Contains(candidate.Id)) continue;
            var first = string.CompareOrdinal(customer.Id.ToString("N"), candidate.Id.ToString("N")) < 0;
            var review = new CustomerDuplicateReview
            {
                PersonalOwnerId = customer.PersonalOwnerId,
                CompanyId = customer.CompanyId,
                FirstCustomerId = first ? customer.Id : candidate.Id,
                SecondCustomerId = first ? candidate.Id : customer.Id,
                EmailMatches = candidate.EmailMatches,
                MobileMatches = candidate.MobileMatches,
                CreatedAtUtc = now,
                InitialDetectedById = actor
            };
            db.Set<CustomerDuplicateReview>().Add(review);
            db.AuditEvents.Add(new AuditEvent
            {
                ActorId = actor,
                EmpresaId = customer.CompanyId,
                Action = "ClienteSemelhante.Detectado",
                ResourceId = review.Id,
                OccurredAt = now
            });
        }
    }

    public async Task<CustomerDuplicateReviewPage> ListAsync(Guid actor, Guid? companyId, string status,
        string? cursor, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await EnsureManagerAsync(actor, companyId, ct);
        var state = status switch
        {
            "Pending" => CustomerDuplicateReviewStatus.Pending,
            "Different" => CustomerDuplicateReviewStatus.Different,
            "Merged" => CustomerDuplicateReviewStatus.Merged,
            _ => throw BusinessException.Invalid()
        };
        var query = Scoped(companyId is null ? actor : null, companyId).AsNoTracking().Where(x => x.Status == state);
        if (cursor is not null)
        {
            var (createdAt, id) = DecodeCursor(cursor, actor, companyId, status);
            query = query.Where(x => EF.Functions.LessThan(ValueTuple.Create(x.CreatedAtUtc, x.Id),
                ValueTuple.Create(createdAt, id)));
        }
        var rows = await query.Include(x => x.FirstCustomer).Include(x => x.SecondCustomer)
            .OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id).Take(51).ToListAsync(ct);
        foreach (var row in rows) ValidateReferences(row, actor, companyId);
        string? nextCursor = null;
        if (rows.Count > 50)
        {
            rows.RemoveAt(50);
            var last = rows[^1];
            nextCursor = WebEncoders.Base64UrlEncode(Encoding.ASCII.GetBytes(
                $"1|{actor:N}|{companyId?.ToString("N") ?? "-"}|{status}|{last.CreatedAtUtc.Ticks.ToString(CultureInfo.InvariantCulture)}|{last.Id:N}"));
        }
        var result = new CustomerDuplicateReviewPage(rows.Select(x => Map(x, actor, companyId)).ToArray(), nextCursor);
        await transaction.CommitAsync(ct);
        return result;
    }

    public async Task<CustomerDuplicateReviewItem> DifferentAsync(Guid actor, Guid? companyId, Guid id,
        ConfirmDifferentCustomersInput input, CancellationToken ct)
    {
        if (input.Fingerprint is not { Length: 64 } fingerprint || !fingerprint.All(Uri.IsHexDigit))
            throw BusinessException.Invalid();
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            await EnsureManagerAsync(actor, companyId, ct);
            var review = await Scoped(companyId is null ? actor : null, companyId)
                .Include(x => x.FirstCustomer).Include(x => x.SecondCustomer).SingleOrDefaultAsync(x => x.Id == id, ct)
                ?? throw BusinessException.NotFound();
            ValidateReferences(review, actor, companyId);
            if (review.Status != CustomerDuplicateReviewStatus.Pending ||
                !string.Equals(Map(review, actor, companyId).ReviewFingerprint, fingerprint, StringComparison.Ordinal))
                throw Changed();
            var now = clock.GetUtcNow().UtcDateTime;
            if (now < review.CreatedAtUtc) throw Changed();
            review.Status = CustomerDuplicateReviewStatus.Different;
            review.DecidedAtUtc = now;
            review.DecidedById = actor;
            db.AuditEvents.Add(new AuditEvent
            {
                ActorId = actor,
                EmpresaId = companyId,
                Action = "ClienteSemelhante.PessoasDiferentes",
                ResourceId = review.Id,
                OccurredAt = now
            });
            await db.SaveChangesAsync(ct);
            await db.Entry(review).ReloadAsync(ct);
            await transaction.CommitAsync(ct);
            return Map(review, actor, companyId);
        }
        catch (Exception error) when (Concurrent(error))
        {
            throw new BusinessException(409, "CONCORRENCIA_REPETIR",
                "A revisão ou o cadastro mudou ao mesmo tempo. Atualize antes de decidir novamente.");
        }
    }

    private IQueryable<CustomerDuplicateReview> Scoped(Guid? owner, Guid? companyId) =>
        db.Set<CustomerDuplicateReview>().Where(x => x.PersonalOwnerId == owner && x.CompanyId == companyId);

    private async Task EnsureManagerAsync(Guid actor, Guid? companyId, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(x => x.Id == actor && x.AccessEnabled && !x.PendingInvitation, ct))
            throw BusinessException.NotFound();
        if (companyId is not Guid company) return;
        await companies.GetAsync(actor, company, ct);
        if (!await companies.HasPermissionAsync(actor, company, FuncoesEmpresa.ClientesGerir, ct))
            throw BusinessException.NotFound();
    }

    private static void ValidateReferences(CustomerDuplicateReview review, Guid actor, Guid? companyId)
    {
        var owner = companyId is null ? actor : (Guid?)null;
        if (review.PersonalOwnerId != owner || review.CompanyId != companyId ||
            review.FirstCustomer.Id != review.FirstCustomerId || review.SecondCustomer.Id != review.SecondCustomerId ||
            review.FirstCustomer.PersonalOwnerId != owner || review.SecondCustomer.PersonalOwnerId != owner ||
            review.FirstCustomer.CompanyId != companyId || review.SecondCustomer.CompanyId != companyId ||
            string.CompareOrdinal(review.FirstCustomerId.ToString("N"), review.SecondCustomerId.ToString("N")) >= 0)
            throw new BusinessException(409, "REVISAO_DADOS_INCONSISTENTES",
                "Não foi possível consultar uma revisão consistente. Solicite a revisão dos cadastros.");
    }

    private static CustomerDuplicateReviewItem Map(CustomerDuplicateReview review, Guid actor, Guid? companyId)
    {
        var first = new ContextCustomerDto(review.FirstCustomer.Id, review.FirstCustomer.Name,
            review.FirstCustomer.Email, review.FirstCustomer.Mobile, review.FirstCustomer.Active);
        var second = new ContextCustomerDto(review.SecondCustomer.Id, review.SecondCustomer.Name,
            review.SecondCustomer.Email, review.SecondCustomer.Mobile, review.SecondCustomer.Active);
        var fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            actor,
            requestedCompanyId = companyId,
            review.Id,
            review.PersonalOwnerId,
            review.CompanyId,
            review.Status,
            review.CreatedAtUtc,
            review.InitialDetectedById,
            review.DecidedAtUtc,
            review.DecidedById,
            review.SurvivorCustomerId,
            review.NameSourceCustomerId,
            review.EmailSourceCustomerId,
            review.MobileSourceCustomerId,
            review.ActiveSourceCustomerId,
            review.EmailMatches,
            review.MobileMatches,
            first,
            second
        })));
        return new(review.Id, review.Status.ToString(), review.CreatedAtUtc, review.DecidedAtUtc,
            review.EmailMatches, review.MobileMatches, first, second, fingerprint,
            review.SurvivorCustomerId, review.NameSourceCustomerId, review.EmailSourceCustomerId,
            review.MobileSourceCustomerId, review.ActiveSourceCustomerId);
    }

    private static (DateTime CreatedAt, Guid Id) DecodeCursor(string cursor, Guid actor, Guid? companyId, string status)
    {
        if (cursor.Length is < 1 or > 512 || cursor.Any(x => !char.IsAsciiLetterOrDigit(x) && x is not '-' and not '_'))
            throw BusinessException.Invalid();
        string[] parts;
        try { parts = Encoding.ASCII.GetString(WebEncoders.Base64UrlDecode(cursor)).Split('|'); }
        catch (FormatException) { throw BusinessException.Invalid(); }
        if (parts.Length != 6 || parts[0] != "1" ||
            !Guid.TryParseExact(parts[1], "N", out var encodedActor) || encodedActor != actor ||
            parts[2] != (companyId?.ToString("N") ?? "-") || parts[3] != status ||
            !long.TryParse(parts[4], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks) ||
            ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks ||
            !Guid.TryParseExact(parts[5], "N", out var id)) throw BusinessException.Invalid();
        return (new DateTime(ticks, DateTimeKind.Utc), id);
    }

    private static bool Concurrent(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
        {
            if (current is DbUpdateConcurrencyException) return true;
            if (current is PostgresException postgres && postgres.SqlState is
                PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected or
                PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ExclusionViolation) return true;
        }
        return false;
    }

    private static BusinessException Changed() => new(409, "REVISAO_CLIENTES_REVISAR",
        "A revisão ou os dados dos clientes mudaram. Atualize antes de confirmar pessoas diferentes.");
}

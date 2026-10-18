using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Contexts;

public sealed record SeriesCancellationInput(string? Fingerprint);
public sealed record SeriesCancellationOccurrence(Guid Id, int? SeriesIndex, string CustomerName,
    string ServiceName, int DurationMinutes, decimal Price, DateOnly Date, TimeOnly StartTime,
    TimeOnly EndTime, DateTime StartsAtUtc, DateTime EndsAtUtc, Guid ProfessionalId,
    string ProfessionalName, Guid? SpaceId, string? SpaceName, int PendingProposalCount);
public sealed record SeriesCancellationPreview(Guid AnchorId, Guid SeriesId, string TimeZoneId,
    string Fingerprint, IReadOnlyList<SeriesCancellationOccurrence> Occurrences);
public sealed record SeriesCancellationResult(IReadOnlyList<Guid> CancelledIds);

// Os cancelamentos individuais compartilham este DbContext e esta transação.
// A confirmação valida novamente todo o conjunto antes da primeira escrita.
public sealed class SeriesCancellationService(AppDbContext db, ContextBookingService personal,
    CompanyBookingService companyBookings, CompanyService companies, AgendaClock agendaClock,
    TimeProvider clock)
{
    public async Task<SeriesCancellationPreview> PreviewAsync(Guid actor, Guid? companyId,
        Guid anchorId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var preview = await ReadAsync(actor, companyId, anchorId, ct);
        await transaction.CommitAsync(ct);
        return preview;
    }

    public async Task<SeriesCancellationResult> CancelAsync(Guid actor, Guid? companyId,
        Guid anchorId, SeriesCancellationInput input, CancellationToken ct)
    {
        if (input.Fingerprint is not { Length: 64 } fingerprint || !fingerprint.All(Uri.IsHexDigit))
            throw BusinessException.Invalid();
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var preview = await ReadAsync(actor, companyId, anchorId, ct);
            if (!string.Equals(fingerprint, preview.Fingerprint, StringComparison.Ordinal))
                throw Changed();
            foreach (var occurrence in preview.Occurrences)
            {
                if (occurrence.StartsAtUtc <= clock.GetUtcNow().UtcDateTime) throw Changed();
                if (companyId is Guid id)
                    await companyBookings.CancelAsync(actor, id, occurrence.Id, ct);
                else
                    await personal.PersonalCancelAsync(actor, occurrence.Id, ct);
            }
            await transaction.CommitAsync(ct);
            return new(preview.Occurrences.Select(x => x.Id).ToArray());
        }
        catch (Exception error) when (ContextBookingService.DatabaseConflict(error) is { } conflict)
        {
            throw conflict;
        }
    }

    internal async Task<SeriesCancellationPreview> ReadAsync(Guid actor, Guid? companyId,
        Guid anchorId, CancellationToken ct)
    {
        if (companyId is Guid company) await companies.GetAsync(actor, company, ct);
        else if (!await db.Users.AnyAsync(x => x.Id == actor && x.AccessEnabled && !x.PendingInvitation, ct))
            throw BusinessException.NotFound();

        var scope = db.ContextBookings.AsNoTracking().Where(x => companyId == null
            ? x.PersonalOwnerId == actor && x.CompanyId == null
            : x.CompanyId == companyId && x.PersonalOwnerId == null);
        var anchor = await scope.SingleOrDefaultAsync(x => x.Id == anchorId, ct)
            ?? throw BusinessException.NotFound();
        if (companyId is Guid anchorCompany)
            await companyBookings.EnsureCanManage(actor, anchorCompany, anchor.ProfessionalId, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        if (anchor.SeriesId is not Guid series || anchor.Status != ContextBookingStatus.Agendado ||
            anchor.StartsAtUtc <= now) throw Changed();

        var rows = await scope.Where(x => x.SeriesId == series &&
                x.Status == ContextBookingStatus.Agendado && x.StartsAtUtc >= anchor.StartsAtUtc && x.StartsAtUtc > now)
            .Include(x => x.Customer).Include(x => x.Service).Include(x => x.Professional).Include(x => x.Space)
            .OrderBy(x => x.StartsAtUtc).ThenBy(x => x.Id).ToListAsync(ct);
        foreach (var row in rows)
        {
            if (companyId is Guid id)
            {
                // Uma transferência não autoriza omitir silenciosamente ocorrências.
                try { await companyBookings.EnsureCanManage(actor, id, row.ProfessionalId, ct); }
                catch (BusinessException) { throw Changed(); }
                if (row.Customer.CompanyId != id || row.Service.CompanyId != id || row.Space?.EmpresaId != id)
                    throw Changed();
            }
            else if (row.Customer.PersonalOwnerId != actor || row.Service.PersonalOwnerId != actor ||
                row.ProfessionalId != actor) throw Changed();
        }
        var ids = rows.Select(x => x.Id).ToArray();
        var proposals = await db.BookingChangeProposals.AsNoTracking()
            .Where(x => ids.Contains(x.BookingId) && x.Status == BookingProposalStatus.Pending)
            .OrderBy(x => x.Id).Select(x => new
            {
                x.Id,
                x.BookingId,
                x.ProfessionalId,
                x.SpaceId,
                x.StartsAtUtc,
                x.EndsAtUtc,
                x.ExpiresAtUtc
            }).ToListAsync(ct);
        var occurrences = rows.Select(x => new SeriesCancellationOccurrence(x.Id, x.SeriesIndex,
            x.Customer.Name, x.ServiceName, x.DurationMinutes, x.Price, x.Date, x.StartTime, x.EndTime,
            x.StartsAtUtc, x.EndsAtUtc, x.ProfessionalId, x.Professional.Nome, x.SpaceId, x.Space?.Nome,
            proposals.Count(p => p.BookingId == x.Id))).ToArray();
        var fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            actor,
            companyId,
            anchorId,
            series,
            zone = agendaClock.ZoneId,
            occurrences,
            proposals
        })));
        return new(anchorId, series, agendaClock.ZoneId, fingerprint, occurrences);
    }

    private static BusinessException Changed() => new(409, "SERIE_ALTERADA",
        "A série mudou ou não pode ser cancelada por completo. Atualize a prévia antes de confirmar.");
}

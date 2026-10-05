using System.Data;
using System.Text.Json;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Agendamentos.Api.Accounts;

public sealed class PersonalDataExportService(IDbContextFactory<AppDbContext> factory,
    AgendaClock agendaClock, TimeProvider clock, IOptions<Microsoft.AspNetCore.Mvc.JsonOptions> json)
{
    public const int CollectionLimit = 10_000;
    public const int ByteLimit = 16 * 1024 * 1024;

    public async Task<byte[]> ExportAsync(PersonalExportCredential credential, CancellationToken ct)
    {
        var document = await ReadAsync(credential, ct);
        using var output = new BoundedOutput(ByteLimit);
        await JsonSerializer.SerializeAsync(output, document, json.Value.JsonSerializerOptions, ct);
        await using var check = await factory.CreateDbContextAsync(ct);
        await VerifyCredentialAsync(check, credential, ct);
        ct.ThrowIfCancellationRequested();
        return output.ToArray();
    }

    private async Task<PersonalDataExport> ReadAsync(PersonalExportCredential credential, CancellationToken ct)
    {
        var actor = credential.Actor;
        await using var db = await factory.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await VerifyCredentialAsync(db, credential, ct);
        var exportedAt = clock.GetUtcNow();
        var profile = await db.Users.AsNoTracking().Where(x => x.Id == actor)
            .Select(x => new PersonalExportProfile(x.Id, x.Nome, x.Email, x.EmailConfirmed, x.PhoneNumber))
            .SingleAsync(ct);
        var preference = await db.ContextBookingSettings.AsNoTracking().Where(x => x.UserId == actor)
            .Select(x => (int?)x.CancellationNoticeHours).SingleOrDefaultAsync(ct);
        var settings = new PersonalExportSettings(agendaClock.ZoneId, preference ?? 12, preference is null);
        var customersQuery = db.ContextCustomers.AsNoTracking().Where(x => x.PersonalOwnerId == actor);
        var servicesQuery = db.ContextServices.AsNoTracking().Where(x => x.PersonalOwnerId == actor);
        var bookingsQuery = db.ContextBookings.AsNoTracking().Where(x => x.PersonalOwnerId == actor);
        var proposalsQuery = db.BookingChangeProposals.AsNoTracking().Where(x => x.PersonalOwnerId == actor);
        var reviewsQuery = db.CustomerDuplicateReviews.AsNoTracking().Where(x => x.PersonalOwnerId == actor);
        if (await customersQuery.AnyAsync(x => x.CompanyId != null, ct) ||
            await servicesQuery.AnyAsync(x => x.CompanyId != null || x.ProfessionalOwnerId != null, ct) ||
            await bookingsQuery.AnyAsync(x => x.CompanyId != null || x.SpaceId != null || x.ProfessionalId != actor ||
                x.Customer.PersonalOwnerId != actor || x.Customer.CompanyId != null ||
                x.Service.PersonalOwnerId != actor || x.Service.CompanyId != null, ct) ||
            await proposalsQuery.AnyAsync(x => x.CompanyId != null || x.SpaceId != null || x.OriginalSpaceId != null ||
                x.ProfessionalId != actor || x.OriginalProfessionalId != actor ||
                x.Customer.PersonalOwnerId != actor || x.Customer.CompanyId != null ||
                x.Booking.PersonalOwnerId != actor || x.Booking.CompanyId != null ||
                x.Booking.CustomerId != x.CustomerId, ct) ||
            await reviewsQuery.AnyAsync(x => x.CompanyId != null ||
                x.FirstCustomer.PersonalOwnerId != actor || x.FirstCustomer.CompanyId != null ||
                x.SecondCustomer.PersonalOwnerId != actor || x.SecondCustomer.CompanyId != null, ct))
            throw new BusinessException(409, "EXPORTACAO_DADOS_INCONSISTENTES",
                "Não foi possível exportar dados consistentes. Solicite a revisão dos cadastros particulares.");
        var customers = await customersQuery.OrderBy(x => x.Id).Take(CollectionLimit + 1)
            .Select(x => new PersonalExportCustomer(x.Id, x.Name, x.Email, x.Mobile, x.Active)).ToListAsync(ct);
        CheckCount(customers.Count);
        var services = await servicesQuery.OrderBy(x => x.Id).Take(CollectionLimit + 1)
            .Select(x => new PersonalExportService(x.Id, x.Name, x.DurationMinutes, x.Price, x.Active)).ToListAsync(ct);
        CheckCount(services.Count);
        var bookings = await bookingsQuery.OrderBy(x => x.Date).ThenBy(x => x.StartTime).ThenBy(x => x.Id)
            .Take(CollectionLimit + 1).Select(x => new PersonalExportBooking(x.Id, x.CustomerId, x.ServiceId,
                x.ServiceName, x.DurationMinutes, x.Price, x.Date, x.StartTime, x.EndTime,
                x.StartsAtUtc, x.EndsAtUtc, x.Status.ToString(), x.CreatedAtUtc, x.CancelledAtUtc,
                x.LateCancellation, x.CancelledByCustomer, x.CancellationNote, x.AllowCustomerOverlap,
                x.SeriesId, x.SeriesIndex)).ToListAsync(ct);
        CheckCount(bookings.Count);
        var proposals = await proposalsQuery.OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id)
            .Take(CollectionLimit + 1).Select(x => new PersonalExportProposal(x.Id, x.BookingId, x.CustomerId,
                x.OriginalDate, x.OriginalStartTime, x.OriginalEndTime, x.OriginalStartsAtUtc, x.OriginalEndsAtUtc,
                x.Date, x.StartTime, x.EndTime, x.StartsAtUtc, x.EndsAtUtc, x.Status.ToString(),
                x.CreatedAtUtc, x.ExpiresAtUtc, x.DecidedAtUtc)).ToListAsync(ct);
        CheckCount(proposals.Count);
        var reviews = await reviewsQuery.OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id)
            .Take(CollectionLimit + 1).Select(x => new PersonalExportCustomerReview(x.Id, x.FirstCustomerId,
                x.SecondCustomerId, x.EmailMatches, x.MobileMatches, x.Status.ToString(), x.CreatedAtUtc,
                x.DecidedAtUtc)).ToListAsync(ct);
        CheckCount(reviews.Count);
        return new(2, exportedAt, "personal-basic", profile, settings, customers, services, bookings, proposals, reviews);
    }

    private async Task VerifyCredentialAsync(AppDbContext db, PersonalExportCredential credential, CancellationToken ct)
    {
        var account = await db.Users.AsNoTracking().Where(x => x.Id == credential.Actor)
            .Select(x => new { x.AccessEnabled, x.PendingInvitation, x.SecurityStamp, x.CanManageUsers }).SingleOrDefaultAsync(ct);
        var now = clock.GetUtcNow();
        if (account is null || !account.AccessEnabled || account.PendingInvitation ||
            account.SecurityStamp != credential.SecurityStamp || account.CanManageUsers != credential.CanManageUsers ||
            credential.ExpiresAtUnixSeconds is long expiry && expiry <= now.ToUnixTimeSeconds())
            throw PersonalExportCredential.Unauthorized();
        if (credential.SessionId is Guid sid && !await db.BrowserSessions.AsNoTracking().AnyAsync(x =>
            x.Id == sid && x.UserId == credential.Actor && x.RevokedAt == null && x.ExpiresAt > now.UtcDateTime &&
            x.SecurityStamp == account.SecurityStamp, ct)) throw PersonalExportCredential.Unauthorized();
    }

    private static void CheckCount(int count)
    {
        if (count > CollectionLimit) throw TooLarge();
    }

    public static BusinessException TooLarge() => new(413, "EXPORTACAO_LIMITE",
        "Seus dados excedem o limite desta exportação. Nenhum arquivo parcial foi gerado; será necessário um fluxo para contas maiores.");

    private sealed class BoundedOutput(int maximum) : MemoryStream
    {
        private void Check(int length)
        {
            if (Position + length > maximum) throw TooLarge();
        }
        public override void Write(byte[] buffer, int offset, int count) { Check(count); base.Write(buffer, offset, count); }
        public override void Write(ReadOnlySpan<byte> buffer) { Check(buffer.Length); base.Write(buffer); }
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken ct)
        { Check(count); return base.WriteAsync(buffer, offset, count, ct); }
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken ct = default)
        { Check(buffer.Length); return base.WriteAsync(buffer, ct); }
    }
}

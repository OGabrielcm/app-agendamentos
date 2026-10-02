using System.Globalization;
using System.Security.Claims;
using System.Text.Json.Serialization;
using Agendamentos.Api.Services;

namespace Agendamentos.Api.Accounts;

public sealed record PersonalExportCredential(Guid Actor, string SecurityStamp, bool CanManageUsers,
    Guid? SessionId, long? ExpiresAtUnixSeconds)
{
    public static PersonalExportCredential FromPrincipal(ClaimsPrincipal principal)
    {
        if (!Guid.TryParse(principal.FindFirstValue("sub"), out var actor) ||
            principal.FindFirstValue("sst") is not string stamp || string.IsNullOrEmpty(stamp)) throw Unauthorized();
        Guid? session = null;
        if (principal.FindFirstValue("sid") is string sid)
        {
            if (!Guid.TryParse(sid, out var parsed)) throw Unauthorized();
            session = parsed;
        }
        long? expiry = null;
        if (principal.Identity?.AuthenticationType != BrowserSessions.Scheme)
        {
            if (!long.TryParse(principal.FindFirstValue("exp"), NumberStyles.None,
                CultureInfo.InvariantCulture, out var parsed)) throw Unauthorized();
            expiry = parsed;
        }
        else if (session is null) throw Unauthorized();
        return new(actor, stamp, principal.FindFirstValue("manageUsers") == "true", session, expiry);
    }

    public static BusinessException Unauthorized() => new(401, "NAO_AUTENTICADO", "Autenticação necessária.");
}

public sealed record PersonalExportProfile(Guid Id, string Nome, string? Email, bool EmailConfirmed,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PhoneNumber);
public sealed record PersonalExportSettings(string TimeZoneId, int CancellationNoticeHours, bool UsesDefaultNoticeHours);
public sealed record PersonalExportCustomer(Guid Id, string Name, string Email, string Mobile, bool Active);
public sealed record PersonalExportService(Guid Id, string Name, int DurationMinutes, decimal Price, bool Active);
public sealed record PersonalExportBooking(Guid Id, Guid CustomerId, Guid ServiceId, string ServiceName,
    int DurationMinutes, decimal Price, DateOnly Date, TimeOnly StartTime, TimeOnly EndTime,
    DateTime StartsAtUtc, DateTime EndsAtUtc, string Status, DateTime CreatedAtUtc,
    DateTime? CancelledAtUtc, bool? LateCancellation, bool CancelledByCustomer, string? CancellationNote,
    bool AllowCustomerOverlap, Guid? SeriesId, int? SeriesIndex);
public sealed record PersonalExportProposal(Guid Id, Guid BookingId, Guid CustomerId,
    DateOnly OriginalDate, TimeOnly OriginalStartTime, TimeOnly OriginalEndTime,
    DateTime OriginalStartsAtUtc, DateTime OriginalEndsAtUtc, DateOnly Date,
    TimeOnly StartTime, TimeOnly EndTime, DateTime StartsAtUtc, DateTime EndsAtUtc,
    string Status, DateTime CreatedAtUtc, DateTime ExpiresAtUtc, DateTime? DecidedAtUtc);
public sealed record PersonalExportCustomerReview(Guid Id, Guid FirstCustomerId, Guid SecondCustomerId,
    bool EmailMatches, bool MobileMatches, string Status, DateTime CreatedAtUtc, DateTime? DecidedAtUtc);
public sealed record PersonalDataExport(int SchemaVersion, DateTimeOffset ExportedAtUtc, string Scope,
    PersonalExportProfile Profile, PersonalExportSettings Settings,
    IReadOnlyList<PersonalExportCustomer> Customers, IReadOnlyList<PersonalExportService> Services,
    IReadOnlyList<PersonalExportBooking> Bookings, IReadOnlyList<PersonalExportProposal> Proposals,
    IReadOnlyList<PersonalExportCustomerReview> CustomerReviews);

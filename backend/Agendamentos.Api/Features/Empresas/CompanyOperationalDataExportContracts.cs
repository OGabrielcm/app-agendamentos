namespace Agendamentos.Api.Companies;

public sealed record CompanyExportIdentity(Guid Id, string Name, Guid CurrentOwnerId);
public sealed record CompanyExportSettings(string TimeZoneId, int SpaceLimit, string CatalogMode,
    bool AllowCustomerOverlap, int CancellationNoticeHours, bool PilotActive, bool OperationEnabled);
public sealed record CompanyExportPerson(Guid Id, string ProfessionalName);
public sealed record CompanyExportSpace(Guid Id, string Name, bool Active);
public sealed record CompanyExportMembership(Guid Id, Guid UserId, string Role, string Status,
    Guid? AcceptedInvitationId);
public sealed record CompanyExportPermission(Guid MembershipId, string Function, bool Allowed,
    Guid GrantedById, DateTime GrantedAtUtc);
public sealed record CompanyExportInvitation(Guid Id, Guid InviteeId, string Role, string Status,
    DateTime CreatedAtUtc, DateTime ExpiresAtUtc, DateTime? ResolvedAtUtc, Guid? ReplacesInvitationId);
public sealed record CompanyExportContractedPeriod(Guid Id, Guid InvitationId, Guid SpaceId,
    int DayOfWeek, TimeOnly StartsAt, TimeOnly EndsAt);
public sealed record CompanyExportMembershipExit(Guid Id, Guid MembershipId, DateOnly DesiredExitDate,
    string Status, DateTime RequestedAtUtc, DateTime? DecidedAtUtc, Guid? DecidedById, DateTime? CompletedAtUtc);
public sealed record CompanyExportCustomer(Guid Id, string Name, string Email, string Mobile,
    bool Active, Guid RegisteredById, Guid IdentityCustomerId);
public sealed record CompanyExportService(Guid Id, Guid? ProfessionalOwnerId, string Name,
    int DurationMinutes, decimal Price, bool Active);
public sealed record CompanyExportBooking(Guid Id, Guid ProfessionalId, Guid SpaceId, Guid CustomerId,
    Guid ServiceId, string ServiceName, int DurationMinutes, decimal Price, DateOnly Date,
    TimeOnly StartTime, TimeOnly EndTime, DateTime StartsAtUtc, DateTime EndsAtUtc, string Status,
    DateTime CreatedAtUtc, DateTime? CancelledAtUtc, bool? LateCancellation, bool CancelledByCustomer,
    bool AllowCustomerOverlap, Guid? SeriesId, int? SeriesIndex);
public sealed record CompanyExportSeries(Guid Id, IReadOnlyList<Guid> BookingIds);
public sealed record CompanyExportProposal(Guid Id, Guid BookingId, Guid CustomerId, Guid ProfessionalId,
    Guid SpaceId, Guid OriginalProfessionalId, Guid OriginalSpaceId, DateOnly OriginalDate,
    TimeOnly OriginalStartTime, TimeOnly OriginalEndTime, DateTime OriginalStartsAtUtc,
    DateTime OriginalEndsAtUtc, DateOnly Date, TimeOnly StartTime, TimeOnly EndTime,
    DateTime StartsAtUtc, DateTime EndsAtUtc, string Status, DateTime CreatedAtUtc,
    DateTime ExpiresAtUtc, DateTime? DecidedAtUtc);
public sealed record CompanyExportCustomerReview(Guid Id, Guid FirstCustomerId, Guid SecondCustomerId,
    bool EmailMatches, bool MobileMatches, string Status, DateTime CreatedAtUtc,
    Guid InitialDetectedById, DateTime? DecidedAtUtc, Guid? DecidedById, Guid? SurvivorCustomerId,
    Guid? NameSourceCustomerId, Guid? EmailSourceCustomerId, Guid? MobileSourceCustomerId,
    Guid? ActiveSourceCustomerId);
public sealed record CompanyExportCommunication(Guid Id, Guid? BookingId, Guid? SeriesId,
    Guid? ProposalId, Guid CustomerId, string Kind, string Status, DateTime DueAtUtc,
    DateTime NextAttemptAtUtc, DateTime? BookingStartsAtUtc, int AttemptCount, int ManualRetryCount,
    DateTime CreatedAtUtc, DateTime? CapturedAtUtc);
public sealed record CompanyExportCommunicationCapture(Guid JobId, DateTime CapturedAtUtc);
public sealed record CompanyOperationalDataExport(int SchemaVersion, DateTimeOffset ExportedAtUtc,
    string Scope, IReadOnlyList<string> ExcludedScopes, CompanyExportIdentity Company,
    CompanyExportSettings Settings, IReadOnlyList<CompanyExportPerson> People,
    IReadOnlyList<CompanyExportSpace> Spaces, IReadOnlyList<CompanyExportMembership> Memberships,
    IReadOnlyList<CompanyExportPermission> Permissions, IReadOnlyList<CompanyExportInvitation> Invitations,
    IReadOnlyList<CompanyExportContractedPeriod> ContractedPeriods,
    IReadOnlyList<CompanyExportMembershipExit> MembershipExits,
    IReadOnlyList<CompanyExportCustomer> Customers, IReadOnlyList<CompanyExportService> Services,
    IReadOnlyList<CompanyExportBooking> Bookings, IReadOnlyList<CompanyExportSeries> Series,
    IReadOnlyList<CompanyExportProposal> Proposals, IReadOnlyList<CompanyExportCustomerReview> CustomerReviews,
    IReadOnlyList<CompanyExportCommunication> Communications,
    IReadOnlyList<CompanyExportCommunicationCapture> CommunicationCaptures);

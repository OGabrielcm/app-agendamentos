using System.Text.Json.Serialization;

namespace Agendamentos.Api.Contexts;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CreateCompanyBookingExceptionProposalInput(
    Guid? CommandId, Guid? CustomerId, Guid? ProfessionalId, Guid? SpaceId, Guid? ServiceId,
    DateOnly? Date, TimeOnly? StartTime, string? PreviewDigest, bool? ConfirmSimultaneous);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CompanyBookingExceptionCommandInput(Guid? CommandId, string? FactsDigest);

public sealed record CompanyBookingExceptionPartyDto(bool Accepted, DateTime? AcceptedAtUtc);

public sealed record CompanyBookingExceptionProposalDto(
    string ContractVersion, Guid Id, Guid CompanyId,
    string Status, string EffectiveStatus, string? EffectiveReason,
    Guid ProfessionalId, string ProfessionalName, Guid MembershipId,
    Guid CurrentInvitationId, Guid RootInvitationId,
    Guid SpaceId, string SpaceName,
    Guid ServiceId, string ServiceName, int DurationMinutes, decimal Price, bool ConfirmSimultaneous,
    Guid CustomerId, Guid IdentityCustomerId, string CustomerName,
    DateOnly Date, TimeOnly StartTime, TimeOnly EndTime, string TimeZoneId,
    DateTime StartsAtUtc, DateTime EndsAtUtc, DateTime ExpiresAtUtc,
    string FinancialTermsState, string FactsDigest,
    CompanyBookingExceptionPartyDto Professional, CompanyBookingExceptionPartyDto Company,
    bool CreatedByViewer, DateTime CreatedAtUtc,
    DateTime? TerminalAtUtc, Guid? BookingId,
    IReadOnlyList<string> AllowedActions, bool ReservationHeld);

public sealed record CompanyBookingExceptionProposalPageDto(Guid CompanyId,
    IReadOnlyList<CompanyBookingExceptionProposalDto> Items, string? NextCursor);

public sealed record CompanyBookingExceptionCommandDto(Guid CommandId, string State,
    string? Kind, Guid? ProposalId);

using System.ComponentModel.DataAnnotations;

namespace Agendamentos.Api.Contexts;

public sealed record CompanyBookingExceptionPreviewInput(
    [Required] Guid? ProfessionalId, [Required] Guid? SpaceId, [Required] Guid? ServiceId,
    [Required] DateOnly? Date, [Required] TimeOnly? StartTime);

public sealed record CompanyBookingExceptionAgreementPeriodDto(Guid SpaceId, string SpaceName,
    int DayOfWeek, TimeOnly StartsAt, TimeOnly EndsAt);
public sealed record CompanyBookingExceptionAgreementDto(Guid MembershipId,
    Guid CurrentInvitationId, Guid RootInvitationId,
    IReadOnlyList<CompanyBookingExceptionAgreementPeriodDto> Periods);
public sealed record CompanyBookingExceptionProfessionalDto(Guid Id, string Name,
    Guid MembershipId, Guid CurrentInvitationId, Guid RootInvitationId);
public sealed record CompanyBookingExceptionSpaceDto(Guid Id, string Name);
public sealed record CompanyBookingExceptionServiceDto(Guid Id, string Name,
    Guid? ProfessionalId, int DurationMinutes, decimal Price);
public sealed record CompanyBookingExceptionOptionsDto(string ContractVersion, Guid CompanyId,
    bool CanPreview, bool OperationEnabled, string TimeZoneId,
    IReadOnlyList<CompanyBookingExceptionProfessionalDto> Professionals,
    IReadOnlyList<CompanyBookingExceptionSpaceDto> Spaces,
    IReadOnlyList<CompanyBookingExceptionServiceDto> Services);
public sealed record CompanyBookingExceptionConflictDto(string Code, string Message);
public sealed record CompanyBookingExceptionApprovalDto(bool Required, bool Accepted);
public sealed record CompanyBookingExceptionApprovalsDto(CompanyBookingExceptionApprovalDto Professional,
    CompanyBookingExceptionApprovalDto Company);
public sealed record CompanyBookingExceptionPreviewDto(string ContractVersion, Guid CompanyId,
    Guid ProfessionalId, string ProfessionalName, Guid SpaceId, string SpaceName,
    Guid ServiceId, string ServiceName, int DurationMinutes, decimal Price, DateOnly Date,
    TimeOnly StartTime, TimeOnly EndTime, string TimeZoneId, DateTime PreviewedAtUtc,
    CompanyBookingExceptionAgreementDto Agreement, bool WithinAgreement, bool CanPrepareException,
    string FinancialTermsState, IReadOnlyList<CompanyBookingExceptionConflictDto> Conflicts,
    CompanyBookingExceptionApprovalsDto Approvals, bool ReservationCreated, string PreviewDigest);

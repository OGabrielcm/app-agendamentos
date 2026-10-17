namespace Agendamentos.Api.Contexts;

public enum CompanyBookingExceptionStatus
{
    AwaitingBoth, AwaitingProfessional, AwaitingOwner, Effective, Declined, Withdrawn, Expired, Invalidated
}

public enum CompanyBookingExceptionDecisionKind
{
    Create, AcceptProfessional, AcceptCompany, Decline, Withdraw, Expire, Invalidate, Effectivate
}

public sealed class CompanyBookingExceptionProposal
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public Guid ProfessionalId { get; set; }
    public Guid MembershipId { get; set; }
    public Guid CurrentInvitationId { get; set; }
    public Guid RootInvitationId { get; set; }
    public Guid OwnerIdAtCreation { get; set; }
    public Guid CustomerId { get; set; }
    public Guid IdentityCustomerId { get; set; }
    public Guid SpaceId { get; set; }
    public Guid ServiceId { get; set; }
    public required string ServiceName { get; set; }
    public int DurationMinutes { get; set; }
    public decimal Price { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public required string TimeZoneId { get; set; }
    public DateTime StartsAtUtc { get; set; }
    public DateTime EndsAtUtc { get; set; }
    public DateTime ExpiresAtUtc => StartsAtUtc;
    public required string FinancialTermsState { get; set; }
    public bool ConfirmSimultaneous { get; set; }
    public required string PreviewDigest { get; set; }
    public required string FactsDigest { get; set; }
    public string ContractVersion { get; set; } = CompanyBookingExceptionDigests.ContractVersion;
    public Guid CreatedById { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public CompanyBookingExceptionStatus Status { get; set; } = CompanyBookingExceptionStatus.AwaitingBoth;
    public DateTime? ProfessionalAcceptedAtUtc { get; set; }
    public DateTime? OwnerAcceptedAtUtc { get; set; }
    public DateTime? TerminalAtUtc { get; set; }
    public DateTime? TerminalCausalAtUtc { get; set; }
    public string? TerminalReason { get; set; }
    public Guid? BookingId { get; set; }
}

public sealed class CompanyBookingExceptionDecision
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProposalId { get; set; }
    public CompanyBookingExceptionDecisionKind Kind { get; set; }
    public Guid? ActorId { get; set; }
    public Guid? CommandId { get; set; }
    public string? PayloadHash { get; set; }
    public required string FactsDigest { get; set; }
    public bool ActedAsProfessional { get; set; }
    public bool ActedAsOwner { get; set; }
    public Guid? ObservedOwnerId { get; set; }
    public Guid? ObservedMembershipId { get; set; }
    public Guid? ObservedCurrentInvitationId { get; set; }
    public Guid? ObservedRootInvitationId { get; set; }
    public Guid? ObservedIdentityReviewId { get; set; }
    public CompanyBookingExceptionStatus FromStatus { get; set; }
    public CompanyBookingExceptionStatus ToStatus { get; set; }
    public string? ReasonCode { get; set; }
    public DateTime CausalAtUtc { get; set; }
    public DateTime RecordedAtUtc { get; set; }
    public Guid? TriggeredByDecisionId { get; set; }
}

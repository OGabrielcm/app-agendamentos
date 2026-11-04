namespace Agendamentos.Api.Finance;

public sealed record ConfirmManualBookingReceiptInput(Guid? CommandId, string? ReceiverKind,
    Guid? ReceiverUserId, long? ExpectedPriceCents, Guid? ExpectedCustomerId,
    string? ExpectedCustomerName, Guid? ExpectedServiceId, string? ExpectedServiceName,
    string? PaymentMethod = null, long? DiscountCents = null);

public sealed record ReceiptReceiverDto(string ReceiverKind, Guid ReceiverUserId, string ReceiverName,
    bool CanConfirm, IReadOnlyList<string> BlockingReasons);

public sealed record ManualBookingReceiptDto(Guid Id, Guid BookingId, string ReceiverKind,
    Guid ReceiverUserId, string ReceiverName, long PriceCents, string Currency, DateTime ConfirmedAtUtc,
    string? PaymentMethod = null, long? DiscountCents = null, long? ReceivedCents = null);

public sealed record ManualBookingReceiptPreviewDto(Guid BookingId, Guid? CompanyId,
    Guid? PersonalOwnerId, string Status, Guid CustomerId, string CustomerName, Guid ServiceId,
    string ServiceName, Guid ProfessionalId, string ProfessionalName, long? PriceCents, string Currency,
    string SnapshotState, bool AttributionNeedsReview, IReadOnlyList<ReceiptReceiverDto> Receivers,
    ManualBookingReceiptDto? Receipt, IReadOnlyList<string> BlockingReasons);

public sealed record ManualBookingReceiptCommandDto(Guid CommandId, string State, ManualBookingReceiptDto? Receipt);

public sealed record ManualBookingReceiptPageDto(string Context, Guid? CompanyId,
    IReadOnlyList<ManualBookingReceiptPreviewDto> Items, string? NextCursor);

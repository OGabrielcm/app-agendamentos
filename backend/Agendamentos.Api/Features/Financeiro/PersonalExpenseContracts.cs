using System.Text.Json.Serialization;

namespace Agendamentos.Api.Finance;

public sealed record CreatePersonalExpenseInput(Guid? CommandId,
    [property: JsonNumberHandling(JsonNumberHandling.Strict)] long? AmountCents, DateOnly? OccurrenceDate,
    string? Category, string? Description, DateOnly? PaidOn = null);

public sealed record MarkPersonalExpensePaidInput(Guid? CommandId, DateOnly? PaidOn = null);

public sealed record PersonalExpenseDto(Guid Id, long AmountCents, string Currency, DateOnly OccurrenceDate,
    string Category, string Description, string Status, DateTime CreatedAtUtc, DateTime? PaidAtUtc,
    DateOnly? PaidOn);

public sealed record PersonalExpensePageDto(IReadOnlyList<PersonalExpenseDto> Items, string? NextCursor);

public sealed record PersonalExpenseCommandDto(Guid CommandId, string State, PersonalExpenseDto? Expense);

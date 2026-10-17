using System.Text.Json.Serialization;

namespace Agendamentos.Api.Finance;

public sealed record CreatePersonalExpenseInput(Guid? CommandId,
    [property: JsonNumberHandling(JsonNumberHandling.Strict)] long? AmountCents, DateOnly? OccurrenceDate,
    string? Category, string? Description);

public sealed record MarkPersonalExpensePaidInput(Guid? CommandId);

public sealed record PersonalExpenseDto(Guid Id, long AmountCents, string Currency, DateOnly OccurrenceDate,
    string Category, string Description, string Status, DateTime CreatedAtUtc, DateTime? PaidAtUtc);

public sealed record PersonalExpensePageDto(IReadOnlyList<PersonalExpenseDto> Items, string? NextCursor);

public sealed record PersonalExpenseCommandDto(Guid CommandId, string State, PersonalExpenseDto? Expense);

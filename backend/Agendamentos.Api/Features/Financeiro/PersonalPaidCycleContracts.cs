using System.Text.Json.Serialization;

namespace Agendamentos.Api.Finance;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RegisterPersonalPaidCycleInput(Guid? CommandId, string? StartsAtUtc, string? EndsAtUtc,
    string? EvidenceReference);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record AnnulPersonalPaidCycleInput(Guid? CommandId, string? Reason);

public sealed record PersonalPaidCycleAnnulmentDto(string AnnulledAtUtc, string Reason);

public sealed record PersonalPaidCycleDto(Guid Id, Guid UserId, string StartsAtUtc, string EndsAtUtc,
    string Origin, string RecordedAtUtc, PersonalPaidCycleAnnulmentDto? Annulment);

public sealed record PersonalPaidCycleListDto(Guid UserId, string UserName, string? Email, string EvaluatedAtUtc,
    Guid? ActiveCycleId, IReadOnlyList<PersonalPaidCycleDto> Items, bool HasMore);

public sealed record PersonalPaidCycleCommandDto(Guid CommandId, string State, PersonalPaidCycleDto? Cycle);

using System.Text.Json.Serialization;

namespace Agendamentos.Api.Finance;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RegisterCompanyPaidCycleInput(Guid? CommandId, string? StartsAtUtc, string? EndsAtUtc,
    int? SpaceLimit, string? EvidenceReference);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record AnnulCompanyPaidCycleInput(Guid? CommandId, string? Reason);

public sealed record CompanyPaidCycleAnnulmentDto(string AnnulledAtUtc, string Reason);

public sealed record CompanyPaidCycleDto(Guid Id, Guid CompanyId, string StartsAtUtc, string EndsAtUtc,
    int SpaceLimit, string Origin, string RecordedAtUtc, CompanyPaidCycleAnnulmentDto? Annulment);

public sealed record CompanyPaidCycleListDto(Guid CompanyId, string CompanyName, string EvaluatedAtUtc,
    Guid? ActiveCycleId, IReadOnlyList<CompanyPaidCycleDto> Items, bool HasMore);

public sealed record CompanyPaidCycleCommandDto(Guid CommandId, string State, CompanyPaidCycleDto? Cycle);

namespace Agendamentos.Api.Privacy;

public sealed record PrivacyInventoryCount(string Category, long Count, long? ScheduledCount,
    string Purpose, string Action);
public sealed record PrivacyInventoryBlocker(string Code, string Message, long? Count = null);
public sealed record PrivacyInventoryDependency(string Code, string Status, string Message);
public sealed record PrivacyInventoryReference(string Kind, Guid Id, string? Status);
public sealed record PrivacyInventoryPreview(int SchemaVersion, string Scope, Guid SubjectId,
    DateTimeOffset GeneratedAtUtc, bool Readonly, bool CanExecute, string Eligibility,
    IReadOnlyList<PrivacyInventoryCount> Counts, IReadOnlyList<PrivacyInventoryBlocker> Blockers,
    IReadOnlyList<PrivacyInventoryDependency> Dependencies, IReadOnlyList<PrivacyInventoryReference> References);

namespace Agendamentos.Api.Accounts;

public sealed record PersonalAuditEntry(Guid Id, Guid? AutorId, string Autor, string Acao,
    string RecursoTipo, Guid RecursoId, DateTime OcorridoEm);
public sealed record PersonalAuditPage(string Scope, string TimeZoneId, DateTime QueriedAtUtc,
    IReadOnlyList<PersonalAuditEntry> Items, string? NextCursor);

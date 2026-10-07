namespace Agendamentos.Api.Companies;

public sealed record ProfessionalAuditEntry(Guid Id, string Acao, string RecursoTipo, Guid RecursoId,
    Guid PessoaAfetadaId, Guid AgreementInvitationId, DateTime OcorridoEm, string CategoriaAutor);
public sealed record ProfessionalAuditCoverage(IReadOnlyList<string> Included, IReadOnlyList<string> Excluded);
public sealed record ProfessionalAuditPage(string Scope, Guid EmpresaId, Guid AgreementInvitationId,
    string TimeZoneId, DateTime QueriedAtUtc, ProfessionalAuditCoverage Coverage,
    IReadOnlyList<ProfessionalAuditEntry> Items, string? NextCursor);

using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/empresas/{companyId:guid}/auditoria-profissional"), Authorize,
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProfessionalAuditsController(ProfessionalAuditService audit) : ControllerBase
{
    [HttpGet]
    public Task<ProfessionalAuditPage> Get(Guid companyId, [FromQuery] int limit = 50,
        [FromQuery] string? cursor = null, CancellationToken ct = default) =>
        audit.GetAsync(PersonalExportCredential.FromPrincipal(User), companyId, limit, cursor, ct);
}

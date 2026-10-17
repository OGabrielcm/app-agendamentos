using System.Security.Claims;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/empresas/{companyId:guid}/auditoria"), Authorize,
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyAuditsController(CompanyAuditService audit) : ControllerBase
{
    [HttpGet]
    public Task<CompanyAuditPage> Get(Guid companyId, [FromQuery] int limit = 50,
        [FromQuery] string? cursor = null, CancellationToken ct = default)
    {
        var actor = Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id : throw BusinessException.Forbidden();
        return audit.GetAsync(actor, companyId, limit, cursor, ct);
    }
}

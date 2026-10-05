using Agendamentos.Api.Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/particular/auditoria"), Authorize,
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PersonalAuditsController(PersonalAuditService audit) : ControllerBase
{
    [HttpGet]
    public Task<PersonalAuditPage> Get([FromQuery] int limit = 50, [FromQuery] string? cursor = null, CancellationToken ct = default) =>
        audit.GetAsync(PersonalExportCredential.FromPrincipal(User), limit, cursor, ct);
}

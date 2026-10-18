using Agendamentos.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/operacao"), Authorize(Policy = "AccountManager"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OperationsController(OperationsService service) : ControllerBase
{
    [HttpGet]
    public Task<object> Read(CancellationToken ct) => service.ReadAsync(ct);
    [HttpGet("auditoria")]
    public Task<object> Audit(CancellationToken ct) => service.AuditAsync(ct);
}

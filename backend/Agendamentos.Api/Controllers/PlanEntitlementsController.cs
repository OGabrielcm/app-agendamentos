using System.Security.Claims;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PlanEntitlementsController(PlanEntitlementService plans) : ControllerBase
{
    private Guid Actor => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id :
        throw BusinessException.Forbidden();

    [HttpGet("api/v2/particular/direitos")]
    public Task<PlanEntitlementDto> Personal(CancellationToken ct) => plans.PersonalAsync(Actor, ct);

    [HttpGet("api/v2/empresas/{companyId:guid}/direitos")]
    public Task<PlanEntitlementDto> Company(Guid companyId, CancellationToken ct) =>
        plans.CompanyAsync(Actor, companyId, ct);
}

using System.Security.Claims;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/empresas/{companyId:guid}/saidas-vinculo"), Authorize,
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyMembershipExitsController(MembershipExitService exits) : ControllerBase
{
    private Guid Actor => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id
        : throw BusinessException.Forbidden();

    [HttpPost("minha")]
    public async Task<IActionResult> RequestExit(Guid companyId, RequestMembershipExitInput input,
        CancellationToken ct)
    {
        var result = await exits.RequestAsync(Actor, companyId, input, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpGet("minhas")]
    public Task<IReadOnlyList<MembershipExitRequestDto>> Mine(Guid companyId, CancellationToken ct) =>
        exits.MineAsync(Actor, companyId, ct);

    [HttpGet]
    public Task<IReadOnlyList<MembershipExitRequestDto>> ForCompany(Guid companyId, CancellationToken ct) =>
        exits.ForCompanyAsync(Actor, companyId, ct);

    [HttpPost("{id:guid}/aprovar")]
    public Task<MembershipExitRequestDto> Approve(Guid companyId, Guid id, CancellationToken ct) =>
        exits.ApproveAsync(Actor, companyId, id, ct);

    [HttpPost("{id:guid}/recusar")]
    public Task<MembershipExitRequestDto> Decline(Guid companyId, Guid id, CancellationToken ct) =>
        exits.DeclineAsync(Actor, companyId, id, ct);

    [HttpGet("{id:guid}/atendimentos-afetados")]
    public Task<IReadOnlyList<AffectedExitBookingDto>> Affected(Guid companyId, Guid id,
        CancellationToken ct) => exits.AffectedAsync(Actor, companyId, id, ct);
}

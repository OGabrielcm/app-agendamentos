using System.Security.Claims;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/convites-empresa"), Authorize,
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyInvitationsController(CompanyInvitationService invitations) : ControllerBase
{
    private Guid Actor => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id
        : throw BusinessException.Forbidden();

    [HttpGet("meus")]
    public Task<IReadOnlyList<CompanyInvitationDto>> Mine(CancellationToken ct) =>
        invitations.MineAsync(Actor, ct);

    [HttpGet("empresa/{companyId:guid}")]
    public Task<IReadOnlyList<CompanyInvitationDto>> ForCompany(Guid companyId, CancellationToken ct) =>
        invitations.ForCompanyAsync(Actor, companyId, ct);

    [HttpPost("empresa/{companyId:guid}")]
    public async Task<IActionResult> Create(Guid companyId, CreateCompanyInvitationInput input, CancellationToken ct)
    {
        var result = await invitations.CreateAsync(Actor, companyId, input, ct);
        return Created($"/api/v2/convites-empresa/empresa/{companyId}", result);
    }

    [HttpPost("empresa/{companyId:guid}/proprio-profissional")]
    public async Task<IActionResult> ProposeOwnProfessional(Guid companyId,
        OwnProfessionalProposalInput input, CancellationToken ct)
    {
        var result = await invitations.ProposeOwnProfessionalAsync(Actor, companyId, input, ct);
        return Created($"/api/v2/convites-empresa/empresa/{companyId}", result);
    }

    [HttpPost("{id:guid}/aceitar")]
    public Task<CompanyInvitationDto> Accept(Guid id, CancellationToken ct) =>
        invitations.AcceptAsync(Actor, id, ct);

    [HttpPost("{id:guid}/recusar")]
    public Task<CompanyInvitationDto> Decline(Guid id, CancellationToken ct) =>
        invitations.DeclineAsync(Actor, id, ct);

    [HttpPost("{id:guid}/revogar")]
    public Task<CompanyInvitationDto> Revoke(Guid id, CancellationToken ct) =>
        invitations.RevokeAsync(Actor, id, ct);
}

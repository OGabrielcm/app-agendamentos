using System.Security.Claims;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/convites-empresa"), Authorize,
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyInvitationsController(CompanyInvitationService invitations,
    CompanyOnboardingService onboarding) : ControllerBase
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

    [HttpPost("empresa/{companyId:guid}/profissionais/{professionalId:guid}/alteracao-horarios")]
    public async Task<IActionResult> ProposePeriodChange(Guid companyId, Guid professionalId,
        ChangeAgreementPeriodsInput input, CancellationToken ct)
    {
        var result = await invitations.ProposePeriodChangeAsync(Actor, companyId,
            professionalId, input, ct);
        return Created($"/api/v2/convites-empresa/empresa/{companyId}", result);
    }

    [HttpGet("{id:guid}/atendimentos-afetados")]
    public Task<IReadOnlyList<AffectedAgreementBookingDto>> AffectedBookings(Guid id,
        CancellationToken ct) => invitations.AffectedBookingsAsync(Actor, id, ct);

    [HttpPost("empresa/{companyId:guid}/nova-conta")]
    public async Task<IActionResult> InviteNewAccount(Guid companyId,
        InviteNewCompanyAccountInput input, CancellationToken ct)
    {
        var result = await onboarding.InviteAsync(Actor, companyId, input, ct);
        return Created($"/api/v2/convites-empresa/empresa/{companyId}", result);
    }

    [HttpPost("empresa/{companyId:guid}/{invitationId:guid}/renovar-link")]
    public Task<CompanyOnboardingLinkDto> RenewLink(Guid companyId, Guid invitationId, CancellationToken ct) =>
        onboarding.RenewAsync(Actor, companyId, invitationId, ct);

    [AllowAnonymous, HttpPost("entrada/consultar"), EnableRateLimiting("login"), RequestSizeLimit(8192)]
    public Task<CompanyOnboardingPreviewDto> Preview(PreviewCompanyOnboardingInput input, CancellationToken ct) =>
        onboarding.PreviewAsync(input, ct);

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

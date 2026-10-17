using System.Security.Claims;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class FinancialTermsController(FinancialTermsService terms) : ControllerBase
{
    private Guid Actor => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id
        : throw BusinessException.Forbidden();

    [HttpGet("api/v2/empresas/{companyId:guid}/termos-financeiros/vinculos")]
    public Task<IReadOnlyList<FinancialTermsMembershipDto>> Memberships(Guid companyId,
        CancellationToken ct) => terms.MembershipsAsync(Actor, companyId, ct);

    [HttpGet("api/v2/empresas/{companyId:guid}/vinculos/{membershipId:guid}/termos-financeiros")]
    public Task<IReadOnlyList<FinancialTermsDto>> List(Guid companyId, Guid membershipId,
        CancellationToken ct) => terms.ListAsync(PersonalExportCredential.FromPrincipal(User), companyId, membershipId, ct);

    [HttpGet("api/v2/empresas/{companyId:guid}/vinculos/{membershipId:guid}/termos-financeiros/vigente")]
    public Task<FinancialTermsDto> Effective(Guid companyId, Guid membershipId,
        [FromQuery] DateOnly? date, CancellationToken ct) => terms.EffectiveAsync(PersonalExportCredential.FromPrincipal(User),
            companyId, membershipId, date ?? throw BusinessException.Invalid(), ct);

    [HttpPost("api/v2/empresas/{companyId:guid}/vinculos/{membershipId:guid}/termos-financeiros")]
    public async Task<IActionResult> Propose(Guid companyId, Guid membershipId,
        ProposeFinancialTermsInput input, CancellationToken ct)
    {
        var result = await terms.ProposeAsync(Actor, companyId, membershipId, input, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPost("api/v2/empresas/{companyId:guid}/vinculos/{membershipId:guid}/termos-financeiros/{id:guid}/aceitar")]
    public Task<FinancialTermsDto> Accept(Guid companyId, Guid membershipId, Guid id,
        CancellationToken ct) => terms.AcceptAsync(Actor, companyId, membershipId, id, ct);

    [HttpPost("api/v2/empresas/{companyId:guid}/vinculos/{membershipId:guid}/termos-financeiros/{id:guid}/recusar")]
    public Task<FinancialTermsDto> Decline(Guid companyId, Guid membershipId, Guid id,
        CancellationToken ct) => terms.DeclineAsync(Actor, companyId, membershipId, id, ct);

    [HttpPost("api/v2/empresas/{companyId:guid}/vinculos/{membershipId:guid}/termos-financeiros/{id:guid}/revogar")]
    public Task<FinancialTermsDto> Revoke(Guid companyId, Guid membershipId, Guid id,
        CancellationToken ct) => terms.RevokeAsync(Actor, companyId, membershipId, id, ct);

    [HttpGet("api/v2/financeiro/avisos")]
    public Task<IReadOnlyList<FinancialTermsNoticeDto>> Notices(CancellationToken ct) =>
        terms.NoticesAsync(Actor, ct);

    [HttpGet("api/v2/financeiro/meus-acordos")]
    public Task<IReadOnlyList<MyFinancialAgreementDto>> MyAgreements(CancellationToken ct) =>
        terms.MyAgreementsAsync(PersonalExportCredential.FromPrincipal(User), ct);

    [HttpPut("api/v2/financeiro/avisos/{id:guid}/lido")]
    public Task<FinancialTermsNoticeDto> ReadNotice(Guid id, CancellationToken ct) =>
        terms.ReadNoticeAsync(Actor, id, ct);
}

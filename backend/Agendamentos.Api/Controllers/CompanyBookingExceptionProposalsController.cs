using Agendamentos.Api.Accounts;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.DTOs;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/empresas/{companyId:guid}/agendamentos/excecoes"), Authorize,
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyBookingExceptionProposalsController(CompanyBookingExceptionProposalService proposals) : ControllerBase
{
    [HttpPost("propostas")]
    public Task<CompanyBookingExceptionProposalDto> Create(Guid companyId,
        CreateCompanyBookingExceptionProposalInput input, CancellationToken ct) =>
        proposals.CreateAsync(PersonalExportCredential.FromPrincipal(User), companyId, input, ct);

    [HttpGet("propostas")]
    public Task<CompanyBookingExceptionProposalPageDto> List(Guid companyId,
        [FromQuery] string? status = null, [FromQuery] int limit = 50, [FromQuery] string? cursor = null,
        CancellationToken ct = default)
    {
        if (Request.Query.ContainsKey("status") && status is null || Request.Query.ContainsKey("cursor") && cursor is null)
            throw BusinessException.Invalid();
        return proposals.ListAsync(PersonalExportCredential.FromPrincipal(User), companyId, status, limit, cursor, ct);
    }

    [HttpPost("propostas/{proposalId:guid}/recusar")]
    public Task<ActionResult<CompanyBookingExceptionProposalDto>> Decline(Guid companyId, Guid proposalId,
        CompanyBookingExceptionCommandInput input, CancellationToken ct) =>
        Decide(companyId, proposalId, CompanyBookingExceptionDecisionKind.Decline, input, ct);

    [HttpPost("propostas/{proposalId:guid}/aceitar-profissional")]
    public Task<ActionResult<CompanyBookingExceptionProposalDto>> AcceptProfessional(Guid companyId, Guid proposalId,
        CompanyBookingExceptionCommandInput input, CancellationToken ct) =>
        Decide(companyId, proposalId, CompanyBookingExceptionDecisionKind.AcceptProfessional, input, ct);

    [HttpPost("propostas/{proposalId:guid}/aceitar-empresa")]
    public Task<ActionResult<CompanyBookingExceptionProposalDto>> AcceptCompany(Guid companyId, Guid proposalId,
        CompanyBookingExceptionCommandInput input, CancellationToken ct) =>
        Decide(companyId, proposalId, CompanyBookingExceptionDecisionKind.AcceptCompany, input, ct);

    [HttpPost("propostas/{proposalId:guid}/desistir")]
    public Task<ActionResult<CompanyBookingExceptionProposalDto>> Withdraw(Guid companyId, Guid proposalId,
        CompanyBookingExceptionCommandInput input, CancellationToken ct) =>
        Decide(companyId, proposalId, CompanyBookingExceptionDecisionKind.Withdraw, input, ct);

    private async Task<ActionResult<CompanyBookingExceptionProposalDto>> Decide(Guid companyId, Guid proposalId,
        CompanyBookingExceptionDecisionKind kind, CompanyBookingExceptionCommandInput input, CancellationToken ct)
    {
        var result = await proposals.DecideAsync(PersonalExportCredential.FromPrincipal(User), companyId, proposalId, kind, input, ct);
        return result.ConflictCode is string code
            ? Conflict(new ApiError(code, "A proposta foi encerrada. Consulte seu estado atual.")) : Ok(result.Proposal);
    }

    [HttpGet("propostas/{proposalId:guid}")]
    public Task<CompanyBookingExceptionProposalDto> Detail(Guid companyId, Guid proposalId, CancellationToken ct) =>
        proposals.DetailAsync(PersonalExportCredential.FromPrincipal(User), companyId, proposalId, ct);

    [HttpGet("comandos/{commandId:guid}")]
    public Task<CompanyBookingExceptionCommandDto> Command(Guid companyId, Guid commandId, CancellationToken ct) =>
        proposals.CommandAsync(PersonalExportCredential.FromPrincipal(User), companyId, commandId, ct);
}

using Agendamentos.Api.Accounts;
using Agendamentos.Api.Contexts;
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

    [HttpGet("propostas/{proposalId:guid}")]
    public Task<CompanyBookingExceptionProposalDto> Detail(Guid companyId, Guid proposalId, CancellationToken ct) =>
        proposals.DetailAsync(PersonalExportCredential.FromPrincipal(User), companyId, proposalId, ct);

    [HttpGet("comandos/{commandId:guid}")]
    public Task<CompanyBookingExceptionCommandDto> Command(Guid companyId, Guid commandId, CancellationToken ct) =>
        proposals.CommandAsync(PersonalExportCredential.FromPrincipal(User), companyId, commandId, ct);
}

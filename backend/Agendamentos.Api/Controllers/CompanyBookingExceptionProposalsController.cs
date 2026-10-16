using Agendamentos.Api.Accounts;
using Agendamentos.Api.Contexts;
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

    [HttpGet("propostas/{proposalId:guid}")]
    public Task<CompanyBookingExceptionProposalDto> Detail(Guid companyId, Guid proposalId, CancellationToken ct) =>
        proposals.DetailAsync(PersonalExportCredential.FromPrincipal(User), companyId, proposalId, ct);

    [HttpGet("comandos/{commandId:guid}")]
    public Task<CompanyBookingExceptionCommandDto> Command(Guid companyId, Guid commandId, CancellationToken ct) =>
        proposals.CommandAsync(PersonalExportCredential.FromPrincipal(User), companyId, commandId, ct);
}

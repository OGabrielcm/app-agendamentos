using Agendamentos.Api.Accounts;
using Agendamentos.Api.Finance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/administracao/empresas/{companyId:guid}/ciclos-pagos"),
 Authorize(Policy = "AccountManager"), RequestSizeLimit(8192),
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyPaidCyclesAdminController(CompanyPaidCycleService cycles) : ControllerBase
{
    [HttpGet]
    public Task<CompanyPaidCycleListDto> List(Guid companyId, CancellationToken ct) =>
        cycles.ListAsync(PersonalExportCredential.FromPrincipal(User), companyId, ct);

    [HttpPost]
    public Task<CompanyPaidCycleDto> Register(Guid companyId, RegisterCompanyPaidCycleInput input, CancellationToken ct) =>
        cycles.RegisterAsync(PersonalExportCredential.FromPrincipal(User), companyId, input, ct);

    [HttpPost("{cycleId:guid}/anulacao")]
    public Task<CompanyPaidCycleDto> Annul(Guid companyId, Guid cycleId, AnnulCompanyPaidCycleInput input,
        CancellationToken ct) => cycles.AnnulAsync(PersonalExportCredential.FromPrincipal(User), companyId, cycleId, input, ct);

    [HttpGet("comandos/{commandId:guid}")]
    public Task<CompanyPaidCycleCommandDto> Command(Guid companyId, Guid commandId, CancellationToken ct) =>
        cycles.CommandAsync(PersonalExportCredential.FromPrincipal(User), companyId, commandId, ct);
}

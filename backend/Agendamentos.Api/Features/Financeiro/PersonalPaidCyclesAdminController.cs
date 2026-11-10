using Agendamentos.Api.Accounts;
using Agendamentos.Api.Finance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/administracao/contas/{userId:guid}/ciclos-pagos"),
 Authorize(Policy = "AccountManager"), RequestSizeLimit(8192),
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PersonalPaidCyclesAdminController(PersonalPaidCycleService cycles) : ControllerBase
{
    [HttpGet]
    public Task<PersonalPaidCycleListDto> List(Guid userId, CancellationToken ct) =>
        cycles.ListAsync(PersonalExportCredential.FromPrincipal(User), userId, ct);

    [HttpPost]
    public Task<PersonalPaidCycleDto> Register(Guid userId, RegisterPersonalPaidCycleInput input, CancellationToken ct) =>
        cycles.RegisterAsync(PersonalExportCredential.FromPrincipal(User), userId, input, ct);

    [HttpPost("{cycleId:guid}/anulacao")]
    public Task<PersonalPaidCycleDto> Annul(Guid userId, Guid cycleId, AnnulPersonalPaidCycleInput input,
        CancellationToken ct) => cycles.AnnulAsync(PersonalExportCredential.FromPrincipal(User), userId, cycleId, input, ct);

    [HttpGet("comandos/{commandId:guid}")]
    public Task<PersonalPaidCycleCommandDto> Command(Guid userId, Guid commandId, CancellationToken ct) =>
        cycles.CommandAsync(PersonalExportCredential.FromPrincipal(User), userId, commandId, ct);
}

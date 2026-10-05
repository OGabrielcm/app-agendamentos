using Agendamentos.Api.Accounts;
using Agendamentos.Api.Privacy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PrivacyInventoryController(PrivacyInventoryService inventory) : ControllerBase
{
    [HttpGet("api/v2/minha-conta/previa-exclusao")]
    public Task<PrivacyInventoryPreview> Account(CancellationToken ct) =>
        inventory.GetAsync(PersonalExportCredential.FromPrincipal(User), null, ct);

    [HttpGet("api/v2/empresas/{companyId:guid}/previa-encerramento-definitivo")]
    public Task<PrivacyInventoryPreview> Company(Guid companyId, CancellationToken ct) =>
        inventory.GetAsync(PersonalExportCredential.FromPrincipal(User), companyId, ct);
}

using Agendamentos.Api.Accounts;
using Agendamentos.Api.Privacy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/administracao/contas/{userId:guid}/exclusao"),
 Authorize(Policy = "AccountManager"), RequestSizeLimit(8192),
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AccountErasureController(AccountErasureService erasure) : ControllerBase
{
    [HttpGet("previa")]
    public Task<AccountErasurePreviewDto> Preview(Guid userId, CancellationToken ct) =>
        erasure.PreviewAsync(PersonalExportCredential.FromPrincipal(User), userId, ct);

    [HttpPost]
    public Task<AccountErasureResultDto> Erase(Guid userId, EraseAccountInput input, CancellationToken ct) =>
        erasure.EraseAsync(PersonalExportCredential.FromPrincipal(User), userId, input, ct);

    [HttpGet("comandos/{commandId:guid}")]
    public Task<AccountErasureCommandDto> Command(Guid userId, Guid commandId, CancellationToken ct) =>
        erasure.CommandAsync(PersonalExportCredential.FromPrincipal(User), userId, commandId, ct);
}

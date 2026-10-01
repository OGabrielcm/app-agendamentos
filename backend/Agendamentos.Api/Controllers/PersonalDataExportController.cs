using Agendamentos.Api.Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/minha-conta/exportacao"), Authorize,
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PersonalDataExportController(PersonalDataExportService export) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var bytes = await export.ExportAsync(PersonalExportCredential.FromPrincipal(User), ct);
        return File(bytes, "application/json", "dados-pessoais-agenda.json");
    }
}

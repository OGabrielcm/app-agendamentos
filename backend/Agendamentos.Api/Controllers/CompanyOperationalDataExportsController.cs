using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/empresas/{companyId}/exportacao-operacional"), Authorize,
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyOperationalDataExportsController(CompanyOperationalDataExportService export) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(Guid companyId, CancellationToken ct)
    {
        var bytes = await export.ExportAsync(PersonalExportCredential.FromPrincipal(User), companyId, ct);
        return File(bytes, "application/json", "dados-operacionais-empresa.json");
    }
}

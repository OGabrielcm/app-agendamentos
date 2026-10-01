using System.Security.Claims;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/empresas/{companyId:guid}/fechamentos"), Authorize,
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyClosurePreviewsController(CompanyClosurePreviewService previews) : ControllerBase
{
    [HttpGet("previa")]
    public Task<CompanyClosurePreview> Preview(Guid companyId, [FromQuery] DateOnly? date, CancellationToken ct)
    {
        var actor = Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id : throw BusinessException.Forbidden();
        return previews.GetAsync(actor, companyId, date ?? throw BusinessException.Invalid(), ct);
    }
}

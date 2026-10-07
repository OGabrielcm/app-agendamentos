using Agendamentos.Api.Accounts;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/empresas/{companyId:guid}/agendamentos/excecoes"), Authorize,
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyBookingExceptionPreviewsController(CompanyBookingExceptionPreviewService previews)
    : ControllerBase
{
    [HttpGet("opcoes")]
    public Task<CompanyBookingExceptionOptionsDto> Options(Guid companyId, [FromQuery] DateOnly? date,
        CancellationToken ct) => previews.OptionsAsync(PersonalExportCredential.FromPrincipal(User),
            companyId, date ?? throw BusinessException.Invalid(), ct);

    [HttpPost("previa")]
    public Task<CompanyBookingExceptionPreviewDto> Preview(Guid companyId,
        CompanyBookingExceptionPreviewInput input, CancellationToken ct) =>
        previews.PreviewAsync(PersonalExportCredential.FromPrincipal(User), companyId, input, ct);
}

using Agendamentos.Api.Accounts;
using Agendamentos.Api.Finance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProfessionalFinanceController(ProfessionalFinanceSummaryService summary,
    ProfessionalPaymentSettingsService settings) : ControllerBase
{
    [HttpGet("api/v2/financeiro/resumo")]
    public Task<FinanceSummaryDto> Summary([FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        CancellationToken ct) => summary.SummaryAsync(PersonalExportCredential.FromPrincipal(User), from, to, ct);

    [HttpGet("api/v2/financeiro/chave-pix")]
    public Task<PixKeyDto> PixKey(CancellationToken ct) =>
        settings.GetAsync(PersonalExportCredential.FromPrincipal(User), ct);

    [HttpPut("api/v2/financeiro/chave-pix")]
    public Task<PixKeyDto> UpdatePixKey(UpdatePixKeyInput input, CancellationToken ct) =>
        settings.UpdateAsync(PersonalExportCredential.FromPrincipal(User), input, ct);
}

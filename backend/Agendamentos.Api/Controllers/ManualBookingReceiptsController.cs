using Agendamentos.Api.Accounts;
using Agendamentos.Api.Finance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ManualBookingReceiptsController(ManualBookingReceiptService receipts) : ControllerBase
{
    [HttpGet("api/v2/financeiro/recebimentos/atendimentos")]
    public Task<ManualBookingReceiptPageDto> List([FromQuery] string? context, [FromQuery] Guid? companyId,
        [FromQuery] int limit = 50, [FromQuery] string? cursor = null, CancellationToken ct = default) =>
        receipts.ListAsync(PersonalExportCredential.FromPrincipal(User), context, companyId, limit, cursor, ct);

    [HttpGet("api/v2/financeiro/atendimentos/{bookingId:guid}/recebimento")]
    public Task<ManualBookingReceiptPreviewDto> Preview(Guid bookingId, CancellationToken ct) =>
        receipts.PreviewAsync(PersonalExportCredential.FromPrincipal(User), bookingId, ct);

    [HttpPost("api/v2/financeiro/atendimentos/{bookingId:guid}/recebimento")]
    public Task<ManualBookingReceiptDto> Confirm(Guid bookingId, ConfirmManualBookingReceiptInput input,
        CancellationToken ct) => receipts.ConfirmAsync(PersonalExportCredential.FromPrincipal(User), bookingId, input, ct);

    [HttpGet("api/v2/financeiro/recebimentos/comandos/{commandId:guid}")]
    public Task<ManualBookingReceiptCommandDto> Command(Guid commandId, CancellationToken ct) =>
        receipts.CommandAsync(PersonalExportCredential.FromPrincipal(User), commandId, ct);
}

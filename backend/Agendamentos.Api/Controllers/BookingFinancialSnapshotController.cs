using Agendamentos.Api.Accounts;
using Agendamentos.Api.Finance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BookingFinancialSnapshotController(BookingFinancialSnapshotService snapshots) : ControllerBase
{
    [HttpGet("api/v2/financeiro/atendimentos/{bookingId:guid}/snapshot")]
    public Task<BookingFinancialSnapshotDto> Get(Guid bookingId, CancellationToken ct) =>
        snapshots.GetAsync(PersonalExportCredential.FromPrincipal(User), bookingId, ct);
}

using System.Security.Claims;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/cliente/atendimento"), AllowAnonymous,
 EnableRateLimiting("client-link"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CustomerBookingLinksController(CustomerBookingLinkService links) : ControllerBase
{
    [HttpPost("consultar")]
    public Task<CustomerBookingViewDto> Read(CustomerBookingLinkInput input, CancellationToken ct) =>
        links.ReadAsync(input.Token, ct);

    [HttpPost("cancelar")]
    public Task<CustomerBookingViewDto> Cancel(CustomerCancelBookingInput input, CancellationToken ct) =>
        links.CancelAsync(input.Token, input.Note, ct);
}

[ApiController, Route("api/v2"), Authorize,
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CustomerBookingLinkIssuanceController(CustomerBookingLinkService links) : ControllerBase
{
    private Guid Actor => Guid.TryParse(User.FindFirstValue("sub"), out var id)
        ? id : throw BusinessException.Forbidden();

    [HttpPost("particular/agendamentos/{bookingId:guid}/link-cliente")]
    public Task<CustomerBookingLinkDto> IssuePersonal(Guid bookingId, CancellationToken ct) =>
        links.IssuePersonalAsync(Actor, bookingId, ct);

    [HttpPost("empresas/{companyId:guid}/agendamentos/{bookingId:guid}/link-cliente")]
    public Task<CustomerBookingLinkDto> IssueCompany(Guid companyId, Guid bookingId,
        CancellationToken ct) => links.IssueCompanyAsync(Actor, companyId, bookingId, ct);
}

using System.Security.Claims;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Agendamentos.Api.Controllers;

[ApiController, Authorize,
 Route("api/v2/particular/agendamentos/{bookingId:guid}/propostas"),
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PersonalBookingChangeProposalsController(BookingChangeProposalService proposals)
    : ControllerBase
{
    private Guid Actor => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id
        : throw BusinessException.Forbidden();

    [HttpGet]
    public Task<BookingProposalLookupDto> Get(Guid bookingId, CancellationToken ct) =>
        proposals.GetPersonalAsync(Actor, bookingId, ct);

    [HttpPost]
    public async Task<IActionResult> Create(Guid bookingId,
        CreateBookingChangeProposalInput input, CancellationToken ct) =>
        StatusCode(201, await proposals.CreatePersonalAsync(Actor, bookingId, input, ct));

    [HttpPost("revogar")]
    public Task<BookingChangeProposalDto> Revoke(Guid bookingId, CancellationToken ct) =>
        proposals.RevokePersonalAsync(Actor, bookingId, ct);
}

[ApiController, Authorize,
 Route("api/v2/empresas/{companyId:guid}/agendamentos/{bookingId:guid}/propostas"),
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyBookingChangeProposalsController(BookingChangeProposalService proposals)
    : ControllerBase
{
    private Guid Actor => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id
        : throw BusinessException.Forbidden();

    [HttpGet]
    public Task<BookingProposalLookupDto> Get(Guid companyId, Guid bookingId, CancellationToken ct) =>
        proposals.GetCompanyAsync(Actor, companyId, bookingId, ct);

    [HttpPost]
    public async Task<IActionResult> Create(Guid companyId, Guid bookingId,
        CreateCompanyBookingChangeProposalInput input, CancellationToken ct) =>
        StatusCode(201, await proposals.CreateCompanyAsync(Actor, companyId, bookingId, input, ct));

    [HttpPost("revogar")]
    public Task<BookingChangeProposalDto> Revoke(Guid companyId, Guid bookingId,
        CancellationToken ct) => proposals.RevokeCompanyAsync(Actor, companyId, bookingId, ct);
}

[ApiController, AllowAnonymous, EnableRateLimiting("client-link"),
 Route("api/v2/cliente/atendimento/proposta"),
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CustomerBookingChangeProposalController(BookingChangeProposalService proposals)
    : ControllerBase
{
    [HttpPost("aceitar")]
    public Task<BookingChangeProposalDto> Accept(CustomerBookingLinkInput input,
        CancellationToken ct) => proposals.AcceptAsync(input.Token, ct);

    [HttpPost("recusar")]
    public Task<BookingChangeProposalDto> Reject(CustomerBookingLinkInput input,
        CancellationToken ct) => proposals.RejectAsync(input.Token, ct);
}

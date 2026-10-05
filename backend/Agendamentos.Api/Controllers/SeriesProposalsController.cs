using System.Security.Claims;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None),
 Route("api/v2/particular/agendamentos/{bookingId:guid}/serie/propostas")]
public sealed class PersonalSeriesProposalsController(SeriesProposalService proposals) : ControllerBase
{
    private Guid Actor => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id
        : throw BusinessException.Forbidden();

    [HttpGet("ocorrencias")]
    public Task<SeriesCancellationPreview> Occurrences(Guid bookingId, CancellationToken ct) =>
        proposals.OccurrencesAsync(Actor, null, bookingId, ct);

    [HttpPost("previa")]
    public Task<SeriesProposalPreview> Preview(Guid bookingId, SeriesProposalInput input, CancellationToken ct) =>
        proposals.PreviewAsync(Actor, null, bookingId, input, ct);

    [HttpPost]
    public async Task<IActionResult> Create(Guid bookingId, SeriesProposalCreateInput input, CancellationToken ct) =>
        StatusCode(201, await proposals.CreateAsync(Actor, null, bookingId, input, ct));
}

[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None),
 Route("api/v2/empresas/{companyId:guid}/agendamentos/{bookingId:guid}/serie/propostas")]
public sealed class CompanySeriesProposalsController(SeriesProposalService proposals) : ControllerBase
{
    private Guid Actor => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id
        : throw BusinessException.Forbidden();

    [HttpGet("ocorrencias")]
    public Task<SeriesCancellationPreview> Occurrences(Guid companyId, Guid bookingId, CancellationToken ct) =>
        proposals.OccurrencesAsync(Actor, companyId, bookingId, ct);

    [HttpPost("previa")]
    public Task<SeriesProposalPreview> Preview(Guid companyId, Guid bookingId, SeriesProposalInput input,
        CancellationToken ct) => proposals.PreviewAsync(Actor, companyId, bookingId, input, ct);

    [HttpPost]
    public async Task<IActionResult> Create(Guid companyId, Guid bookingId, SeriesProposalCreateInput input,
        CancellationToken ct) => StatusCode(201,
            await proposals.CreateAsync(Actor, companyId, bookingId, input, ct));
}

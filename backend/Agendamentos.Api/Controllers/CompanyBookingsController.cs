using System.Security.Claims;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/empresas/{companyId:guid}/agendamentos"), Authorize,
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyBookingsController(CompanyBookingService bookings, SeriesCancellationService series) : ControllerBase
{
    private Guid Actor => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id
        : throw BusinessException.Forbidden();

    [HttpGet]
    public Task<IReadOnlyList<CompanyBookingDto>> List(Guid companyId, [FromQuery] DateOnly from,
        [FromQuery] DateOnly to, [FromQuery] Guid? professionalId, [FromQuery] Guid? spaceId,
        CancellationToken ct) => bookings.ListAsync(Actor, companyId, from, to, professionalId, spaceId, ct);

    [HttpGet("opcoes")]
    public Task<CompanyBookingOptionsDto> Options(Guid companyId, [FromQuery] DateOnly date,
        CancellationToken ct) => bookings.OptionsAsync(Actor, companyId, date, ct);

    [HttpGet("{id:guid}")]
    public Task<CompanyBookingDto> Get(Guid companyId, Guid id, CancellationToken ct) =>
        bookings.GetAsync(Actor, companyId, id, ct);

    [HttpPost]
    public async Task<IActionResult> Create(Guid companyId, CreateCompanyBookingInput input, CancellationToken ct)
    {
        var result = await bookings.CreateAsync(Actor, companyId, input, ct);
        return Created($"/api/v2/empresas/{companyId}/agendamentos/{result.Id}", result);
    }

    [HttpPost("serie/previa")]
    public Task<CompanySeriesPreviewDto> SeriesPreview(Guid companyId, CompanySeriesInput input,
        CancellationToken ct) => bookings.SeriesPreviewAsync(Actor, companyId, input, ct);

    [HttpPost("serie")]
    public async Task<IActionResult> CreateSeries(Guid companyId, CompanySeriesInput input,
        CancellationToken ct)
    {
        var result = await bookings.CreateSeriesAsync(Actor, companyId, input, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPut("{id:guid}/reagendar")]
    public IActionResult Reschedule(Guid companyId, Guid id) => throw new BusinessException(409,
        "PROPOSTA_OBRIGATORIA", "Para mudar o horário, crie uma proposta e aguarde o aceite do cliente.");

    [HttpPut("{id:guid}/cancelar")]
    public Task<CompanyBookingDto> Cancel(Guid companyId, Guid id, CancellationToken ct) =>
        bookings.CancelAsync(Actor, companyId, id, ct);

    [HttpPut("{id:guid}/concluir")]
    public Task<CompanyBookingDto> Complete(Guid companyId, Guid id, CancellationToken ct) =>
        bookings.FinishAsync(Actor, companyId, id, ContextBookingStatus.Concluido, ct);

    [HttpGet("{id:guid}/serie/cancelamento/previa")]
    public Task<SeriesCancellationPreview> CancellationPreview(Guid companyId, Guid id, CancellationToken ct) =>
        series.PreviewAsync(Actor, companyId, id, ct);

    [HttpPost("{id:guid}/serie/cancelamento")]
    public Task<SeriesCancellationResult> CancelSeries(Guid companyId, Guid id, SeriesCancellationInput input,
        CancellationToken ct) => series.CancelAsync(Actor, companyId, id, input, ct);

    [HttpPut("{id:guid}/nao-compareceu")]
    public Task<CompanyBookingDto> NoShow(Guid companyId, Guid id, CancellationToken ct) =>
        bookings.FinishAsync(Actor, companyId, id, ContextBookingStatus.NaoCompareceu, ct);
}

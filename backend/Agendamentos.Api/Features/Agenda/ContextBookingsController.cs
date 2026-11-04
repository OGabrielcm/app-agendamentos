using System.Security.Claims;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/particular/agendamentos"), Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PersonalBookingsController(ContextBookingService bookings, SeriesCancellationService series,
    BookingChangeProposalService changes) : ControllerBase
{
    private Guid Actor => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id : throw BusinessException.Forbidden();

    [HttpGet("configuracao")]
    public Task<PersonalBookingSettingsDto> Settings(CancellationToken ct) => bookings.PersonalSettingsAsync(Actor, ct);

    [HttpPut("configuracao")]
    public Task<PersonalBookingSettingsDto> SetSettings(UpdatePersonalBookingSettingsInput input, CancellationToken ct) =>
        bookings.SetPersonalSettingsAsync(Actor, input, ct);

    [HttpGet]
    public Task<IReadOnlyList<ContextBookingDto>> List([FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct) =>
        bookings.PersonalListAsync(Actor, from, to, ct);

    [HttpGet("{id:guid}")]
    public Task<ContextBookingDto> Get(Guid id, CancellationToken ct) => bookings.PersonalGetAsync(Actor, id, ct);

    [HttpPost]
    public async Task<IActionResult> Create(CreateContextBookingInput input, CancellationToken ct)
    {
        var result = await bookings.PersonalCreateAsync(Actor, input, ct);
        return Created($"/api/v2/particular/agendamentos/{result.Id}", result);
    }

    [HttpPost("serie/previa")]
    public Task<PersonalSeriesPreviewDto> SeriesPreview(PersonalSeriesInput input, CancellationToken ct) =>
        bookings.PersonalSeriesPreviewAsync(Actor, input, ct);

    [HttpPost("serie")]
    public async Task<IActionResult> CreateSeries(PersonalSeriesInput input, CancellationToken ct)
    {
        var result = await bookings.PersonalCreateSeriesAsync(Actor, input, ct);
        return StatusCode(201, result);
    }

    [HttpPut("{id:guid}/reagendar")]
    public IActionResult Reschedule(Guid id) => throw new BusinessException(409,
        "PROPOSTA_OBRIGATORIA", "Para mudar o horário, crie uma proposta e aguarde o aceite do cliente.");

    [HttpPost("{id:guid}/remarcar")]
    public Task<ContextBookingDto> RescheduleDirect(Guid id, CreateBookingChangeProposalInput input,
        CancellationToken ct) => changes.ReschedulePersonalAsync(Actor, id, input, ct);

    [HttpPut("{id:guid}/cancelar")]
    public Task<ContextBookingDto> Cancel(Guid id, CancellationToken ct) => bookings.PersonalCancelAsync(Actor, id, ct);

    [HttpGet("{id:guid}/serie/cancelamento/previa")]
    public Task<SeriesCancellationPreview> CancellationPreview(Guid id, CancellationToken ct) =>
        series.PreviewAsync(Actor, null, id, ct);

    [HttpPost("{id:guid}/serie/cancelamento")]
    public Task<SeriesCancellationResult> CancelSeries(Guid id, SeriesCancellationInput input, CancellationToken ct) =>
        series.CancelAsync(Actor, null, id, input, ct);

    [HttpPut("{id:guid}/confirmar")]
    public Task<ContextBookingDto> Confirm(Guid id, CancellationToken ct) => bookings.PersonalConfirmAsync(Actor, id, ct);

    [HttpPut("{id:guid}/chegou")]
    public Task<ContextBookingDto> Arrive(Guid id, CancellationToken ct) => bookings.PersonalArriveAsync(Actor, id, ct);

    [HttpPut("{id:guid}/concluir")]
    public Task<ContextBookingDto> Complete(Guid id, CancellationToken ct) =>
        bookings.PersonalFinishAsync(Actor, id, ContextBookingStatus.Concluido, ct);

    [HttpPut("{id:guid}/nao-compareceu")]
    public Task<ContextBookingDto> NoShow(Guid id, CancellationToken ct) =>
        bookings.PersonalFinishAsync(Actor, id, ContextBookingStatus.NaoCompareceu, ct);
}

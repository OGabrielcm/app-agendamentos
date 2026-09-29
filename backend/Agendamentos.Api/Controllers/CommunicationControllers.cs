using System.Security.Claims;
using Agendamentos.Api.Communications;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/particular/comunicacao"), Authorize,
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PersonalCommunicationController(NotificationManagementService messages) : ControllerBase
{
    private Guid Actor => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id
        : throw BusinessException.Forbidden();

    [HttpGet]
    public Task<NotificationPage> List([FromQuery] int pagina = 1, [FromQuery] string? status = null,
        CancellationToken ct = default) => messages.PersonalListAsync(Actor, pagina, status, ct);

    [HttpPost("{id:guid}/reenviar")]
    public Task<NotificationDto> Retry(Guid id, CancellationToken ct) =>
        messages.PersonalRetryAsync(Actor, id, ct);

    [HttpPut("{id:guid}/destinatario")]
    public Task<NotificationDto> Correct(Guid id, CorrectNotificationRecipientInput input,
        CancellationToken ct) => messages.PersonalCorrectAsync(Actor, id, input, ct);
}

[ApiController, Route("api/v2/empresas/{companyId:guid}/comunicacao"), Authorize,
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyCommunicationController(NotificationManagementService messages) : ControllerBase
{
    private Guid Actor => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id
        : throw BusinessException.Forbidden();

    [HttpGet]
    public Task<NotificationPage> List(Guid companyId, [FromQuery] int pagina = 1,
        [FromQuery] string? status = null, CancellationToken ct = default) =>
        messages.CompanyListAsync(Actor, companyId, pagina, status, ct);

    [HttpPost("{id:guid}/reenviar")]
    public Task<NotificationDto> Retry(Guid companyId, Guid id, CancellationToken ct) =>
        messages.CompanyRetryAsync(Actor, companyId, id, ct);

    [HttpPut("{id:guid}/destinatario")]
    public Task<NotificationDto> Correct(Guid companyId, Guid id, CorrectNotificationRecipientInput input,
        CancellationToken ct) => messages.CompanyCorrectAsync(Actor, companyId, id, input, ct);
}

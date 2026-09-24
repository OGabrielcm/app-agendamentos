using System.Security.Claims;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/minha-agenda"), Authorize,
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MyContextCalendarController(MyContextCalendarService calendar) : ControllerBase
{
    [HttpGet]
    public Task<MyContextCalendarDto> Get([FromQuery] DateOnly from, [FromQuery] DateOnly to,
        CancellationToken ct)
    {
        var actor = Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id
            : throw BusinessException.Forbidden();
        return calendar.GetAsync(actor, from, to, ct);
    }
}

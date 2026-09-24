using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/fuso-horario"), Authorize,
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ContextTimeZoneController(AgendaClock clock) : ControllerBase
{
    [HttpGet]
    public object Get() => new { timeZoneId = clock.Zone.Id };
}

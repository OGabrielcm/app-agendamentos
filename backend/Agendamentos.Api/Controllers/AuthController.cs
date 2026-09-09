using Agendamentos.Api.Accounts;
using Agendamentos.Api.DTOs;
using Agendamentos.Api.Interfaces;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/auth"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AuthController(IAuthService service, BrowserSessions sessions, TokenIssuer issuer) : ControllerBase
{
    [AllowAnonymous, HttpPost("login"), EnableRateLimiting("login")]
    public async Task<LoginDto> Login(LoginInput input, CancellationToken ct)
    {
        var result = await service.LoginAsync(input);
        return Request.Headers["X-Agenda-Request"] == "1"
            ? await sessions.CreateAsync(result.Usuario.Id, result.ExpiresAt, HttpContext, ct) : result;
    }
    [HttpGet("session"), Authorize(AuthenticationSchemes = BrowserSessions.Scheme)]
    public async Task<LoginDto> Session(CancellationToken ct)
    {
        var session = await sessions.FindAsync(Request.Cookies[BrowserSessions.CookieName], ct);
        if (session is null) throw new BusinessException(401, "NAO_AUTENTICADO", "Autenticação necessária.");
        return issuer.Issue(session.User, session.ExpiresAt, session.Id);
    }
    [AllowAnonymous, HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await sessions.RevokeAsync(HttpContext, ct);
        return NoContent();
    }
}

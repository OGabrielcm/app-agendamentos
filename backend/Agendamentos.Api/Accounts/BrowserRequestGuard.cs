using Agendamentos.Api.DTOs;

namespace Agendamentos.Api.Accounts;

public sealed class BrowserRequestGuard(RequestDelegate next, IConfiguration config)
{
    private readonly HashSet<string> _origins = new(config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [], StringComparer.Ordinal);
    public async Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        var safe = HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method);
        var browserRequest = request.Cookies.ContainsKey(BrowserSessions.CookieName) || request.Headers.ContainsKey("X-Agenda-Request");
        if (!safe && browserRequest && (request.Headers["X-Agenda-Request"] != "1" ||
            request.Headers.TryGetValue("Origin", out var origin) && !_origins.Contains(origin.ToString())))
        {
            context.Response.StatusCode = 403;
            await context.Response.WriteAsJsonAsync(new ApiError("ORIGEM_INVALIDA", "Requisição de navegador não autorizada."));
            return;
        }
        await next(context);
    }
}

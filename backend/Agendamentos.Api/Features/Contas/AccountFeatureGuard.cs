using Microsoft.Extensions.Options;

namespace Agendamentos.Api.Accounts;

public sealed class AccountFeatureGuard(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IOptions<AccountEmailOptions> options)
    {
        if (!options.Value.AccountMessages && context.Request.Path.Value?.TrimEnd('/').ToLowerInvariant() is
            "/api/acesso/recuperar-senha" or "/api/acesso/solicitar-verificacao-email" or "/api/acesso/verificar-email")
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            context.Response.Headers.CacheControl = "no-store";
            return;
        }
        await next(context);
    }
}

using Microsoft.Extensions.Options;

namespace Agendamentos.Api.Accounts;

public sealed class AccountFeatureGuard(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IOptions<AccountEmailOptions> options, IOptions<SignupOptions> signup)
    {
        var path = context.Request.Path.Value?.TrimEnd('/').ToLowerInvariant();
        var accountRoute = path is "/api/acesso/recuperar-senha" or "/api/acesso/solicitar-verificacao-email" or "/api/acesso/verificar-email";
        var signupRoute = path == "/api/acesso/cadastro" || path?.StartsWith("/api/acesso/cadastro/", StringComparison.Ordinal) == true;
        if (!options.Value.AccountMessages && (accountRoute || signupRoute) || !signup.Value.Enabled && signupRoute)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            context.Response.Headers.CacheControl = "no-store";
            return;
        }
        await next(context);
    }
}

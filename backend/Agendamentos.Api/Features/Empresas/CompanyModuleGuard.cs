using Microsoft.Extensions.Options;

namespace Agendamentos.Api.Companies;

public sealed class CompanyModuleGuard(RequestDelegate next)
{
    private static readonly PathString[] Prefixes =
    [
        "/api/v2/empresas",
        "/api/v2/convites-empresa",
        "/api/v2/administracao/empresas",
        "/api/v2/financeiro/avisos",
        "/api/v2/financeiro/meus-acordos"
    ];

    public static bool Blocks(PathString path) =>
        Prefixes.Any(prefix => path.StartsWithSegments(prefix, StringComparison.OrdinalIgnoreCase));

    public async Task InvokeAsync(HttpContext context, IOptions<CompanyModuleOptions> options)
    {
        if (!options.Value.Enabled && Blocks(context.Request.Path))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            context.Response.Headers.CacheControl = "no-store";
            return;
        }
        await next(context);
    }
}

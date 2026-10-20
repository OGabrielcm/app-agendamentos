namespace Agendamentos.Api.Configuration;

public static class FrontendHosting
{
    public static void UseFrontendHosting(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers.XContentTypeOptions = "nosniff";
                headers["Referrer-Policy"] = "no-referrer";
                headers.XFrameOptions = "DENY";
                headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
                headers.StrictTransportSecurity = "max-age=63072000; includeSubDomains";
                headers.ContentSecurityPolicy = "default-src 'self'; script-src 'self'; style-src 'self'; font-src 'self'; img-src 'self' data:; connect-src 'self'; object-src 'none'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
                if (IsBackendPath(context.Request.Path))
                {
                    headers.CacheControl = "no-store";
                    headers["CDN-Cache-Control"] = "no-store";
                }
                return Task.CompletedTask;
            });
            await next(context);
        });
        app.UseWhen(context => !IsBackendPath(context.Request.Path), frontend =>
            frontend.UseStaticFiles(new StaticFileOptions
            {
                OnPrepareResponse = context => context.Context.Response.Headers.CacheControl =
                    context.Context.Request.Path.StartsWithSegments("/assets")
                        ? "public,max-age=31536000,immutable"
                        : "no-store"
            }));
    }

    public static void MapFrontend(this WebApplication app)
    {
        var index = app.Environment.WebRootFileProvider.GetFileInfo("index.html");
        if (!index.Exists || index.PhysicalPath is null) return;

        app.MapFallback("{*path:frontend}", async context =>
        {
            if (Path.HasExtension(context.Request.Path) || context.Request.Path.StartsWithSegments("/assets"))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
            context.Response.Headers.CacheControl = "no-store";
            await Results.File(index.PhysicalPath, "text/html; charset=utf-8").ExecuteAsync(context);
        }).WithMetadata(new Microsoft.AspNetCore.Routing.HttpMethodMetadata(["GET", "HEAD"])).AllowAnonymous();
    }

    internal static bool IsBackendPath(PathString path) =>
        path.StartsWithSegments("/api") || path.StartsWithSegments("/health");
}

public sealed class FrontendPathConstraint : IRouteConstraint
{
    public bool Match(HttpContext? httpContext, IRouter? route, string routeKey, RouteValueDictionary values, RouteDirection routeDirection) =>
        httpContext is not null && !FrontendHosting.IsBackendPath(httpContext.Request.Path);
}

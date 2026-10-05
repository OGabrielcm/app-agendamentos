using Agendamentos.Api.Controllers;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace Agendamentos.Api.Companies;

public sealed class CompanyOperationalDataExportResponseCache(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        var controller = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
        if (controller?.ControllerTypeInfo.AsType() == typeof(CompanyOperationalDataExportsController))
            context.Response.OnStarting(() =>
            {
                context.Response.Headers.CacheControl = "no-store";
                context.Response.Headers.Pragma = "no-cache";
                return Task.CompletedTask;
            });
        return next(context);
    }
}

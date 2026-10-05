using Agendamentos.Api.Controllers;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace Agendamentos.Api.Accounts;

public sealed class PersonalAuditResponseCache(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        var controller = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
        if (controller?.ControllerTypeInfo.AsType() == typeof(PersonalAuditsController))
            context.Response.OnStarting(() =>
            {
                context.Response.Headers.CacheControl = "no-store";
                context.Response.Headers.Pragma = "no-cache";
                return Task.CompletedTask;
            });
        return next(context);
    }
}

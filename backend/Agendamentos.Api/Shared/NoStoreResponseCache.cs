using Agendamentos.Api.Controllers;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace Agendamentos.Api.Services;

public sealed class NoStoreResponseCache(RequestDelegate next)
{
    private static readonly HashSet<Type> NoStoreControllers =
    [
        typeof(PrivacyInventoryController),
        typeof(CompanyBookingExceptionProposalsController),
        typeof(PersonalAuditsController),
        typeof(PersonalDataExportController),
        typeof(ProfessionalAuditsController),
        typeof(CompanyOperationalDataExportsController)
    ];

    public Task InvokeAsync(HttpContext context)
    {
        var controller = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
        if (controller is not null && NoStoreControllers.Contains(controller.ControllerTypeInfo.AsType()))
            context.Response.OnStarting(() =>
            {
                context.Response.Headers.CacheControl = "no-store";
                context.Response.Headers.Pragma = "no-cache";
                return Task.CompletedTask;
            });
        return next(context);
    }
}

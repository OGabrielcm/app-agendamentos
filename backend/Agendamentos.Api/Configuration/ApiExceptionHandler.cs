using Agendamentos.Api.DTOs;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Diagnostics;

namespace Agendamentos.Api.Configuration;

public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && cancellationToken.IsCancellationRequested) return false;
        var business = exception as BusinessException;
        context.Response.StatusCode = business?.Status ?? 500;
        if (business?.Status == 401) context.Response.Headers.WWWAuthenticate = "Bearer";
        if (business is null) logger.LogError("Falha interna na API. Tipo: {ExceptionType}", exception.GetType().Name);
        await context.Response.WriteAsJsonAsync(new ApiError(business?.Code ?? "ERRO_INTERNO",
            business?.Message ?? "Não foi possível concluir a operação."), cancellationToken);
        return true;
    }
}

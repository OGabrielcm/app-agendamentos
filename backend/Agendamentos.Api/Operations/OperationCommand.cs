using System.Text.Json;
using System.Text.Json.Serialization;
using Agendamentos.Api.Services;

namespace Agendamentos.Api.Operations;

public static class OperationCommand
{
    public static async Task<int> RunAsync(OperationsService service)
    {
        try
        {
            var buffer = new char[8193];
            var count = await Console.In.ReadBlockAsync(buffer, 0, buffer.Length);
            if (count is 0 or > 8192) throw BusinessException.Invalid();
            var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, RespectRequiredConstructorParameters = true };
            var value = JsonSerializer.Deserialize<OperationReport>(new string(buffer, 0, count), options) ?? throw BusinessException.Invalid();
            await service.RecordAsync(value, default);
            Console.WriteLine("Estado operacional registrado.");
            return 0;
        }
        catch (Exception) { Console.Error.WriteLine("Não foi possível registrar o estado operacional."); return 1; }
    }
}

using System.Text;
using Agendamentos.Api.Entities;
using Agendamentos.Api.Services;

namespace Agendamentos.Api.Configuration;

public static class AdminCommands
{
    public static async Task<int> RunAsync(string[] args, AccountProvisioner service)
    {
        try
        {
            var values = new Dictionary<string, string>();
            for (var i = 1; i < args.Length; i += 2)
            {
                if (i + 1 >= args.Length || !values.TryAdd(args[i], args[i + 1])) throw BusinessException.Invalid();
            }
            var allowed = args[0] == "reset-password" ? new[] { "--email" } : ["--email", "--nome", "--papel", "--prestador-id"];
            if (values.Keys.Except(allowed).Any() || !values.TryGetValue("--email", out var email)) throw BusinessException.Invalid();
            if (args[0] == "reset-password")
            {
                await service.ResetPasswordAsync(email, ReadPasswordAsync);
                Console.WriteLine("Senha atualizada; tokens anteriores revogados.");
            }
            else
            {
                if (!values.TryGetValue("--nome", out var name) || !values.TryGetValue("--papel", out var rawRole) ||
                    !Enum.TryParse<PapelUsuario>(rawRole, out var role) || !Enum.IsDefined(role) || role.ToString() != rawRole) throw BusinessException.Invalid();
                Guid? provider = null;
                if (values.TryGetValue("--prestador-id", out var rawProvider)) provider = Guid.TryParse(rawProvider, out var id) ? id : throw BusinessException.Invalid();
                var result = await service.CreateAsync(email, name, role, provider, ReadPasswordAsync, CancellationToken.None);
                Console.WriteLine($"Conta {(result.Created ? "criada" : "já existente, preservada")}. ID: {result.User.Id}");
            }
            return 0;
        }
        catch (BusinessException error) { Console.Error.WriteLine(error.Message); return 1; }
        catch (Exception) { Console.Error.WriteLine("Não foi possível executar o procedimento. Confira banco, migrations e configuração."); return 1; }
    }
    private static Task<string> ReadPasswordAsync()
    {
        if (Console.IsInputRedirected) return Task.FromResult(Console.ReadLine() ?? "");
        Console.Write("Senha (entrada oculta): ");
        var value = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) { Console.WriteLine(); return Task.FromResult(value.ToString()); }
            if (key.Key == ConsoleKey.Backspace && value.Length > 0) value.Length--;
            else if (!char.IsControl(key.KeyChar)) value.Append(key.KeyChar);
        }
    }
}

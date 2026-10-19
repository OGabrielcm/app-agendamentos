using Agendamentos.Api.Services;

namespace Agendamentos.Api.Accounts;

public static class GrantAccountAdmin
{
    public static async Task<int> RunAsync(string[] args, AccountAdministration accounts)
    {
        try
        {
            if (args.Length != 3 || args[1] != "--email") throw BusinessException.Invalid();
            await accounts.GrantManagerAsync(args[2], default);
            Console.WriteLine("Permissão de gestão concedida; entre novamente para utilizá-la.");
            return 0;
        }
        catch (BusinessException e) { Console.Error.WriteLine(e.Message); return 1; }
        catch (Exception) { Console.Error.WriteLine("Não foi possível conceder a permissão. Confira conta, migrations e configuração."); return 1; }
    }
}

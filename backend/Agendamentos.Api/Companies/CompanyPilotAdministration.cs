using Agendamentos.Api.Accounts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Companies;

public static class CompanyAccess
{
    public static bool Enabled(bool subscriptionActive, bool pilotActive) => subscriptionActive || pilotActive;
}

// Disponível somente na CLI administrativa; não ampliar a permissão global de gerenciar contas.
public sealed class CompanyPilotAdministration(AppDbContext db, TimeProvider clock)
{
    public async Task<bool> SetAsync(Guid companyId, bool enabled, string reason, CancellationToken ct)
    {
        var cleanReason = InputText.Required(reason, 500);
        if (companyId == Guid.Empty) throw BusinessException.Invalid();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Serializa mudanças de estado e torna a repetição idempotente, inclusive sob concorrência.
        var company = await db.Empresas.FromSqlInterpolated($"SELECT * FROM \"Empresas\" WHERE \"Id\" = {companyId} FOR UPDATE")
            .SingleOrDefaultAsync(ct) ?? throw BusinessException.NotFound();
        if (company.PilotoAtivo == enabled) return false;
        company.PilotoAtivo = enabled;
        db.AuditEvents.Add(new AuditEvent
        {
            EmpresaId = companyId,
            ResourceId = companyId,
            Action = enabled ? "Empresa.PilotoAtivado" : "Empresa.PilotoDesativado",
            Reason = cleanReason,
            OccurredAt = clock.GetUtcNow().UtcDateTime
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }
}

public static class CompanyPilotCommand
{
    public static async Task<int> RunAsync(string[] args, CompanyPilotAdministration pilot)
    {
        try
        {
            var values = new Dictionary<string, string>();
            for (var i = 1; i < args.Length; i += 2)
                if (i + 1 >= args.Length || !values.TryAdd(args[i], args[i + 1])) throw BusinessException.Invalid();
            if (values.Count != 3 || !values.TryGetValue("--company-id", out var rawId) ||
                !Guid.TryParse(rawId, out var companyId) || !values.TryGetValue("--enabled", out var rawEnabled) ||
                !bool.TryParse(rawEnabled, out var enabled) || !values.TryGetValue("--reason", out var reason))
                throw BusinessException.Invalid();
            var changed = await pilot.SetAsync(companyId, enabled, reason, CancellationToken.None);
            Console.WriteLine(changed ? "Estado do piloto atualizado e auditado." : "O piloto já estava nesse estado. Nenhuma alteração aplicada.");
            return 0;
        }
        catch (BusinessException error) { Console.Error.WriteLine(error.Message); return 1; }
        catch (Exception) { Console.Error.WriteLine("Não foi possível alterar o piloto. Confira a configuração e o estado da empresa antes de repetir."); return 1; }
    }
}

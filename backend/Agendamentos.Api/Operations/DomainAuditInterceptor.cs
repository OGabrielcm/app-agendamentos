using System.Security.Claims;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Agendamentos.Api.Operations;

public sealed class DomainAuditInterceptor(IHttpContextAccessor http) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Capture(eventData.Context);
        return result;
    }
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
    {
        Capture(eventData.Context);
        return ValueTask.FromResult(result);
    }
    private void Capture(DbContext? db)
    {
        if (db is null) return;
        db.ChangeTracker.DetectChanges();
        var actor = Guid.TryParse(http.HttpContext?.User.FindFirstValue("sub"), out var id) ? id : (Guid?)null;
        var changes = db.ChangeTracker.Entries().Where(x =>
            x.Entity is Cliente or Prestador or Servico or ServicoDisponibilidade or Agendamento &&
            x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToArray();
        foreach (var entry in changes)
        {
            var action = entry.State switch { EntityState.Added => "Criado", EntityState.Deleted => "Excluido", _ => "Atualizado" };
            if (entry.State == EntityState.Modified && entry.Entity is Agendamento booking && entry.Property("Status").IsModified)
                action = booking.Status.ToString();
            else if (entry.State == EntityState.Modified && entry.Entity is ICadastro catalog && entry.Property("Ativo").IsModified)
                action = catalog.Ativo ? "Reativado" : "Inativado";
            db.Set<AuditEvent>().Add(new()
            {
                ActorId = actor,
                Action = entry.Metadata.ClrType.Name + "." + action,
                ResourceId = (Guid)entry.Property("Id").CurrentValue!,
                OccurredAt = DateTime.UtcNow
            });
        }
    }
}

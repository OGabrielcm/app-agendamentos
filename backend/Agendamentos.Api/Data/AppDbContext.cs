using Agendamentos.Api.Operations;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<Usuario, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<OperationState> OperationStates => Set<OperationState>();
    public DbSet<BrowserSession> BrowserSessions => Set<BrowserSession>();
    public DbSet<AccountLink> AccountLinks => Set<AccountLink>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<Empresa> Empresas => Set<Empresa>();
    public DbSet<EspacoEmpresa> EspacosEmpresa => Set<EspacoEmpresa>();
    public DbSet<VinculoEmpresa> VinculosEmpresa => Set<VinculoEmpresa>();
    public DbSet<PermissaoVinculo> PermissoesVinculo => Set<PermissaoVinculo>();
    public DbSet<ContextCustomer> ContextCustomers => Set<ContextCustomer>();
    public DbSet<ContextService> ContextServices => Set<ContextService>();
    public DbSet<ContextBooking> ContextBookings => Set<ContextBooking>();
    public DbSet<Prestador> Prestadores => Set<Prestador>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Servico> Servicos => Set<Servico>();
    public DbSet<ServicoDisponibilidade> ServicoDisponibilidades => Set<ServicoDisponibilidade>();
    public DbSet<Agendamento> Agendamentos => Set<Agendamento>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        model.HasPostgresExtension("btree_gist");
        model.Entity<Usuario>().Property(x => x.AccessEnabled).HasDefaultValue(true);
        model.Entity<Usuario>().Property(x => x.CancelamentoPrazoHorasParticular).HasDefaultValue(12);
        model.Entity<Usuario>().ToTable("AspNetUsers", table =>
            table.HasCheckConstraint("CK_Usuario_CancelamentoPrazoParticular", "\"CancelamentoPrazoHorasParticular\" BETWEEN 0 AND 168"));
        model.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

}

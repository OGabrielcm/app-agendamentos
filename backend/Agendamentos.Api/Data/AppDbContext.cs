using Agendamentos.Api.Operations;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Communications;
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
    public DbSet<CompanyInvitation> CompanyInvitations => Set<CompanyInvitation>();
    public DbSet<ContractedPeriod> ContractedPeriods => Set<ContractedPeriod>();
    public DbSet<MembershipExitRequest> MembershipExitRequests => Set<MembershipExitRequest>();
    public DbSet<ContextCustomer> ContextCustomers => Set<ContextCustomer>();
    public DbSet<CustomerDuplicateReview> CustomerDuplicateReviews => Set<CustomerDuplicateReview>();
    public DbSet<CustomerIdentityMergeMember> CustomerIdentityMergeMembers => Set<CustomerIdentityMergeMember>();
    public DbSet<ContextService> ContextServices => Set<ContextService>();
    public DbSet<ContextBooking> ContextBookings => Set<ContextBooking>();
    public DbSet<BookingChangeProposal> BookingChangeProposals => Set<BookingChangeProposal>();
    public DbSet<CompanyBookingExceptionProposal> CompanyBookingExceptionProposals => Set<CompanyBookingExceptionProposal>();
    public DbSet<CompanyBookingExceptionDecision> CompanyBookingExceptionDecisions => Set<CompanyBookingExceptionDecision>();
    public DbSet<ContextBookingSettings> ContextBookingSettings => Set<ContextBookingSettings>();
    public DbSet<NotificationJob> NotificationJobs => Set<NotificationJob>();
    public DbSet<LocalInboxEntry> LocalInboxEntries => Set<LocalInboxEntry>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        model.HasPostgresExtension("btree_gist");
        model.Entity<Usuario>().Property(x => x.AccessEnabled).HasDefaultValue(true);
        model.Entity<Usuario>().Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("now()");
        model.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

}

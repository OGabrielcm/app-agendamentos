using System.Text.Json;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Agendamentos.IntegrationTests;

public sealed partial class CompanyPaidCycleTests
{
    [Fact]
    public async Task M2UpgradeAndEmptyRollbackPreserveRegisteredAnnulledAndReplacementA2Facts()
    {
        var data = NewData();
        await using var api = data.Api();
        using var admin = await Admin(api);
        var companyId = await Company(admin);
        var cycle = await Register(admin, companyId, Registration(Now(data), Now(data).AddDays(2)));
        var annulled = await Ok(await Post(admin, AnnulPath(companyId, cycle.Id), Annulment()));
        Assert.NotNull(annulled.Annulment);
        var replacement = await Register(admin, companyId, Registration(Now(data), Now(data).AddDays(2)));
        Assert.NotEqual(cycle.Id, replacement.Id);

        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var migrated = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
        const string previous = "20261017144749_AddCompanyPaidCycleAdministration";
        await migrated.GetService<IMigrator>().MigrateAsync(previous);
        string expected;
        await using (var source = Fixture.CreateContext())
        await using (var historical = HistoricalMigrationModel.CreateContext(connection,
            HistoricalMigrationModel.Target(migrated, previous)))
        {
            var user = await source.Users.AsNoTracking().SingleAsync(x => x.Id == admin.Id);
            var company = await source.Empresas.AsNoTracking().SingleAsync(x => x.Id == companyId);
            HistoricalMigrationModel.AddRow(historical, user.GetType().FullName!, user);
            HistoricalMigrationModel.AddRow(historical, company.GetType().FullName!, company);
            var cycles = await source.Set<SubscriptionPaidCycle>().IgnoreQueryFilters().AsNoTracking().ToArrayAsync();
            var commands = await source.Set<CompanyPaidCycleCommand>().AsNoTracking().ToArrayAsync();
            var original = cycles.Single(x => x.Id == cycle.Id);
            var annulmentId = original.AnnulmentId;
            original.AnnulmentId = null;
            HistoricalMigrationModel.AddRow(historical, original.GetType().FullName!, original);
            original.AnnulmentId = annulmentId;
            var firstCommand = commands.Single(x => x.CycleId == cycle.Id);
            HistoricalMigrationModel.AddRow(historical, firstCommand.GetType().FullName!, firstCommand);
            await historical.SaveChangesAsync();
            await using (var transaction = await historical.Database.BeginTransactionAsync())
            {
                var annulment = await source.Set<CompanyPaidCycleAnnulment>().AsNoTracking().SingleAsync();
                HistoricalMigrationModel.AddRow(historical, annulment.GetType().FullName!, annulment);
                await historical.SaveChangesAsync();
                historical.ChangeTracker.Entries().Single(x =>
                    x.Metadata.Name == typeof(SubscriptionPaidCycle).FullName &&
                    (Guid)x.Property("Id").CurrentValue! == cycle.Id).Property("AnnulmentId").CurrentValue = annulmentId;
                await historical.SaveChangesAsync();
                await transaction.CommitAsync();
            }
            var current = cycles.Single(x => x.Id == replacement.Id);
            HistoricalMigrationModel.AddRow(historical, current.GetType().FullName!, current);
            var replacementCommand = commands.Single(x => x.CycleId == replacement.Id);
            HistoricalMigrationModel.AddRow(historical, replacementCommand.GetType().FullName!, replacementCommand);
            foreach (var audit in await source.AuditEvents.AsNoTracking()
                .Where(x => x.Action.StartsWith("AssinaturaEmpresa.")).ToArrayAsync())
                HistoricalMigrationModel.AddRow(historical, audit.GetType().FullName!, audit);
            await historical.SaveChangesAsync();
            expected = await M2PaidCycleFacts(source);
        }

        await migrated.GetService<IMigrator>().MigrateAsync("20261017204052_AddCompanyBookingExceptionProposals");
        Assert.Equal(expected, await M2PaidCycleFacts(migrated));
        Assert.Empty(await migrated.CompanyBookingExceptionProposals.ToArrayAsync());
        Assert.Empty(await migrated.CompanyBookingExceptionDecisions.ToArrayAsync());
        await migrated.GetService<IMigrator>().MigrateAsync(previous);
        Assert.Equal(expected, await M2PaidCycleFacts(migrated));
        Assert.Equal(previous, (await migrated.Database.GetAppliedMigrationsAsync()).Last());
        await migrated.Database.MigrateAsync();
        Assert.Equal(expected, await M2PaidCycleFacts(migrated));
        Assert.False(migrated.Database.HasPendingModelChanges());
    }

    private static async Task<string> M2PaidCycleFacts(AppDbContext db) => JsonSerializer.Serialize(new
    {
        cycles = await db.Set<SubscriptionPaidCycle>().IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
        commands = await db.Set<CompanyPaidCycleCommand>().AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
        annulments = await db.Set<CompanyPaidCycleAnnulment>().AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
        audits = await db.AuditEvents.AsNoTracking().Where(x => x.Action.StartsWith("AssinaturaEmpresa.")).OrderBy(x => x.Id).ToArrayAsync()
    }, Web);
}

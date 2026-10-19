using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed partial class CompanyPaidCycleTests
{
    private const string PaidCycleMigration = "20261017144749_AddCompanyPaidCycleAdministration";
    private const string PrePaidCycleMigration = "20261015230548_AddPersonalExpenses";

    private sealed record SchemaSetup(Guid Admin, Guid Company, Guid OtherCompany, Guid Personal, SubscriptionPaidCycle Current,
        SubscriptionPaidCycle Synthetic, SubscriptionPaidCycle PersonalCycle, SubscriptionPaidCycle Annulled,
        SubscriptionPaidCycle Ended, Guid AnnulmentId, Guid CommandRowId);

    private async Task<SchemaSetup> Schema(ManualReceiptTestData data, TestApi api)
    {
        using var admin = await Admin(api);
        using var owner = await ManualReceiptTestData.User(api);
        var company = await Company(owner);
        var otherCompany = await Company(owner, "Outra empresa schema");
        var now = Now(data);
        var current = await Register(admin, company, Registration(now, now.AddDays(10), evidence: "SINT-SCHEMA-ATUAL"));
        var annulled = await Register(admin, company, Registration(now.AddDays(10), now.AddDays(20), evidence: "SINT-SCHEMA-ANULADO"));
        await Ok(await Post(admin, AnnulPath(company, annulled.Id), Annulment()));
        var ended = await Insert(company, now.AddDays(-40), now.AddDays(-10));
        var synthetic = await Insert(otherCompany, now.AddDays(-5), now.AddDays(5), PaidCycleOrigin.SyntheticTest);
        var personal = await Insert(null, now.AddDays(-5), now.AddDays(5), PaidCycleOrigin.SyntheticTest, owner.Id);
        await using var db = Fixture.CreateContext();
        return new(admin.Id, company, otherCompany, owner.Id, await Row(current.Id), synthetic, personal, await Row(annulled.Id), ended,
            (await db.Set<CompanyPaidCycleAnnulment>().SingleAsync()).Id,
            (await db.Set<CompanyPaidCycleCommand>().SingleAsync(x => x.CycleId == current.Id)).Id);
    }

    private async Task RejectsSql(string sql, string constraint, string state = "23514")
    {
        await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        var error = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync());
        Assert.Equal(state, error.SqlState);
        Assert.Equal(constraint, error.ConstraintName);
    }

    private async Task<string> Snapshot()
    {
        await using var db = Fixture.CreateContext();
        var cycles = await db.Set<SubscriptionPaidCycle>().IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id).ToArrayAsync();
        var commands = await db.Set<CompanyPaidCycleCommand>().AsNoTracking().OrderBy(x => x.Id).ToArrayAsync();
        var annulments = await db.Set<CompanyPaidCycleAnnulment>().AsNoTracking().OrderBy(x => x.Id).ToArrayAsync();
        return System.Text.Json.JsonSerializer.Serialize(new { cycles, commands, annulments });
    }

    private static string Values(SubscriptionPaidCycle cycle, Guid? company, Guid? personal, string origin, DateTime start,
        DateTime end, string evidence, Guid? annulment) =>
        $"""
        INSERT INTO "SubscriptionPaidCycles" ("Id", "PersonalOwnerId", "CompanyId", "SpaceLimit", "StartsAtUtc", "EndsAtUtc", "RecordedAtUtc", "Origin", "EvidenceReference", "AnnulmentId")
        VALUES ('{Guid.NewGuid()}', {Sql(personal)}, {Sql(company)}, {(company is null ? "NULL" : "10")}, '{Iso(start)}', '{Iso(end)}', '{Iso(cycle.RecordedAtUtc)}', '{origin}', '{evidence}', {Sql(annulment)})
        """;

    private static string Sql(Guid? value) => value is Guid id ? $"'{id}'" : "NULL";

    private static string AnnulmentSql(Guid cycle, Guid company, Guid actor, DateTime at, Guid? id = null) => $"""
        INSERT INTO "CompanyPaidCycleAnnulments" ("Id", "CycleId", "CompanyId", "ActorId", "CommandId", "Reason", "PayloadHash", "AnnulledAtUtc")
        VALUES ('{id ?? Guid.NewGuid()}', '{cycle}', '{company}', '{actor}', '{Guid.NewGuid()}', 'Motivo sintético de teste', repeat('b', 64), '{Iso(at)}')
        """;

    private static string CommandSql(Guid cycle, Guid company, Guid actor, DateTime at) => $"""
        INSERT INTO "CompanyPaidCycleCommands" ("Id", "ActorId", "CommandId", "CompanyId", "CycleId", "PayloadHash", "RecordedAtUtc")
        VALUES ('{Guid.NewGuid()}', '{actor}', '{Guid.NewGuid()}', '{company}', '{cycle}', repeat('c', 64), '{Iso(at)}')
        """;

    [Fact]
    public async Task SqlTriggersRejectEveryMutationOfPaidCycleFactsWithoutPartialEffect()
    {
        var data = NewData();
        await using var api = data.Api();
        var setup = await Schema(data, api);
        var now = Now(data);
        var before = await Snapshot();
        const string immutable = "TR_SubscriptionPaidCycle_Immutable";
        foreach (var row in new[] { setup.Current, setup.Synthetic, setup.PersonalCycle, setup.Annulled })
            await RejectsSql($"DELETE FROM \"SubscriptionPaidCycles\" WHERE \"Id\" = '{row.Id}'", immutable);
        await RejectsSql($"DELETE FROM \"CompanyPaidCycleCommands\" WHERE \"Id\" = '{setup.CommandRowId}'", "TR_CompanyPaidCycleCommand_Immutable");
        await RejectsSql($"UPDATE \"CompanyPaidCycleCommands\" SET \"PayloadHash\" = repeat('d', 64) WHERE \"Id\" = '{setup.CommandRowId}'", "TR_CompanyPaidCycleCommand_Immutable");
        await RejectsSql($"DELETE FROM \"CompanyPaidCycleAnnulments\" WHERE \"Id\" = '{setup.AnnulmentId}'", "TR_CompanyPaidCycleAnnulment_Immutable");
        await RejectsSql($"UPDATE \"CompanyPaidCycleAnnulments\" SET \"Reason\" = 'Motivo reescrito depois' WHERE \"Id\" = '{setup.AnnulmentId}'", "TR_CompanyPaidCycleAnnulment_Immutable");
        await RejectsSql($"UPDATE \"SubscriptionPaidCycles\" SET \"EndsAtUtc\" = '{Iso(now.AddDays(5))}' WHERE \"Id\" = '{setup.Current.Id}'", immutable);
        await RejectsSql($"UPDATE \"SubscriptionPaidCycles\" SET \"SpaceLimit\" = 20 WHERE \"Id\" = '{setup.Current.Id}'", immutable);
        await RejectsSql($"UPDATE \"SubscriptionPaidCycles\" SET \"AnnulmentId\" = NULL WHERE \"Id\" = '{setup.Annulled.Id}'", immutable);
        await RejectsSql($"UPDATE \"SubscriptionPaidCycles\" SET \"AnnulmentId\" = '{Guid.NewGuid()}' WHERE \"Id\" = '{setup.Annulled.Id}'", immutable);
        await RejectsSql($"UPDATE \"SubscriptionPaidCycles\" SET \"AnnulmentId\" = '{Guid.NewGuid()}' WHERE \"Id\" = '{setup.Current.Id}'", immutable);
        await RejectsSql($"UPDATE \"SubscriptionPaidCycles\" SET \"AnnulmentId\" = '{setup.AnnulmentId}' WHERE \"Id\" = '{setup.Current.Id}'", immutable);
        await RejectsSql($"UPDATE \"SubscriptionPaidCycles\" SET \"AnnulmentId\" = '{Guid.NewGuid()}' WHERE \"Id\" = '{setup.Synthetic.Id}'", immutable);
        await RejectsSql($"UPDATE \"SubscriptionPaidCycles\" SET \"AnnulmentId\" = '{Guid.NewGuid()}' WHERE \"Id\" = '{setup.PersonalCycle.Id}'", immutable);
        var joined = Guid.NewGuid();
        await RejectsSql($"""
            {AnnulmentSql(setup.Current.Id, setup.Company, setup.Admin, now, joined)};
            UPDATE "SubscriptionPaidCycles" SET "AnnulmentId" = '{joined}', "EndsAtUtc" = '{Iso(now.AddDays(5))}' WHERE "Id" = '{setup.Current.Id}'
            """, immutable);
        const string unannulled = "TR_SubscriptionPaidCycle_InsertUnannulled";
        await RejectsSql(Values(setup.Current, setup.Company, null, "ApprovedPayment", now.AddDays(-100), now.AddDays(-90), "SINT-NOVO-1", setup.AnnulmentId), unannulled);
        await RejectsSql(Values(setup.Current, setup.Company, null, "ApprovedPayment", setup.Current.StartsAtUtc, setup.Current.EndsAtUtc, setup.Current.EvidenceReference, setup.AnnulmentId), unannulled);
        await RejectsSql(Values(setup.Current, setup.Company, null, "ApprovedPayment", setup.Current.StartsAtUtc, setup.Current.EndsAtUtc, "SINT-NOVO-2", Guid.NewGuid()), unannulled);
        await RejectsSql(Values(setup.Current, null, setup.Personal, "SyntheticTest", setup.PersonalCycle.StartsAtUtc, setup.PersonalCycle.EndsAtUtc, "SINT-NOVO-3", setup.AnnulmentId), unannulled);
        await RejectsSql(Values(setup.Current, setup.OtherCompany, null, "SyntheticTest", setup.Synthetic.StartsAtUtc, setup.Synthetic.EndsAtUtc, "SINT-NOVO-4", Guid.NewGuid()), unannulled);
        const string command = "TR_PaidCycleCommand_Coherent";
        await RejectsSql(CommandSql(setup.Current.Id, setup.OtherCompany, setup.Admin, setup.Current.RecordedAtUtc), command);
        await RejectsSql(CommandSql(setup.Synthetic.Id, setup.OtherCompany, setup.Admin, setup.Synthetic.RecordedAtUtc), command);
        await RejectsSql(CommandSql(setup.Ended.Id, setup.Company, setup.Admin, setup.Ended.RecordedAtUtc.AddTicks(10)), command);
        await RejectsSql(CommandSql(setup.PersonalCycle.Id, setup.Company, setup.Admin, setup.PersonalCycle.RecordedAtUtc), command);
        const string annulment = "TR_PaidCycleAnnulment_Coherent";
        await RejectsSql(AnnulmentSql(setup.Current.Id, setup.OtherCompany, setup.Admin, now), annulment);
        await RejectsSql(AnnulmentSql(setup.PersonalCycle.Id, setup.Company, setup.Admin, now), annulment);
        await RejectsSql(AnnulmentSql(setup.Synthetic.Id, setup.OtherCompany, setup.Admin, now), annulment);
        await RejectsSql(AnnulmentSql(setup.Annulled.Id, setup.Company, setup.Admin, now), annulment);
        await RejectsSql(AnnulmentSql(setup.Current.Id, setup.Company, setup.Admin, setup.Current.RecordedAtUtc.AddTicks(-10)), annulment);
        await RejectsSql(AnnulmentSql(setup.Current.Id, setup.Company, setup.Admin, now), "TR_PaidCycleAnnulment_Applied");
        await RejectsSql(Values(setup.Current, setup.Company, null, "ApprovedPayment", now.AddDays(5), now.AddDays(15), "SINT-NOVO-5", null), "excl_paid_cycle_company", "23P01");
        await RejectsSql(Values(setup.Current, setup.Company, null, "ApprovedPayment", now.AddDays(-100), now.AddDays(-90), setup.Current.EvidenceReference, null), "IX_SubscriptionPaidCycles_Origin_EvidenceReference", "23505");
        Assert.Equal(before, await Snapshot());
        await using (var connection = new NpgsqlConnection(Fixture.ConnectionString))
        {
            await connection.OpenAsync();
            var reused = Values(setup.Current, setup.Company, null, "ApprovedPayment", setup.Annulled.StartsAtUtc, setup.Annulled.EndsAtUtc,
                setup.Annulled.EvidenceReference, null);
            await using (var insert = new NpgsqlCommand(reused, connection)) Assert.Equal(1, await insert.ExecuteNonQueryAsync());
            var endedAnnulment = Guid.NewGuid();
            await using var annul = new NpgsqlCommand($"""
                {AnnulmentSql(setup.Ended.Id, setup.Company, setup.Admin, now, endedAnnulment)};
                UPDATE "SubscriptionPaidCycles" SET "AnnulmentId" = '{endedAnnulment}' WHERE "Id" = '{setup.Ended.Id}'
                """, connection);
            Assert.Equal(2, await annul.ExecuteNonQueryAsync());
        }
        var endedAfter = await Row(setup.Ended.Id);
        SameOriginalColumns(setup.Ended, endedAfter);
        Assert.NotNull(endedAfter.AnnulmentId);
        await using var db = Fixture.CreateContext();
        var tracked = await db.Set<CompanyPaidCycleCommand>().SingleAsync(x => x.Id == setup.CommandRowId);
        tracked.PayloadHash = new string('e', 64);
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();
        db.Set<CompanyPaidCycleAnnulment>().Remove(await db.Set<CompanyPaidCycleAnnulment>().SingleAsync(x => x.Id == setup.AnnulmentId));
        var removal = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal("TR_CompanyPaidCycleAnnulment_Immutable", Assert.IsType<PostgresException>(removal.InnerException).ConstraintName);
        db.ChangeTracker.Clear();
        var cycle = await db.Set<SubscriptionPaidCycle>().IgnoreQueryFilters().SingleAsync(x => x.Id == setup.Current.Id);
        cycle.AnnulmentId = setup.AnnulmentId;
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task MigrationKeepsExistingCyclesValidAndRefusesRollback()
    {
        var data = NewData();
        await using var api = data.Api();
        using var owner = await ManualReceiptTestData.User(api);
        var company = await Company(owner);
        var cycle = await Insert(company, Now(data), Now(data).AddDays(10), PaidCycleOrigin.SyntheticTest);
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var baseline = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
        await baseline.GetService<IMigrator>().MigrateAsync(PrePaidCycleMigration);
        await using (var historical = HistoricalMigrationModel.CreateContext(connection,
            HistoricalMigrationModel.Target(baseline, PrePaidCycleMigration)))
        await using (var source = Fixture.CreateContext())
        {
            var ownerId = owner.Id;
            HistoricalMigrationModel.AddRow(historical, typeof(Agendamentos.Api.Models.Usuario).FullName!,
                await source.Users.AsNoTracking().SingleAsync(x => x.Id == ownerId));
            HistoricalMigrationModel.AddRow(historical, typeof(Agendamentos.Api.Companies.Empresa).FullName!,
                await source.Empresas.AsNoTracking().SingleAsync(x => x.Id == company));
            HistoricalMigrationModel.AddRow(historical, typeof(SubscriptionPaidCycle).FullName!, cycle);
            await historical.SaveChangesAsync();
        }
        await baseline.GetService<IMigrator>().MigrateAsync(PaidCycleMigration);
        Assert.False(baseline.Database.HasPendingModelChanges());
        var applied = (await baseline.Database.GetAppliedMigrationsAsync()).ToArray();
        Assert.Equal(PaidCycleMigration, applied[^1]);
        var migrated = await baseline.Set<SubscriptionPaidCycle>().AsNoTracking().SingleAsync();
        Assert.Equal((cycle.Id, (Guid?)null), (migrated.Id, migrated.AnnulmentId));
        Assert.Contains("\"AnnulmentId\" IS NULL", await baseline.Database.SqlQueryRaw<string>("""
            SELECT indexdef AS "Value" FROM pg_indexes WHERE indexname = 'IX_SubscriptionPaidCycles_Origin_EvidenceReference'
            """).SingleAsync());
        Assert.Contains("\"AnnulmentId\" IS NULL", await baseline.Database.SqlQueryRaw<string>("""
            SELECT pg_get_constraintdef(oid) AS "Value" FROM pg_constraint WHERE conname = 'excl_paid_cycle_company'
            """).SingleAsync());
        Assert.DoesNotContain("AnnulmentId", await baseline.Database.SqlQueryRaw<string>("""
            SELECT pg_get_constraintdef(oid) AS "Value" FROM pg_constraint WHERE conname = 'excl_paid_cycle_personal'
            """).SingleAsync());
        Assert.Equal(8, await baseline.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM pg_trigger WHERE NOT tgisinternal AND tgname IN
              ('TR_SubscriptionPaidCycle_InsertUnannulled', 'TR_SubscriptionPaidCycle_Immutable', 'TR_SubscriptionPaidCycle_AnnulmentProof',
               'TR_PaidCycleCommand_Coherent', 'TR_PaidCycleAnnulment_Coherent', 'TR_PaidCycleAnnulment_Applied',
               'TR_CompanyPaidCycleCommand_Immutable', 'TR_CompanyPaidCycleAnnulment_Immutable')
            """).SingleAsync());
        var error = await Assert.ThrowsAsync<NotSupportedException>(() => baseline.GetService<IMigrator>().MigrateAsync(PrePaidCycleMigration));
        Assert.Contains("ciclos pagos", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(applied, await baseline.Database.GetAppliedMigrationsAsync());
        Assert.Equal(cycle.Id, (await baseline.Set<SubscriptionPaidCycle>().AsNoTracking().SingleAsync()).Id);
        await baseline.GetService<IMigrator>().MigrateAsync(PaidCycleMigration);
        Assert.Equal(applied, await baseline.Database.GetAppliedMigrationsAsync());
    }
}

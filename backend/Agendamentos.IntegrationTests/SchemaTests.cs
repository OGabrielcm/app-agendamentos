using Agendamentos.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Agendamentos.IntegrationTests;

public sealed class SchemaTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    [Theory]
    [InlineData("20260924224030_TrackBookingScheduleConcurrency")]
    [InlineData("0")]
    public async Task RetirementCannotBeReversedAndLeavesDatabaseUntouched(string target)
    {
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("20260928152848_RetireLegacyPrototype");
        var migrations = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        var error = await Assert.ThrowsAsync<NotSupportedException>(() => db.GetService<IMigrator>().MigrateAsync(target));
        Assert.Contains("não permite reversão", error.Message);
        Assert.Equal(migrations, (await db.Database.GetAppliedMigrationsAsync()).ToArray());
        Assert.Equal(0, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM information_schema.tables
            WHERE table_schema = 'public' AND table_name = 'Agendamentos'
            """).SingleAsync());
        Assert.Equal(3, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM pg_constraint
            WHERE conname IN ('excl_v2_profissional', 'excl_v2_espaco', 'excl_v2_cliente_empresa')
            """).SingleAsync());
    }

    [Fact]
    public async Task CompanyOnboardingLinkBindingCannotBeDropped()
    {
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("20260928233740_AddCompanyOnboardingLinks");
        var migrations = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        var error = await Assert.ThrowsAsync<NotSupportedException>(() => db.GetService<IMigrator>()
            .MigrateAsync("20260928185229_AddCompanyPilotAccess"));
        Assert.Contains("vínculo dos links empresariais", error.Message);
        Assert.Equal(migrations, (await db.Database.GetAppliedMigrationsAsync()).ToArray());
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'AccountLinks'
              AND column_name = 'CompanyInvitationId'
            """).SingleAsync());
    }

    [Fact]
    public async Task LocalCommunicationHistoryCannotBeDropped()
    {
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("20260929013012_AddLocalCommunicationOutbox");
        var migrations = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        var error = await Assert.ThrowsAsync<NotSupportedException>(() => db.GetService<IMigrator>()
            .MigrateAsync("20260928233740_AddCompanyOnboardingLinks"));
        Assert.Contains("fila e a caixa de testes", error.Message);
        Assert.Equal(migrations, (await db.Database.GetAppliedMigrationsAsync()).ToArray());
        Assert.Equal(2, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM information_schema.tables
            WHERE table_schema = 'public' AND table_name IN ('NotificationJobs', 'LocalInboxEntries')
            """).SingleAsync());
        Assert.Equal(6, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM pg_constraint
            WHERE conname LIKE 'CK_NotificationJob_%'
            """).SingleAsync());
    }

    [Fact]
    public async Task BookingProposalDecisionsCannotBeDropped()
    {
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("20260929054601_AddBookingChangeProposals");
        var migrations = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        var error = await Assert.ThrowsAsync<NotSupportedException>(() => db.GetService<IMigrator>()
            .MigrateAsync("20260929013012_AddLocalCommunicationOutbox"));
        Assert.Contains("propostas e decisões", error.Message);
        Assert.Equal(migrations, (await db.Database.GetAppliedMigrationsAsync()).ToArray());
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM information_schema.tables
            WHERE table_schema = 'public' AND table_name = 'PropostasMudancaAtendimento'
            """).SingleAsync());
        Assert.Equal(3, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM pg_constraint
            WHERE conname IN ('excl_proposta_profissional', 'excl_proposta_espaco',
                              'excl_proposta_cliente_empresa')
            """).SingleAsync());
    }

    [Fact]
    public async Task ProposalNotificationHistoryCannotBeDropped()
    {
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connection).Options);
        await db.Database.MigrateAsync();
        var migrations = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        var error = await Assert.ThrowsAsync<NotSupportedException>(() => db.GetService<IMigrator>()
            .MigrateAsync("20260929054601_AddBookingChangeProposals"));
        Assert.Contains("vínculo histórico", error.Message);
        Assert.Equal(migrations, (await db.Database.GetAppliedMigrationsAsync()).ToArray());
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'NotificationJobs'
              AND column_name = 'ProposalId'
            """).SingleAsync());
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM pg_constraint
            WHERE conname = 'CK_NotificationJob_Proposal'
            """).SingleAsync());
    }

    [Fact]
    public async Task MigrationsAreIdempotentAndMatchTheCurrentModel()
    {
        await using var db = Fixture.CreateContext();
        await db.Database.MigrateAsync();
        var applied = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        Assert.Contains(applied, x => x.EndsWith("InitialCreate", StringComparison.Ordinal));
        Assert.Contains(applied, x => x.EndsWith("RetireLegacyPrototype", StringComparison.Ordinal));
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*)::int AS \"Value\" FROM pg_extension WHERE extname = 'btree_gist'").SingleAsync());
    }

    [Fact]
    public async Task RetiredPrototypeHasNoTablesOrGlobalUserRole()
    {
        await using var db = Fixture.CreateContext();
        var oldTables = await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM information_schema.tables
            WHERE table_schema = 'public' AND table_name IN
              ('Agendamentos', 'Clientes', 'Prestadores', 'Servicos', 'ServicoDisponibilidades')
            """).SingleAsync();
        var oldColumns = await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'AspNetUsers'
              AND column_name IN ('Papel', 'PrestadorId')
            """).SingleAsync();
        Assert.Equal(0, oldTables);
        Assert.Equal(0, oldColumns);
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM information_schema.tables
            WHERE table_schema = 'public' AND table_name = 'AspNetUsers'
            """).SingleAsync());
    }
}

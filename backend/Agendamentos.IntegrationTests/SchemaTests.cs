using Microsoft.EntityFrameworkCore;

namespace Agendamentos.IntegrationTests;

public sealed class SchemaTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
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

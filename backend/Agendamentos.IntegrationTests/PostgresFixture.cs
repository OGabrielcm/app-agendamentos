using Agendamentos.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Agendamentos.IntegrationTests;

public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18.6")
        .WithDatabase("agendamentos_tests")
        .WithUsername("agendamentos")
        .WithPassword(Guid.NewGuid().ToString("N"))
        .Build();

    public string ConnectionString => _container.GetConnectionString();
    public AppDbContext CreateContext() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseNpgsql(ConnectionString).Options);

    public Task InitializeAsync() => InitializeAsync(null);

    public async Task InitializeAsync(string? migration)
    {
        await _container.StartAsync();
        await using var db = CreateContext();
        await db.GetService<IMigrator>().MigrateAsync(migration);
    }

    public async Task ResetAsync()
    {
        // Somente o banco efêmero pertencente a este fixture; nunca o banco de desenvolvimento.
        await using var db = CreateContext();
        await db.Database.ExecuteSqlRawAsync("""TRUNCATE "OperationStates", "AuditEvents", "AspNetUsers", "AspNetRoles", "Empresas" CASCADE""");
    }

    public async Task DisposeAsync() => await _container.DisposeAsync();

    public async Task<string> CreateEmptyDatabaseAsync()
    {
        var database = "empty_" + Guid.NewGuid().ToString("N");
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"CREATE DATABASE {database}", connection);
        await command.ExecuteNonQueryAsync();
        return new NpgsqlConnectionStringBuilder(ConnectionString) { Database = database }.ConnectionString;
    }

}

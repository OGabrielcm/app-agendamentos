using Agendamentos.Api.Data;
using Agendamentos.Api.Entities;
using Microsoft.EntityFrameworkCore;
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

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await using var db = CreateContext();
        await db.Database.MigrateAsync();
    }

    public async Task ResetAsync()
    {
        // Somente o banco efêmero pertencente a este fixture; nunca o banco de desenvolvimento.
        await using var db = CreateContext();
        await db.Database.ExecuteSqlRawAsync("""TRUNCATE "OperationStates", "AuditEvents", "Agendamentos", "ServicoDisponibilidades", "AspNetUsers", "AspNetRoles", "Clientes", "Prestadores", "Servicos" CASCADE""");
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

    public async Task<(Cliente Cliente, Servico Servico, Prestador Prestador)> SeedAsync()
    {
        await using var db = CreateContext();
        var cliente = new Cliente { Nome = "Cliente de teste", Telefone = "000000000" };
        var servico = new Servico { Nome = "Serviço de teste", DuracaoMinutos = 30 };
        var prestador = new Prestador { Nome = "Prestador de teste" };
        db.AddRange(cliente, servico, prestador);
        await db.SaveChangesAsync();
        return (cliente, servico, prestador);
    }
}

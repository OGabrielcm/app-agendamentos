using Agendamentos.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using NpgsqlTypes;

namespace Agendamentos.IntegrationTests;

public sealed class ExclusionTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    [Theory]
    [InlineData(false, "Agendado")]
    [InlineData(true, "Agendado")]
    [InlineData(false, "Concluido")]
    [InlineData(true, "Concluido")]
    public async Task DirectSqlRejectsOverlappingRanges(bool hasProvider, string status)
    {
        var (customer, service, provider) = await Fixture.SeedAsync();
        var (_, anotherService, _) = await Fixture.SeedAsync();
        var owner = hasProvider ? provider.Id : (Guid?)null;
        await Insert(customer.Id, service.Id, owner, new(8, 20), new(8, 40), status);
        var error = await Assert.ThrowsAsync<PostgresException>(() => Insert(customer.Id, anotherService.Id, owner, new(8, 30), new(9, 0)));
        Assert.Equal(PostgresErrorCodes.ExclusionViolation, error.SqlState);
        Assert.Equal(hasProvider ? "excl_overlap_por_prestador" : "excl_overlap_global", error.ConstraintName);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AdjacentRangesAreAllowedAndCancellationReleasesRange(bool hasProvider)
    {
        var (customer, service, provider) = await Fixture.SeedAsync();
        var owner = hasProvider ? provider.Id : (Guid?)null;
        var first = await Insert(customer.Id, service.Id, owner, new(8, 0), new(8, 30));
        await Insert(customer.Id, service.Id, owner, new(8, 30), new(9, 0));
        await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync();
        await using var cancel = new NpgsqlCommand("""UPDATE "Agendamentos" SET "Status" = 'Cancelado' WHERE "Id" = @id""", connection);
        cancel.Parameters.AddWithValue("id", first);
        await cancel.ExecuteNonQueryAsync();
        await Insert(customer.Id, service.Id, owner, new(8, 0), new(8, 30));
        await using var db = Fixture.CreateContext();
        Assert.Equal(2, await db.Agendamentos.CountAsync(x => x.Status != StatusAgendamento.Cancelado));
    }
    [Fact]
    public async Task DifferentProvidersAndGlobalGroupAreIndependent()
    {
        var (customer, service, first) = await Fixture.SeedAsync();
        var (_, _, second) = await Fixture.SeedAsync();
        await Insert(customer.Id, service.Id, first.Id, new(8, 0), new(8, 30));
        await Insert(customer.Id, service.Id, second.Id, new(8, 0), new(8, 30));
        await Insert(customer.Id, service.Id, null, new(8, 0), new(8, 30));
        await using var db = Fixture.CreateContext();
        Assert.Equal(3, await db.Agendamentos.CountAsync());
    }
    [Fact]
    public async Task NewMigrationCanRollBackAndReapplyWithoutModelDrift()
    {
        await using var db = Fixture.CreateContext();
        var previous = db.Database.GetMigrations().Single(x => x.EndsWith("UniqueUserEmail", StringComparison.Ordinal));
        await db.GetService<IMigrator>().MigrateAsync(previous);
        Assert.Single(await db.Database.GetPendingMigrationsAsync());
        await db.Database.MigrateAsync();
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        var (customer, service, _) = await Fixture.SeedAsync();
        await Insert(customer.Id, service.Id, null, new(8, 0), new(8, 30));
        Assert.Equal("23P01", (await Assert.ThrowsAsync<PostgresException>(() => Insert(customer.Id, service.Id, null, new(8, 0), new(8, 30)))).SqlState);
    }
    private async Task<Guid> Insert(Guid customer, Guid service, Guid? provider, TimeOnly start, TimeOnly end, string status = "Agendado")
    {
        var id = Guid.NewGuid();
        await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            INSERT INTO "Agendamentos" ("Id", "ClienteId", "ServicoId", "PrestadorId", "Data", "HoraInicio", "HoraFim", "Status")
            VALUES (@id, @customer, @service, @provider, @date, @start, @end, @status)
            """, connection);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("customer", customer);
        command.Parameters.AddWithValue("service", service);
        command.Parameters.AddWithValue("provider", NpgsqlDbType.Uuid, (object?)provider ?? DBNull.Value);
        command.Parameters.AddWithValue("date", new DateOnly(2030, 1, 7));
        command.Parameters.AddWithValue("start", start);
        command.Parameters.AddWithValue("end", end);
        command.Parameters.AddWithValue("status", status);
        await command.ExecuteNonQueryAsync();
        return id;
    }
}

using Agendamentos.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class SchemaTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task MigrationCanBeReappliedAndModelMatchesSnapshot()
    {
        await using var db = Fixture.CreateContext();
        await db.Database.MigrateAsync();
        var applied = (await db.Database.GetAppliedMigrationsAsync()).ToList();
        Assert.Contains(applied, x => x.EndsWith("InitialCreate", StringComparison.Ordinal));
        Assert.Contains(applied, x => x.EndsWith("UniqueUserEmail", StringComparison.Ordinal));
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*)::int AS \"Value\" FROM pg_extension WHERE extname = 'btree_gist'").SingleAsync());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1440)]
    public async Task RejectsInvalidDuration(int duration)
    {
        await using var db = Fixture.CreateContext();
        db.Servicos.Add(new Servico { Nome = "Inválido", DuracaoMinutos = duration });
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal("CK_Servico_Duracao", Assert.IsType<PostgresException>(error.InnerException).ConstraintName);
    }

    [Fact]
    public async Task RejectsNegativePrice()
    {
        await using var db = Fixture.CreateContext();
        db.Servicos.Add(new Servico { Nome = "Inválido", DuracaoMinutos = 30, Preco = -1 });
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal("CK_Servico_Preco", Assert.IsType<PostgresException>(error.InnerException).ConstraintName);
    }

    [Fact]
    public async Task PreservesFalseActiveAndNullablePrice()
    {
        await using var db = Fixture.CreateContext();
        var servico = new Servico { Nome = "Inativo", DuracaoMinutos = 30, Ativo = false };
        db.Servicos.Add(servico);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var saved = await db.Servicos.SingleAsync(x => x.Id == servico.Id);
        Assert.False(saved.Ativo);
        Assert.Null(saved.Preco);
    }

    [Fact]
    public async Task EnforcesSingleWindowPerServiceAndDay()
    {
        var (_, servico, _) = await Fixture.SeedAsync();
        await using var db = Fixture.CreateContext();
        for (var i = 0; i < 2; i++)
            db.ServicoDisponibilidades.Add(new ServicoDisponibilidade
            {
                ServicoId = servico.Id,
                DiaSemana = DiaSemana.Segunda,
                HorarioAbertura = new(8, 0),
                HorarioFechamento = new(17, 0)
            });
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }

    [Fact]
    public async Task RejectsReversedWindow()
    {
        var (_, servico, _) = await Fixture.SeedAsync();
        await using var db = Fixture.CreateContext();
        db.ServicoDisponibilidades.Add(new ServicoDisponibilidade
        {
            ServicoId = servico.Id,
            DiaSemana = DiaSemana.Segunda,
            HorarioAbertura = new(17, 0),
            HorarioFechamento = new(8, 0)
        });
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal("CK_Disponibilidade_Janela", Assert.IsType<PostgresException>(error.InnerException).ConstraintName);
    }

    [Theory]
    [InlineData(StatusAgendamento.Agendado)]
    [InlineData(StatusAgendamento.Cancelado)]
    [InlineData(StatusAgendamento.Concluido)]
    public async Task PreservesHistoryWhenDeletingReferencedClient(StatusAgendamento status)
    {
        var (cliente, servico, _) = await Fixture.SeedAsync();
        await using var db = Fixture.CreateContext();
        var reserva = Appointment(cliente.Id, servico.Id);
        reserva.Status = status;
        db.Agendamentos.Add(reserva);
        await db.SaveChangesAsync();
        // Simula outra requisição e exercita a FK no PostgreSQL, não o rastreador do EF.
        db.ChangeTracker.Clear();
        db.Clientes.Remove(cliente);
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var postgres = Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal(PostgresErrorCodes.RestrictViolation, postgres.SqlState);
        Assert.Equal("FK_Agendamentos_Clientes_ClienteId", postgres.ConstraintName);
        await using var verification = Fixture.CreateContext();
        Assert.True(await verification.Agendamentos.AnyAsync(x => x.Id == reserva.Id));
        Assert.Equal(status.ToString(), await verification.Database.SqlQuery<string>(
            $"SELECT \"Status\" AS \"Value\" FROM \"Agendamentos\" WHERE \"Id\" = {reserva.Id}").SingleAsync());
    }

    [Theory]
    [InlineData(0, "CK_Agendamento_Intervalo")]
    [InlineData(1, "CK_Agendamento_Minutos")]
    [InlineData(2, "CK_Agendamento_Status")]
    public async Task RejectsInvalidAppointmentShape(int scenario, string constraint)
    {
        var (cliente, servico, _) = await Fixture.SeedAsync();
        await using var db = Fixture.CreateContext();
        var reserva = Appointment(cliente.Id, servico.Id);
        if (scenario == 0) reserva.HoraFim = reserva.HoraInicio;
        if (scenario == 1) reserva.HoraInicio = new TimeOnly(8, 0, 1);
        if (scenario == 2) reserva.Status = (StatusAgendamento)999;
        db.Agendamentos.Add(reserva);
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(constraint, Assert.IsType<PostgresException>(error.InnerException).ConstraintName);
    }

    [Fact]
    public async Task RejectsProviderUserWithoutProviderLink()
    {
        await using var db = Fixture.CreateContext();
        db.Users.Add(new Usuario { Id = Guid.NewGuid(), Nome = "Inválido", Papel = PapelUsuario.Prestador });
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal("CK_Usuario_PapelVinculo", Assert.IsType<PostgresException>(error.InnerException).ConstraintName);
    }

    private static Agendamento Appointment(Guid clienteId, Guid servicoId) => new()
    {
        ClienteId = clienteId,
        ServicoId = servicoId,
        Data = new DateOnly(2030, 1, 7),
        HoraInicio = new(8, 0),
        HoraFim = new(8, 30)
    };
}

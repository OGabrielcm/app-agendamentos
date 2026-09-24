using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Data;
using Agendamentos.Api.Models;
using Agendamentos.Api.Repositories;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Agendamentos.IntegrationTests;

public sealed class BookingRaceTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private TestApi Api(IInterceptor interceptor, SafeApiErrorDiagnostics? diagnostics = null) => new(Fixture.ConnectionString, services =>
    {
        services.RemoveAll<IDbContextFactory<AppDbContext>>();
        services.AddSingleton<IDbContextFactory<AppDbContext>>(new PooledDbContextFactory<AppDbContext>(
            new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Fixture.ConnectionString).AddInterceptors(interceptor).Options));
        diagnostics?.Register(services);
    });
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConcurrentHttpCreationAcceptsExactlyOne(bool provider)
    {
        var data = await BookingSetup.Create(Fixture, provider);
        var gate = new TwoReaders(db => AddedBooking(db));
        var diagnostics = new SafeApiErrorDiagnostics();
        await using var api = Api(gate, diagnostics);
        using var client = await api.AttendantAsync();
        var responses = await Task.WhenAll(client.PostAsJsonAsync("/api/agendamentos", data.Input()), client.PostAsJsonAsync("/api/agendamentos", data.Input()));
        var outcomes = await Task.WhenAll(responses.Select(async response =>
            $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}"));
        var details = $"Prepared={gate.Prepared} | " + string.Join(" | ", outcomes) +
            " | diagnostics: " + diagnostics.Codes;
        Assert.True(gate.Prepared == 2, details);
        Assert.True(responses.Count(x => x.StatusCode == HttpStatusCode.Created) == 1, details);
        Assert.True(responses.Count(x => x.StatusCode == HttpStatusCode.Conflict) == 1, details);
        var rejected = Assert.Single(responses, x => x.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal("HORARIO_INDISPONIVEL", (await rejected.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());
        await using var db = Fixture.CreateContext();
        Assert.Single(await db.Agendamentos.Where(x => x.Status != StatusAgendamento.Cancelado).ToListAsync());
    }
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task CreationVersusWindowChangePreservesConsistency(bool configurationFirst, bool disable)
    {
        var data = await BookingSetup.Create(Fixture);
        var gate = new PauseFirst(db => configurationFirst ? AddedBooking(db) : db.ChangeTracker.Entries<ServicoDisponibilidade>().Any(x => x.State == EntityState.Modified));
        await using var api = Api(gate);
        using var client = await api.AttendantAsync();
        Task<HttpResponseMessage> Change() => client.PutAsJsonAsync($"/api/servicos/{data.Service.Id}/disponibilidades/{(DiaSemana)data.Date.DayOfWeek}",
            new { horarioAbertura = "09:00", horarioFechamento = "10:00", ativo = !disable });
        Task<HttpResponseMessage> Create() => client.PostAsJsonAsync("/api/agendamentos", data.Input());
        var paused = configurationFirst ? Create() : Change();
        HttpResponseMessage second;
        try { await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(45)); second = await (configurationFirst ? Change() : Create()); }
        finally { gate.Release.TrySetResult(); }
        var first = await paused;
        var creation = configurationFirst ? first : second;
        var config = configurationFirst ? second : first;
        Assert.Equal(HttpStatusCode.OK, config.StatusCode);
        await using var db = Fixture.CreateContext();
        var bookings = await db.Agendamentos.ToListAsync();
        if (configurationFirst)
        {
            Assert.Equal(HttpStatusCode.BadRequest, creation.StatusCode);
            Assert.Empty(bookings);
        }
        else
        {
            Assert.Equal(HttpStatusCode.Created, creation.StatusCode);
            Assert.Equal(StatusAgendamento.Cancelado, Assert.Single(bookings).Status);
            Assert.Single((await config.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("agendamentosCancelados").EnumerateArray());
        }
    }
    [Theory]
    [InlineData("duration", true)]
    [InlineData("duration", false)]
    [InlineData("requires", true)]
    [InlineData("requires", false)]
    [InlineData("client-inactive", true)]
    [InlineData("client-inactive", false)]
    [InlineData("service-inactive", true)]
    [InlineData("service-inactive", false)]
    [InlineData("provider-inactive", true)]
    [InlineData("provider-inactive", false)]
    [InlineData("client-delete", true)]
    [InlineData("client-delete", false)]
    [InlineData("service-delete", true)]
    [InlineData("service-delete", false)]
    [InlineData("provider-delete", true)]
    [InlineData("provider-delete", false)]
    public async Task CreationVersusCatalogMutationPreservesInvariants(string mode, bool configurationFirst)
    {
        var data = await BookingSetup.Create(Fixture, true);
        var gate = new PauseFirst(db => configurationFirst ? AddedBooking(db) : db.ChangeTracker.Entries()
            .Any(x => x.Entity is ICadastro && x.State is EntityState.Modified or EntityState.Deleted));
        await using var api = Api(gate);
        using var client = await api.AttendantAsync();
        Task<HttpResponseMessage> Create() => client.PostAsJsonAsync("/api/agendamentos", data.Input("08:30"));
        Task<HttpResponseMessage> Change() => mode switch
        {
            "duration" or "requires" or "service-inactive" => client.PutAsJsonAsync($"/api/servicos/{data.Service.Id}",
                new { nome = data.Service.Nome, duracaoMinutos = mode == "duration" ? 60 : 30, requerPrestador = mode != "requires", ativo = mode != "service-inactive" }),
            "client-inactive" => client.PutAsJsonAsync($"/api/clientes/{data.Customer.Id}", new { nome = data.Customer.Nome, telefone = data.Customer.Telefone, ativo = false }),
            "provider-inactive" => client.PutAsJsonAsync($"/api/prestadores/{data.Provider.Id}", new { nome = data.Provider.Nome, ativo = false }),
            "client-delete" => client.DeleteAsync($"/api/clientes/{data.Customer.Id}"),
            "service-delete" => client.DeleteAsync($"/api/servicos/{data.Service.Id}"),
            "provider-delete" => client.DeleteAsync($"/api/prestadores/{data.Provider.Id}"),
            _ => throw new InvalidOperationException()
        };
        var paused = configurationFirst ? Create() : Change();
        HttpResponseMessage second;
        try { await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(45)); second = await (configurationFirst ? Change() : Create()); }
        finally { gate.Release.TrySetResult(); }
        var first = await paused;
        var creation = configurationFirst ? first : second;
        var config = configurationFirst ? second : first;
        await using var db = Fixture.CreateContext();
        if (configurationFirst)
        {
            Assert.True(config.IsSuccessStatusCode, "A mudança anterior à reserva deve ser aceita.");
            Assert.Contains(creation.StatusCode, new[] { HttpStatusCode.BadRequest, HttpStatusCode.NotFound, HttpStatusCode.Conflict });
            Assert.Empty(await db.Agendamentos.ToListAsync());
        }
        else
        {
            Assert.Equal(HttpStatusCode.Created, creation.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, config.StatusCode);
            Assert.Equal(StatusAgendamento.Agendado, Assert.Single(await db.Agendamentos.ToListAsync()).Status);
            Assert.True((await db.Clientes.FindAsync(data.Customer.Id))!.Ativo);
            Assert.True((await db.Prestadores.FindAsync(data.Provider.Id))!.Ativo);
            var service = (await db.Servicos.FindAsync(data.Service.Id))!;
            Assert.True(service.Ativo); Assert.True(service.RequerPrestador); Assert.Equal(30, service.DuracaoMinutos);
        }
    }
    [Fact]
    public async Task TwoReschedulesCreateOnlyOneReplacement()
    {
        var data = await BookingSetup.Create(Fixture);
        var gate = new TwoReaders(db => db.ChangeTracker.Entries<Agendamento>().Any(x => x.State == EntityState.Modified));
        await using var api = Api(gate);
        using var client = await api.AttendantAsync();
        var original = await (await client.PostAsJsonAsync("/api/agendamentos", data.Input())).Content.ReadFromJsonAsync<JsonElement>();
        var id = original.GetProperty("id").GetGuid();
        var route = $"/api/agendamentos/{id}/reagendar";
        var responses = await Task.WhenAll(client.PutAsJsonAsync(route, new { data = data.Date, horaInicio = "08:30" }),
            client.PutAsJsonAsync(route, new { data = data.Date, horaInicio = "09:00" }));
        Assert.Equal(2, gate.Prepared);
        Assert.Single(responses, x => x.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, x => x.StatusCode == HttpStatusCode.Conflict);
        await using var db = Fixture.CreateContext();
        Assert.Equal(2, await db.Agendamentos.CountAsync());
        Assert.Single(await db.Agendamentos.Where(x => x.Status == StatusAgendamento.Agendado).ToListAsync());
    }
    [Fact]
    public async Task CancelVersusCompleteHasOneValidTransition()
    {
        var data = await BookingSetup.Create(Fixture);
        var booking = new Agendamento { ClienteId = data.Customer.Id, ServicoId = data.Service.Id, Data = new(2020, 1, 1), HoraInicio = new(8, 0), HoraFim = new(8, 30) };
        await using (var db = Fixture.CreateContext()) { db.Add(booking); await db.SaveChangesAsync(); }
        var gate = new TwoReaders(db => db.ChangeTracker.Entries<Agendamento>().Any(x => x.State == EntityState.Modified));
        await using var api = Api(gate);
        using var client = await api.AttendantAsync();
        var responses = await Task.WhenAll(client.PutAsync($"/api/agendamentos/{booking.Id}/cancelar", null), client.PutAsync($"/api/agendamentos/{booking.Id}/concluir", null));
        Assert.Equal(2, gate.Prepared);
        Assert.Single(responses, x => x.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, x => x.StatusCode == HttpStatusCode.Conflict);
        await using var verification = Fixture.CreateContext();
        Assert.Contains((await verification.Agendamentos.FindAsync(booking.Id))!.Status, new[] { StatusAgendamento.Cancelado, StatusAgendamento.Concluido });
    }
    [Fact]
    public async Task FailureAfterRescheduleFlushRestoresOriginal()
    {
        var data = await BookingSetup.Create(Fixture);
        await using var api = Api(new FailAfterCancellationFlush());
        using var client = await api.AttendantAsync();
        var original = await (await client.PostAsJsonAsync("/api/agendamentos", data.Input())).Content.ReadFromJsonAsync<JsonElement>();
        var id = original.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/api/agendamentos/{id}/reagendar", new { data = data.Date, horaInicio = "08:30" })).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.Equal(StatusAgendamento.Agendado, Assert.Single(await db.Agendamentos.ToListAsync()).Status);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PersistenceTranslatesExclusionWithoutPrecheck(bool provider)
    {
        var data = await BookingSetup.Create(Fixture, provider);
        var unit = new UnitOfWork(new PooledDbContextFactory<AppDbContext>(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Fixture.ConnectionString).Options));
        var error = await Assert.ThrowsAsync<BusinessException>(() => unit.WriteAsync((r, ct) =>
        {
            for (var i = 0; i < 2; i++) r.Add(new Agendamento
            {
                ClienteId = data.Customer.Id,
                ServicoId = data.Service.Id,
                PrestadorId = provider ? data.Provider.Id : null,
                Data = data.Date,
                HoraInicio = new(8, 0),
                HoraFim = new(8, 30)
            });
            return Task.FromResult(true);
        }, default));
        Assert.Equal("HORARIO_INDISPONIVEL", error.Code);
        await using var db = Fixture.CreateContext();
        Assert.Empty(await db.Agendamentos.ToListAsync());
    }
    private static bool AddedBooking(DbContext db) => db.ChangeTracker.Entries<Agendamento>().Any(x => x.State == EntityState.Added);
    private sealed class TwoReaders(Func<DbContext, bool> matches) : SaveChangesInterceptor
    {
        private int _arrivals;
        private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int Prepared => Math.Min(_arrivals, 2);
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
        {
            if (matches(eventData.Context!))
            {
                var order = Interlocked.Increment(ref _arrivals);
                if (order == 2) _ready.TrySetResult();
                if (order <= 2) await _ready.Task.WaitAsync(TimeSpan.FromSeconds(45), ct);
            }
            return result;
        }
    }
    private sealed class PauseFirst(Func<DbContext, bool> matches) : SaveChangesInterceptor
    {
        private int _arrivals;
        public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
        {
            if (matches(eventData.Context!) && Interlocked.Increment(ref _arrivals) == 1)
            {
                Reached.TrySetResult();
                await Release.Task.WaitAsync(TimeSpan.FromSeconds(45), ct);
            }
            return result;
        }
    }
    private sealed class FailAfterCancellationFlush : SaveChangesInterceptor
    {
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<Agendamento>().Any(x => x.Entity.Status == StatusAgendamento.Cancelado))
                throw BusinessException.Invalid();
            return ValueTask.FromResult(result);
        }
    }
}

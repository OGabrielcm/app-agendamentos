using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Configuration;
using Agendamentos.Api.DTOs;
using Agendamentos.Api.Entities;
using Agendamentos.Api.Repositories;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Options;

namespace Agendamentos.IntegrationTests;

public sealed class BookingTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task HttpFlowCreatesRejectsConflictCancelsAndReleasesSlot()
    {
        var data = await BookingSetup.Create(Fixture);
        await using var api = new TestApi(Fixture.ConnectionString);
        using var client = await api.AttendantAsync();
        var before = await client.GetFromJsonAsync<JsonElement>(data.Hours);
        Assert.Equal(4, before.GetProperty("horarios").GetArrayLength());
        var created = await client.PostAsJsonAsync("/api/agendamentos", data.Input());
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.False(created.Headers.Location!.IsAbsoluteUri);
        var dto = await client.GetFromJsonAsync<JsonElement>(created.Headers.Location);
        Assert.Equal("08:30", dto.GetProperty("horaFim").GetString());
        var id = dto.GetProperty("id").GetGuid();
        var conflict = await client.PostAsJsonAsync("/api/agendamentos", data.Input());
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal("HORARIO_INDISPONIVEL", (await conflict.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());
        Assert.Equal(3, (await client.GetFromJsonAsync<JsonElement>(data.Hours)).GetProperty("horarios").GetArrayLength());
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsync($"/api/agendamentos/{id}/cancelar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsync($"/api/agendamentos/{id}/cancelar", null)).StatusCode);
        Assert.Equal(4, (await client.GetFromJsonAsync<JsonElement>(data.Hours)).GetProperty("horarios").GetArrayLength());
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsync($"/api/agendamentos/{id}/concluir", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"/api/agendamentos/{id}/reagendar", new { data = data.Date, horaInicio = "08:30" })).StatusCode);
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DifferentServicesShareTheRelevantAgenda(bool requiresProvider)
    {
        var first = await BookingSetup.Create(Fixture, requiresProvider, 20);
        var second = await BookingSetup.Create(Fixture, requiresProvider);
        await using var api = new TestApi(Fixture.ConnectionString);
        using var client = await api.AttendantAsync();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/agendamentos", first.Input("08:20"))).StatusCode);
        var secondBody = new
        {
            clienteId = second.Customer.Id,
            servicoId = second.Service.Id,
            data = second.Date,
            prestadorId = requiresProvider ? first.Provider.Id : (Guid?)null,
            horaInicio = "08:30"
        };
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/agendamentos", secondBody)).StatusCode);
        var url = second.Hours.Replace(second.Provider.Id.ToString(), first.Provider.Id.ToString());
        var hours = await client.GetFromJsonAsync<JsonElement>(url);
        Assert.DoesNotContain(hours.GetProperty("horarios").EnumerateArray(), x => x.GetProperty("horaInicio").GetString() == "08:30");
    }
    [Fact]
    public async Task DifferentProvidersAndUnassignedServicesCanCoincide()
    {
        var first = await BookingSetup.Create(Fixture, true);
        var second = await BookingSetup.Create(Fixture, true);
        var global = await BookingSetup.Create(Fixture);
        await using var api = new TestApi(Fixture.ConnectionString);
        using var client = await api.AttendantAsync();
        foreach (var data in new[] { first, second, global })
            Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/agendamentos", data.Input())).StatusCode);
    }
    [Fact]
    public async Task ProviderIsRequiredExactlyWhenConfigured()
    {
        var data = await BookingSetup.Create(Fixture, true);
        await using var api = new TestApi(Fixture.ConnectionString);
        using var client = await api.AttendantAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/agendamentos", new { clienteId = data.Customer.Id, servicoId = data.Service.Id, data = data.Date, horaInicio = "08:00" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(data.Hours.Split('&')[0])).StatusCode);
        var global = await BookingSetup.Create(Fixture);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/agendamentos", global.Input(provider: data.Provider.Id))).StatusCode);
    }
    [Theory]
    [InlineData("cliente")]
    [InlineData("servico")]
    [InlineData("prestador")]
    public async Task RejectsInactiveReferences(string resource)
    {
        var data = await BookingSetup.Create(Fixture, true);
        await using (var db = Fixture.CreateContext())
        {
            if (resource == "cliente") (await db.Clientes.FindAsync(data.Customer.Id))!.Ativo = false;
            if (resource == "servico") (await db.Servicos.FindAsync(data.Service.Id))!.Ativo = false;
            if (resource == "prestador") (await db.Prestadores.FindAsync(data.Provider.Id))!.Ativo = false;
            await db.SaveChangesAsync();
        }
        await using var api = new TestApi(Fixture.ConnectionString);
        using var client = await api.AttendantAsync();
        var response = await client.PostAsJsonAsync("/api/agendamentos", data.Input());
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("CADASTRO_INATIVO", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());
    }
    [Theory]
    [InlineData("07:30")]
    [InlineData("08:15")]
    [InlineData("09:45")]
    [InlineData("23:45")]
    [InlineData("08:00:01")]
    public async Task RejectsInvalidTimes(string start)
    {
        var data = await BookingSetup.Create(Fixture);
        await using var api = new TestApi(Fixture.ConnectionString);
        using var client = await api.AttendantAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/agendamentos", data.Input(start))).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.Empty(await db.Agendamentos.ToListAsync());
    }
    [Fact]
    public async Task PastMissingAndDisabledWindowsReturnNoSlotsAndCannotBeBooked()
    {
        var data = await BookingSetup.Create(Fixture);
        await using var api = new TestApi(Fixture.ConnectionString);
        using var client = await api.AttendantAsync();
        var past = data.Hours.Replace(data.Date.ToString("yyyy-MM-dd"), "2020-01-01");
        Assert.Empty((await client.GetFromJsonAsync<JsonElement>(past)).GetProperty("horarios").EnumerateArray());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/agendamentos", new { clienteId = data.Customer.Id, servicoId = data.Service.Id, data = "2020-01-01", horaInicio = "08:00" })).StatusCode);
        await client.PutAsJsonAsync($"/api/servicos/{data.Service.Id}/disponibilidades/{(DiaSemana)data.Date.DayOfWeek}", new { horarioAbertura = "08:00", horarioFechamento = "10:00", ativo = false });
        Assert.Empty((await client.GetFromJsonAsync<JsonElement>(data.Hours)).GetProperty("horarios").EnumerateArray());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/agendamentos", data.Input())).StatusCode);
        var nextDay = data.Hours.Replace(data.Date.ToString("yyyy-MM-dd"), data.Date.AddDays(1).ToString("yyyy-MM-dd"));
        Assert.Empty((await client.GetFromJsonAsync<JsonElement>(nextDay)).GetProperty("horarios").EnumerateArray());
    }
    [Fact]
    public async Task RescheduleCanReuseOriginalSlotButCannotExcludeItFromCreation()
    {
        var data = await BookingSetup.Create(Fixture);
        var other = await BookingSetup.Create(Fixture);
        await using var api = new TestApi(Fixture.ConnectionString);
        using var client = await api.AttendantAsync();
        var original = await (await client.PostAsJsonAsync("/api/agendamentos", data.Input())).Content.ReadFromJsonAsync<JsonElement>();
        var id = original.GetProperty("id").GetGuid();
        Assert.Equal(4, (await client.GetFromJsonAsync<JsonElement>(data.Hours + $"&reagendamentoDe={id}")).GetProperty("horarios").GetArrayLength());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(other.Hours + $"&reagendamentoDe={id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync($"/api/agendamentos?reagendamentoDe={id}", data.Input())).StatusCode);
        var response = await client.PutAsJsonAsync($"/api/agendamentos/{id}/reagendar", new { data = data.Date, horaInicio = "08:00" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var replacement = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("novoAgendamento");
        Assert.NotEqual(id, replacement.GetProperty("id").GetGuid());
        Assert.Equal(data.Customer.Id, replacement.GetProperty("clienteId").GetGuid());
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"/api/agendamentos/{id}/reagendar", new { data = data.Date, horaInicio = "09:00" })).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.Equal(2, await db.Agendamentos.CountAsync());
        Assert.Single(await db.Agendamentos.Where(x => x.Status == StatusAgendamento.Agendado).ToListAsync());
    }
    [Fact]
    public async Task FailedReschedulePreservesOriginal()
    {
        var data = await BookingSetup.Create(Fixture);
        await using var api = new TestApi(Fixture.ConnectionString);
        using var client = await api.AttendantAsync();
        var original = await (await client.PostAsJsonAsync("/api/agendamentos", data.Input())).Content.ReadFromJsonAsync<JsonElement>();
        var id = original.GetProperty("id").GetGuid();
        await client.PostAsJsonAsync("/api/agendamentos", data.Input("08:30"));
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"/api/agendamentos/{id}/reagendar", new { data = data.Date, horaInicio = "08:30" })).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.Equal(StatusAgendamento.Agendado, (await db.Agendamentos.FindAsync(id))!.Status);
    }
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public async Task CompletionRequiresStrictlyAfterEndAndIsTerminal(long ticksAfter)
    {
        var data = await BookingSetup.Create(Fixture);
        var end = data.Date.ToDateTime(new TimeOnly(8, 30), DateTimeKind.Utc);
        var booking = new Agendamento { ClienteId = data.Customer.Id, ServicoId = data.Service.Id, Data = data.Date, HoraInicio = new(8, 0), HoraFim = new(8, 30) };
        await using (var db = Fixture.CreateContext()) { db.Add(booking); await db.SaveChangesAsync(); }
        var unit = new UnitOfWork(new PooledDbContextFactory<Agendamentos.Api.Data.AppDbContext>(
            new DbContextOptionsBuilder<Agendamentos.Api.Data.AppDbContext>().UseNpgsql(Fixture.ConnectionString).Options));
        var clock = new AgendaClock(new FixedTime(new DateTimeOffset(end.AddTicks(ticksAfter))), Options.Create(new AgendaOptions { TimeZoneId = "Etc/UTC" }));
        var service = new BookingService(unit, clock);
        if (ticksAfter <= 0)
        {
            Assert.Equal("ATENDIMENTO_NAO_TERMINADO", (await Assert.ThrowsAsync<BusinessException>(() => service.CompleteAsync(booking.Id, default))).Code);
        }
        else
        {
            Assert.Equal(StatusAgendamento.Concluido, (await service.CompleteAsync(booking.Id, default)).Status);
            Assert.Equal(StatusAgendamento.Concluido, (await service.CompleteAsync(booking.Id, default)).Status);
            await Assert.ThrowsAsync<BusinessException>(() => service.CancelAsync(booking.Id, default));
            await Assert.ThrowsAsync<BusinessException>(() => service.RescheduleAsync(booking.Id, new(data.Date, new(9, 0), null), default));
        }
    }
    [Fact]
    public async Task ProviderCannotWriteBookingsOrReadArbitraryDetail()
    {
        var data = await BookingSetup.Create(Fixture, true);
        await using var api = new TestApi(Fixture.ConnectionString);
        var (_, email, password) = await api.AccountAsync(PapelUsuario.Prestador, data.Provider.Id);
        using var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/agendamentos", data.Input())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(data.Hours)).StatusCode);
        var id = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/agendamentos/{id}")).StatusCode);
        foreach (var action in new[] { "cancelar", "concluir", "reagendar" })
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"/api/agendamentos/{id}/{action}", new { data = data.Date, horaInicio = "09:00" })).StatusCode);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WindowChangePreservesOngoingAndRollsBackAsAWhole(bool failCommit)
    {
        var data = await BookingSetup.Create(Fixture);
        var ongoing = new Agendamento { ClienteId = data.Customer.Id, ServicoId = data.Service.Id, Data = data.Date, HoraInicio = new(8, 0), HoraFim = new(8, 30) };
        var future = new Agendamento { ClienteId = data.Customer.Id, ServicoId = data.Service.Id, Data = data.Date, HoraInicio = new(8, 30), HoraFim = new(9, 0) };
        await using (var db = Fixture.CreateContext()) { db.AddRange(ongoing, future); await db.SaveChangesAsync(); }
        var options = new DbContextOptionsBuilder<Agendamentos.Api.Data.AppDbContext>().UseNpgsql(Fixture.ConnectionString);
        if (failCommit) options.AddInterceptors(new RejectCommit());
        var unit = new UnitOfWork(new PooledDbContextFactory<Agendamentos.Api.Data.AppDbContext>(options.Options));
        var clock = new AgendaClock(new FixedTime(new DateTimeOffset(data.Date.ToDateTime(new TimeOnly(8, 15), DateTimeKind.Utc))),
            Options.Create(new AgendaOptions { TimeZoneId = "Etc/UTC" }));
        var service = new CatalogService(unit, clock);
        if (failCommit)
            Assert.Equal("CONCORRENCIA_REPETIR", (await Assert.ThrowsAsync<BusinessException>(() => service.SaveWindowAsync(data.Service.Id,
                (DiaSemana)data.Date.DayOfWeek, new(new(8, 0), new(10, 0), false), default))).Code);
        else
        {
            var result = await service.SaveWindowAsync(data.Service.Id, (DiaSemana)data.Date.DayOfWeek, new(new(8, 0), new(10, 0), false), default);
            Assert.Equal(future.Id, Assert.Single(result.AgendamentosCancelados).Id);
        }
        await using var verification = Fixture.CreateContext();
        Assert.Equal(StatusAgendamento.Agendado, (await verification.Agendamentos.FindAsync(ongoing.Id))!.Status);
        Assert.Equal(failCommit ? StatusAgendamento.Agendado : StatusAgendamento.Cancelado, (await verification.Agendamentos.FindAsync(future.Id))!.Status);
        Assert.Equal(failCommit, (await verification.ServicoDisponibilidades.SingleAsync(x => x.ServicoId == data.Service.Id)).Ativo);
    }
    private sealed class RejectCommit : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction, TransactionEventData eventData,
            InterceptionResult result, CancellationToken cancellationToken = default) =>
            throw new PostgresException("Falha controlada", "ERROR", "ERROR", PostgresErrorCodes.SerializationFailure);
    }

    private sealed class FixedTime(DateTimeOffset value) : TimeProvider { public override DateTimeOffset GetUtcNow() => value; }
}

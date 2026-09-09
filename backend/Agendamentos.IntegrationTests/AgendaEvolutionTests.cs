using System.Text.Json;
using System.Text.Json.Serialization;
using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.DTOs;
using Agendamentos.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.IntegrationTests;

public sealed class AgendaEvolutionTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task WeeklyAgendaMatchesDailyResultsWithinInclusiveBounds()
    {
        var data = await BookingSetup.Create(Fixture, true);
        await using var db = Fixture.CreateContext();
        for (var i = 0; i < 8; i++) db.Agendamentos.Add(Booking(data, data.Date.AddDays(i)));
        await db.SaveChangesAsync();
        await using var api = new TestApi(Fixture.ConnectionString);
        using var client = await api.AttendantAsync();
        var week = await Read<AgendaPeriodoDto>(client, $"/api/agendamentos/periodo?inicio={data.Date:yyyy-MM-dd}&fim={data.Date.AddDays(6):yyyy-MM-dd}");
        Assert.Equal(7, week!.Agendamentos.Count);
        Assert.Equal(week.Agendamentos.OrderBy(x => x.Data).Select(x => x.Id), week.Agendamentos.Select(x => x.Id));
        Assert.Equal("Etc/UTC", week.FusoHorario);
        foreach (var day in week.Agendamentos)
        {
            var daily = await Read<AgendaDto>(client, $"/api/agendamentos?data={day.Data:yyyy-MM-dd}");
            Assert.Equal(day.Id, Assert.Single(daily!.Agendamentos).Id);
        }
    }
    [Theory]
    [InlineData(-1)]
    [InlineData(7)]
    public async Task ReversedOrOverlongPeriodIsRejected(int endOffset)
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var client = await api.AttendantAsync();
        var start = new DateOnly(2026, 9, 10);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"/api/agendamentos/periodo?inicio={start:yyyy-MM-dd}&fim={start.AddDays(endOffset):yyyy-MM-dd}")).StatusCode);
    }
    [Fact]
    public async Task ProviderCannotReadOtherProfessionalInWeekOrCustomerHistory()
    {
        var own = await BookingSetup.Create(Fixture, true);
        var other = await BookingSetup.Create(Fixture, true);
        await using var db = Fixture.CreateContext();
        db.Agendamentos.AddRange(Booking(own, own.Date), Booking(other, own.Date));
        await db.SaveChangesAsync();
        await using var api = new TestApi(Fixture.ConnectionString);
        var (_, email, password) = await api.AccountAsync(PapelUsuario.Prestador, own.Provider.Id);
        using var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        var route = $"/api/agendamentos/periodo?inicio={own.Date:yyyy-MM-dd}&fim={own.Date.AddDays(6):yyyy-MM-dd}";
        var week = await Read<AgendaPeriodoDto>(client, route);
        Assert.Equal(own.Provider.Id, Assert.Single(week!.Agendamentos).PrestadorId);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(route + $"&prestadorId={other.Provider.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/clientes/{own.Customer.Id}/agendamentos")).StatusCode);
        using var staff = await api.AttendantAsync();
        Assert.Equal(2, (await Read<AgendaPeriodoDto>(staff, route))!.Agendamentos.Count);
    }
    [Fact]
    public async Task UpcomingAndHistoryPartitionRecordsWithoutChangingStatuses()
    {
        var data = await BookingSetup.Create(Fixture, true);
        var next = Booking(data, data.Date);
        var completed = Booking(data, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2), StatusAgendamento.Concluido);
        var cancelled = Booking(data, data.Date.AddDays(1), StatusAgendamento.Cancelado);
        await using var db = Fixture.CreateContext();
        db.Agendamentos.AddRange(next, completed, cancelled);
        await db.SaveChangesAsync();
        await using var api = new TestApi(Fixture.ConnectionString);
        using var client = await api.AttendantAsync();
        var upcoming = await Read<ClienteHistoricoDto>(client, $"/api/clientes/{data.Customer.Id}/agendamentos");
        var history = await Read<ClienteHistoricoDto>(client, $"/api/clientes/{data.Customer.Id}/agendamentos?proximos=false");
        Assert.Equal(next.Id, Assert.Single(upcoming!.Agendamentos).Id);
        Assert.Equal(2, history!.Total);
        Assert.Contains(history.Agendamentos, x => x.Id == completed.Id && x.Status == StatusAgendamento.Concluido);
        Assert.Contains(history.Agendamentos, x => x.Id == cancelled.Id && x.Status == StatusAgendamento.Cancelado);
        Assert.Equal(3, await db.Agendamentos.CountAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/clientes/{Guid.NewGuid()}/agendamentos")).StatusCode);
    }
    [Fact]
    public async Task InactiveCustomerHistoryIsPaginatedAndScopedToCustomer()
    {
        var data = await BookingSetup.Create(Fixture);
        var other = await BookingSetup.Create(Fixture);
        await using var db = Fixture.CreateContext();
        for (var i = 0; i < 26; i++) db.Agendamentos.Add(Booking(data, data.Date.AddDays(i), StatusAgendamento.Cancelado));
        db.Agendamentos.Add(Booking(other, other.Date, StatusAgendamento.Cancelado));
        await db.Clientes.Where(x => x.Id == data.Customer.Id).ExecuteUpdateAsync(set => set.SetProperty(x => x.Ativo, false));
        await db.SaveChangesAsync();
        await using var api = new TestApi(Fixture.ConnectionString);
        using var client = await api.AttendantAsync();
        var first = await Read<ClienteHistoricoDto>(client, $"/api/clientes/{data.Customer.Id}/agendamentos?proximos=false&pagina=1");
        var second = await Read<ClienteHistoricoDto>(client, $"/api/clientes/{data.Customer.Id}/agendamentos?proximos=false&pagina=2");
        Assert.Equal(26, first!.Total); Assert.Equal(25, first.Agendamentos.Count);
        Assert.Single(second!.Agendamentos);
        Assert.Equal(data.Date.AddDays(25), first.Agendamentos[0].Data);
        Assert.Equal(data.Date, second.Agendamentos[0].Data);
        Assert.Empty(first.Agendamentos.Select(x => x.Id).Intersect(second.Agendamentos.Select(x => x.Id)));
        Assert.All(first.Agendamentos.Concat(second.Agendamentos), x => Assert.Equal(data.Customer.Id, x.ClienteId));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"/api/clientes/{data.Customer.Id}/agendamentos?pagina=0")).StatusCode);
    }
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(allowIntegerValues: false) } };
    private static Task<T?> Read<T>(HttpClient client, string path) => client.GetFromJsonAsync<T>(path, Json);
    private static Agendamento Booking(BookingSetup data, DateOnly date, StatusAgendamento status = StatusAgendamento.Agendado) => new()
    {
        ClienteId = data.Customer.Id,
        ServicoId = data.Service.Id,
        PrestadorId = data.Service.RequerPrestador ? data.Provider.Id : null,
        Data = date,
        HoraInicio = new(8, 0),
        HoraFim = new(8, 30),
        Status = status
    };
}

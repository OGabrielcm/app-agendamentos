using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.IntegrationTests;

public sealed class AgendaAndWindowTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task ProviderReadsOnlyOwnAgendaAndCannotFilterAnotherProvider()
    {
        var (customer, service, first) = await Fixture.SeedAsync();
        var (_, _, second) = await Fixture.SeedAsync();
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(10);
        await using (var db = Fixture.CreateContext())
        {
            foreach (var provider in new[] { first, second })
                db.Agendamentos.Add(new() { ClienteId = customer.Id, ServicoId = service.Id, PrestadorId = provider.Id, Data = date, HoraInicio = new(8, 0), HoraFim = new(8, 30) });
            await db.SaveChangesAsync();
        }
        await using var api = new TestApi(Fixture.ConnectionString);
        var (_, email, password) = await api.AccountAsync(PapelUsuario.Prestador, first.Id);
        using var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        var json = await client.GetFromJsonAsync<JsonElement>($"/api/agendamentos?data={date:yyyy-MM-dd}");
        var item = Assert.Single(json.GetProperty("agendamentos").EnumerateArray());
        Assert.Equal(first.Id, item.GetProperty("prestadorId").GetGuid());
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/agendamentos?data={date:yyyy-MM-dd}&prestadorId={second.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/agendamentos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/servicos/{service.Id}/disponibilidades")).StatusCode);
    }
    [Fact]
    public async Task WindowReductionCancelsOnlyAffectedFutureAppointmentsAndReturnsContactList()
    {
        var (customer, service, _) = await Fixture.SeedAsync();
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(14);
        var day = (DiaSemana)date.DayOfWeek;
        var outside = new Agendamento { ClienteId = customer.Id, ServicoId = service.Id, Data = date, HoraInicio = new(16, 0), HoraFim = new(16, 30) };
        var inside = new Agendamento { ClienteId = customer.Id, ServicoId = service.Id, Data = date, HoraInicio = new(8, 0), HoraFim = new(8, 30) };
        var past = new Agendamento { ClienteId = customer.Id, ServicoId = service.Id, Data = date.AddDays(-28), HoraInicio = new(16, 0), HoraFim = new(16, 30) };
        await using (var db = Fixture.CreateContext())
        {
            db.AddRange(outside, inside, past);
            db.ServicoDisponibilidades.Add(new() { ServicoId = service.Id, DiaSemana = day, HorarioAbertura = new(8, 0), HorarioFechamento = new(17, 0) });
            await db.SaveChangesAsync();
        }
        await using var api = new TestApi(Fixture.ConnectionString);
        using var client = await api.AttendantAsync();
        var path = $"/api/servicos/{service.Id}/disponibilidades/{day}";
        var response = await client.PutAsJsonAsync(path, new { horarioAbertura = "08:00", horarioFechamento = "12:00", ativo = true });
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        var cancelled = Assert.Single(json.GetProperty("agendamentosCancelados").EnumerateArray());
        Assert.Equal(outside.Id, cancelled.GetProperty("id").GetGuid());
        Assert.Equal(customer.Telefone, cancelled.GetProperty("clienteTelefone").GetString());
        Assert.Equal("Cancelado", cancelled.GetProperty("status").GetString());
        await using var verify = Fixture.CreateContext();
        Assert.Equal(StatusAgendamento.Cancelado, (await verify.Agendamentos.FindAsync(outside.Id))!.Status);
        Assert.Equal(StatusAgendamento.Agendado, (await verify.Agendamentos.FindAsync(inside.Id))!.Status);
        Assert.Equal(StatusAgendamento.Agendado, (await verify.Agendamentos.FindAsync(past.Id))!.Status);
        Assert.Single(await verify.ServicoDisponibilidades.Where(x => x.ServicoId == service.Id).ToListAsync());
        var repeated = await client.PutAsJsonAsync(path, new { horarioAbertura = "08:00", horarioFechamento = "12:00", ativo = true });
        Assert.Empty((await repeated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("agendamentosCancelados").EnumerateArray());
        var disabled = await client.PutAsJsonAsync(path, new { horarioAbertura = "08:00", horarioFechamento = "12:00", ativo = false });
        Assert.Single((await disabled.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("agendamentosCancelados").EnumerateArray());
    }
    [Theory]
    [InlineData("Segunda", "17:00", "08:00")]
    [InlineData("Segunda", "08:00:01", "17:00")]
    [InlineData("8", "08:00", "17:00")]
    public async Task InvalidWindowDoesNotPersist(string day, string start, string end)
    {
        var (_, service, _) = await Fixture.SeedAsync();
        await using var api = new TestApi(Fixture.ConnectionString);
        using var client = await api.AttendantAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/api/servicos/{service.Id}/disponibilidades/{day}",
            new { horarioAbertura = start, horarioFechamento = end, ativo = true })).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.Empty(await db.ServicoDisponibilidades.Where(x => x.ServicoId == service.Id).ToListAsync());
    }
}

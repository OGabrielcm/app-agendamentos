using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Contexts;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.IntegrationTests;

public sealed class McpCreateBookingToolTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static readonly DateOnly Date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(8);

    private static async Task<JsonElement> CallAsync(HttpClient client, object arguments)
    {
        var response = await client.PostAsJsonAsync("/api/v2/mcp", new
        {
            jsonrpc = "2.0", id = 1, method = "tools/call", @params = new { name = "criar_atendimento", arguments }
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("result");
    }

    private static string Situation(JsonElement result) =>
        result.GetProperty("structuredContent").GetProperty("situacao").GetString()!;

    private static string Code(JsonElement result)
    {
        Assert.True(result.GetProperty("isError").GetBoolean());
        return result.GetProperty("structuredContent").GetProperty("codigo").GetString()!;
    }

    private static async Task<Guid> CustomerAsync(HttpClient owner, string name)
    {
        var response = await owner.PostAsJsonAsync("/api/v2/particular/clientes",
            new { name, email = $"{Guid.NewGuid():N}@mcp.test", mobile = Random.Shared.NextInt64(10000000000, 99999999999).ToString() });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ContextCustomerDto>())!.Id;
    }

    private static async Task ServiceAsync(HttpClient owner, string name)
    {
        (await owner.PostAsJsonAsync("/api/v2/particular/servicos", new { name, durationMinutes = 45, price = 60m }))
            .EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Preview_asks_for_missing_time_and_writes_only_after_confirmation()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await api.AttendantAsync();
        var customer = await CustomerAsync(owner, "Fábio Nunes");
        await ServiceAsync(owner, "Corte");

        var noTime = await CallAsync(owner, new { cliente = "fabio nunes", servico = "corte", data = Date.ToString("yyyy-MM-dd") });
        Assert.False(noTime.GetProperty("isError").GetBoolean());
        Assert.Equal("informar_horario", Situation(noTime));
        var noDate = await CallAsync(owner, new { cliente = "Fábio", servico = "Corte" });
        Assert.Equal("informar_data", Situation(noDate));

        var preview = await CallAsync(owner, new { cliente = "Fábio Nunes", servico = "Corte", data = Date.ToString("yyyy-MM-dd"), horario = "14:00" });
        Assert.Equal("aguardando_confirmacao", Situation(preview));
        var content = preview.GetProperty("structuredContent");
        Assert.Equal(customer, content.GetProperty("clienteId").GetGuid());
        Assert.Equal("14:45", content.GetProperty("termino").GetString());
        await using (var db = Fixture.CreateContext())
            Assert.Equal(0, await db.ContextBookings.CountAsync());

        var token = content.GetProperty("confirmacao").GetString()!;
        var created = await CallAsync(owner, new { confirmacao = token });
        Assert.Equal("criado", Situation(created));
        var bookingId = created.GetProperty("structuredContent").GetProperty("atendimentoId").GetGuid();
        await using (var db = Fixture.CreateContext())
        {
            var booking = await db.ContextBookings.SingleAsync();
            Assert.Equal(bookingId, booking.Id);
            Assert.Equal(customer, booking.CustomerId);
            Assert.Equal(Date, booking.Date);
            Assert.Equal(new TimeOnly(14, 0), booking.StartTime);
            Assert.Equal(ContextBookingStatus.Agendado, booking.Status);
            Assert.True(await db.AuditEvents.AnyAsync(x => x.ResourceId == bookingId && x.Action == "AgendamentoContextual.Criado"));
        }

        Assert.Equal("HORARIO_INDISPONIVEL", Code(await CallAsync(owner, new { confirmacao = token })));
        await using (var db = Fixture.CreateContext())
            Assert.Equal(1, await db.ContextBookings.CountAsync());
    }

    [Fact]
    public async Task Repeated_names_and_unknown_records_ask_instead_of_guessing()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await api.AttendantAsync();
        var first = await CustomerAsync(owner, "Ana Souza");
        var second = await CustomerAsync(owner, "ana  souza");
        await ServiceAsync(owner, "Corte");
        await ServiceAsync(owner, "Corte e barba");

        var ambiguous = await CallAsync(owner, new { cliente = "Ana Souza", servico = "Corte", data = Date.ToString("yyyy-MM-dd"), horario = "10:00" });
        Assert.False(ambiguous.GetProperty("isError").GetBoolean());
        Assert.Equal("escolher_cliente", Situation(ambiguous));
        var options = ambiguous.GetProperty("structuredContent").GetProperty("opcoes").EnumerateArray()
            .Select(x => x.GetProperty("id").GetGuid()).ToHashSet();
        Assert.Equal(new HashSet<Guid> { first, second }, options);

        var exactService = await CallAsync(owner, new { cliente_id = first.ToString(), servico = "corte", data = Date.ToString("yyyy-MM-dd"), horario = "10:00" });
        Assert.Equal("aguardando_confirmacao", Situation(exactService));
        var partialService = await CallAsync(owner, new { cliente_id = first.ToString(), servico = "cor", data = Date.ToString("yyyy-MM-dd"), horario = "10:00" });
        Assert.Equal("escolher_servico", Situation(partialService));

        Assert.Equal("CLIENTE_NAO_ENCONTRADO", Code(await CallAsync(owner,
            new { cliente = "Zuleica", servico = "Corte", data = Date.ToString("yyyy-MM-dd"), horario = "10:00" })));
        Assert.Equal("SERVICO_NAO_ENCONTRADO", Code(await CallAsync(owner,
            new { cliente_id = first.ToString(), servico = "Massagem", data = Date.ToString("yyyy-MM-dd"), horario = "10:00" })));
        Assert.Equal("DADOS_INVALIDOS", Code(await CallAsync(owner,
            new { cliente_id = first.ToString(), servico = "Corte", data = Date.ToString("yyyy-MM-dd"), horario = "10h" })));

        await using var db = Fixture.CreateContext();
        Assert.Equal(0, await db.ContextBookings.CountAsync());
    }

    [Fact]
    public async Task Confirmation_belongs_to_its_account_and_preview_reports_conflicts()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await api.AttendantAsync();
        using var stranger = await api.AttendantAsync();
        var customer = await CustomerAsync(owner, "Carla Dias");
        await ServiceAsync(owner, "Escova");
        await ServiceAsync(stranger, "Escova");

        Assert.Equal("CLIENTE_NAO_ENCONTRADO", Code(await CallAsync(stranger,
            new { cliente_id = customer.ToString(), servico = "Escova", data = Date.ToString("yyyy-MM-dd"), horario = "09:00" })));

        var preview = await CallAsync(owner, new { cliente = "Carla", servico = "Escova", data = Date.ToString("yyyy-MM-dd"), horario = "09:00" });
        var token = preview.GetProperty("structuredContent").GetProperty("confirmacao").GetString()!;
        Assert.Equal("CONFIRMACAO_INVALIDA", Code(await CallAsync(stranger, new { confirmacao = token })));
        Assert.Equal("CONFIRMACAO_INVALIDA", Code(await CallAsync(owner, new { confirmacao = token[..^4] + "AAAA" })));
        Assert.Equal("criado", Situation(await CallAsync(owner, new { confirmacao = token })));

        var conflict = await CallAsync(owner, new { cliente = "Carla", servico = "Escova", data = Date.ToString("yyyy-MM-dd"), horario = "09:30" });
        Assert.Equal("HORARIO_INDISPONIVEL", Code(conflict));
        var past = await CallAsync(owner, new { cliente = "Carla", servico = "Escova", data = "2020-01-01", horario = "09:00" });
        Assert.True(past.GetProperty("isError").GetBoolean());

        await using var db = Fixture.CreateContext();
        Assert.Equal(1, await db.ContextBookings.CountAsync());
    }
}

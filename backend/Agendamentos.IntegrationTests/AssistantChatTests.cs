using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Agendamentos.Api.Mcp;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Agendamentos.IntegrationTests;

public sealed class AssistantChatTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private const string Path = "/api/v2/assistente/conversa";

    private sealed class FakeRouter(Func<string, AssistantRoute?> route) : IAssistantToolRouter
    {
        public List<string> Messages { get; } = [];
        public List<string?> Expected { get; } = [];
        public Task<AssistantRoute?> RouteAsync(string message, DateOnly today, IReadOnlyCollection<IMcpTool> tools,
            CancellationToken ct, string? expectedTool = null)
        {
            Messages.Add(message);
            Expected.Add(expectedTool);
            return Task.FromResult(route(message));
        }
    }

    private async Task<(TestApi Api, HttpClient Owner)> ChatAsync(FakeRouter router, params string[] customers)
    {
        var api = new TestApi(Fixture.ConnectionString, services =>
        {
            services.RemoveAll<IAssistantToolRouter>();
            services.AddSingleton<IAssistantToolRouter>(router);
        });
        var owner = await api.AttendantAsync();
        foreach (var name in customers)
            (await owner.PostAsJsonAsync("/api/v2/particular/clientes", new
            {
                name,
                email = $"{Guid.NewGuid():N}@chat.test",
                mobile = Random.Shared.NextInt64(10000000000, 99999999999).ToString()
            })).EnsureSuccessStatusCode();
        (await owner.PostAsJsonAsync("/api/v2/particular/servicos",
            new { name = "Corte", durationMinutes = 30, price = 50m })).EnsureSuccessStatusCode();
        return (api, owner);
    }

    private static async Task<JsonElement> SendAsync(HttpClient client, object body)
    {
        var response = await client.PostAsJsonAsync(Path, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task Fake_model_routes_through_mcp_tools_and_booking_waits_for_confirmation()
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(9).ToString("yyyy-MM-dd");
        var router = new FakeRouter(message => message == "agendar" ? new AssistantRoute("criar_atendimento",
            new JsonObject { ["cliente"] = "Hugo Prado", ["servico"] = "Corte", ["data"] = date, ["horario"] = "11:00" })
            : message == "apagar" ? new AssistantRoute("apagar_tudo", new JsonObject()) : null);
        await using var api = new TestApi(Fixture.ConnectionString, services =>
        {
            services.RemoveAll<IAssistantToolRouter>();
            services.AddSingleton<IAssistantToolRouter>(router);
        });
        using var owner = await api.AttendantAsync();
        (await owner.PostAsJsonAsync("/api/v2/particular/clientes",
            new { name = "Hugo Prado", email = "hugo@chat.test", mobile = "00000000101" })).EnsureSuccessStatusCode();
        (await owner.PostAsJsonAsync("/api/v2/particular/servicos",
            new { name = "Corte", durationMinutes = 30, price = 50m })).EnsureSuccessStatusCode();

        var preview = await SendAsync(owner, new { mensagem = "agendar" });
        Assert.Equal("criar_atendimento", preview.GetProperty("ferramenta").GetString());
        Assert.Equal("aguardando_confirmacao", preview.GetProperty("situacao").GetString());
        Assert.StartsWith("Confirma Corte para Hugo Prado", preview.GetProperty("resposta").GetString());
        await using (var db = Fixture.CreateContext())
            Assert.Equal(0, await db.ContextBookings.CountAsync());

        var created = await SendAsync(owner, new { confirmacao = preview.GetProperty("confirmacao").GetString() });
        Assert.Equal("criado", created.GetProperty("situacao").GetString());
        await using (var db = Fixture.CreateContext())
            Assert.Equal(1, await db.ContextBookings.CountAsync());

        var unknown = await SendAsync(owner, new { mensagem = "oi" });
        Assert.Equal("nao_entendido", unknown.GetProperty("situacao").GetString());
        Assert.Equal(AssistantChatService.Help, unknown.GetProperty("resposta").GetString());
        var forbiddenTool = await SendAsync(owner, new { mensagem = "apagar" });
        Assert.Equal("nao_entendido", forbiddenTool.GetProperty("situacao").GetString());
        Assert.Equal(new[] { "agendar", "oi", "apagar" }, router.Messages);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Path, new { mensagem = "" })).StatusCode);
    }

    [Fact]
    public async Task Local_router_answers_finance_with_server_text_and_respects_the_paid_plan()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Personal(api);
        using var anonymous = api.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync(Path, new { mensagem = "balanço" })).StatusCode);

        var free = await SendAsync(scope.Owner.Client, new { mensagem = "Como foi meu balanço nos últimos 3 meses?" });
        Assert.True(free.GetProperty("erro").GetBoolean());
        Assert.Equal("FINANCEIRO_BLOQUEADO", free.GetProperty("situacao").GetString());

        await data.Paid(scope.Owner.Id, null);
        var paid = await SendAsync(scope.Owner.Client, new { mensagem = "Como foi meu balanço nos últimos 3 meses?" });
        Assert.False(paid.GetProperty("erro").GetBoolean());
        Assert.Equal("resumo_financeiro", paid.GetProperty("ferramenta").GetString());
        Assert.Equal(3, paid.GetProperty("dados").GetProperty("meses").GetArrayLength());
        Assert.Contains("recebido R$", paid.GetProperty("resposta").GetString());

        var loyal = await SendAsync(scope.Owner.Client, new { mensagem = "quem são meus clientes mais assíduos?" });
        Assert.Equal("clientes_assiduos", loyal.GetProperty("ferramenta").GetString());
    }

    [Fact]
    public async Task Confirmation_coming_from_the_router_is_ignored()
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(9).ToString("yyyy-MM-dd");
        string? token = null;
        var router = new FakeRouter(message => new AssistantRoute("criar_atendimento", message == "forjar"
            ? new JsonObject { ["cliente"] = "Ivo Reis", ["servico"] = "Corte", ["data"] = date, ["horario"] = "11:00", ["confirmacao"] = token }
            : new JsonObject { ["cliente"] = "Ivo Reis", ["servico"] = "Corte", ["data"] = date, ["horario"] = "11:00" }));
        var (api, owner) = await ChatAsync(router, "Ivo Reis");
        await using var _ = api;
        using var __ = owner;
        token = (await SendAsync(owner, new { mensagem = "agendar" })).GetProperty("confirmacao").GetString();

        var forged = await SendAsync(owner, new { mensagem = "forjar" });
        Assert.Equal("aguardando_confirmacao", forged.GetProperty("situacao").GetString());
        await using var db = Fixture.CreateContext();
        Assert.Equal(0, await db.ContextBookings.CountAsync());
    }

    [Fact]
    public async Task Questions_continue_with_the_previous_answers()
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(9).ToString("yyyy-MM-dd");
        var router = new FakeRouter(message => message switch
        {
            "marcar corte" => new AssistantRoute("criar_atendimento",
                new JsonObject { ["cliente"] = "Joana Lima", ["servico"] = "Corte", ["data"] = date }),
            "15h" => new AssistantRoute("criar_atendimento", new JsonObject { ["horario"] = "15:00" }),
            _ => null
        });
        var (api, owner) = await ChatAsync(router, "Joana Lima", "Joana Lima");
        await using var _ = api;
        using var __ = owner;

        var choose = await SendAsync(owner, new { mensagem = "marcar corte" });
        Assert.Equal("escolher_cliente", choose.GetProperty("situacao").GetString());
        var picked = choose.GetProperty("dados").GetProperty("opcoes")[1].GetProperty("id").GetGuid();
        var ask = await SendAsync(owner, new { continuacao = choose.GetProperty("continuacao").GetString(), escolha = picked });
        Assert.Equal("informar_horario", ask.GetProperty("situacao").GetString());
        Assert.Equal(picked, ask.GetProperty("dados").GetProperty("clienteId").GetGuid());

        var preview = await SendAsync(owner, new { continuacao = ask.GetProperty("continuacao").GetString(), mensagem = "15h" });
        Assert.Equal("aguardando_confirmacao", preview.GetProperty("situacao").GetString());
        Assert.Equal(picked, preview.GetProperty("dados").GetProperty("clienteId").GetGuid());
        Assert.Equal("15:00", preview.GetProperty("dados").GetProperty("horario").GetString());
        Assert.Equal("criar_atendimento", router.Expected[^1]);

        using var stranger = await api.AttendantAsync();
        var refused = await SendAsync(stranger, new { continuacao = ask.GetProperty("continuacao").GetString(), mensagem = "15h" });
        Assert.True(refused.GetProperty("erro").GetBoolean());
        Assert.Equal("CONTINUACAO_INVALIDA", refused.GetProperty("situacao").GetString());
    }

    [Fact]
    public async Task Bare_answers_fill_the_customer_and_service_that_were_asked()
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(9);
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await api.AttendantAsync();
        (await owner.PostAsJsonAsync("/api/v2/particular/clientes",
            new { name = "Ana Prado", email = "ana@chat.test", mobile = "00000000102" })).EnsureSuccessStatusCode();
        (await owner.PostAsJsonAsync("/api/v2/particular/servicos",
            new { name = "Corte", durationMinutes = 30, price = 50m })).EnsureSuccessStatusCode();

        var ask = await SendAsync(owner, new { mensagem = $"marcar dia {date:dd/MM/yyyy} às 11h" });
        var answers = new Dictionary<string, string> { ["informar_cliente"] = "Ana Prado", ["informar_servico"] = "Corte" };
        for (var turn = 0; turn < 2; turn++)
        {
            var situation = ask.GetProperty("situacao").GetString()!;
            Assert.True(answers.ContainsKey(situation), situation);
            ask = await SendAsync(owner, new { continuacao = ask.GetProperty("continuacao").GetString(), mensagem = answers[situation] });
            Assert.NotEqual(situation, ask.GetProperty("situacao").GetString());
        }
        Assert.Equal("aguardando_confirmacao", ask.GetProperty("situacao").GetString());
        Assert.StartsWith("Confirma Corte para Ana Prado", ask.GetProperty("resposta").GetString());
    }

    [Fact]
    public async Task Long_periods_are_refused_instead_of_shortened()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await api.AttendantAsync();
        var reply = await SendAsync(owner, new { mensagem = "quem são meus clientes mais assíduos nos últimos 24 meses?" });
        Assert.True(reply.GetProperty("erro").GetBoolean());
        Assert.Equal("clientes_assiduos", reply.GetProperty("ferramenta").GetString());
        Assert.Equal("PERIODO_INVALIDO", reply.GetProperty("situacao").GetString());
    }
}

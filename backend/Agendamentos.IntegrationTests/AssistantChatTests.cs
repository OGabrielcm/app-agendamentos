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
        public Task<AssistantRoute?> RouteAsync(string message, DateOnly today, IReadOnlyCollection<IMcpTool> tools,
            CancellationToken ct)
        {
            Messages.Add(message);
            return Task.FromResult(route(message));
        }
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
        Assert.Equal("RECURSO_PAGO", free.GetProperty("situacao").GetString());

        await data.Paid(scope.Owner.Id, null);
        var paid = await SendAsync(scope.Owner.Client, new { mensagem = "Como foi meu balanço nos últimos 3 meses?" });
        Assert.False(paid.GetProperty("erro").GetBoolean());
        Assert.Equal("resumo_financeiro", paid.GetProperty("ferramenta").GetString());
        Assert.Equal(3, paid.GetProperty("dados").GetProperty("meses").GetArrayLength());
        Assert.Contains("recebido R$", paid.GetProperty("resposta").GetString());

        var loyal = await SendAsync(scope.Owner.Client, new { mensagem = "quem são meus clientes mais assíduos?" });
        Assert.Equal("clientes_assiduos", loyal.GetProperty("ferramenta").GetString());
    }
}

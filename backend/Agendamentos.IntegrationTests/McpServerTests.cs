using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.IntegrationTests;

public sealed class McpServerTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private const string Path = "/api/v2/mcp";

    private static async Task<JsonElement> RpcAsync(HttpClient client, string method, object? parameters = null, int id = 1)
    {
        var response = await client.PostAsJsonAsync(Path, new { jsonrpc = "2.0", id, method, @params = parameters });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<JsonElement> CallAsync(HttpClient client, string tool, object arguments)
    {
        var response = await RpcAsync(client, "tools/call", new { name = tool, arguments });
        return response.GetProperty("result");
    }

    [Fact]
    public async Task Initialize_and_list_expose_only_the_read_tools()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var actor = await ManualReceiptTestData.User(api);

        var initialized = await RpcAsync(actor.Client, "initialize", new { protocolVersion = "2025-06-18" });
        Assert.Equal("2025-06-18", initialized.GetProperty("result").GetProperty("protocolVersion").GetString());
        var listed = await RpcAsync(actor.Client, "tools/list", null, 2);
        Assert.Equal(2, listed.GetProperty("id").GetInt32());
        var names = listed.GetProperty("result").GetProperty("tools").EnumerateArray()
            .Select(x => x.GetProperty("name").GetString()!).ToArray();
        Assert.Equal(new[] { "clientes_assiduos", "criar_atendimento", "resumo_financeiro" }, names);

        var unknown = await RpcAsync(actor.Client, "resources/list");
        Assert.Equal(-32601, unknown.GetProperty("error").GetProperty("code").GetInt32());
        var invalid = await actor.Client.PostAsJsonAsync(Path, new { jsonrpc = "1.0", id = 3, method = "ping" });
        Assert.Equal(-32600, (await invalid.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("error").GetProperty("code").GetInt32());
        var missingTool = await RpcAsync(actor.Client, "tools/call", new { name = "apagar_tudo", arguments = new { } });
        Assert.Equal(-32602, missingTool.GetProperty("error").GetProperty("code").GetInt32());
    }

    [Fact]
    public async Task Calls_require_a_current_credential()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var anonymous = api.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync(Path,
            new { jsonrpc = "2.0", id = 1, method = "tools/list" })).StatusCode);

        using var actor = await ManualReceiptTestData.User(api);
        await RpcAsync(actor.Client, "tools/list");
        await using (var db = Fixture.CreateContext())
            await db.Users.Where(x => x.Id == actor.Id)
                .ExecuteUpdateAsync(x => x.SetProperty(u => u.SecurityStamp, Guid.NewGuid().ToString("N")));
        Assert.Equal(HttpStatusCode.Unauthorized, (await actor.Client.PostAsJsonAsync(Path,
            new { jsonrpc = "2.0", id = 1, method = "tools/list" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await actor.Client.PostAsJsonAsync(Path, new
        {
            jsonrpc = "2.0",
            id = 2,
            method = "tools/call",
            @params = new { name = "clientes_assiduos", arguments = new { de = "2026-01-01", ate = "2026-01-31" } }
        })).StatusCode);
    }

    [Fact]
    public async Task Finance_summary_is_paid_only_and_scoped_to_the_logged_user()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Personal(api);
        using var other = await data.Personal(api);
        var today = DateOnly.FromDateTime(data.Clock.Now.UtcDateTime);
        var arguments = new { de = today.AddDays(-40).ToString("yyyy-MM-dd"), ate = scope.Date.AddDays(1).ToString("yyyy-MM-dd") };

        var free = await CallAsync(scope.Owner.Client, "resumo_financeiro", arguments);
        Assert.True(free.GetProperty("isError").GetBoolean());
        Assert.Equal("FINANCEIRO_BLOQUEADO", free.GetProperty("structuredContent").GetProperty("codigo").GetString());

        await data.Paid(scope.Owner.Id, null);
        await data.Paid(other.Owner.Id, null);
        var paidBooking = await data.Book(scope, "10:00");
        await data.Book(scope, "11:00");
        await data.Book(other, "10:00");
        var preview = await ManualReceiptTestData.Preview(scope.Owner, paidBooking);
        await ManualReceiptTestData.Confirm(scope.Owner, paidBooking,
            ManualReceiptTestData.Input(preview, scope.Owner, "Personal") with { PaymentMethod = "Pix" });

        var result = await CallAsync(scope.Owner.Client, "resumo_financeiro", arguments);
        Assert.False(result.GetProperty("isError").GetBoolean());
        var content = result.GetProperty("structuredContent");
        Assert.Equal(7001L, content.GetProperty("recebidoCentavos").GetInt64());
        Assert.Equal(0L, content.GetProperty("despesasPagasCentavos").GetInt64());
        Assert.Equal(7001L, content.GetProperty("resultadoCentavos").GetInt64());
        Assert.Equal(7001L, content.GetProperty("aReceberEmAbertoCentavos").GetInt64());
        Assert.Equal(1, content.GetProperty("aReceberEmAberto").GetInt32());
        var months = content.GetProperty("meses").EnumerateArray().ToArray();
        Assert.True(months.Length >= 2);
        Assert.Equal(1, months.Sum(x => x.GetProperty("recebimentos").GetInt32()));
        Assert.Contains("R$", result.GetProperty("content")[0].GetProperty("text").GetString());

        var paidOn = today.AddDays(-35);
        Assert.Equal(HttpStatusCode.OK, (await scope.Owner.Client.PostAsJsonAsync("/api/v2/particular/despesas", new
        {
            commandId = Guid.NewGuid(),
            amountCents = 1250,
            occurrenceDate = paidOn.ToString("yyyy-MM-dd"),
            category = "Material",
            description = "Despesa lançada depois",
            paidOn = paidOn.ToString("yyyy-MM-dd")
        })).StatusCode);
        var late = (await CallAsync(scope.Owner.Client, "resumo_financeiro", arguments)).GetProperty("structuredContent");
        Assert.Equal(1250L, late.GetProperty("despesasPagasCentavos").GetInt64());
        Assert.Equal(1250L, late.GetProperty("meses").EnumerateArray()
            .Single(x => x.GetProperty("mes").GetString() == paidOn.ToString("yyyy-MM"))
            .GetProperty("despesasPagasCentavos").GetInt64());
        var recent = await CallAsync(scope.Owner.Client, "resumo_financeiro",
            new { de = today.AddDays(-5).ToString("yyyy-MM-dd"), ate = today.ToString("yyyy-MM-dd") });
        Assert.Equal(0L, recent.GetProperty("structuredContent").GetProperty("despesasPagasCentavos").GetInt64());

        var otherResult = await CallAsync(other.Owner.Client, "resumo_financeiro", arguments);
        Assert.Equal(0L, otherResult.GetProperty("structuredContent").GetProperty("recebidoCentavos").GetInt64());

        var tooLong = await CallAsync(scope.Owner.Client, "resumo_financeiro",
            new { de = "2025-01-01", ate = "2026-01-05" });
        Assert.True(tooLong.GetProperty("isError").GetBoolean());
        Assert.Equal("PERIODO_INVALIDO", tooLong.GetProperty("structuredContent").GetProperty("codigo").GetString());
    }

    [Fact]
    public async Task Loyal_customers_rank_only_completed_bookings_of_the_logged_user()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Personal(api);
        using var other = await data.Personal(api);
        await data.Book(scope, "09:00");
        await data.Book(scope, "10:00");
        await data.Book(scope, "11:00", conclude: false);
        await data.Book(other, "09:00");
        var arguments = new
        {
            de = scope.Date.AddDays(-1).ToString("yyyy-MM-dd"),
            ate = scope.Date.AddDays(1).ToString("yyyy-MM-dd"),
            limite = 3
        };

        var result = await CallAsync(scope.Owner.Client, "clientes_assiduos", arguments);

        Assert.False(result.GetProperty("isError").GetBoolean());
        var customers = result.GetProperty("structuredContent").GetProperty("clientes").EnumerateArray().ToArray();
        var customer = Assert.Single(customers);
        Assert.Equal(scope.CustomerId, customer.GetProperty("clienteId").GetGuid());
        Assert.Equal(2, customer.GetProperty("atendimentos").GetInt32());
        Assert.Equal(1, customer.GetProperty("posicao").GetInt32());
        Assert.False(customer.TryGetProperty("celular", out _));

        var invalid = await CallAsync(scope.Owner.Client, "clientes_assiduos", new { de = "2026-13-01", ate = "2026-12-31" });
        Assert.True(invalid.GetProperty("isError").GetBoolean());
        var badLimit = await CallAsync(scope.Owner.Client, "clientes_assiduos", arguments with { limite = 50 });
        Assert.True(badLimit.GetProperty("isError").GetBoolean());
    }
}

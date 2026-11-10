using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Finance;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.IntegrationTests;

public sealed class FreeFinanceTrialTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private const string Rights = "/api/v2/particular/direitos";
    private const string Expenses = "/api/v2/particular/despesas";
    private static readonly string Summary =
        $"/api/v2/financeiro/resumo?from={DateTime.UtcNow:yyyy-MM}-01&to={DateTime.UtcNow:yyyy-MM}-15";
    private const string Receipts = "/api/v2/financeiro/recebimentos/atendimentos?context=Personal";

    private static object Expense() => new
    {
        commandId = Guid.NewGuid(),
        amountCents = 2500,
        occurrenceDate = DateTime.UtcNow.ToString("yyyy-MM-dd"),
        category = "Material",
        description = "Teste do Financeiro"
    };

    private static async Task<string?> Code(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString();

    private static async Task<(HttpClient Client, Guid Id)> TrialAsync(TestApi api)
    {
        var (user, email, password) = await api.AccountAsync(financeTrial: true);
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        return (client, user.Id);
    }

    private async Task CreatedAsync(Guid user, DateTime createdAt)
    {
        await using var db = Fixture.CreateContext();
        await db.Users.Where(x => x.Id == user)
            .ExecuteUpdateAsync(update => update.SetProperty(x => x.CreatedAtUtc, createdAt));
    }

    [Fact]
    public async Task New_free_account_has_the_full_financeiro_for_thirty_days()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _) = await TrialAsync(api);

        var rights = (await owner.GetFromJsonAsync<PlanEntitlementDto>(Rights))!;
        Assert.Equal("Free", rights.State);
        Assert.True(rights.CanReadFinancialHistory);
        Assert.True(rights.CanCreateFinancialEntries);
        Assert.True(rights.CanExportFinancialData);
        Assert.NotNull(rights.FinanceTrialEndsAtUtc);
        Assert.InRange(rights.FinanceTrialEndsAtUtc!.Value, DateTime.UtcNow.AddDays(29), DateTime.UtcNow.AddDays(31));

        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync(Summary)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync(Receipts)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.PostAsJsonAsync(Expenses, Expense())).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync(Expenses)).StatusCode);
    }

    [Fact]
    public async Task After_thirty_days_without_paid_plan_reads_and_writes_are_blocked_but_export_stays()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, actor) = await TrialAsync(api);
        Assert.Equal(HttpStatusCode.OK, (await owner.PostAsJsonAsync(Expenses, Expense())).StatusCode);
        await CreatedAsync(actor, DateTime.UtcNow.AddDays(-31));

        var rights = (await owner.GetFromJsonAsync<PlanEntitlementDto>(Rights))!;
        Assert.False(rights.CanReadFinancialHistory);
        Assert.False(rights.CanCreateFinancialEntries);
        Assert.True(rights.CanExportFinancialData);
        Assert.Null(rights.FinanceTrialEndsAtUtc);

        foreach (var path in new[] { Summary, Receipts, Expenses })
        {
            var response = await owner.GetAsync(path);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal("FINANCEIRO_BLOQUEADO", await Code(response));
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsJsonAsync(Expenses, Expense())).StatusCode);
        await using (var db = Fixture.CreateContext())
            Assert.Equal(1, await db.Set<PersonalExpense>().CountAsync());

        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync("/api/v2/minha-conta/exportacao")).StatusCode);
    }

    [Fact]
    public async Task An_account_that_already_had_a_paid_cycle_gets_no_trial()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, actor) = await TrialAsync(api);
        var ended = await new ManualReceiptTestData(Fixture).Paid(actor, null, DateTime.UtcNow.AddDays(-20),
            start: DateTime.UtcNow.AddDays(-50));
        Assert.True(ended.EndsAtUtc < DateTime.UtcNow);

        var rights = (await owner.GetFromJsonAsync<PlanEntitlementDto>(Rights))!;
        Assert.Equal("Expired", rights.State);
        Assert.False(rights.CanReadFinancialHistory);
        Assert.Null(rights.FinanceTrialEndsAtUtc);
        Assert.Equal("FINANCEIRO_BLOQUEADO", await Code(await owner.GetAsync(Summary)));
    }

    [Fact]
    public async Task After_expiry_commands_reconcile_and_existing_expenses_settle_but_new_entries_are_blocked()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, actor) = await TrialAsync(api);
        var paidCommand = Guid.NewGuid();
        var openCommand = Guid.NewGuid();
        var paid = await (await owner.PostAsJsonAsync(Expenses, new
        {
            commandId = paidCommand,
            amountCents = 4000,
            occurrenceDate = DateTime.UtcNow.ToString("yyyy-MM-dd"),
            category = "Material",
            description = "Paga no teste"
        })).Content.ReadFromJsonAsync<JsonElement>();
        var open = await (await owner.PostAsJsonAsync(Expenses, new
        {
            commandId = openCommand,
            amountCents = 1500,
            occurrenceDate = DateTime.UtcNow.ToString("yyyy-MM-dd"),
            category = "Material",
            description = "Em aberto"
        })).Content.ReadFromJsonAsync<JsonElement>();
        var payment = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.OK, (await owner.PostAsJsonAsync(
            $"{Expenses}/{paid.GetProperty("id").GetGuid()}/marcar-paga", new { commandId = payment })).StatusCode);
        await CreatedAsync(actor, DateTime.UtcNow.AddDays(-31));

        var lookup = await owner.GetFromJsonAsync<JsonElement>($"{Expenses}/comandos/{paidCommand}");
        Assert.Equal("Created", lookup.GetProperty("state").GetString());
        Assert.Equal(HttpStatusCode.OK, (await owner.PostAsJsonAsync(
            $"{Expenses}/{paid.GetProperty("id").GetGuid()}/marcar-paga", new { commandId = payment })).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await owner.PostAsJsonAsync(
            $"{Expenses}/{open.GetProperty("id").GetGuid()}/marcar-paga", new { commandId = Guid.NewGuid() })).StatusCode);
        var newExpense = await owner.PostAsJsonAsync(Expenses, Expense());
        Assert.Equal(HttpStatusCode.Forbidden, newExpense.StatusCode);
        Assert.Equal("FINANCEIRO_BLOQUEADO", await Code(newExpense));
        await using var db = Fixture.CreateContext();
        Assert.Equal(2, await db.Set<PersonalExpensePayment>().CountAsync());
        Assert.Equal(2, await db.Set<PersonalExpense>().CountAsync());
    }

    [Fact]
    public async Task Export_after_expiry_keeps_the_financial_facts()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, actor) = await TrialAsync(api);
        var expense = await (await owner.PostAsJsonAsync(Expenses, Expense())).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, (await owner.PostAsJsonAsync(
            $"{Expenses}/{expense.GetProperty("id").GetGuid()}/marcar-paga", new { commandId = Guid.NewGuid() })).StatusCode);
        await CreatedAsync(actor, DateTime.UtcNow.AddDays(-31));

        var export = await owner.GetAsync("/api/v2/minha-conta/exportacao");
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
        var body = await export.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(4, body.GetProperty("schemaVersion").GetInt32());
        var exported = Assert.Single(body.GetProperty("expenses").EnumerateArray());
        Assert.Equal(expense.GetProperty("id").GetGuid(), exported.GetProperty("id").GetGuid());
        Assert.Equal(2500, exported.GetProperty("amountCents").GetInt64());
        Assert.NotEqual(JsonValueKind.Null, exported.GetProperty("paidAtUtc").ValueKind);
        Assert.Empty(body.GetProperty("receipts").EnumerateArray());
    }
}

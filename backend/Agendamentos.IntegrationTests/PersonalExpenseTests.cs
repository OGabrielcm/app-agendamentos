using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Configuration;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Models;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using static Agendamentos.IntegrationTests.ManualReceiptTestData;

namespace Agendamentos.IntegrationTests;

public sealed class PersonalExpenseTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private const string Path = "/api/v2/particular/despesas";
    private const string PreExpenseMigration = "20261008221200_AddCustomerIdentityMerges";
    private const string ExpenseMigration = "20261015230548_AddPersonalExpenses";
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Theory]
    [InlineData("amountCents", "0")]
    [InlineData("amountCents", "-1")]
    [InlineData("amountCents", "1000000000000")]
    [InlineData("amountCents", "12.5")]
    [InlineData("amountCents", "\"100\"")]
    [InlineData("amountCents", null)]
    [InlineData("occurrenceDate", "\"2026-02-30\"")]
    [InlineData("occurrenceDate", "\"2026-1-5\"")]
    [InlineData("occurrenceDate", "\"2026-10-10T00:00:00\"")]
    [InlineData("occurrenceDate", "\"1999-12-31\"")]
    [InlineData("occurrenceDate", "\"2100-01-01\"")]
    [InlineData("occurrenceDate", null)]
    [InlineData("category", "\"\"")]
    [InlineData("category", "\"   \"")]
    [InlineData("category", "\"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\"")]
    [InlineData("category", "\"Ali\\u0007mento\"")]
    [InlineData("category", null)]
    [InlineData("description", "\"\"")]
    [InlineData("description", "\"linha\\nquebrada\"")]
    [InlineData("description", "long")]
    [InlineData("description", null)]
    [InlineData("commandId", "\"00000000-0000-0000-0000-000000000000\"")]
    [InlineData("commandId", null)]
    [InlineData("currency", "\"BRL\"")]
    [InlineData("status", "\"Paid\"")]
    [InlineData("paidAtUtc", "\"2026-10-10T00:00:00Z\"")]
    [InlineData("personalOwnerId", "\"11111111-1111-1111-1111-111111111111\"")]
    public async Task InvalidCreationIsRejectedWithoutPersistence(string field, string? value)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var actor = await User(api);
        await data.Paid(actor.Id, null);
        var payload = Payload();
        if (value is null) payload.Remove(field);
        else payload[field] = JsonNode.Parse(value == "long" ? $"\"{new string('d', 501)}\"" : value);
        var response = await Send(actor, Path, payload);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal("DADOS_INVALIDOS", await Code(response));
        await AssertNoFacts();
    }

    [Fact]
    public async Task BoundaryValuesAreAcceptedAndStoredTrimmed()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var actor = await User(api);
        await data.Paid(actor.Id, null);
        var created = await Create(actor, Payload(amount: FinancialMonetaryTerms.MaximumCents, date: "2099-12-31",
            category: "  " + new string('c', 60) + " ", description: " " + new string('d', 500)));
        Assert.Equal(FinancialMonetaryTerms.MaximumCents, created.AmountCents);
        Assert.Equal(new string('c', 60), created.Category);
        Assert.Equal(new string('d', 500), created.Description);
        var minimum = await Create(actor, Payload(amount: 1, date: "2000-01-01"));
        Assert.Equal(1, minimum.AmountCents);
        Assert.Equal("BRL", minimum.Currency);
        Assert.Equal("Planned", minimum.Status);
        Assert.Null(minimum.PaidAtUtc);
    }

    [Fact]
    public async Task PostgreSqlRejectsInvalidRowsUpdatesAndDeletesWithoutPartialWrites()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var actor = await User(api);
        using var other = await User(api);
        await data.Paid(actor.Id, null);
        var expense = await Create(actor, Payload());
        var now = DateTime.UtcNow;
        const string insertExpense = """
            INSERT INTO "PersonalExpenses" ("Id", "CommandId", "PersonalOwnerId", "CreatedById", "AmountCents", "Currency", "OccurrenceDate", "Category", "Description", "CreatedAtUtc")
            VALUES (@id, @command, @owner, @author, @amount, @currency, @date, @category, 'Descrição', @created)
            """;
        async Task<string> Expense(Guid? id = null, Guid? author = null, long amount = 100, string currency = "BRL",
            DateOnly? date = null, object? category = null) => await SqlState(insertExpense,
            ("id", id ?? Guid.NewGuid()), ("command", Guid.NewGuid()), ("owner", actor.Id), ("author", author ?? actor.Id),
            ("amount", amount), ("currency", currency), ("date", date ?? new DateOnly(2026, 10, 10)),
            ("category", category ?? "Categoria"), ("created", now));
        Assert.Equal(PostgresErrorCodes.CheckViolation, await Expense(amount: 0));
        Assert.Equal(PostgresErrorCodes.CheckViolation, await Expense(amount: 1_000_000_000_000));
        Assert.Equal(PostgresErrorCodes.CheckViolation, await Expense(currency: "USD"));
        Assert.Equal(PostgresErrorCodes.CheckViolation, await Expense(author: other.Id));
        Assert.Equal(PostgresErrorCodes.CheckViolation, await Expense(id: Guid.Empty));
        Assert.Equal(PostgresErrorCodes.CheckViolation, await Expense(date: new DateOnly(1999, 12, 31)));
        Assert.Equal(PostgresErrorCodes.CheckViolation, await Expense(category: "   "));
        Assert.Equal(PostgresErrorCodes.NotNullViolation, await Expense(category: DBNull.Value));
        const string insertPayment = """
            INSERT INTO "PersonalExpensePayments" ("Id", "CommandId", "ExpenseId", "PersonalOwnerId", "PaidById", "PaidAtUtc")
            VALUES (@id, @command, @expense, @owner, @payer, @paid)
            """;
        async Task<string> Payment(Guid? owner = null, Guid? payer = null, object? paid = null) => await SqlState(insertPayment,
            ("id", Guid.NewGuid()), ("command", Guid.NewGuid()), ("expense", expense.Id), ("owner", owner ?? actor.Id),
            ("payer", payer ?? owner ?? actor.Id), ("paid", paid ?? expense.CreatedAtUtc.AddSeconds(1)));
        Assert.Equal(PostgresErrorCodes.CheckViolation, await Payment(payer: other.Id));
        Assert.Equal(PostgresErrorCodes.CheckViolation, await Payment(owner: other.Id));
        await using (var connection = new NpgsqlConnection(Fixture.ConnectionString))
        {
            await connection.OpenAsync();
            await using var transaction = await connection.BeginTransactionAsync();
            await using (var disable = new NpgsqlCommand("ALTER TABLE \"PersonalExpensePayments\" DISABLE TRIGGER \"CT_PersonalExpensePayments_Expense\"", connection, transaction))
                await disable.ExecuteNonQueryAsync();
            await using var foreign = new NpgsqlCommand(insertPayment, connection, transaction);
            foreach (var (name, value) in new (string, object)[] { ("id", Guid.NewGuid()), ("command", Guid.NewGuid()),
                ("expense", expense.Id), ("owner", other.Id), ("payer", other.Id), ("paid", expense.CreatedAtUtc) })
                foreign.Parameters.AddWithValue(name, value);
            Assert.Equal(PostgresErrorCodes.ForeignKeyViolation,
                (await Assert.ThrowsAsync<PostgresException>(() => foreign.ExecuteNonQueryAsync())).SqlState);
            await transaction.RollbackAsync();
        }
        Assert.Equal(PostgresErrorCodes.CheckViolation, await Payment(paid: expense.CreatedAtUtc.AddTicks(-10)));
        Assert.Equal(PostgresErrorCodes.NotNullViolation, await Payment(paid: DBNull.Value));
        await using (var connection = new NpgsqlConnection(Fixture.ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(insertPayment, connection);
            foreach (var (name, value) in new (string, object)[] { ("id", Guid.NewGuid()), ("command", Guid.NewGuid()),
                ("expense", expense.Id), ("owner", actor.Id), ("payer", actor.Id), ("paid", expense.CreatedAtUtc) })
                command.Parameters.AddWithValue(name, value);
            Assert.Equal(1, await command.ExecuteNonQueryAsync());
        }
        Assert.Equal(PostgresErrorCodes.UniqueViolation, await Payment());
        foreach (var statement in new[]
        {
            "UPDATE \"PersonalExpenses\" SET \"AmountCents\" = 1",
            "UPDATE \"PersonalExpenses\" SET \"Category\" = \"Category\"",
            "DELETE FROM \"PersonalExpenses\"",
            "UPDATE \"PersonalExpensePayments\" SET \"PaidAtUtc\" = \"PaidAtUtc\"",
            "DELETE FROM \"PersonalExpensePayments\""
        })
            Assert.Equal(PostgresErrorCodes.CheckViolation, await SqlState(statement));
        await using var db = Fixture.CreateContext();
        var stored = await db.Set<PersonalExpense>().SingleAsync();
        var payment = await db.Set<PersonalExpensePayment>().SingleAsync();
        Assert.Equal(expense.AmountCents, stored.AmountCents);
        stored.AmountCents++;
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();
        db.Remove(await db.Set<PersonalExpensePayment>().SingleAsync());
        Assert.Equal(PostgresErrorCodes.CheckViolation, Assert.IsType<PostgresException>(
            (await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync())).InnerException).SqlState);
        await using var evidence = Fixture.CreateContext();
        Assert.Equal(expense.AmountCents, (await evidence.Set<PersonalExpense>().SingleAsync()).AmountCents);
        Assert.Equal(payment.Id, (await evidence.Set<PersonalExpensePayment>().SingleAsync()).Id);
    }

    [Fact]
    public async Task CreationRequiresCurrentPersonalOrOwnerBenefitRightAtFinalInstant()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var free = await User(api);
        var denied = await Send(free, Path, Payload());
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.True(denied.Headers.CacheControl?.NoStore);
        Assert.Equal("FINANCEIRO_BLOQUEADO", await Code(denied));
        await AssertCode(await free.Client.GetAsync(Path), HttpStatusCode.Forbidden, "FINANCEIRO_BLOQUEADO");
        var ended = await data.Paid(free.Id, null, data.Clock.Now.UtcDateTime);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(free, Path, Payload())).StatusCode);
        await AssertNoFacts();
        await data.Paid(free.Id, null, ended.EndsAtUtc.AddMinutes(1), start: ended.EndsAtUtc);
        await Create(free, Payload());
        using var owner = await User(api);
        var company = await owner.Client.PostAsJsonAsync("/api/v2/empresas", new { nome = "Benefício F2" });
        Assert.Equal(HttpStatusCode.Created, company.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(owner, Path, Payload())).StatusCode);
        await data.Paid(null, (await company.Content.ReadFromJsonAsync<EmpresaDto>())!.Id);
        await Create(owner, Payload());
    }

    [Fact]
    public async Task ExpiredCycleKeepsReplayAndPaymentButBlocksNewCreation()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var actor = await User(api);
        var cycle = await data.Paid(actor.Id, null, data.Clock.Now.UtcDateTime.AddHours(1));
        var payload = Payload();
        var first = await Send(actor, Path, payload);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var original = await first.Content.ReadAsStringAsync();
        data.Clock.Now = new DateTimeOffset(cycle.EndsAtUtc);
        var replay = await Send(actor, Path, payload);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(original, await replay.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(actor, Path, Payload())).StatusCode);
        var expense = JsonSerializer.Deserialize<PersonalExpenseDto>(original, Web)!;
        data.Clock.Now = data.Clock.Now.AddMinutes(1);
        var paid = await Pay(actor, expense.Id, Guid.NewGuid());
        Assert.Equal(HttpStatusCode.OK, paid.StatusCode);
        Assert.Equal("Paid", (await paid.Content.ReadFromJsonAsync<PersonalExpenseDto>())!.Status);
    }

    [Theory]
    [InlineData("session")]
    [InlineData("stamp")]
    [InlineData("account")]
    public async Task RevokedCredentialIsUnauthorizedForEveryRoute(string change)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var actor = await User(api, browser: true);
        await data.Paid(actor.Id, null);
        var payload = Payload();
        var expense = await Create(actor, payload);
        await using (var db = Fixture.CreateContext())
        {
            if (change == "session")
                await db.BrowserSessions.Where(x => x.Id == actor.SessionId).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, DateTime.UtcNow));
            else if (change == "stamp")
                await db.Users.Where(x => x.Id == actor.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.SecurityStamp, Guid.NewGuid().ToString("N")));
            else
                await db.Users.Where(x => x.Id == actor.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.AccessEnabled, false));
        }
        foreach (var response in new[]
        {
            await Send(actor, Path, payload),
            await Send(actor, Path, Payload()),
            await Pay(actor, expense.Id, Guid.NewGuid()),
            await actor.Client.GetAsync(Path),
            await actor.Client.GetAsync($"{Path}/{expense.Id}"),
            await actor.Client.GetAsync($"{Path}/comandos/{payload["commandId"]!.GetValue<Guid>()}")
        })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
        }
        await using var evidence = Fixture.CreateContext();
        Assert.Single(await evidence.Set<PersonalExpense>().ToArrayAsync());
        Assert.Empty(await evidence.Set<PersonalExpensePayment>().ToArrayAsync());
    }

    [Fact]
    public async Task OnlyTheOwnerReachesExpensesAndMembershipExitChangesNothing()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        using var outsider = await User(api);
        await data.Paid(scope.Professional.Id, null);
        await data.Paid(scope.Owner.Id, null);
        await data.Paid(null, scope.CompanyId);
        await data.Grant(scope, scope.Professional, FuncoesEmpresa.FinanceiroDespesasGerir, true);
        await data.Paid(outsider.Id, null);
        var (managerUser, managerEmail, managerPassword) = await api.AccountAsync();
        await data.Paid(managerUser.Id, null);
        await using (var services = api.Services.CreateAsyncScope())
            await services.ServiceProvider.GetRequiredService<AccountAdministration>().GrantManagerAsync(managerEmail, default);
        using var manager = api.CreateClient();
        manager.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(manager, managerEmail, managerPassword));
        var payload = Payload();
        var expense = await Create(scope.Professional, payload);
        var command = payload["commandId"]!.GetValue<Guid>();
        foreach (var client in new[] { scope.Owner.Client, outsider.Client, manager })
        {
            var detail = await client.GetAsync($"{Path}/{expense.Id}");
            Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);
            Assert.True(detail.Headers.CacheControl?.NoStore);
            Assert.Equal("RECURSO_NAO_ENCONTRADO", await Code(detail));
            Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync($"{Path}/{expense.Id}/marcar-paga",
                new { commandId = Guid.NewGuid() })).StatusCode);
            var lookup = (await client.GetFromJsonAsync<PersonalExpenseCommandDto>($"{Path}/comandos/{command}"))!;
            Assert.Equal("NotFound", lookup.State);
            Assert.Null(lookup.Expense);
            var page = await client.GetAsync(Path);
            Assert.Equal(HttpStatusCode.OK, page.StatusCode);
            Assert.DoesNotContain(expense.Id.ToString(), await page.Content.ReadAsStringAsync());
        }
        Assert.NotEqual(expense.Id, (await Create(scope.Owner, payload)).Id);
        await using (var db = Fixture.CreateContext())
            await db.VinculosEmpresa.Where(x => x.EmpresaId == scope.CompanyId && x.UsuarioId == scope.Professional.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Estado, EstadoVinculo.Encerrado));
        Assert.Equal(expense, Assert.Single((await List(scope.Professional, "")).Items));
        Assert.Equal(expense, await scope.Professional.Client.GetFromJsonAsync<PersonalExpenseDto>($"{Path}/{expense.Id}"));
        var paid = await Pay(scope.Professional, expense.Id, Guid.NewGuid());
        Assert.Equal(HttpStatusCode.OK, paid.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await scope.Owner.Client.GetAsync($"{Path}/{expense.Id}")).StatusCode);
        await using var evidence = Fixture.CreateContext();
        Assert.Equal(2, await evidence.Set<PersonalExpense>().CountAsync());
        Assert.Equal(scope.Professional.Id, (await evidence.Set<PersonalExpense>().SingleAsync(x => x.Id == expense.Id)).PersonalOwnerId);
    }

    [Fact]
    public async Task CommandKeysAreIdempotentPerKindAndPayloadAndNeverPayByInference()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var actor = await User(api);
        await data.Paid(actor.Id, null);
        var payload = Payload();
        var create = payload["commandId"]!.GetValue<Guid>();
        var first = await Send(actor, Path, payload);
        var original = await first.Content.ReadAsStringAsync();
        var expense = JsonSerializer.Deserialize<PersonalExpenseDto>(original, Web)!;
        Assert.Equal(original, await (await Send(actor, Path, payload)).Content.ReadAsStringAsync());
        var padded = Payload(create, category: "  Alimentação ", description: "Mercado do mês  ");
        Assert.Equal(original, await (await Send(actor, Path, padded)).Content.ReadAsStringAsync());
        foreach (var changed in new[] { Payload(create, amount: 12346), Payload(create, date: "2026-10-11"),
            Payload(create, category: "alimentação"), Payload(create, description: "Mercado do mes") })
            await AssertCode(await Send(actor, Path, changed), HttpStatusCode.Conflict, "EXPENSE_COMMAND_MISMATCH");
        await AssertCode(await Pay(actor, expense.Id, create), HttpStatusCode.Conflict, "EXPENSE_COMMAND_MISMATCH");
        var second = await Create(actor, Payload(date: "2026-10-01"));
        var pay = Guid.NewGuid();
        var paidResponse = await Pay(actor, expense.Id, pay);
        Assert.Equal(HttpStatusCode.OK, paidResponse.StatusCode);
        var paid = await paidResponse.Content.ReadAsStringAsync();
        Assert.Equal(paid, await (await Pay(actor, expense.Id, pay)).Content.ReadAsStringAsync());
        Assert.Equal(paid, await (await Send(actor, Path, payload)).Content.ReadAsStringAsync());
        await AssertCode(await Pay(actor, second.Id, pay), HttpStatusCode.Conflict, "EXPENSE_COMMAND_MISMATCH");
        await AssertCode(await Send(actor, Path, Payload(pay)), HttpStatusCode.Conflict, "EXPENSE_COMMAND_MISMATCH");
        await AssertCode(await Pay(actor, expense.Id, Guid.NewGuid()), HttpStatusCode.Conflict, "EXPENSE_ALREADY_PAID");
        await AssertCode(await Pay(actor, Guid.NewGuid(), Guid.NewGuid()), HttpStatusCode.NotFound, "RECURSO_NAO_ENCONTRADO");
        Assert.Equal(HttpStatusCode.BadRequest, (await actor.Client.PostAsJsonAsync($"{Path}/{expense.Id}/marcar-paga", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await actor.Client.PostAsJsonAsync($"{Path}/{second.Id}/marcar-paga",
            new { commandId = Guid.NewGuid(), paidAtUtc = DateTime.UtcNow })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await actor.Client.GetAsync($"{Path}/comandos/{Guid.Empty}")).StatusCode);
        var created = (await actor.Client.GetFromJsonAsync<PersonalExpenseCommandDto>($"{Path}/comandos/{create}"))!;
        Assert.Equal("Created", created.State);
        Assert.Equal("Paid", created.Expense!.Status);
        var marked = (await actor.Client.GetFromJsonAsync<PersonalExpenseCommandDto>($"{Path}/comandos/{pay}"))!;
        Assert.Equal("MarkedPaid", marked.State);
        Assert.Equal(created.Expense, marked.Expense);
        Assert.Equal("NotFound", (await actor.Client.GetFromJsonAsync<PersonalExpenseCommandDto>($"{Path}/comandos/{Guid.NewGuid()}"))!.State);
        await using var db = Fixture.CreateContext();
        Assert.Equal(2, await db.Set<PersonalExpense>().CountAsync());
        Assert.Equal(expense.Id, (await db.Set<PersonalExpensePayment>().SingleAsync()).ExpenseId);
        Assert.Equal(2, await db.AuditEvents.CountAsync(x => x.Action == PersonalExpenseService.CreatedAction));
        Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.Action == PersonalExpenseService.MarkedPaidAction));
        Assert.Equal("Planned", (await actor.Client.GetFromJsonAsync<PersonalExpenseDto>($"{Path}/{second.Id}"))!.Status);
    }

    [Theory]
    [InlineData("sameCreate")]
    [InlineData("twoPayments")]
    [InlineData("createAndPay")]
    public async Task ConcurrentCommandsPersistAtMostOneFactPerKeyAndExpense(string race)
    {
        var rendezvous = new Rendezvous(race == "twoPayments" ? "FOR UPDATE" : "INSERT INTO \"PersonalExpense");
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api(rendezvous);
        using var actor = await User(api);
        await data.Paid(actor.Id, null);
        var existing = await Create(actor, Payload(date: "2026-09-01"));
        var key = Guid.NewGuid();
        var payload = Payload(key);
        rendezvous.Enabled = true;
        var responses = await Task.WhenAll(race switch
        {
            "sameCreate" => [Send(actor, Path, payload), Send(actor, Path, payload)],
            "twoPayments" => [Pay(actor, existing.Id, key), Pay(actor, existing.Id, Guid.NewGuid())],
            _ => new[] { Send(actor, Path, payload), Pay(actor, existing.Id, key) }
        }).WaitAsync(TimeSpan.FromSeconds(45));
        rendezvous.Enabled = false;
        Assert.Equal(2, rendezvous.Arrivals);
        var statuses = responses.Select(x => x.StatusCode).OrderBy(x => (int)x).ToArray();
        await using var db = Fixture.CreateContext();
        if (race == "sameCreate")
        {
            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK], statuses);
            Assert.Equal(await responses[0].Content.ReadAsStringAsync(), await responses[1].Content.ReadAsStringAsync());
            Assert.Equal(2, await db.Set<PersonalExpense>().CountAsync());
            Assert.Equal(2, await db.AuditEvents.CountAsync(x => x.Action == PersonalExpenseService.CreatedAction));
            return;
        }
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], statuses);
        var conflict = responses.Single(x => x.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(race == "twoPayments" ? "EXPENSE_ALREADY_PAID" : "EXPENSE_COMMAND_MISMATCH", await Code(conflict));
        var expenses = await db.Set<PersonalExpense>().CountAsync(x => x.CommandId == key);
        var payments = await db.Set<PersonalExpensePayment>().CountAsync(x => x.CommandId == key);
        if (race == "createAndPay") Assert.Equal(1, expenses + payments);
        Assert.True(await db.Set<PersonalExpensePayment>().CountAsync() <= 1);
        Assert.Equal(await db.Set<PersonalExpensePayment>().CountAsync(),
            await db.AuditEvents.CountAsync(x => x.Action == PersonalExpenseService.MarkedPaidAction));
        Assert.Equal(await db.Set<PersonalExpense>().CountAsync(),
            await db.AuditEvents.CountAsync(x => x.Action == PersonalExpenseService.CreatedAction));
        if (race == "twoPayments") Assert.Single(await db.Set<PersonalExpensePayment>().ToArrayAsync());
    }

    [Fact]
    public async Task AuditFailureRollsBackExpenseAndPayment()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var actor = await User(api);
        await data.Paid(actor.Id, null);
        var existing = await Create(actor, Payload());
        var payload = Payload(date: "2026-10-02");
        var command = payload["commandId"]!.GetValue<Guid>();
        var pay = Guid.NewGuid();
        await using var db = Fixture.CreateContext();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE FUNCTION f2_test_fail_expense_audit() RETURNS trigger LANGUAGE plpgsql AS $body$
            BEGIN
              IF NEW."Action" LIKE 'DespesaPessoal.%' THEN
                RAISE EXCEPTION 'Synthetic expense audit failure';
              END IF;
              RETURN NEW;
            END;
            $body$;
            CREATE TRIGGER f2_test_fail_expense_audit BEFORE INSERT ON "AuditEvents"
              FOR EACH ROW EXECUTE FUNCTION f2_test_fail_expense_audit();
            """);
        try
        {
            Assert.Equal(HttpStatusCode.InternalServerError, (await Send(actor, Path, payload)).StatusCode);
            Assert.Equal(HttpStatusCode.InternalServerError, (await Pay(actor, existing.Id, pay)).StatusCode);
            Assert.Equal(1, await db.Set<PersonalExpense>().CountAsync());
            Assert.Empty(await db.Set<PersonalExpensePayment>().ToArrayAsync());
            Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.Action.StartsWith("DespesaPessoal.")));
            foreach (var key in new[] { command, pay })
                Assert.Equal("NotFound", (await actor.Client.GetFromJsonAsync<PersonalExpenseCommandDto>($"{Path}/comandos/{key}"))!.State);
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("""
                DROP TRIGGER f2_test_fail_expense_audit ON "AuditEvents";
                DROP FUNCTION f2_test_fail_expense_audit();
                """);
        }
        await Create(actor, payload);
        Assert.Equal(HttpStatusCode.OK, (await Pay(actor, existing.Id, pay)).StatusCode);
    }

    [Fact]
    public async Task SubMicrosecondInstantsAndOccurrenceDateAreIdenticalAcrossEveryRead()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var actor = await User(api);
        data.Clock.Now = new DateTimeOffset(2026, 10, 1, 2, 30, 0, TimeSpan.Zero).AddTicks(1_234_567);
        await data.Paid(actor.Id, null, data.Clock.Now.UtcDateTime.AddDays(5));
        var payload = Payload(date: "2026-09-30");
        var command = payload["commandId"]!.GetValue<Guid>();
        var response = await Send(actor, Path, payload);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var created = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"occurrenceDate\":\"2026-09-30\"", created);
        Assert.Contains("\"createdAtUtc\":\"2026-10-01T02:30:00.123456Z\"", created);
        Assert.Contains("\"paidAtUtc\":null", created);
        var id = JsonSerializer.Deserialize<PersonalExpenseDto>(created, Web)!.Id;
        await AssertSameEverywhere(actor, id, command, created, payload);
        data.Clock.Now = data.Clock.Now.AddMinutes(5).AddTicks(3);
        var pay = Guid.NewGuid();
        var paidResponse = await Pay(actor, id, pay);
        Assert.Equal(HttpStatusCode.OK, paidResponse.StatusCode);
        var paid = await paidResponse.Content.ReadAsStringAsync();
        Assert.Contains("\"occurrenceDate\":\"2026-09-30\"", paid);
        Assert.Contains("\"createdAtUtc\":\"2026-10-01T02:30:00.123456Z\"", paid);
        Assert.Contains("\"paidAtUtc\":\"2026-10-01T02:35:00.123457Z\"", paid);
        Assert.Equal(paid, await (await Pay(actor, id, pay)).Content.ReadAsStringAsync());
        Assert.Equal(paid, (await GetJson(actor, $"{Path}/comandos/{pay}")).GetProperty("expense").GetRawText());
        await AssertSameEverywhere(actor, id, command, paid, payload);
        await using var db = Fixture.CreateContext();
        var stored = await db.Set<PersonalExpense>().SingleAsync();
        Assert.Equal(new DateOnly(2026, 9, 30), stored.OccurrenceDate);
        Assert.Equal(stored.CreatedAtUtc, (await db.AuditEvents.SingleAsync(x => x.Action == PersonalExpenseService.CreatedAction)).OccurredAt);
        Assert.Equal((await db.Set<PersonalExpensePayment>().SingleAsync()).PaidAtUtc,
            (await db.AuditEvents.SingleAsync(x => x.Action == PersonalExpenseService.MarkedPaidAction)).OccurredAt);
    }

    [Fact]
    public async Task ExpenseEventsHaveNoCompanyAndStayOutOfEveryAuditReader()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        await data.Paid(scope.Professional.Id, null);
        await data.Paid(scope.Owner.Id, null);
        var expense = await Create(scope.Professional, Payload());
        var paid = await Pay(scope.Professional, expense.Id, Guid.NewGuid());
        var paidAt = (await paid.Content.ReadFromJsonAsync<PersonalExpenseDto>())!.PaidAtUtc;
        await using (var db = Fixture.CreateContext())
        {
            var events = await db.AuditEvents.Where(x => x.Action.StartsWith("DespesaPessoal.")).OrderBy(x => x.OccurredAt).ToArrayAsync();
            Assert.Equal([PersonalExpenseService.CreatedAction, PersonalExpenseService.MarkedPaidAction], events.Select(x => x.Action));
            Assert.All(events, x => Assert.Null(x.EmpresaId));
            Assert.All(events, x => Assert.Null(x.Reason));
            Assert.All(events, x => Assert.Equal(scope.Professional.Id, x.ActorId));
            Assert.All(events, x => Assert.Equal(expense.Id, x.ResourceId));
            Assert.Equal([expense.CreatedAtUtc, paidAt!.Value], events.Select(x => x.OccurredAt));
        }
        var (_, email, password) = await api.AccountAsync();
        await using (var services = api.Services.CreateAsyncScope())
            await services.ServiceProvider.GetRequiredService<AccountAdministration>().GrantManagerAsync(email, default);
        using var manager = api.CreateClient();
        manager.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(manager, email, password));
        foreach (var (client, route) in new[]
        {
            (scope.Professional.Client, "/api/v2/particular/auditoria"),
            (scope.Owner.Client, "/api/v2/particular/auditoria"),
            (scope.Owner.Client, $"/api/v2/empresas/{scope.CompanyId}/auditoria"),
            (scope.Professional.Client, $"/api/v2/empresas/{scope.CompanyId}/auditoria-profissional"),
            (scope.Owner.Client, $"/api/v2/empresas/{scope.CompanyId}/auditoria-profissional")
        })
        {
            var response = await client.GetAsync(route);
            var body = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode is HttpStatusCode.OK or HttpStatusCode.NotFound or HttpStatusCode.Forbidden, route);
            Assert.DoesNotContain("DespesaPessoal", body);
            Assert.DoesNotContain(expense.Id.ToString(), body);
        }
        await using (var db = Fixture.CreateContext())
        {
            var future = DateTime.UtcNow.AddYears(1);
            for (var index = 0; index < 120; index++)
                db.AuditEvents.Add(new AuditEvent
                {
                    ActorId = index % 2 == 0 ? scope.Professional.Id : null,
                    EmpresaId = index % 3 == 0 ? scope.CompanyId : null,
                    ResourceId = index % 4 == 0 ? expense.Id : Guid.NewGuid(),
                    Action = index % 2 == 0 ? PersonalExpenseService.CreatedAction : PersonalExpenseService.MarkedPaidAction,
                    Reason = index % 5 == 0 ? "Evento incoerente" : null,
                    OccurredAt = future.AddMinutes(index)
                });
            await db.SaveChangesAsync();
        }
        var global = await manager.GetAsync("/api/operacao/auditoria");
        Assert.Equal(HttpStatusCode.OK, global.StatusCode);
        var globalItems = (await global.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().ToArray();
        Assert.NotEmpty(globalItems);
        Assert.All(globalItems, x => Assert.DoesNotContain("DespesaPessoal", x.GetProperty("acao").GetString()));
        Assert.DoesNotContain(globalItems, x => x.GetProperty("recursoId").ValueKind == JsonValueKind.String &&
            x.GetProperty("recursoId").GetGuid() == expense.Id);
        Assert.Equal(HttpStatusCode.OK, (await scope.Professional.Client.GetAsync("/api/v2/particular/auditoria")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await scope.Owner.Client.GetAsync($"/api/v2/empresas/{scope.CompanyId}/auditoria")).StatusCode);
    }

    [Fact]
    public async Task CompanyAuditExcludesContaminatedExpenseEventsBeforePaging()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        await data.Paid(scope.Professional.Id, null);
        var expense = await Create(scope.Professional, Payload());
        var route = $"/api/v2/empresas/{scope.CompanyId}/auditoria";
        async Task<Guid[]> Walk(int limit)
        {
            var ids = new List<Guid>();
            string? cursor = null;
            do
            {
                var response = await scope.Owner.Client.GetAsync($"{route}?limit={limit}{(cursor is null ? "" : $"&cursor={cursor}")}");
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                var page = (await response.Content.ReadFromJsonAsync<CompanyAuditPage>())!;
                Assert.True(page.Items.Count <= limit);
                Assert.All(page.Items, x => Assert.DoesNotContain("DespesaPessoal", x.Acao));
                ids.AddRange(page.Items.Select(x => x.Id));
                cursor = page.NextCursor;
            } while (cursor is not null);
            return ids.ToArray();
        }
        var before = await Walk(100);
        Assert.True(before.Length >= 2);
        await using (var db = Fixture.CreateContext())
        {
            var times = await db.AuditEvents.Where(x => x.EmpresaId == scope.CompanyId).Select(x => x.OccurredAt).ToArrayAsync();
            var anchors = times.Concat([DateTime.UtcNow.AddYears(1)]).ToArray();
            for (var index = 0; index < 40; index++)
                db.AuditEvents.Add(new AuditEvent
                {
                    ActorId = index % 2 == 0 ? scope.Professional.Id : scope.Owner.Id,
                    EmpresaId = scope.CompanyId,
                    ResourceId = index % 3 == 0 ? expense.Id : Guid.NewGuid(),
                    Action = index % 2 == 0 ? PersonalExpenseService.CreatedAction : PersonalExpenseService.MarkedPaidAction,
                    OccurredAt = anchors[index % anchors.Length].AddTicks(index % 5 - 2)
                });
            await db.SaveChangesAsync();
        }
        Assert.Equal(before, await Walk(100));
        Assert.Equal(before, await Walk(1));
        Assert.Equal(before, await Walk(2));
        var first = (await scope.Owner.Client.GetFromJsonAsync<CompanyAuditPage>($"{route}?limit=1"))!;
        Assert.Equal(before[0], Assert.Single(first.Items).Id);
    }

    [Fact]
    public async Task DeletionPreviewStaysUnintegratedAndExportIncludesExpenses()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var actor = await User(api);
        await data.Paid(actor.Id, null);
        const string preview = "/api/v2/minha-conta/previa-exclusao";
        const string export = "/api/v2/minha-conta/exportacao";
        var previewBefore = await GetJson(actor, preview);
        var exportBefore = await GetJson(actor, export);
        var expense = await Create(actor, Payload(category: "Categoria privada F2", description: "Descrição privada F2"));
        Assert.Equal(HttpStatusCode.OK, (await Pay(actor, expense.Id, Guid.NewGuid())).StatusCode);
        var previewAfter = await GetJson(actor, preview);
        var exportAfter = await GetJson(actor, export);
        foreach (var property in new[] { "blockers", "dependencies", "references", "canExecute", "eligibility" })
            Assert.Equal(previewBefore.GetProperty(property).GetRawText(), previewAfter.GetProperty(property).GetRawText());
        string[] Categories(JsonElement preview, bool withAudit) => preview.GetProperty("counts").EnumerateArray()
            .Where(x => withAudit || x.GetProperty("category").GetString() != "auditoria_conta").Select(x => x.GetRawText()).ToArray();
        Assert.Equal(Categories(previewBefore, false), Categories(previewAfter, false));
        Assert.Equal(previewBefore.GetProperty("counts").GetArrayLength(), previewAfter.GetProperty("counts").GetArrayLength());
        Assert.Contains(previewAfter.GetProperty("blockers").EnumerateArray(), x => x.GetProperty("code").GetString() == "FINANCEIRO_NAO_INTEGRADO");
        Assert.Contains(previewAfter.GetProperty("dependencies").EnumerateArray(), x =>
            x.GetProperty("code").GetString() == "financeiro" && x.GetProperty("status").GetString() == "nao_integrada");
        Assert.False(previewAfter.GetProperty("canExecute").GetBoolean());
        foreach (var property in exportBefore.EnumerateObject().Where(x => x.Name is not ("exportedAtUtc" or "expenses")))
            Assert.Equal(property.Value.GetRawText(), exportAfter.GetProperty(property.Name).GetRawText());
        var exported = Assert.Single(exportAfter.GetProperty("expenses").EnumerateArray());
        Assert.Equal(expense.Id, exported.GetProperty("id").GetGuid());
        Assert.Equal("Descrição privada F2", exported.GetProperty("description").GetString());
        Assert.DoesNotContain("privada F2", previewAfter.GetRawText());
        Assert.DoesNotContain(expense.Id.ToString(), previewAfter.GetRawText());
    }

    [Fact]
    public async Task PaginationFiltersOrdersAndRejectsForeignOrMalformedCursors()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var actor = await User(api);
        using var other = await User(api);
        await data.Paid(actor.Id, null);
        await data.Paid(other.Id, null);
        var created = new List<PersonalExpenseDto>();
        foreach (var date in new[] { "2026-10-01", "2026-10-03", "2026-10-03", "2026-09-30", "2026-10-02" })
            created.Add(await Create(actor, Payload(date: date)));
        var foreign = await Create(other, Payload(date: "2026-10-02"));
        foreach (var expense in new[] { created[1], created[3] })
            Assert.Equal(HttpStatusCode.OK, (await Pay(actor, expense.Id, Guid.NewGuid())).StatusCode);
        var expected = (await List(actor, "")).Items.Select(x => x.Id).ToArray();
        Assert.Equal(created.OrderByDescending(x => x.OccurrenceDate).ThenByDescending(x => x.Id).Select(x => x.Id), expected);
        Assert.DoesNotContain(foreign.Id, expected);
        var walked = new List<Guid>();
        string? cursor = null;
        do
        {
            var page = await List(actor, $"limit=2{(cursor is null ? "" : $"&cursor={cursor}")}");
            Assert.True(page.Items.Count <= 2);
            walked.AddRange(page.Items.Select(x => x.Id));
            cursor = page.NextCursor;
        } while (cursor is not null);
        Assert.Equal(expected, walked);
        var paid = await List(actor, "status=Paid&limit=1");
        Assert.All(paid.Items, x => Assert.Equal("Paid", x.Status));
        var paidRest = await List(actor, $"status=Paid&cursor={paid.NextCursor}");
        Assert.Equal(2, paid.Items.Count + paidRest.Items.Count);
        Assert.Null(paidRest.NextCursor);
        Assert.Equal(3, (await List(actor, "status=Planned")).Items.Count);
        Assert.All((await List(actor, "status=Planned")).Items, x => Assert.Equal("Planned", x.Status));
        var plannedCursor = (await List(actor, "status=Planned&limit=1")).NextCursor!;
        var otherCursor = (await List(other, "limit=1")).NextCursor;
        Assert.Null(otherCursor);
        string Craft(string text) => WebEncoders.Base64UrlEncode(Encoding.ASCII.GetBytes(text));
        var invalid = new[]
        {
            "limit=0", "limit=101", "limit=abc", "status=paid", "status=All", "cursor=%21%21",
            "cursor=" + Craft("garbage"),
            $"status=Paid&cursor={plannedCursor}",
            $"cursor={plannedCursor}",
            "cursor=" + Craft($"2|personal-expenses|{actor.Id:N}|-|{new DateOnly(2026, 10, 3).DayNumber}|{Guid.NewGuid():N}"),
            "cursor=" + Craft($"1|manual-receipts|{actor.Id:N}|-|{new DateOnly(2026, 10, 3).DayNumber}|{Guid.NewGuid():N}"),
            "cursor=" + Craft($"1|personal-expenses|{other.Id:N}|-|{new DateOnly(2026, 10, 3).DayNumber}|{Guid.NewGuid():N}"),
            "cursor=" + Craft($"1|personal-expenses|{actor.Id:N}|-|{new DateOnly(2026, 10, 3).DayNumber}|{Guid.Empty:N}"),
            "cursor=" + Craft($"1|personal-expenses|{actor.Id:N}|-|-5|{Guid.NewGuid():N}")
        };
        foreach (var query in invalid)
        {
            var response = await actor.Client.GetAsync($"{Path}?{query}");
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore, query);
        }
        var crafted = Craft($"1|personal-expenses|{actor.Id:N}|Planned|{new DateOnly(2026, 10, 2).DayNumber}|{Guid.Empty.ToString("N").Replace('0', 'f')}");
        var positioned = await List(actor, $"status=Planned&cursor={crafted}");
        Assert.Equal(created.Where(x => x.OccurrenceDate <= new DateOnly(2026, 10, 2) && x.Id != created[3].Id)
            .OrderByDescending(x => x.OccurrenceDate).ThenByDescending(x => x.Id).Select(x => x.Id), positioned.Items.Select(x => x.Id));
        Assert.DoesNotContain(positioned.Items, x => x.Id == foreign.Id);
    }

    [Fact]
    public async Task MigrationAddsEmptyExpenseStorageToFilledBaselineAndRefusesRollback()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var actor = await User(api);
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var baseline = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
        await baseline.GetService<IMigrator>().MigrateAsync(PreExpenseMigration);
        await using (var historical = HistoricalMigrationModel.CreateContext(connection,
            HistoricalMigrationModel.Target(baseline, PreExpenseMigration)))
        await using (var source = Fixture.CreateContext())
        {
            var actorId = actor.Id;
            HistoricalMigrationModel.AddRow(historical, typeof(Usuario).FullName!,
                await source.Users.AsNoTracking().SingleAsync(x => x.Id == actorId));
            await historical.SaveChangesAsync();
        }
        await baseline.GetService<IMigrator>().MigrateAsync(ExpenseMigration);
        Assert.False(baseline.Database.HasPendingModelChanges());
        var applied = (await baseline.Database.GetAppliedMigrationsAsync()).ToArray();
        Assert.EndsWith("_AddPersonalExpenses", applied[^1]);
        Assert.Empty(await baseline.Set<PersonalExpense>().ToArrayAsync());
        Assert.Equal(0, await baseline.Database.SqlQueryRaw<int>(
            "SELECT count(*)::int AS \"Value\" FROM \"PersonalExpensePayments\"").SingleAsync());
        Assert.True(await baseline.Users.AnyAsync(x => x.Id == actor.Id));
        var error = await Assert.ThrowsAsync<NotSupportedException>(() => baseline.GetService<IMigrator>().MigrateAsync(PreExpenseMigration));
        Assert.Contains("despesas", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(applied, await baseline.Database.GetAppliedMigrationsAsync());
        Assert.True(await baseline.Users.AnyAsync(x => x.Id == actor.Id));
        await baseline.GetService<IMigrator>().MigrateAsync(ExpenseMigration);
        Assert.Equal(applied, await baseline.Database.GetAppliedMigrationsAsync());
    }

    [Fact]
    public async Task PaidOnMigrationIsAdditiveAndRefusesRollbackOnceADateIsStored()
    {
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
        var migrator = db.GetService<IMigrator>();
        var target = db.Database.GetMigrations().Single(x => x.EndsWith("_AddPersonalExpensePaymentPaidOn"));
        var previous = db.Database.GetMigrations().TakeWhile(x => x != target).Last();
        await migrator.MigrateAsync(previous);
        await migrator.MigrateAsync(target);
        Assert.Equal(target, (await db.Database.GetAppliedMigrationsAsync()).Last());
        await migrator.MigrateAsync(previous);
        await migrator.MigrateAsync(target);
        var owner = Guid.NewGuid();
        var expense = Guid.NewGuid();
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "AspNetUsers" ("Id", "Nome", "AccessFailedCount", "EmailConfirmed", "LockoutEnabled", "PhoneNumberConfirmed", "TwoFactorEnabled")
            VALUES ({0}, 'Titular sintético', 0, false, false, false, false);
            INSERT INTO "PersonalExpenses" ("Id", "CommandId", "PersonalOwnerId", "CreatedById", "AmountCents", "Currency", "OccurrenceDate", "Category", "Description", "CreatedAtUtc")
            VALUES ({1}, {2}, {0}, {0}, 100, 'BRL', DATE '2026-10-10', 'Teste', 'Sintético', TIMESTAMPTZ '2026-10-10 12:00:00+00');
            INSERT INTO "PersonalExpensePayments" ("Id", "CommandId", "ExpenseId", "PersonalOwnerId", "PaidById", "PaidAtUtc", "PaidOn")
            VALUES ({3}, {4}, {1}, {0}, {0}, TIMESTAMPTZ '2026-10-10 13:00:00+00', DATE '2026-10-10');
            """, owner, expense, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var applied = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        var error = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync(previous));
        Assert.Contains("data de pagamento", error.MessageText);
        Assert.Equal(applied, await db.Database.GetAppliedMigrationsAsync());
    }

    [Fact]
    public async Task CreationCanCarryThePaymentDateInOneCommandAndLocalToday()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = FortalezaApi(data);
        using var actor = await User(api);
        data.Clock.Now = new DateTimeOffset(2026, 10, 1, 2, 30, 0, TimeSpan.Zero);
        await data.Paid(actor.Id, null, data.Clock.Now.UtcDateTime.AddDays(5));
        var payload = Payload(date: "2026-09-30");
        payload["paidOn"] = "2026-09-30";
        var command = payload["commandId"]!.GetValue<Guid>();
        var response = await Send(actor, Path, payload);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var created = await response.Content.ReadAsStringAsync();
        var expense = JsonSerializer.Deserialize<PersonalExpenseDto>(created, Web)!;
        Assert.Equal("Paid", expense.Status);
        Assert.Equal(new DateOnly(2026, 9, 30), expense.PaidOn);
        Assert.Equal(expense.CreatedAtUtc, expense.PaidAtUtc);
        await AssertSameEverywhere(actor, expense.Id, command, created, payload);
        foreach (var changed in new[] { "2026-09-29", null })
        {
            var other = Payload(command, date: "2026-09-30");
            if (changed is not null) other["paidOn"] = changed;
            await AssertCode(await Send(actor, Path, other), HttpStatusCode.Conflict, "EXPENSE_COMMAND_MISMATCH");
        }
        await AssertCode(await Pay(actor, expense.Id, Guid.NewGuid()), HttpStatusCode.Conflict, "EXPENSE_ALREADY_PAID");
        var tomorrow = Payload(date: "2026-09-30");
        tomorrow["paidOn"] = "2026-10-01";
        await AssertCode(await Send(actor, Path, tomorrow), HttpStatusCode.BadRequest, "EXPENSE_PAID_ON_INVALID");
        var ancient = Payload(date: "2026-09-30");
        ancient["paidOn"] = "1999-12-31";
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(actor, Path, ancient)).StatusCode);
        var advance = Payload(date: "2026-10-10");
        advance["paidOn"] = "2026-09-20";
        Assert.Equal(new DateOnly(2026, 9, 20), (await Create(actor, advance)).PaidOn);
        await using var db = Fixture.CreateContext();
        Assert.Equal(2, await db.Set<PersonalExpense>().CountAsync());
        var payment = await db.Set<PersonalExpensePayment>().SingleAsync(x => x.ExpenseId == expense.Id);
        Assert.Equal(command, payment.CommandId);
        Assert.Equal(new DateOnly(2026, 9, 30), payment.PaidOn);
        Assert.Equal(2, await db.AuditEvents.CountAsync(x => x.ResourceId == expense.Id));
        Assert.Equal(payment.PaidAtUtc, (await db.AuditEvents.SingleAsync(x =>
            x.ResourceId == expense.Id && x.Action == PersonalExpenseService.MarkedPaidAction)).OccurredAt);
    }

    [Fact]
    public async Task MarkingPaidAcceptsAPastDateDefaultsToLocalTodayAndReadsLegacyRows()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = FortalezaApi(data);
        using var actor = await User(api);
        data.Clock.Now = new DateTimeOffset(2026, 10, 1, 2, 30, 0, TimeSpan.Zero);
        await data.Paid(actor.Id, null, data.Clock.Now.UtcDateTime.AddDays(5));
        var first = await Create(actor, Payload(date: "2026-09-10"));
        var second = await Create(actor, Payload(date: "2026-09-11"));
        var legacy = await Create(actor, Payload(date: "2026-09-12"));
        await AssertCode(await PayOn(actor, first.Id, Guid.NewGuid(), "2026-10-01"), HttpStatusCode.BadRequest, "EXPENSE_PAID_ON_INVALID");
        var pay = Guid.NewGuid();
        var dated = await PayOn(actor, first.Id, pay, "2026-09-15");
        Assert.Equal(HttpStatusCode.OK, dated.StatusCode);
        var body = await dated.Content.ReadAsStringAsync();
        Assert.Contains("\"paidOn\":\"2026-09-15\"", body);
        Assert.Equal(body, await (await PayOn(actor, first.Id, pay, "2026-09-15")).Content.ReadAsStringAsync());
        Assert.Equal(body, await (await Pay(actor, first.Id, pay)).Content.ReadAsStringAsync());
        await AssertCode(await PayOn(actor, first.Id, pay, "2026-09-16"), HttpStatusCode.Conflict, "EXPENSE_COMMAND_MISMATCH");
        var today = (await (await Pay(actor, second.Id, Guid.NewGuid())).Content.ReadFromJsonAsync<PersonalExpenseDto>())!;
        Assert.Equal(new DateOnly(2026, 9, 30), today.PaidOn);
        await using (var db = Fixture.CreateContext())
        {
            db.Set<PersonalExpensePayment>().Add(new PersonalExpensePayment
            {
                CommandId = Guid.NewGuid(),
                ExpenseId = legacy.Id,
                PersonalOwnerId = actor.Id,
                PaidById = actor.Id,
                PaidAtUtc = new DateTime(2026, 10, 1, 2, 40, 0, DateTimeKind.Utc)
            });
            await db.SaveChangesAsync();
        }
        var read = (await actor.Client.GetFromJsonAsync<PersonalExpenseDto>($"{Path}/{legacy.Id}"))!;
        Assert.Equal("Paid", read.Status);
        Assert.Null(await LegacyPaidOn(legacy.Id));
        Assert.Equal(new DateOnly(2026, 9, 30), read.PaidOn);
    }

    private TestApi FortalezaApi(ManualReceiptTestData data) => new(Fixture.ConnectionString, services =>
    {
        services.RemoveAll<TimeProvider>();
        services.AddSingleton<TimeProvider>(data.Clock);
        services.PostConfigure<AgendaOptions>(options => options.TimeZoneId = "America/Fortaleza");
    });

    private async Task<DateOnly?> LegacyPaidOn(Guid expense)
    {
        await using var db = Fixture.CreateContext();
        return (await db.Set<PersonalExpensePayment>().SingleAsync(x => x.ExpenseId == expense)).PaidOn;
    }

    private static Task<HttpResponseMessage> PayOn(Actor actor, Guid expense, Guid command, string paidOn) =>
        actor.Client.PostAsJsonAsync($"{Path}/{expense}/marcar-paga", new { commandId = command, paidOn });

    private async Task AssertSameEverywhere(Actor actor, Guid id, Guid command, string expected, JsonObject payload)
    {
        var detail = await actor.Client.GetAsync($"{Path}/{id}");
        Assert.True(detail.Headers.CacheControl?.NoStore);
        Assert.Equal(expected, await detail.Content.ReadAsStringAsync());
        Assert.Equal(expected, Assert.Single((await GetJson(actor, Path)).GetProperty("items").EnumerateArray()).GetRawText());
        var lookup = await GetJson(actor, $"{Path}/comandos/{command}");
        Assert.Equal("Created", lookup.GetProperty("state").GetString());
        Assert.Equal(expected, lookup.GetProperty("expense").GetRawText());
        Assert.Equal(expected, await (await Send(actor, Path, payload)).Content.ReadAsStringAsync());
    }

    private static JsonObject Payload(Guid? command = null, long amount = 12345, string date = "2026-10-10",
        string category = "Alimentação", string description = "Mercado do mês") => new()
        {
            ["commandId"] = command ?? Guid.NewGuid(),
            ["amountCents"] = amount,
            ["occurrenceDate"] = date,
            ["category"] = category,
            ["description"] = description
        };

    private static Task<HttpResponseMessage> Send(Actor actor, string path, JsonObject payload) =>
        actor.Client.PostAsync(path, new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json"));

    private static Task<HttpResponseMessage> Pay(Actor actor, Guid expense, Guid command) =>
        actor.Client.PostAsJsonAsync($"{Path}/{expense}/marcar-paga", new { commandId = command });

    private static async Task<PersonalExpenseDto> Create(Actor actor, JsonObject payload)
    {
        var response = await Send(actor, Path, payload);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        return (await response.Content.ReadFromJsonAsync<PersonalExpenseDto>())!;
    }

    private static async Task<PersonalExpensePageDto> List(Actor actor, string query)
    {
        var response = await actor.Client.GetAsync($"{Path}?{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        return (await response.Content.ReadFromJsonAsync<PersonalExpensePageDto>())!;
    }

    private static async Task<JsonElement> GetJson(Actor actor, string path)
    {
        var response = await actor.Client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<string?> Code(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString();

    private static async Task AssertCode(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal(code, await Code(response));
    }

    private async Task<string> SqlState(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        return (await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync())).SqlState;
    }

    private async Task AssertNoFacts()
    {
        await using var db = Fixture.CreateContext();
        Assert.Empty(await db.Set<PersonalExpense>().ToArrayAsync());
        Assert.Empty(await db.Set<PersonalExpensePayment>().ToArrayAsync());
        Assert.Empty(await db.AuditEvents.Where(x => x.Action.StartsWith("DespesaPessoal.")).ToArrayAsync());
    }

    private sealed class Rendezvous(string marker) : DbCommandInterceptor
    {
        private readonly TaskCompletionSource _both = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _arrivals;
        public bool Enabled { get; set; }
        public int Arrivals => _arrivals;

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            await WaitAsync(command, ct);
            return result;
        }

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
        {
            await WaitAsync(command, ct);
            return result;
        }

        private async Task WaitAsync(DbCommand command, CancellationToken ct)
        {
            if (!Enabled || !command.CommandText.Contains(marker, StringComparison.Ordinal)) return;
            if (Interlocked.Increment(ref _arrivals) == 2) _both.TrySetResult();
            await _both.Task.WaitAsync(TimeSpan.FromSeconds(15), ct);
        }
    }
}

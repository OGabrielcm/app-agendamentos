using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Privacy;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class AccountErasureTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static string ErasurePath(Guid user) => $"/api/v2/administracao/contas/{user}/exclusao";
    private static string PreviewPath(Guid user) => $"{ErasurePath(user)}/previa";
    private static string CommandPath(Guid user, Guid command) => $"{ErasurePath(user)}/comandos/{command}";

    private ManualReceiptTestData NewData()
    {
        var data = new ManualReceiptTestData(Fixture);
        var now = DateTime.UtcNow;
        data.Clock.Now = new DateTimeOffset(new DateTime(now.Ticks - now.Ticks % 10, DateTimeKind.Utc));
        data.AgendaTime.Now = data.Clock.Now;
        return data;
    }

    private async Task<ManualReceiptTestData.Actor> Manager(TestApi api)
    {
        var (user, email, password) = await api.AccountAsync();
        await using (var db = Fixture.CreateContext())
            await db.Users.Where(x => x.Id == user.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.CanManageUsers, true));
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        return new(client, user.Id, email, null, DateTime.UtcNow.AddHours(1));
    }

    private static string Today(ManualReceiptTestData data) =>
        DateOnly.FromDateTime(data.AgendaTime.Now.UtcDateTime).ToString("yyyy-MM-dd");

    private static JsonObject Input(string email, string requestedOn, bool refund = false, string? delay = null,
        Guid? command = null)
    {
        var body = new JsonObject
        {
            ["commandId"] = command ?? Guid.NewGuid(),
            ["requestedOn"] = requestedOn,
            ["emailConfirmation"] = email,
            ["paidCycleRefundHandled"] = refund
        };
        if (delay is not null) body["delayReason"] = delay;
        return body;
    }

    private static Task<HttpResponseMessage> Post(HttpClient client, string path, JsonObject body) =>
        client.PostAsync(path, new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"));

    private static async Task<T> Ok<T>(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{(int)response.StatusCode}: {body}");
        Assert.True(response.Headers.CacheControl?.NoStore);
        return JsonSerializer.Deserialize<T>(body, Web)!;
    }

    private static async Task Rejected(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(status == response.StatusCode, $"{(int)response.StatusCode}: {body}");
        Assert.True(code == JsonDocument.Parse(body).RootElement.GetProperty("codigo").GetString(), body);
    }

    private async Task<(ManualReceiptTestData.Scope Scope, Guid Booking)> FullAccount(ManualReceiptTestData data, TestApi api)
    {
        var scope = await data.Personal(api);
        var owner = scope.Owner.Client;
        await data.Paid(scope.Owner.Id, null);
        await data.Paid(scope.Owner.Id, null, start: data.Clock.Now.UtcDateTime.AddDays(-40),
            end: data.Clock.Now.UtcDateTime.AddDays(-10));
        var booking = await data.Book(scope, "10:00");
        var preview = await ManualReceiptTestData.Preview(scope.Owner, booking);
        await ManualReceiptTestData.Confirm(scope.Owner, booking, ManualReceiptTestData.Input(preview, scope.Owner, "Personal"));
        await data.Outcome(scope, await data.Book(scope, "11:00", conclude: false), "cancelar");

        var expenseResponse = await owner.PostAsJsonAsync("/api/v2/particular/despesas", new
        {
            commandId = Guid.NewGuid(),
            amountCents = 4500L,
            occurrenceDate = DateOnly.FromDateTime(data.Clock.Now.UtcDateTime),
            category = "Material",
            description = "Compra de material"
        });
        Assert.Equal(HttpStatusCode.OK, expenseResponse.StatusCode);
        var expense = (await expenseResponse.Content.ReadFromJsonAsync<PersonalExpenseDto>())!;
        Assert.Equal(HttpStatusCode.OK, (await owner.PostAsJsonAsync(
            $"/api/v2/particular/despesas/{expense.Id}/marcar-paga", new { commandId = Guid.NewGuid() })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.PutAsJsonAsync("/api/v2/financeiro/chave-pix",
            new UpdatePixKeyInput("(85) 99999-1234"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.PutAsJsonAsync("/api/v2/minha-conta/perfil",
            new UpdateProfessionalProfileInput("Pessoa que sai", "(85) 98888-1234", "Manicure"))).StatusCode);
        (await owner.PostAsJsonAsync("/api/v2/particular/bloqueios", new
        {
            date = scope.Date.AddDays(3),
            startTime = "08:00",
            endTime = "12:00",
            reason = "Curso"
        })).EnsureSuccessStatusCode();
        await MergedReview(scope.Owner.Id);
        await using (var db = Fixture.CreateContext())
        {
            db.AuditEvents.Add(new AuditEvent { ActorId = scope.Owner.Id, Action = "Conta.Teste", OccurredAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
        }
        return (scope, booking);
    }

    private async Task MergedReview(Guid owner)
    {
        var customers = new[]
        {
            new ContextCustomer { PersonalOwnerId = owner, RegisteredById = owner, Name = "Origem", Email = "dup@example.test", Mobile = "11911111111" },
            new ContextCustomer { PersonalOwnerId = owner, RegisteredById = owner, Name = "Sobrevivente", Email = "dup@example.test", Mobile = "11911111111" }
        }.OrderBy(x => x.Id.ToString("N"), StringComparer.Ordinal).ToArray();
        var review = new CustomerDuplicateReview
        {
            PersonalOwnerId = owner,
            FirstCustomer = customers[0],
            SecondCustomer = customers[1],
            EmailMatches = true,
            MobileMatches = true,
            Status = CustomerDuplicateReviewStatus.Merged,
            CreatedAtUtc = DateTime.UtcNow.AddHours(-2),
            InitialDetectedById = owner,
            DecidedAtUtc = DateTime.UtcNow.AddHours(-1),
            DecidedById = owner,
            SurvivorCustomerId = customers[1].Id,
            NameSourceCustomerId = customers[0].Id,
            EmailSourceCustomerId = customers[1].Id,
            MobileSourceCustomerId = customers[0].Id,
            ActiveSourceCustomerId = customers[1].Id
        };
        await using var db = Fixture.CreateContext();
        db.CustomerDuplicateReviews.Add(review);
        db.CustomerIdentityMergeMembers.AddRange(
            new CustomerIdentityMergeMember { Customer = customers[0], Review = review, Role = CustomerIdentityMergeRole.Source },
            new CustomerIdentityMergeMember { Customer = customers[1], Review = review, Role = CustomerIdentityMergeRole.Survivor });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Erasure_deletes_account_data_keeps_paid_cycles_and_anonymizes_the_user()
    {
        var data = NewData();
        await using var api = data.Api();
        using var manager = await Manager(api);
        var (scope, _) = await FullAccount(data, api);
        using var _scope = scope;
        var (bystander, _) = await FullAccount(data, api);
        using var _bystander = bystander;
        var user = scope.Owner.Id;

        var preview = await Ok<AccountErasurePreviewDto>(await manager.Client.GetAsync(PreviewPath(user)));
        Assert.False(preview.Erased);
        Assert.Empty(preview.Blockers);
        Assert.NotNull(preview.ActivePaidCycleEndsAtUtc);
        foreach (var category in new[] { "reservas", "recebimentos", "retratos_financeiros", "clientes", "servicos",
                     "despesas", "pagamentos_despesa", "bloqueios", "configuracao_pagamento", "perfil_profissional",
                     "revisoes_clientes", "membros_mesclagem", "auditoria" })
            Assert.True(preview.Deleted.Single(x => x.Category == category).Count > 0, category);
        Assert.Equal(2, preview.Kept.Single(x => x.Category == "ciclos_pagos").Count);

        await Rejected(await Post(manager.Client, ErasurePath(user), Input(scope.Owner.Email, Today(data))),
            HttpStatusCode.Conflict, "DEVOLUCAO_NAO_CONFIRMADA");

        var command = Guid.NewGuid();
        var body = Input(scope.Owner.Email.ToUpperInvariant(), Today(data), refund: true, command: command);
        var result = await Ok<AccountErasureResultDto>(await Post(manager.Client, ErasurePath(user), body));
        Assert.Equal(scope.Owner.Email, result.RequesterEmail);
        Assert.Equal(2, result.Kept.Single(x => x.Category == "ciclos_pagos").Count);

        var after = await Ok<AccountErasurePreviewDto>(await manager.Client.GetAsync(PreviewPath(user)));
        Assert.True(after.Erased);
        Assert.All(after.Deleted, x => Assert.Equal(0, x.Count));
        Assert.Equal("CONTA_JA_EXCLUIDA", Assert.Single(after.Blockers).Code);

        await using (var db = Fixture.CreateContext())
        {
            var row = await db.Users.AsNoTracking().SingleAsync(x => x.Id == user);
            Assert.Equal(AccountErasureService.ErasedName, row.Nome);
            Assert.Equal($"excluida-{user:N}@{AccountErasureService.ErasedDomain}", row.Email);
            Assert.Null(row.PasswordHash);
            Assert.Null(row.PhoneNumber);
            Assert.False(row.AccessEnabled);
            Assert.Null(row.PrivacyNoticeVersion);
            Assert.Equal(2, await db.Set<SubscriptionPaidCycle>().IgnoreQueryFilters().CountAsync(x => x.PersonalOwnerId == user));
            var record = await db.Set<AccountErasureRecord>().SingleAsync(x => x.UserId == user);
            Assert.Equal(manager.Id, record.ActorId);
            Assert.Equal(scope.Owner.Email, record.RequesterEmail);
            Assert.True(await db.AuditEvents.AnyAsync(x => x.Action == AccountErasureAuditActions.Erased && x.ResourceId == record.Id));
            Assert.False(await db.AuditEvents.AnyAsync(x => x.ActorId == user || x.ResourceId == user));

            // A outra conta fica intacta.
            Assert.True(await db.ContextBookings.AnyAsync(x => x.PersonalOwnerId == bystander.Owner.Id));
            Assert.True(await db.Set<PersonalExpense>().AnyAsync(x => x.PersonalOwnerId == bystander.Owner.Id));
            Assert.True(await db.CustomerDuplicateReviews.AnyAsync(x => x.PersonalOwnerId == bystander.Owner.Id));
        }

        // A sessão antiga e o login com a senha antiga deixam de funcionar.
        Assert.Equal(HttpStatusCode.Unauthorized, (await scope.Owner.Client.GetAsync("/api/v2/minha-conta/perfil")).StatusCode);
        using var anonymous = api.CreateClient();
        Assert.False((await anonymous.PostAsJsonAsync("/api/auth/login",
            new { email = scope.Owner.Email, senha = "qualquer" })).IsSuccessStatusCode);

        // O mesmo comando devolve o mesmo resultado; outro comando encontra a conta excluída.
        var replay = await Ok<AccountErasureResultDto>(await Post(manager.Client, ErasurePath(user), body));
        Assert.Equal(result.CompletedAtUtc, replay.CompletedAtUtc);
        await Rejected(await Post(manager.Client, ErasurePath(user),
            Input(scope.Owner.Email, Today(data), refund: true, delay: "Outro motivo qualquer", command: command)),
            HttpStatusCode.Conflict, "COMANDO_REUTILIZADO");
        await Rejected(await Post(manager.Client, ErasurePath(user), Input(scope.Owner.Email, Today(data), refund: true)),
            HttpStatusCode.Conflict, "CONTA_JA_EXCLUIDA");
        var lookup = await Ok<AccountErasureCommandDto>(await manager.Client.GetAsync(CommandPath(user, command)));
        Assert.Equal("Erased", lookup.State);
        Assert.Equal("NotFound", (await Ok<AccountErasureCommandDto>(
            await manager.Client.GetAsync(CommandPath(user, Guid.NewGuid())))).State);
    }

    [Fact]
    public async Task Blockers_and_input_rules_refuse_the_erasure_without_changing_anything()
    {
        var data = NewData();
        await using var api = data.Api();
        using var manager = await Manager(api);
        using var scope = await data.Personal(api);
        var user = scope.Owner.Id;
        var today = DateOnly.FromDateTime(data.AgendaTime.Now.UtcDateTime);

        await Rejected(await Post(manager.Client, ErasurePath(manager.Id), Input(manager.Email, Today(data))),
            HttpStatusCode.Conflict, "CONTA_PROPRIA");
        await Rejected(await Post(manager.Client, ErasurePath(user), Input("outra@example.test", Today(data))),
            HttpStatusCode.Conflict, "EMAIL_NAO_CONFERE");
        await Rejected(await Post(manager.Client, ErasurePath(user),
            Input(scope.Owner.Email, today.AddDays(1).ToString("yyyy-MM-dd"))), HttpStatusCode.Conflict, "PRAZO_DO_PEDIDO");
        await Rejected(await Post(manager.Client, ErasurePath(user),
            Input(scope.Owner.Email, today.AddDays(-16).ToString("yyyy-MM-dd"))), HttpStatusCode.Conflict, "PRAZO_DO_PEDIDO");
        await Rejected(await Post(manager.Client, ErasurePath(user),
            Input(scope.Owner.Email, Today(data), delay: "curto")), HttpStatusCode.BadRequest, "DADOS_INVALIDOS");

        var future = await data.Book(scope, "15:00", conclude: false);
        await Rejected(await Post(manager.Client, ErasurePath(user), Input(scope.Owner.Email, Today(data))),
            HttpStatusCode.Conflict, "ATENDIMENTOS_FUTUROS");
        var preview = await Ok<AccountErasurePreviewDto>(await manager.Client.GetAsync(PreviewPath(user)));
        Assert.Contains(preview.Blockers, x => x.Code == "ATENDIMENTOS_FUTUROS");
        await data.Outcome(scope, future, "cancelar");

        var company = await scope.Owner.Client.PostAsJsonAsync("/api/v2/empresas", new { nome = "Empresa da conta" });
        Assert.Equal(HttpStatusCode.Created, company.StatusCode);
        await Rejected(await Post(manager.Client, ErasurePath(user), Input(scope.Owner.Email, Today(data))),
            HttpStatusCode.Conflict, "CONTA_COM_EMPRESA");

        using var other = await ManualReceiptTestData.User(api);
        await using (var db = Fixture.CreateContext())
            await db.Users.Where(x => x.Id == other.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.CanManageUsers, true));
        await Rejected(await Post(manager.Client, ErasurePath(other.Id), Input(other.Email, Today(data))),
            HttpStatusCode.Conflict, "CONTA_ADMINISTRADORA");
        await Rejected(await Post(manager.Client, ErasurePath(Guid.NewGuid()), Input(other.Email, Today(data))),
            HttpStatusCode.NotFound, "RECURSO_NAO_ENCONTRADO");

        await using (var db = Fixture.CreateContext())
        {
            Assert.False(await db.Set<AccountErasureRecord>().AnyAsync(x => x.UserId == user || x.UserId == other.Id));
            Assert.Equal(scope.Owner.Email, await db.Users.Where(x => x.Id == user).Select(x => x.Email).SingleAsync());
        }
    }

    [Fact]
    public async Task Late_request_needs_a_delay_reason_that_is_recorded()
    {
        var data = NewData();
        await using var api = data.Api();
        using var manager = await Manager(api);
        using var scope = await data.Personal(api);
        var late = DateOnly.FromDateTime(data.AgendaTime.Now.UtcDateTime).AddDays(-20).ToString("yyyy-MM-dd");

        var result = await Ok<AccountErasureResultDto>(await Post(manager.Client, ErasurePath(scope.Owner.Id),
            Input(scope.Owner.Email, late, delay: "Pedido chegou na caixa de spam")));
        Assert.Equal(late, result.RequestedOn);
        Assert.Equal("Pedido chegou na caixa de spam", result.DelayReason);
    }

    [Fact]
    public async Task Only_a_current_account_manager_can_preview_or_erase()
    {
        var data = NewData();
        await using var api = data.Api();
        using var scope = await data.Personal(api);
        using var other = await ManualReceiptTestData.User(api);

        Assert.Equal(HttpStatusCode.Forbidden, (await other.Client.GetAsync(PreviewPath(scope.Owner.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(other.Client, ErasurePath(scope.Owner.Id),
            Input(scope.Owner.Email, Today(data)))).StatusCode);
        using var anonymous = api.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(PreviewPath(scope.Owner.Id))).StatusCode);
    }

    [Fact]
    public async Task Database_still_blocks_deleting_financial_facts_outside_an_erasure_of_their_owner()
    {
        var data = NewData();
        await using var api = data.Api();
        var (scope, _) = await FullAccount(data, api);
        using var _scope = scope;
        var owner = scope.Owner.Id;

        foreach (var (sql, setting) in new (string, string?)[]
                 {
                     ("DELETE FROM \"PersonalExpenses\" WHERE \"PersonalOwnerId\" = @u", null),
                     ("DELETE FROM \"PersonalExpensePayments\" WHERE \"PersonalOwnerId\" = @u", Guid.NewGuid().ToString("D")),
                     ("DELETE FROM \"CustomerIdentityMergeMember\" WHERE \"ReviewId\" IN (SELECT \"Id\" FROM \"RevisoesClientesSemelhantes\" WHERE \"PersonalOwnerId\" = @u)", null),
                     ("DELETE FROM \"CustomerIdentityMergeMember\" WHERE \"ReviewId\" IN (SELECT \"Id\" FROM \"RevisoesClientesSemelhantes\" WHERE \"PersonalOwnerId\" = @u)", ""),
                     ("DELETE FROM \"RevisoesClientesSemelhantes\" WHERE \"PersonalOwnerId\" = @u", null),
                     ("DELETE FROM \"PersonalExpenses\" WHERE \"PersonalOwnerId\" = @u", ""),
                     ("DELETE FROM \"RevisoesClientesSemelhantes\" WHERE \"PersonalOwnerId\" = @u", Guid.NewGuid().ToString("D")),
                     ("UPDATE \"PersonalExpenses\" SET \"Description\" = 'x' WHERE \"PersonalOwnerId\" = @u", owner.ToString("D")),
                 })
        {
            await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
            await connection.OpenAsync();
            await using var transaction = await connection.BeginTransactionAsync();
            if (setting is not null)
            {
                await using var set = new NpgsqlCommand("SELECT set_config('app.account_erasure_user', @s, true)", connection, transaction);
                set.Parameters.AddWithValue("s", setting);
                await set.ExecuteNonQueryAsync();
            }
            await using var command = new NpgsqlCommand(sql, connection, transaction);
            command.Parameters.AddWithValue("u", owner);
            var error = await Record.ExceptionAsync(() => command.ExecuteNonQueryAsync());
            Assert.True(error is PostgresException { SqlState: PostgresErrorCodes.CheckViolation } postgres &&
                postgres.MessageText.Contains("immutable", StringComparison.Ordinal), $"{sql}: {error?.Message}");
        }
    }

    [Fact]
    public async Task Erasure_record_is_append_only()
    {
        var data = NewData();
        await using var api = data.Api();
        using var manager = await Manager(api);
        using var scope = await data.Personal(api);
        await Ok<AccountErasureResultDto>(await Post(manager.Client, ErasurePath(scope.Owner.Id),
            Input(scope.Owner.Email, Today(data))));

        await using var db = Fixture.CreateContext();
        foreach (var sql in new[]
                 {
                     "UPDATE \"AccountErasureRecords\" SET \"RequesterEmail\" = 'x@y.z' WHERE \"UserId\" = {0}",
                     "DELETE FROM \"AccountErasureRecords\" WHERE \"UserId\" = {0}"
                 })
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() =>
                db.Database.ExecuteSqlRawAsync(sql, scope.Owner.Id));
            Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        }
    }

    [Fact]
    public async Task Erased_account_cannot_be_reactivated_or_receive_new_data()
    {
        var data = NewData();
        await using var api = data.Api();
        using var manager = await Manager(api);
        using var scope = await data.Personal(api);
        var user = scope.Owner.Id;
        await Ok<AccountErasureResultDto>(await Post(manager.Client, ErasurePath(user), Input(scope.Owner.Email, Today(data))));

        await Rejected(await manager.Client.PutAsJsonAsync($"/api/contas/{user}", new { habilitada = true, gerenciaContas = true }),
            HttpStatusCode.Conflict, "CONTA_EXCLUIDA");
        await Rejected(await manager.Client.PostAsync($"/api/contas/{user}/link", null),
            HttpStatusCode.Conflict, "CONTA_EXCLUIDA");
        await Rejected(await Post(manager.Client, $"/api/v2/administracao/contas/{user}/ciclos-pagos", new JsonObject
        {
            ["commandId"] = Guid.NewGuid(),
            ["startsAtUtc"] = CompanyPaidCyclePayload.Format(data.Clock.Now.UtcDateTime),
            ["endsAtUtc"] = CompanyPaidCyclePayload.Format(data.Clock.Now.UtcDateTime.AddDays(30)),
            ["evidenceReference"] = "PIX-" + Guid.NewGuid().ToString("N")
        }), HttpStatusCode.Conflict, "CONTA_EXCLUIDA");

        // Um pedido que já passou pela autenticação antes da exclusão não consegue gravar depois dela.
        await using var db = Fixture.CreateContext();
        foreach (var sql in new[]
                 {
                     "INSERT INTO \"ClientesContextuais\" (\"Id\", \"PersonalOwnerId\", \"RegisteredById\", \"Name\", \"Email\", \"Mobile\", \"Active\") VALUES (gen_random_uuid(), {0}, {0}, 'Cliente tardio', 'tardio@example.test', '11900000000', true)",
                     "UPDATE \"AspNetUsers\" SET \"AccessEnabled\" = true WHERE \"Id\" = {0}",
                 })
        {
            var error = await Record.ExceptionAsync(() => db.Database.ExecuteSqlRawAsync(sql, user));
            Assert.True(error is PostgresException { SqlState: PostgresErrorCodes.CheckViolation } postgres &&
                postgres.MessageText.Contains("Erased accounts", StringComparison.Ordinal), $"{sql}: {error?.Message}");
        }
    }

    [Fact]
    public async Task Former_admin_with_payment_history_is_blocked_in_the_preview()
    {
        var data = NewData();
        await using var api = data.Api();
        using var manager = await Manager(api);
        using var target = await data.Personal(api);
        using var formerAdmin = await Manager(api);
        await Ok<AccountErasureResultDto>(await Post(formerAdmin.Client, ErasurePath(target.Owner.Id),
            Input(target.Owner.Email, Today(data))));
        await using (var db = Fixture.CreateContext())
            await db.Users.Where(x => x.Id == formerAdmin.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.CanManageUsers, false));

        var preview = await Ok<AccountErasurePreviewDto>(await manager.Client.GetAsync(PreviewPath(formerAdmin.Id)));
        Assert.Contains(preview.Blockers, x => x.Code == "CONTA_COM_HISTORICO_ADMINISTRATIVO");
        await Rejected(await Post(manager.Client, ErasurePath(formerAdmin.Id), Input(formerAdmin.Email, Today(data))),
            HttpStatusCode.Conflict, "CONTA_COM_HISTORICO_ADMINISTRATIVO");
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Agendamentos.Api.Finance;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class PersonalPaidCycleTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static string CyclesPath(Guid user) => $"/api/v2/administracao/contas/{user}/ciclos-pagos";
    private static string AnnulPath(Guid user, Guid cycle) => $"{CyclesPath(user)}/{cycle}/anulacao";
    private static string CommandPath(Guid user, Guid command) => $"{CyclesPath(user)}/comandos/{command}";
    private static string Iso(DateTime instant) => CompanyPaidCyclePayload.Format(instant);
    private static DateTime Micro(DateTime instant) => new(instant.Ticks - instant.Ticks % 10, DateTimeKind.Utc);

    private ManualReceiptTestData NewData()
    {
        var data = new ManualReceiptTestData(Fixture);
        data.Clock.Now = new DateTimeOffset(Micro(DateTime.UtcNow));
        data.AgendaTime.Now = data.Clock.Now;
        return data;
    }

    private async Task<(HttpClient Client, Guid Id)> Person(TestApi api, bool manager = false)
    {
        var (user, email, password) = await api.AccountAsync();
        if (manager)
            await using (var db = Fixture.CreateContext())
                await db.Users.Where(x => x.Id == user.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.CanManageUsers, true));
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        return (client, user.Id);
    }

    private static JsonObject Registration(DateTime start, DateTime end, string? evidence = null, Guid? command = null) => new()
    {
        ["commandId"] = command ?? Guid.NewGuid(),
        ["startsAtUtc"] = Iso(start),
        ["endsAtUtc"] = Iso(end),
        ["evidenceReference"] = evidence ?? "PIX-" + Guid.NewGuid().ToString("N")
    };

    private static JsonObject Annulment(string reason = "Pagamento devolvido ao cliente", Guid? command = null) => new()
    {
        ["commandId"] = command ?? Guid.NewGuid(),
        ["reason"] = reason
    };

    private static Task<HttpResponseMessage> Post(HttpClient client, string path, JsonObject body) =>
        client.PostAsync(path, new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"));

    private static async Task<PersonalPaidCycleDto> Ok(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        return JsonSerializer.Deserialize<PersonalPaidCycleDto>(await response.Content.ReadAsStringAsync(), Web)!;
    }

    private static async Task Rejected(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(status == response.StatusCode, $"{(int)response.StatusCode}: {body}");
        Assert.True(code == JsonDocument.Parse(body).RootElement.GetProperty("codigo").GetString(), body);
    }

    private static async Task<PlanEntitlementDto> Rights(HttpClient owner) =>
        (await owner.GetFromJsonAsync<PlanEntitlementDto>("/api/v2/particular/direitos"))!;

    private async Task<(int Cycles, int Commands, int Annulments, int Audits)> Facts(Guid user)
    {
        await using var db = Fixture.CreateContext();
        var cycles = await db.Set<SubscriptionPaidCycle>().IgnoreQueryFilters().Where(x => x.PersonalOwnerId == user)
            .Select(x => x.Id).ToArrayAsync();
        return (cycles.Length,
            await db.Set<PersonalPaidCycleCommand>().CountAsync(x => x.UserId == user),
            await db.Set<PersonalPaidCycleAnnulment>().CountAsync(x => x.UserId == user),
            await db.AuditEvents.CountAsync(x => PersonalPaidCycleAuditActions.All.Contains(x.Action) &&
                x.ResourceId != null && cycles.Contains(x.ResourceId.Value)));
    }

    [Fact]
    public async Task RegistrationTurnsThePlanPaidReplaysAndCanBeAnnulled()
    {
        var data = NewData();
        await using var api = data.Api();
        var admin = await Person(api, manager: true);
        var owner = await Person(api);
        Assert.Equal("Free", (await Rights(owner.Client)).State);

        var now = data.Clock.Now.UtcDateTime;
        var body = Registration(now, now.AddMonths(1), "PIX-PESSOAL-0001");
        var cycle = await Ok(await Post(admin.Client, CyclesPath(owner.Id), body));
        Assert.Equal(owner.Id, cycle.UserId);
        Assert.Equal("ApprovedPayment", cycle.Origin);
        Assert.Equal(Iso(now), cycle.StartsAtUtc);
        Assert.Null(cycle.Annulment);
        var paid = await Rights(owner.Client);
        Assert.Equal("Paid", paid.State);
        Assert.Null(paid.MonthlyBookingLimit);

        var replay = await Ok(await Post(admin.Client, CyclesPath(owner.Id), body));
        Assert.Equal(cycle.Id, replay.Id);
        Assert.Equal((1, 1, 0, 1), await Facts(owner.Id));
        var lookup = await admin.Client.GetFromJsonAsync<PersonalPaidCycleCommandDto>(
            CommandPath(owner.Id, body["commandId"]!.GetValue<Guid>()), Web);
        Assert.Equal("Applied", lookup!.State);
        Assert.Equal(cycle.Id, lookup.Cycle!.Id);
        var list = await admin.Client.GetFromJsonAsync<PersonalPaidCycleListDto>(CyclesPath(owner.Id), Web);
        Assert.Equal(cycle.Id, list!.ActiveCycleId);
        Assert.Single(list.Items);

        var changed = Registration(now, now.AddMonths(2), "PIX-PESSOAL-0001", body["commandId"]!.GetValue<Guid>());
        await Rejected(await Post(admin.Client, CyclesPath(owner.Id), changed), HttpStatusCode.Conflict,
            "PAID_CYCLE_COMMAND_MISMATCH");

        var annulBody = Annulment();
        var annulled = await Ok(await Post(admin.Client, AnnulPath(owner.Id, cycle.Id), annulBody));
        Assert.Equal("Pagamento devolvido ao cliente", annulled.Annulment!.Reason);
        Assert.Equal("Free", (await Rights(owner.Client)).State);
        Assert.Equal(annulled.Id, (await Ok(await Post(admin.Client, AnnulPath(owner.Id, cycle.Id), annulBody))).Id);
        await Rejected(await Post(admin.Client, AnnulPath(owner.Id, cycle.Id), Annulment()), HttpStatusCode.Conflict,
            "PAID_CYCLE_ALREADY_ANNULLED");
        Assert.Equal((1, 1, 1, 2), await Facts(owner.Id));

        var again = await Ok(await Post(admin.Client, CyclesPath(owner.Id), Registration(now, now.AddMonths(1))));
        Assert.NotEqual(cycle.Id, again.Id);
        Assert.Equal("Paid", (await Rights(owner.Client)).State);
    }

    [Fact]
    public async Task OnlyACurrentAccountManagerReachesTheEndpoints()
    {
        var data = NewData();
        await using var api = data.Api();
        var owner = await Person(api);
        var other = await Person(api);
        var now = data.Clock.Now.UtcDateTime;
        Assert.Equal(HttpStatusCode.Forbidden,
            (await Post(owner.Client, CyclesPath(owner.Id), Registration(now, now.AddMonths(1)))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.Client.GetAsync(CyclesPath(owner.Id))).StatusCode);
        using var anonymous = api.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(CyclesPath(owner.Id))).StatusCode);
        Assert.Equal("Free", (await Rights(owner.Client)).State);
        Assert.Equal((0, 0, 0, 0), await Facts(owner.Id));
    }

    [Fact]
    public async Task RulesRejectOverlapsDuplicatesUnknownAccountsAndLooseRenewals()
    {
        var data = NewData();
        await using var api = data.Api();
        var admin = await Person(api, manager: true);
        var owner = await Person(api);
        var second = await Person(api);
        var now = data.Clock.Now.UtcDateTime;
        var first = await Ok(await Post(admin.Client, CyclesPath(owner.Id), Registration(now, now.AddMonths(1), "PIX-REGRAS-1")));

        await Rejected(await Post(admin.Client, CyclesPath(owner.Id), Registration(now, now.AddDays(10))),
            HttpStatusCode.Conflict, "PAID_CYCLE_OVERLAP");
        await Rejected(await Post(admin.Client, CyclesPath(second.Id), Registration(now, now.AddMonths(1), "PIX-REGRAS-1")),
            HttpStatusCode.Conflict, "PAID_CYCLE_EVIDENCE_DUPLICATE");
        await Rejected(await Post(admin.Client, CyclesPath(owner.Id),
                Registration(DateTime.Parse(first.EndsAtUtc).ToUniversalTime().AddDays(1), now.AddMonths(3))),
            HttpStatusCode.Conflict, "PAID_CYCLE_FUTURE_START_NOT_ADJACENT");
        await Rejected(await Post(admin.Client, CyclesPath(owner.Id), Registration(now.AddHours(-1), now.AddMonths(1))),
            HttpStatusCode.BadRequest, "CYCLE_INTERVAL_INVALID");
        Assert.Equal(HttpStatusCode.NotFound,
            (await Post(admin.Client, CyclesPath(Guid.NewGuid()), Registration(now, now.AddMonths(1)))).StatusCode);

        var end = DateTime.Parse(first.EndsAtUtc, null, System.Globalization.DateTimeStyles.AdjustToUniversal);
        var renewal = await Ok(await Post(admin.Client, CyclesPath(owner.Id), Registration(end, end.AddMonths(1))));
        Assert.Equal(first.EndsAtUtc, renewal.StartsAtUtc);

        await using (var db = Fixture.CreateContext())
            await db.Users.Where(x => x.Id == second.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.PendingSignup, true)
                .SetProperty(x => x.SignupRequestedAtUtc, DateTime.UtcNow).SetProperty(x => x.SignupCreatedAtUtc, DateTime.UtcNow)
                .SetProperty(x => x.PasswordHash, (string?)null).SetProperty(x => x.EmailConfirmed, false));
        Assert.Equal(HttpStatusCode.NotFound,
            (await Post(admin.Client, CyclesPath(second.Id), Registration(now, now.AddMonths(1)))).StatusCode);
    }

    [Fact]
    public async Task DatabaseRejectsAnnulmentWithoutProofAndKeepsFactsAppendOnly()
    {
        var data = NewData();
        await using var api = data.Api();
        var admin = await Person(api, manager: true);
        var owner = await Person(api);
        var now = data.Clock.Now.UtcDateTime;
        var cycle = await Ok(await Post(admin.Client, CyclesPath(owner.Id), Registration(now, now.AddMonths(1))));

        await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync();
        async Task<string?> Fails(string sql)
        {
            await using var command = new NpgsqlCommand(sql, connection);
            command.Parameters.AddWithValue("cycle", cycle.Id);
            command.Parameters.AddWithValue("user", owner.Id);
            var error = await Record.ExceptionAsync(() => command.ExecuteNonQueryAsync());
            return (error as PostgresException)?.SqlState;
        }
        Assert.Equal("23514", await Fails(
            "UPDATE \"SubscriptionPaidCycles\" SET \"AnnulmentId\" = gen_random_uuid() WHERE \"Id\" = @cycle"));
        Assert.Equal("23514", await Fails("DELETE FROM \"PersonalPaidCycleCommands\" WHERE \"CycleId\" = @cycle"));
        Assert.Equal("23514", await Fails(
            "INSERT INTO \"PersonalPaidCycleAnnulments\" (\"Id\", \"CycleId\", \"UserId\", \"ActorId\", \"CommandId\", \"Reason\", \"PayloadHash\", \"AnnulledAtUtc\") " +
            "VALUES (gen_random_uuid(), @cycle, @user, @user, gen_random_uuid(), 'Anulação sem marcação', repeat('a', 64), now() + interval '1 day')"));
        Assert.Equal("23P01", await Fails(
            "INSERT INTO \"SubscriptionPaidCycles\" (\"Id\", \"PersonalOwnerId\", \"StartsAtUtc\", \"EndsAtUtc\", \"RecordedAtUtc\", \"Origin\", \"EvidenceReference\") " +
            "VALUES (gen_random_uuid(), @user, now(), now() + interval '10 days', now(), 'ApprovedPayment', 'PIX-SOBREPOSTO')"));
        Assert.Equal((1, 1, 0, 1), await Facts(owner.Id));
    }
}

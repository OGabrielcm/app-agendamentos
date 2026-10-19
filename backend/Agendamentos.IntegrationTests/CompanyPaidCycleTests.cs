using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Privacy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Agendamentos.IntegrationTests;

public sealed partial class CompanyPaidCycleTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static string CyclesPath(Guid company) => $"/api/v2/administracao/empresas/{company}/ciclos-pagos";
    private static string AnnulPath(Guid company, Guid cycle) => $"{CyclesPath(company)}/{cycle}/anulacao";
    private static string CommandPath(Guid company, Guid command) => $"{CyclesPath(company)}/comandos/{command}";
    private static string Iso(DateTime instant) => CompanyPaidCyclePayload.Format(instant);
    private static DateTime Micro(DateTime instant) => new(instant.Ticks - instant.Ticks % 10, DateTimeKind.Utc);
    private static DateTime Now(ManualReceiptTestData data) => data.Clock.Now.UtcDateTime;

    private ManualReceiptTestData NewData()
    {
        var data = new ManualReceiptTestData(Fixture);
        data.Clock.Now = new DateTimeOffset(Micro(DateTime.UtcNow));
        data.AgendaTime.Now = data.Clock.Now;
        return data;
    }

    private async Task<ManualReceiptTestData.Actor> Admin(TestApi api, bool browser = false) =>
        (await Person(api, true, browser)).Actor;

    private async Task<(ManualReceiptTestData.Actor Actor, string Password)> Person(TestApi api, bool manager = false,
        bool browser = false)
    {
        var (user, email, password) = await api.AccountAsync();
        if (manager)
            await using (var db = Fixture.CreateContext())
                await db.Users.Where(x => x.Id == user.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.CanManageUsers, true));
        return (await Login(api, user.Id, email, password, browser), password);
    }

    private static async Task<ManualReceiptTestData.Actor> Login(TestApi api, Guid id, string email, string password,
        bool browser = false)
    {
        var client = api.CreateClient();
        if (browser) client.DefaultRequestHeaders.Add("X-Agenda-Request", "1");
        var token = await api.LoginAsync(client, email, password);
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        var session = jwt.Claims.SingleOrDefault(x => x.Type == "sid")?.Value;
        return new(client, id, email, session is null ? null : Guid.Parse(session), jwt.ValidTo);
    }

    private static async Task<Guid> Company(ManualReceiptTestData.Actor owner, string name = "Empresa A2 QA")
    {
        var response = await owner.Client.PostAsJsonAsync("/api/v2/empresas", new { nome = name });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<EmpresaDto>())!.Id;
    }

    private static JsonObject Registration(DateTime start, DateTime end, int limit = 10, string? evidence = null,
        Guid? command = null) => new()
        {
            ["commandId"] = command ?? Guid.NewGuid(),
            ["startsAtUtc"] = Iso(start),
            ["endsAtUtc"] = Iso(end),
            ["spaceLimit"] = limit,
            ["evidenceReference"] = evidence ?? "SINT-" + Guid.NewGuid().ToString("N")
        };

    private static JsonObject Annulment(string reason = "Registro com período errado", Guid? command = null) => new()
    {
        ["commandId"] = command ?? Guid.NewGuid(),
        ["reason"] = reason
    };

    private static Task<HttpResponseMessage> Post(ManualReceiptTestData.Actor actor, string path, JsonObject body) =>
        actor.Client.PostAsync(path, new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"));

    private static async Task<CompanyPaidCycleDto> Ok(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        return JsonSerializer.Deserialize<CompanyPaidCycleDto>(await response.Content.ReadAsStringAsync(), Web)!;
    }

    private static async Task<string> Rejected(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(code, JsonDocument.Parse(body).RootElement.GetProperty("codigo").GetString());
        return body;
    }

    private static async Task<string?> Code(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        return body.Length == 0 ? null : JsonDocument.Parse(body).RootElement.TryGetProperty("codigo", out var code) ? code.GetString() : null;
    }

    private static async Task<CompanyPaidCycleDto> Register(ManualReceiptTestData.Actor admin, Guid company, JsonObject body) =>
        await Ok(await Post(admin, CyclesPath(company), body));

    private static async Task<CompanyPaidCycleListDto> List(ManualReceiptTestData.Actor admin, Guid company)
    {
        var response = await admin.Client.GetAsync(CyclesPath(company));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        return (await response.Content.ReadFromJsonAsync<CompanyPaidCycleListDto>(Web))!;
    }

    private static async Task<CompanyPaidCycleCommandDto> Lookup(ManualReceiptTestData.Actor admin, Guid company, Guid command)
    {
        var response = await admin.Client.GetAsync(CommandPath(company, command));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        return (await response.Content.ReadFromJsonAsync<CompanyPaidCycleCommandDto>(Web))!;
    }

    private static async Task<PlanEntitlementDto> Rights(ManualReceiptTestData.Actor owner, Guid company) =>
        (await owner.Client.GetFromJsonAsync<PlanEntitlementDto>($"/api/v2/empresas/{company}/direitos"))!;

    private async Task<(int Cycles, int Commands, int Annulments, int Marked, int Audits)> Facts()
    {
        await using var db = Fixture.CreateContext();
        return (await db.Set<SubscriptionPaidCycle>().IgnoreQueryFilters().CountAsync(x => x.Origin == PaidCycleOrigin.ApprovedPayment),
            await db.Set<CompanyPaidCycleCommand>().CountAsync(), await db.Set<CompanyPaidCycleAnnulment>().CountAsync(),
            await db.Set<SubscriptionPaidCycle>().IgnoreQueryFilters().CountAsync(x => x.AnnulmentId != null),
            await db.AuditEvents.CountAsync(x => CompanyPaidCycleAuditActions.All.Contains(x.Action)));
    }

    private async Task<SubscriptionPaidCycle> Insert(Guid? company, DateTime start, DateTime end,
        PaidCycleOrigin origin = PaidCycleOrigin.ApprovedPayment, Guid? personal = null, string? evidence = null, int limit = 10)
    {
        var cycle = new SubscriptionPaidCycle
        {
            CompanyId = company,
            PersonalOwnerId = personal,
            SpaceLimit = company is null ? null : limit,
            StartsAtUtc = start,
            EndsAtUtc = end,
            RecordedAtUtc = start,
            Origin = origin,
            EvidenceReference = evidence ?? "SINT-" + Guid.NewGuid().ToString("N")
        };
        await using var db = Fixture.CreateContext();
        db.Set<SubscriptionPaidCycle>().Add(cycle);
        await db.SaveChangesAsync();
        return cycle;
    }

    private async Task<SubscriptionPaidCycle> Row(Guid cycle)
    {
        await using var db = Fixture.CreateContext();
        return await db.Set<SubscriptionPaidCycle>().IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == cycle);
    }

    private static void SameOriginalColumns(SubscriptionPaidCycle before, SubscriptionPaidCycle after)
    {
        Assert.Equal((before.Id, before.PersonalOwnerId, before.CompanyId, before.SpaceLimit, before.StartsAtUtc,
                before.EndsAtUtc, before.RecordedAtUtc, before.Origin, before.EvidenceReference),
            (after.Id, after.PersonalOwnerId, after.CompanyId, after.SpaceLimit, after.StartsAtUtc,
                after.EndsAtUtc, after.RecordedAtUtc, after.Origin, after.EvidenceReference));
    }

    [Fact]
    public void CanonicalHashesMatchDocumentedVectors()
    {
        var company = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var start = new DateTime(2026, 10, 17, 12, 0, 0, DateTimeKind.Utc);
        Assert.Equal("17b2d611b1a3a9230c8b9fac3c7b808c8636a4e2ba736f964f8425b48f8c91a6",
            CompanyPaidCyclePayload.RegistrationHash(company, start, start.AddDays(30).AddTicks(1234560), 10, "SINT-VECTOR-1"));
        Assert.Equal("43d1ee708db80be28dec12d6bc1543dd64d99414d00e887899fed4d7dec35f5b",
            CompanyPaidCyclePayload.AnnulmentHash(company, Guid.Parse("22222222-2222-2222-2222-222222222222"), "Registro com período errado"));
        Assert.Equal("2026-11-16T12:00:00.123456Z", Iso(start.AddDays(30).AddTicks(1234560)));
    }

    [Fact]
    public async Task RegistrationReplayListAndLookupShareOneFactAndOneAudit()
    {
        var data = NewData();
        await using var api = data.Api();
        using var admin = await Admin(api);
        using var owner = await ManualReceiptTestData.User(api);
        var company = await Company(owner);
        var now = Now(data);
        var body = Registration(now, now.AddDays(30), 10, "SINT-A2-0001");
        var first = await Post(admin, CyclesPath(company), body);
        var raw = await first.Content.ReadAsStringAsync();
        var cycle = await Ok(first);
        Assert.Equal(company, cycle.CompanyId);
        Assert.Equal("ApprovedPayment", cycle.Origin);
        Assert.Equal(Iso(now), cycle.StartsAtUtc);
        Assert.Equal(Iso(now.AddDays(30)), cycle.EndsAtUtc);
        Assert.Equal(Iso(now), cycle.RecordedAtUtc);
        Assert.Equal(10, cycle.SpaceLimit);
        Assert.Null(cycle.Annulment);
        Assert.DoesNotContain("SINT-A2-0001", raw);
        var replay = await Post(admin, CyclesPath(company), body);
        Assert.Equal(raw, await replay.Content.ReadAsStringAsync());
        var list = await List(admin, company);
        Assert.Equal(company, list.CompanyId);
        Assert.Equal("Empresa A2 QA", list.CompanyName);
        Assert.Equal(Iso(now), list.EvaluatedAtUtc);
        Assert.Equal(cycle.Id, list.ActiveCycleId);
        Assert.False(list.HasMore);
        Assert.Equal(cycle, Assert.Single(list.Items));
        var lookup = await Lookup(admin, company, body["commandId"]!.GetValue<Guid>());
        Assert.Equal("Applied", lookup.State);
        Assert.Equal(cycle, lookup.Cycle);
        Assert.Equal((1, 1, 0, 0, 1), await Facts());
        await using var db = Fixture.CreateContext();
        var command = await db.Set<CompanyPaidCycleCommand>().SingleAsync();
        Assert.Equal(CompanyPaidCyclePayload.RegistrationHash(company, now, now.AddDays(30), 10, "SINT-A2-0001"), command.PayloadHash);
        Assert.Equal((admin.Id, company, cycle.Id, now), (command.ActorId, command.CompanyId, command.CycleId, command.RecordedAtUtc));
        var stored = await db.Set<SubscriptionPaidCycle>().SingleAsync(x => x.Id == cycle.Id);
        Assert.Equal("SINT-A2-0001", stored.EvidenceReference);
        Assert.Null(stored.PersonalOwnerId);
        var audit = await db.AuditEvents.SingleAsync(x => x.Action == CompanyPaidCycleAuditActions.Registered);
        Assert.Equal((admin.Id, (Guid?)company, (Guid?)cycle.Id, now, (string?)null),
            (audit.ActorId!.Value, audit.EmpresaId, audit.ResourceId, audit.OccurredAt, audit.Reason));
    }

    [Theory]
    [InlineData("commandId", null, "DADOS_INVALIDOS")]
    [InlineData("commandId", "\"00000000-0000-0000-0000-000000000000\"", "DADOS_INVALIDOS")]
    [InlineData("startsAtUtc", null, "DADOS_INVALIDOS")]
    [InlineData("startsAtUtc", "\"2026-10-17T12:00:00\"", "DADOS_INVALIDOS")]
    [InlineData("startsAtUtc", "\"2026-10-17T12:00:00+00:00\"", "DADOS_INVALIDOS")]
    [InlineData("startsAtUtc", "\"2026-10-17T12:00:00.1234567Z\"", "DADOS_INVALIDOS")]
    [InlineData("startsAtUtc", "\"2026-10-17 12:00:00Z\"", "DADOS_INVALIDOS")]
    [InlineData("startsAtUtc", "\"2026-02-30T12:00:00Z\"", "DADOS_INVALIDOS")]
    [InlineData("startsAtUtc", "\"2019-12-31T23:59:59.999999Z\"", "DADOS_INVALIDOS")]
    [InlineData("endsAtUtc", "\"2100-01-01T00:00:00Z\"", "DADOS_INVALIDOS")]
    [InlineData("endsAtUtc", "\"2026-10-17T12:00:00Z\\n\"", "DADOS_INVALIDOS")]
    [InlineData("spaceLimit", null, "DADOS_INVALIDOS")]
    [InlineData("spaceLimit", "7", "DADOS_INVALIDOS")]
    [InlineData("evidenceReference", null, "DADOS_INVALIDOS")]
    [InlineData("evidenceReference", "\"SINT 1\"", "DADOS_INVALIDOS")]
    [InlineData("evidenceReference", "\" SINT-1\"", "DADOS_INVALIDOS")]
    [InlineData("evidenceReference", "\"SINT-1\\n\"", "DADOS_INVALIDOS")]
    [InlineData("evidenceReference", "\"pagador@example.test\"", "DADOS_INVALIDOS")]
    [InlineData("evidenceReference", "\"https://example.test/pagamento\"", "DADOS_INVALIDOS")]
    [InlineData("evidenceReference", "\"-SINT\"", "DADOS_INVALIDOS")]
    [InlineData("evidenceReference", "LONG", "DADOS_INVALIDOS")]
    [InlineData("origin", "\"ApprovedPayment\"", "DADOS_INVALIDOS")]
    [InlineData("companyId", "\"11111111-1111-1111-1111-111111111111\"", "DADOS_INVALIDOS")]
    [InlineData("personalOwnerId", "\"11111111-1111-1111-1111-111111111111\"", "DADOS_INVALIDOS")]
    [InlineData("recordedAtUtc", "\"2026-10-17T12:00:00Z\"", "DADOS_INVALIDOS")]
    [InlineData("price", "100", "DADOS_INVALIDOS")]
    [InlineData("endsAtUtc", "START", "CYCLE_INTERVAL_INVALID")]
    [InlineData("endsAtUtc", "SHORT", "CYCLE_INTERVAL_INVALID")]
    [InlineData("endsAtUtc", "LONG", "CYCLE_INTERVAL_INVALID")]
    public async Task InvalidRegistrationPersistsNothing(string field, string? value, string code)
    {
        var data = NewData();
        await using var api = data.Api();
        using var admin = await Admin(api);
        using var owner = await ManualReceiptTestData.User(api);
        var company = await Company(owner);
        var now = Now(data);
        var body = Registration(now, now.AddDays(30));
        if (value is null) body.Remove(field);
        else body[field] = value switch
        {
            "LONG" when field == "evidenceReference" => JsonValue.Create(new string('A', 151)),
            "START" => JsonValue.Create(Iso(now)),
            "SHORT" => JsonValue.Create(Iso(now.AddDays(1).AddTicks(-10))),
            "LONG" => JsonValue.Create(Iso(now.AddDays(366).AddTicks(10))),
            _ => JsonNode.Parse(value)
        };
        await Rejected(await Post(admin, CyclesPath(company), body), HttpStatusCode.BadRequest, code);
        Assert.Equal((0, 0, 0, 0, 0), await Facts());
    }

    [Fact]
    public async Task ApprovedLimitsAreExactToTheMicrosecond()
    {
        var data = NewData();
        await using var api = data.Api();
        using var admin = await Admin(api);
        using var owner = await ManualReceiptTestData.User(api);
        var now = Now(data);
        var micro = TimeSpan.FromTicks(10);
        var companies = new List<Guid>();
        for (var index = 0; index < 7; index++) companies.Add(await Company(owner, $"Limites A2 {index}"));
        await Register(admin, companies[0], Registration(now, now.AddDays(1)));
        await Register(admin, companies[1], Registration(now, now.AddDays(366)));
        await Rejected(await Post(admin, CyclesPath(companies[2]), Registration(now, now.AddDays(1) - micro)),
            HttpStatusCode.BadRequest, "CYCLE_INTERVAL_INVALID");
        await Rejected(await Post(admin, CyclesPath(companies[2]), Registration(now, now.AddDays(366) + micro)),
            HttpStatusCode.BadRequest, "CYCLE_INTERVAL_INVALID");
        var backdated = Registration(now.AddMinutes(-15), now.AddDays(30));
        var backdatedRaw = await (await Post(admin, CyclesPath(companies[2]), backdated)).Content.ReadAsStringAsync();
        await Rejected(await Post(admin, CyclesPath(companies[3]), Registration(now.AddMinutes(-15) - micro, now.AddDays(30))),
            HttpStatusCode.BadRequest, "CYCLE_INTERVAL_INVALID");
        await Rejected(await Post(admin, CyclesPath(companies[3]), Registration(now + micro, now.AddDays(30))),
            HttpStatusCode.Conflict, "PAID_CYCLE_FUTURE_START_NOT_ADJACENT");
        var horizon = now.AddDays(90);
        await Register(admin, companies[4], Registration(now, horizon));
        await Register(admin, companies[4], Registration(horizon, horizon.AddDays(30), 20));
        await Register(admin, companies[5], Registration(now, horizon + micro));
        await Rejected(await Post(admin, CyclesPath(companies[5]), Registration(horizon + micro, horizon.AddDays(30))),
            HttpStatusCode.BadRequest, "CYCLE_INTERVAL_INVALID");
        var active = await Register(admin, companies[6], Registration(now, now.AddDays(10)));
        await Rejected(await Post(admin, CyclesPath(companies[6]), Registration(now.AddDays(10) + micro, now.AddDays(20))),
            HttpStatusCode.Conflict, "PAID_CYCLE_FUTURE_START_NOT_ADJACENT");
        var renewal = await Register(admin, companies[6], Registration(now.AddDays(10), now.AddDays(20)));
        Assert.Equal(active.EndsAtUtc, renewal.StartsAtUtc);
        await Rejected(await Post(admin, CyclesPath(companies[6]), Registration(now.AddDays(20), now.AddDays(30))),
            HttpStatusCode.Conflict, "PAID_CYCLE_FUTURE_START_NOT_ADJACENT");
        data.Clock.Now = data.Clock.Now.AddHours(1);
        var replay = await Post(admin, CyclesPath(companies[2]), backdated);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(backdatedRaw, await replay.Content.ReadAsStringAsync());
        Assert.Equal((8, 8, 0, 0, 8), await Facts());
    }

    [Fact]
    public async Task OverlapAndEvidenceUseOnlyValidCycles()
    {
        var data = NewData();
        await using var api = data.Api();
        using var admin = await Admin(api);
        using var owner = await ManualReceiptTestData.User(api);
        var now = Now(data);
        var first = await Company(owner, "Sobreposição A");
        var second = await Company(owner, "Sobreposição B");
        var third = await Company(owner, "Sobreposição C");
        var fourth = await Company(owner, "Sobreposição D");
        await Register(admin, first, Registration(now, now.AddDays(10), evidence: "SINT-PAGO-1"));
        await Register(admin, first, Registration(now.AddDays(10), now.AddDays(20), evidence: "SINT-PAGO-2"));
        await Insert(second, now.AddDays(-2), now.AddTicks(10));
        var overlap = await Rejected(await Post(admin, CyclesPath(second), Registration(now, now.AddDays(5), evidence: "SINT-PAGO-3")),
            HttpStatusCode.Conflict, "PAID_CYCLE_OVERLAP");
        Assert.DoesNotContain("SINT-PAGO-3", overlap);
        await Register(admin, third, Registration(now, now.AddDays(10), evidence: "SINT-PAGO-4"));
        var duplicate = await Rejected(await Post(admin, CyclesPath(fourth), Registration(now, now.AddDays(10), evidence: "SINT-PAGO-1")),
            HttpStatusCode.Conflict, "PAID_CYCLE_EVIDENCE_DUPLICATE");
        Assert.DoesNotContain("SINT-PAGO-1", duplicate);
        Assert.DoesNotContain("Sobreposição A", duplicate);
        await Insert(null, now.AddDays(-3), now.AddDays(-2), PaidCycleOrigin.SyntheticTest, owner.Id, "SINT-SINTETICO");
        await Register(admin, fourth, Registration(now, now.AddDays(10), evidence: "SINT-SINTETICO"));
        await Rejected(await Post(admin, CyclesPath(fourth), Registration(now, now.AddDays(10), evidence: "sint-pago-1")),
            HttpStatusCode.Conflict, "PAID_CYCLE_OVERLAP");
        Assert.Equal((5, 4, 0, 0, 4), await Facts());
    }

    [Fact]
    public async Task CommandKeysBelongToActorCompanyAndOperation()
    {
        var data = NewData();
        await using var api = data.Api();
        using var admin = await Admin(api);
        using var other = await Admin(api);
        using var owner = await ManualReceiptTestData.User(api);
        var now = Now(data);
        var first = await Company(owner, "Chave A");
        var second = await Company(owner, "Chave B");
        var key = Guid.NewGuid();
        var body = Registration(now, now.AddDays(10), 10, "SINT-CHAVE-1", key);
        var cycle = await Register(admin, first, body);
        var changed = Registration(now, now.AddDays(10), 20, "SINT-CHAVE-1", key);
        await Rejected(await Post(admin, CyclesPath(first), changed), HttpStatusCode.Conflict, "PAID_CYCLE_COMMAND_MISMATCH");
        await Rejected(await Post(admin, CyclesPath(second), body), HttpStatusCode.Conflict, "PAID_CYCLE_COMMAND_MISMATCH");
        var independent = await Register(other, second, Registration(now, now.AddDays(10), 10, "SINT-CHAVE-2", key));
        Assert.NotEqual(cycle.Id, independent.Id);
        Assert.Equal("NotFound", (await Lookup(other, first, key)).State);
        Assert.Null((await Lookup(other, first, key)).Cycle);
        Assert.Equal("NotFound", (await Lookup(admin, second, key)).State);
        Assert.Equal("NotFound", (await Lookup(admin, first, Guid.NewGuid())).State);
        Assert.Equal("Applied", (await Lookup(admin, first, key)).State);
        await Rejected(await Post(admin, AnnulPath(first, cycle.Id), Annulment(command: key)),
            HttpStatusCode.Conflict, "PAID_CYCLE_COMMAND_MISMATCH");
        var annulKey = Guid.NewGuid();
        var annulled = await Ok(await Post(admin, AnnulPath(first, cycle.Id), Annulment(command: annulKey)));
        Assert.NotNull(annulled.Annulment);
        await Rejected(await Post(admin, CyclesPath(first), Registration(now, now.AddDays(10), 10, "SINT-CHAVE-3", annulKey)),
            HttpStatusCode.Conflict, "PAID_CYCLE_COMMAND_MISMATCH");
        await Rejected(await Post(admin, AnnulPath(first, cycle.Id), Annulment("Outro motivo para a mesma chave", annulKey)),
            HttpStatusCode.Conflict, "PAID_CYCLE_COMMAND_MISMATCH");
        var lookup = await Lookup(admin, first, annulKey);
        Assert.Equal("Annulled", lookup.State);
        Assert.Equal(annulled, lookup.Cycle);
        Assert.Equal("NotFound", (await Lookup(admin, second, annulKey)).State);
        Assert.Equal((2, 2, 1, 1, 3), await Facts());
    }

    [Fact]
    public async Task SubMicrosecondClockKeepsIdenticalInstantsEverywhere()
    {
        var data = NewData();
        data.Clock.Now = data.Clock.Now.AddTicks(7);
        await using var api = data.Api();
        using var admin = await Admin(api);
        using var owner = await ManualReceiptTestData.User(api);
        var company = await Company(owner);
        var truncated = Micro(Now(data));
        var body = Registration(truncated, truncated.AddDays(10));
        var first = await Post(admin, CyclesPath(company), body);
        var raw = await first.Content.ReadAsStringAsync();
        var cycle = await Ok(first);
        Assert.Equal(Iso(truncated), cycle.RecordedAtUtc);
        Assert.Equal(raw, await (await Post(admin, CyclesPath(company), body)).Content.ReadAsStringAsync());
        Assert.Equal(cycle, Assert.Single((await List(admin, company)).Items));
        Assert.Equal(cycle, (await Lookup(admin, company, body["commandId"]!.GetValue<Guid>())).Cycle);
        data.Clock.Now = data.Clock.Now.AddTicks(13);
        var annul = Annulment();
        var annulResponse = await Post(admin, AnnulPath(company, cycle.Id), annul);
        var annulRaw = await annulResponse.Content.ReadAsStringAsync();
        var annulled = await Ok(annulResponse);
        var annulledAt = Micro(Now(data));
        Assert.Equal(Iso(annulledAt), annulled.Annulment!.AnnulledAtUtc);
        Assert.Equal(annulRaw, await (await Post(admin, AnnulPath(company, cycle.Id), annul)).Content.ReadAsStringAsync());
        Assert.Equal(annulled, Assert.Single((await List(admin, company)).Items));
        Assert.Equal(annulled, (await Lookup(admin, company, annul["commandId"]!.GetValue<Guid>())).Cycle);
        await using var db = Fixture.CreateContext();
        Assert.Equal(truncated, (await db.Set<SubscriptionPaidCycle>().IgnoreQueryFilters().SingleAsync()).RecordedAtUtc);
        Assert.Equal(annulledAt, (await db.Set<CompanyPaidCycleAnnulment>().SingleAsync()).AnnulledAtUtc);
    }

    [Fact]
    public async Task AnnulmentAcceptsCurrentFutureAndEndedCyclesAndKeepsOriginalRows()
    {
        var data = NewData();
        await using var api = data.Api();
        using var admin = await Admin(api);
        using var other = await Admin(api);
        using var owner = await ManualReceiptTestData.User(api);
        var now = Now(data);
        var company = await Company(owner);
        var foreign = await Company(owner, "Outra empresa A2");
        var currentBody = Registration(now, now.AddDays(10));
        var current = await Register(admin, company, currentBody);
        var future = await Register(admin, company, Registration(now.AddDays(10), now.AddDays(20)));
        var ended = await Insert(company, now.AddDays(-40), now.AddDays(-10));
        var synthetic = await Insert(company, now.AddDays(-80), now.AddDays(-50), PaidCycleOrigin.SyntheticTest);
        var before = new[] { await Row(current.Id), await Row(future.Id), await Row(ended.Id) };
        foreach (var reason in new[] { "123456789", new string('a', 501), "             ", "Motivo com\nquebra de linha", "Motivo com\ttabulação", "Motivo com\u2028separador de linha", "\nMotivo com quebra inicial" })
            await Rejected(await Post(admin, AnnulPath(company, current.Id), Annulment(reason)), HttpStatusCode.BadRequest, "DADOS_INVALIDOS");
        await Rejected(await Post(admin, AnnulPath(company, current.Id), new JsonObject { ["reason"] = "Registro com período errado" }),
            HttpStatusCode.BadRequest, "DADOS_INVALIDOS");
        await Rejected(await Post(admin, AnnulPath(foreign, current.Id), Annulment()), HttpStatusCode.NotFound, "RECURSO_NAO_ENCONTRADO");
        await Rejected(await Post(admin, AnnulPath(company, Guid.NewGuid()), Annulment()), HttpStatusCode.NotFound, "RECURSO_NAO_ENCONTRADO");
        await Rejected(await Post(admin, AnnulPath(Guid.NewGuid(), current.Id), Annulment()), HttpStatusCode.NotFound, "RECURSO_NAO_ENCONTRADO");
        await Rejected(await Post(admin, AnnulPath(company, synthetic.Id), Annulment()), HttpStatusCode.Conflict, "PAID_CYCLE_NOT_ANNULLABLE");
        Assert.Equal((3, 2, 0, 0, 2), await Facts());
        var key = Guid.NewGuid();
        var body = Annulment("  Período informado com erro de digitação  ", key);
        var response = await Post(other, AnnulPath(company, current.Id), body);
        var raw = await response.Content.ReadAsStringAsync();
        var annulled = await Ok(response);
        Assert.Equal("Período informado com erro de digitação", annulled.Annulment!.Reason);
        Assert.Equal(Iso(now), annulled.Annulment.AnnulledAtUtc);
        Assert.Equal(current with { Annulment = annulled.Annulment }, annulled);
        Assert.Equal(raw, await (await Post(other, AnnulPath(company, current.Id), body)).Content.ReadAsStringAsync());
        await Rejected(await Post(admin, AnnulPath(company, current.Id), Annulment()), HttpStatusCode.Conflict, "PAID_CYCLE_ALREADY_ANNULLED");
        await Ok(await Post(admin, AnnulPath(company, future.Id), Annulment("Renovação registrada por engano")));
        var endedAnnulled = await Ok(await Post(admin, AnnulPath(company, ended.Id), Annulment("Ciclo antigo registrado na empresa errada")));
        Assert.NotNull(endedAnnulled.Annulment);
        var after = new[] { await Row(current.Id), await Row(future.Id), await Row(ended.Id) };
        for (var index = 0; index < before.Length; index++)
        {
            SameOriginalColumns(before[index], after[index]);
            Assert.Null(before[index].AnnulmentId);
            Assert.NotNull(after[index].AnnulmentId);
        }
        Assert.Equal((3, 2, 3, 3, 5), await Facts());
        var list = await List(admin, company);
        Assert.Null(list.ActiveCycleId);
        Assert.Equal(4, list.Items.Count);
        Assert.Equal(3, list.Items.Count(x => x.Annulment is not null));
        Assert.Null(list.Items.Single(x => x.Id == synthetic.Id).Annulment);
        Assert.Equal("SyntheticTest", list.Items.Single(x => x.Id == synthetic.Id).Origin);
        Assert.Equal(annulled, (await Lookup(admin, company, currentBody["commandId"]!.GetValue<Guid>())).Cycle);
        Assert.Equal("Annulled", (await Lookup(other, company, key)).State);
        await using var db = Fixture.CreateContext();
        var audit = await db.AuditEvents.SingleAsync(x => x.Action == CompanyPaidCycleAuditActions.Annulled && x.ResourceId == current.Id);
        Assert.Equal((other.Id, (Guid?)company, now, (string?)"Período informado com erro de digitação"),
            (audit.ActorId!.Value, audit.EmpresaId, audit.OccurredAt, audit.Reason));
    }

    [Fact]
    public async Task AnnulmentRemovesRightsAndAllowsCorrectCycleWithSameEvidence()
    {
        var data = NewData();
        await using var api = data.Api();
        using var admin = await Admin(api);
        using var owner = await ManualReceiptTestData.User(api);
        var now = Now(data);
        var company = await Company(owner);
        var before = await Rights(owner, company);
        Assert.NotEqual("Paid", before.State);
        Assert.True(before.CanCreateInvitations);
        var body = Registration(now, now.AddDays(30), 5, "SINT-CORRIGIR-1");
        var wrong = await Register(admin, company, body);
        var paid = await Rights(owner, company);
        Assert.Equal("Paid", paid.State);
        Assert.Equal(wrong.Id, paid.PaidCycle!.Id);
        Assert.Equal(5, paid.SpaceLimit);
        Assert.Equal("Unknown", paid.DebtState);
        Assert.Contains("PAYMENT_INTEGRATION_PENDING", paid.PendingReasons);
        Assert.Contains("DEBT_STATUS_UNKNOWN", paid.PendingReasons);
        Assert.DoesNotContain("SYNTHETIC_PAYMENT_FACT", paid.PendingReasons);
        var personal = (await owner.Client.GetFromJsonAsync<PlanEntitlementDto>("/api/v2/particular/direitos"))!;
        Assert.Equal(company, personal.BenefitFromCompanyId);
        Assert.True(personal.CanCreateFinancialEntries);
        await Ok(await Post(admin, AnnulPath(company, wrong.Id), Annulment("Capacidade registrada com erro")));
        var annulled = await Rights(owner, company);
        Assert.Equal(before.State, annulled.State);
        Assert.Null(annulled.PaidCycle);
        Assert.True(annulled.CanCreateInvitations);
        Assert.Equal("Unknown", annulled.DebtState);
        var lost = (await owner.Client.GetFromJsonAsync<PlanEntitlementDto>("/api/v2/particular/direitos"))!;
        Assert.Null(lost.BenefitFromCompanyId);
        Assert.False(lost.CanCreateFinancialEntries);
        var correct = await Register(admin, company, Registration(now, now.AddDays(30), 10, "SINT-CORRIGIR-1"));
        Assert.NotEqual(wrong.Id, correct.Id);
        var fixedRights = await Rights(owner, company);
        Assert.Equal(correct.Id, fixedRights.PaidCycle!.Id);
        Assert.Equal(10, fixedRights.SpaceLimit);
        var list = await List(admin, company);
        Assert.Equal(correct.Id, list.ActiveCycleId);
        Assert.Equal(2, list.Items.Count);
        Assert.NotNull(list.Items.Single(x => x.Id == wrong.Id).Annulment);
        Assert.NotNull((await Lookup(admin, company, body["commandId"]!.GetValue<Guid>())).Cycle!.Annulment);
        await using var db = Fixture.CreateContext();
        Assert.Equal(new[] { correct.Id }, await db.Set<SubscriptionPaidCycle>().Where(x => x.CompanyId == company).Select(x => x.Id).ToArrayAsync());
    }

    [Fact]
    public async Task AnnullingTheOnlyEndedCycleRemovesExpiryAndUnblocksInvitations()
    {
        var data = NewData();
        await using var api = data.Api();
        using var admin = await Admin(api);
        using var owner = await ManualReceiptTestData.User(api);
        var now = Now(data);
        var company = await Company(owner);
        var ended = await Insert(company, now.AddDays(-40), now.AddDays(-10));
        var expired = await Rights(owner, company);
        Assert.Equal("Expired", expired.State);
        Assert.Contains("PAID_CYCLE_EXPIRED", expired.PendingReasons);
        Assert.False(expired.CanCreateInvitations);
        await Ok(await Post(admin, AnnulPath(company, ended.Id), Annulment("Ciclo encerrado registrado na empresa errada")));
        var restored = await Rights(owner, company);
        Assert.NotEqual("Expired", restored.State);
        Assert.DoesNotContain("PAID_CYCLE_EXPIRED", restored.PendingReasons);
        Assert.True(restored.CanCreateInvitations);
        Assert.NotNull(Assert.Single((await List(admin, company)).Items).Annulment);
    }

    [Fact]
    public async Task RegisteredCyclesDriveCapacityRenewalExpiryAndPilotPrecedence()
    {
        var data = NewData();
        await using var api = data.Api();
        using var admin = await Admin(api);
        using var owner = await ManualReceiptTestData.User(api);
        var now = Now(data);
        var company = await Company(owner);
        var pilot = await Company(owner, "Piloto A2");
        await using (var db = Fixture.CreateContext())
            await db.Empresas.Where(x => x.Id == pilot).ExecuteUpdateAsync(s => s.SetProperty(x => x.PilotoAtivo, true));
        var first = await Register(admin, company, Registration(now, now.AddDays(10), 10));
        var renewal = await Register(admin, company, Registration(now.AddDays(10), now.AddDays(20), 5));
        var pilotCycle = await Register(admin, pilot, Registration(now, now.AddDays(10), 20));
        for (var index = 0; index < 6; index++)
            Assert.Equal(HttpStatusCode.Created, (await owner.Client.PostAsJsonAsync($"/api/v2/empresas/{company}/espacos",
                new { nome = $"Sala A2 {index}" })).StatusCode);
        var paid = await Rights(owner, company);
        Assert.Equal(("Paid", 10, first.Id), (paid.State, paid.SpaceLimit!.Value, paid.PaidCycle!.Id));
        var pilotRights = await Rights(owner, pilot);
        Assert.Equal(("Paid", 20, pilotCycle.Id), (pilotRights.State, pilotRights.SpaceLimit!.Value, pilotRights.PaidCycle!.Id));
        await using (var db = Fixture.CreateContext())
        {
            Assert.True(await db.Empresas.Where(x => x.Id == pilot).Select(x => x.PilotoAtivo).SingleAsync());
            var expected = await db.Set<SubscriptionPaidCycle>().Where(x => x.CompanyId == company || x.CompanyId == pilot)
                .OrderBy(x => x.CompanyId).Select(x => x.CompanyId).FirstAsync();
            Assert.Equal(expected, (await owner.Client.GetFromJsonAsync<PlanEntitlementDto>("/api/v2/particular/direitos"))!.BenefitFromCompanyId);
        }
        data.Clock.Now = new DateTimeOffset(now.AddDays(10).AddTicks(-10));
        Assert.Equal(first.Id, (await Rights(owner, company)).PaidCycle!.Id);
        data.Clock.Now = new DateTimeOffset(now.AddDays(10));
        var switched = await Rights(owner, company);
        Assert.Equal(("NeedsSpaceSelection", 5, renewal.Id), (switched.State, switched.SpaceLimit!.Value, switched.PaidCycle!.Id));
        Assert.Contains("SPACE_SELECTION_REQUIRED", switched.PendingReasons);
        data.Clock.Now = new DateTimeOffset(now.AddDays(20));
        var expired = await Rights(owner, company);
        Assert.Equal("Expired", expired.State);
        Assert.Contains("PAID_CYCLE_EXPIRED", expired.PendingReasons);
        Assert.Null(expired.PaidCycle);
        Assert.Equal("Unknown", expired.DebtState);
    }

    [Fact]
    public async Task CompanyCashProofFollowsRegisteredCycleUntilAnnulmentWithoutRewritingReceipts()
    {
        var data = NewData();
        await using var api = data.Api();
        using var admin = await Admin(api);
        using var scope = await data.Company(api);
        var company = scope.CompanyId!.Value;
        var cycle = await Register(admin, company, Registration(Now(data), Now(data).AddDays(30)));
        var booking = await data.Book(scope);
        var input = ManualReceiptTestData.Input(await ManualReceiptTestData.Preview(scope.Owner, booking), scope.Owner, "CompanyCash");
        var receipt = await ManualReceiptTestData.Confirm(scope.Owner, booking, input);
        var next = await data.Book(scope, "11:00");
        await Ok(await Post(admin, AnnulPath(company, cycle.Id), Annulment("Pagamento atribuído à empresa errada")));
        var preview = await ManualReceiptTestData.Preview(scope.Owner, next);
        Assert.Contains("COMPANY_PAID_CYCLE_REQUIRED", preview.Receivers.Single(x => x.ReceiverKind == "CompanyCash").BlockingReasons);
        var refused = await scope.Owner.Client.PostAsJsonAsync(ManualReceiptTestData.ReceiptPath(next),
            ManualReceiptTestData.Input(preview, scope.Owner, "CompanyCash"));
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal("COMPANY_PAID_CYCLE_REQUIRED", await Code(refused));
        Assert.Equal(receipt, await ManualReceiptTestData.Confirm(scope.Owner, booking, input));
        await using var db = Fixture.CreateContext();
        Assert.Equal(receipt.Id, (await db.Set<ManualBookingReceipt>().SingleAsync()).Id);
        Assert.Equal("AdministrativePilot", (await Rights(scope.Owner, company)).State);
    }

    [Fact]
    public async Task AuditIsGlobalOnlyAndCompanyCountsStillGrow()
    {
        var data = NewData();
        await using var api = data.Api();
        using var admin = await Admin(api);
        using var owner = await ManualReceiptTestData.User(api);
        var company = await Company(owner);
        var now = Now(data);
        await using (var db = Fixture.CreateContext())
        {
            foreach (var offset in new[] { -3, -2, -1 })
                db.AuditEvents.Add(new AuditEvent { ActorId = owner.Id, EmpresaId = company, Action = "Empresa.TesteA2", OccurredAt = now.AddSeconds(offset) });
            await db.SaveChangesAsync();
        }
        var companyPath = $"/api/v2/empresas/{company}/previa-encerramento-definitivo";
        var companyBefore = (await owner.Client.GetFromJsonAsync<PrivacyInventoryPreview>(companyPath, Web))!;
        var personalBefore = (await admin.Client.GetFromJsonAsync<PrivacyInventoryPreview>("/api/v2/minha-conta/previa-exclusao", Web))!;
        var cycle = await Register(admin, company, Registration(now, now.AddDays(10)));
        data.Clock.Now = data.Clock.Now.AddSeconds(1);
        await Ok(await Post(admin, AnnulPath(company, cycle.Id), Annulment("Motivo administrativo sintético")));
        await using (var db = Fixture.CreateContext())
        {
            foreach (var offset in new[] { 0.5, 2 })
                db.AuditEvents.Add(new AuditEvent { ActorId = owner.Id, EmpresaId = company, Action = "Empresa.TesteA2", OccurredAt = now.AddSeconds(offset) });
            await db.SaveChangesAsync();
        }
        var seen = new List<CompanyAuditEntry>();
        string? cursor = null;
        do
        {
            var page = (await owner.Client.GetFromJsonAsync<CompanyAuditPage>(
                $"/api/v2/empresas/{company}/auditoria?limit=1{(cursor is null ? "" : $"&cursor={cursor}")}", Web))!;
            seen.AddRange(page.Items);
            cursor = page.NextCursor;
        } while (cursor is not null);
        await using (var db = Fixture.CreateContext())
        {
            var expected = await db.AuditEvents.Where(x => x.EmpresaId == company && !CompanyPaidCycleAuditActions.All.Contains(x.Action))
                .OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.Id).Select(x => x.Id).ToArrayAsync();
            Assert.Equal(expected, seen.Select(x => x.Id).ToArray());
            Assert.Equal(2, await db.AuditEvents.CountAsync(x => x.EmpresaId == company && CompanyPaidCycleAuditActions.All.Contains(x.Action)));
        }
        Assert.DoesNotContain(seen, x => x.Acao.StartsWith("AssinaturaEmpresa.", StringComparison.Ordinal));
        Assert.DoesNotContain(seen, x => x.Motivo == "Motivo administrativo sintético");
        var global = await admin.Client.GetFromJsonAsync<JsonElement>("/api/operacao/auditoria");
        var items = global.EnumerateArray().ToArray();
        var registered = items.Single(x => x.GetProperty("acao").GetString() == CompanyPaidCycleAuditActions.Registered);
        var annulled = items.Single(x => x.GetProperty("acao").GetString() == CompanyPaidCycleAuditActions.Annulled);
        Assert.Equal(admin.Id, registered.GetProperty("autorId").GetGuid());
        Assert.Equal("Conta teste", registered.GetProperty("autor").GetString());
        Assert.Equal(JsonValueKind.Null, registered.GetProperty("motivo").ValueKind);
        Assert.Equal("Motivo administrativo sintético", annulled.GetProperty("motivo").GetString());
        Assert.Equal(cycle.Id, annulled.GetProperty("recursoId").GetGuid());
        var personalAudit = await (await admin.Client.GetAsync("/api/v2/particular/auditoria")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("AssinaturaEmpresa", personalAudit);
        var companyAfter = (await owner.Client.GetFromJsonAsync<PrivacyInventoryPreview>(companyPath, Web))!;
        long Count(PrivacyInventoryPreview preview, string category) => preview.Counts.Single(x => x.Category == category).Count;
        Assert.Equal(Count(companyBefore, "auditoria") + 4, Count(companyAfter, "auditoria"));
        Assert.Equal(Count(companyBefore, "autores_referenciados") + 1, Count(companyAfter, "autores_referenciados"));
        Assert.Equal(companyBefore.Dependencies, companyAfter.Dependencies);
        Assert.Equal(companyBefore.Blockers.Select(x => x.Code), companyAfter.Blockers.Select(x => x.Code));
        var serialized = JsonSerializer.Serialize(companyAfter, Web);
        Assert.DoesNotContain("Motivo administrativo", serialized);
        Assert.DoesNotContain(admin.Email, serialized);
        var personalAfter = (await admin.Client.GetFromJsonAsync<PrivacyInventoryPreview>("/api/v2/minha-conta/previa-exclusao", Web))!;
        Assert.Equal(Count(personalBefore, "autoria_auditoria_empresa") + 2, Count(personalAfter, "autoria_auditoria_empresa"));
    }
}

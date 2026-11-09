using System.Data;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Finance;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed partial class CompanyPaidCycleTests
{
    [Theory]
    [InlineData("GET", "")]
    [InlineData("POST", "")]
    [InlineData("POST", "/00000000-0000-0000-0000-000000000001/anulacao")]
    [InlineData("GET", "/comandos/00000000-0000-0000-0000-000000000001")]
    public async Task AnonymousRequestsAreUnauthorizedAndNeverStored(string method, string suffix)
    {
        var data = NewData();
        await using var api = data.Api();
        using var anonymous = api.CreateClient();
        var path = CyclesPath(Guid.NewGuid()) + suffix;
        var response = method == "GET" ? await anonymous.GetAsync(path)
            : await anonymous.PostAsync(path, new StringContent("{}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Theory]
    [InlineData("user")]
    [InlineData("owner")]
    [InlineData("professional")]
    [InlineData("grants")]
    public async Task NonManagersAreForbiddenOnEveryRouteWithoutEnumeration(string role)
    {
        var data = NewData();
        await using var api = data.Api();
        using var admin = await Admin(api);
        using var scope = await data.Company(api);
        var company = scope.CompanyId!.Value;
        var cycle = await Register(admin, company, Registration(Now(data), Now(data).AddDays(10)));
        using var outsider = await ManualReceiptTestData.User(api);
        using var attendant = role == "grants" ? await data.Attendant(api, scope) : null;
        if (attendant is not null)
            foreach (var grant in new[] { FuncoesEmpresa.FinanceiroPagamentosConfirmar, FuncoesEmpresa.FinanceiroDespesasGerir,
                         FuncoesEmpresa.FinanceiroDashboardLer, FuncoesEmpresa.FinanceiroRelatoriosExportar })
                await data.Grant(scope, attendant, grant, true);
        var actor = role switch
        {
            "owner" => scope.Owner,
            "professional" => scope.Professional,
            "grants" => attendant!,
            _ => outsider
        };
        var before = await Facts();
        foreach (var target in new[] { company, Guid.NewGuid() })
        {
            var requests = new Func<Task<HttpResponseMessage>>[]
            {
                () => actor.Client.GetAsync(CyclesPath(target)),
                () => Post(actor, CyclesPath(target), Registration(Now(data), Now(data).AddDays(10))),
                () => actor.Client.PostAsync(CyclesPath(target), new StringContent("{\"origin\":1", Encoding.UTF8, "application/json")),
                () => Post(actor, AnnulPath(target, cycle.Id), Annulment()),
                () => actor.Client.PostAsync(AnnulPath(target, cycle.Id), new StringContent("[]", Encoding.UTF8, "application/json")),
                () => actor.Client.GetAsync(CommandPath(target, Guid.NewGuid()))
            };
            foreach (var request in requests)
                await Rejected(await request(), HttpStatusCode.Forbidden, "ACESSO_NEGADO");
        }
        Assert.Equal(before, await Facts());
    }

    [Theory]
    [InlineData("manager")]
    [InlineData("disabled")]
    [InlineData("session")]
    public async Task RevokedManagerIsUnauthorizedForWritesReplaysListsAndLookups(string change)
    {
        var data = NewData();
        await using var api = data.Api();
        using var admin = await Admin(api, browser: change == "session");
        using var other = await Admin(api);
        using var owner = await ManualReceiptTestData.User(api);
        var company = await Company(owner);
        var registration = Registration(Now(data), Now(data).AddDays(10));
        var cycle = await Register(admin, company, registration);
        var annulment = Annulment();
        var future = await Register(admin, company, Registration(Now(data).AddDays(10), Now(data).AddDays(20)));
        await Ok(await Post(admin, AnnulPath(company, future.Id), annulment));
        if (change == "session")
            await using (var db = Fixture.CreateContext())
                await db.BrowserSessions.Where(x => x.Id == admin.SessionId).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, DateTime.UtcNow));
        else
            Assert.Equal(HttpStatusCode.OK, (await other.Client.PutAsJsonAsync($"/api/contas/{admin.Id}",
                new { habilitada = change != "disabled", gerenciaContas = false })).StatusCode);
        var before = await Facts();
        await Rejected(await Post(admin, CyclesPath(company), registration), HttpStatusCode.Unauthorized, "NAO_AUTENTICADO");
        await Rejected(await Post(admin, AnnulPath(company, future.Id), annulment), HttpStatusCode.Unauthorized, "NAO_AUTENTICADO");
        await Rejected(await Post(admin, AnnulPath(company, cycle.Id), Annulment()), HttpStatusCode.Unauthorized, "NAO_AUTENTICADO");
        await Rejected(await Post(admin, CyclesPath(company), Registration(Now(data).AddDays(20), Now(data).AddDays(30))),
            HttpStatusCode.Unauthorized, "NAO_AUTENTICADO");
        await Rejected(await admin.Client.GetAsync(CyclesPath(company)), HttpStatusCode.Unauthorized, "NAO_AUTENTICADO");
        await Rejected(await admin.Client.GetAsync(CommandPath(company, registration["commandId"]!.GetValue<Guid>())),
            HttpStatusCode.Unauthorized, "NAO_AUTENTICADO");
        Assert.Equal(before, await Facts());
    }

    [Theory]
    [InlineData("register", false)]
    [InlineData("register", true)]
    [InlineData("annul", false)]
    [InlineData("annul", true)]
    public async Task ConcurrentRevocationEitherPrecedesTheWriteOrWaitsForItsCommit(string operation, bool afterLock)
    {
        var observer = new CycleObserver();
        var data = NewData();
        await using var api = data.Api(observer);
        using var admin = await Admin(api);
        using var owner = await ManualReceiptTestData.User(api);
        var company = await Company(owner);
        var existing = await Register(admin, company, Registration(Now(data), Now(data).AddDays(10)));
        var body = operation == "register" ? Registration(Now(data).AddDays(10), Now(data).AddDays(20)) : Annulment();
        var path = operation == "register" ? CyclesPath(company) : AnnulPath(company, existing.Id);
        var before = await Facts();
        NpgsqlCommand Revocation(NpgsqlConnection connection)
        {
            var command = new NpgsqlCommand("UPDATE \"AspNetUsers\" SET \"CanManageUsers\" = false, \"SecurityStamp\" = @stamp WHERE \"Id\" = @id", connection);
            command.Parameters.AddWithValue("stamp", Guid.NewGuid().ToString("N"));
            command.Parameters.AddWithValue("id", admin.Id);
            return command;
        }
        observer.Marker = "FROM \"AspNetUsers\"";
        if (!afterLock)
        {
            observer.BeforeLock = async () =>
            {
                await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
                await connection.OpenAsync();
                await using var revocation = Revocation(connection);
                Assert.Equal(1, await revocation.ExecuteNonQueryAsync());
            };
            observer.Enabled = true;
            var rejected = await Post(admin, path, body);
            observer.Enabled = false;
            Assert.True(observer.Invoked);
            Assert.Contains(rejected.StatusCode, new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Conflict });
            Assert.Equal(before, await Facts());
            return;
        }
        observer.PauseAfterLock = true;
        observer.Enabled = true;
        var write = Post(admin, path, body);
        await observer.Locked.Task.WaitAsync(TimeSpan.FromSeconds(15));
        await using var revoker = new NpgsqlConnection(Fixture.ConnectionString);
        await revoker.OpenAsync();
        await using var mutation = Revocation(revoker);
        var revoked = mutation.ExecuteNonQueryAsync();
        try
        {
            await WaitForLock(revoker.ProcessID, revoked);
            observer.Continue.TrySetResult();
            await Ok(await write.WaitAsync(TimeSpan.FromSeconds(15)));
            Assert.Equal(1, await revoked.WaitAsync(TimeSpan.FromSeconds(15)));
            observer.Enabled = false;
            var after = await Facts();
            Assert.Equal(operation == "register" ? before.Cycles + 1 : before.Cycles, after.Cycles);
            Assert.Equal(operation == "register" ? before.Annulments : before.Annulments + 1, after.Annulments);
            await Rejected(await Post(admin, CyclesPath(company), Registration(Now(data).AddDays(20), Now(data).AddDays(30))),
                HttpStatusCode.Unauthorized, "NAO_AUTENTICADO");
            Assert.Equal(after, await Facts());
        }
        finally
        {
            observer.Continue.TrySetResult();
            observer.Enabled = false;
            await write.WaitAsync(TimeSpan.FromSeconds(15));
            await revoked.WaitAsync(TimeSpan.FromSeconds(15));
        }
    }

    [Theory]
    [InlineData("register", "token")]
    [InlineData("register", "session")]
    [InlineData("annul", "token")]
    [InlineData("annul", "session")]
    [InlineData("replay", "token")]
    [InlineData("replay", "session")]
    [InlineData("list", "token")]
    [InlineData("list", "session")]
    [InlineData("lookup", "token")]
    [InlineData("lookup", "session")]
    public async Task ExpiryDuringTheOperationIsUnauthorizedWithoutNewFacts(string operation, string expiry)
    {
        var observer = new CycleObserver();
        var data = NewData();
        await using var api = data.Api(observer);
        using var admin = await Admin(api, browser: expiry == "session");
        using var owner = await ManualReceiptTestData.User(api);
        var company = await Company(owner);
        var registration = Registration(Now(data), Now(data).AddDays(10));
        CompanyPaidCycleDto? cycle = operation == "register" ? null : await Register(admin, company, registration);
        DateTime instant;
        if (expiry == "token") instant = admin.TokenExpiresAtUtc;
        else
        {
            instant = Now(data).AddMinutes(1);
            await using var db = Fixture.CreateContext();
            await db.BrowserSessions.Where(x => x.Id == admin.SessionId).ExecuteUpdateAsync(s => s.SetProperty(x => x.ExpiresAt, instant));
        }
        var before = await Facts();
        if (operation == "register") observer.ReadMarker = "INSERT INTO \"SubscriptionPaidCycles\"";
        observer.OnRead = () => data.Clock.Now = new DateTimeOffset(instant);
        observer.Enabled = true;
        var response = operation switch
        {
            "register" or "replay" => await Post(admin, CyclesPath(company), registration),
            "annul" => await Post(admin, AnnulPath(company, cycle!.Id), Annulment()),
            "list" => await admin.Client.GetAsync(CyclesPath(company)),
            _ => await admin.Client.GetAsync(CommandPath(company, registration["commandId"]!.GetValue<Guid>()))
        };
        observer.Enabled = false;
        Assert.True(observer.Read);
        await Rejected(response, HttpStatusCode.Unauthorized, "NAO_AUTENTICADO");
        Assert.Equal(before, await Facts());
    }

    [Fact]
    public async Task FactInstantIsCapturedBeforeTheWriteEvenWhenTheClockAdvances()
    {
        var observer = new CycleObserver();
        var data = NewData();
        await using var api = data.Api(observer);
        using var admin = await Admin(api);
        using var owner = await ManualReceiptTestData.User(api);
        var company = await Company(owner);
        var instant = Now(data);
        observer.Marker = "INSERT INTO \"SubscriptionPaidCycles\"";
        observer.OnWrite = () => data.Clock.Now = data.Clock.Now.AddSeconds(2);
        observer.Enabled = true;
        var cycle = await Register(admin, company, Registration(instant, instant.AddDays(10)));
        Assert.Equal(Iso(instant), cycle.RecordedAtUtc);
        var annulledAt = Now(data);
        Assert.Equal(instant.AddSeconds(2), annulledAt);
        observer.Reset("INSERT INTO \"CompanyPaidCycleAnnulments\"");
        var annulled = await Ok(await Post(admin, AnnulPath(company, cycle.Id), Annulment()));
        observer.Enabled = false;
        Assert.Equal(Iso(annulledAt), annulled.Annulment!.AnnulledAtUtc);
        await using var db = Fixture.CreateContext();
        Assert.Equal(instant, (await db.Set<CompanyPaidCycleCommand>().SingleAsync()).RecordedAtUtc);
        Assert.Equal(annulledAt, (await db.AuditEvents.SingleAsync(x => x.Action == CompanyPaidCycleAuditActions.Annulled)).OccurredAt);
    }

    [Fact]
    public async Task SimultaneousOverlappingRegistrationsPersistOneCycle()
    {
        var rendezvous = new Rendezvous(2);
        var data = NewData();
        var diagnostics = new SafeApiErrorDiagnostics();
        await using var api = data.Api(diagnostics.Register, rendezvous);
        using var admin = await Admin(api);
        using var owner = await ManualReceiptTestData.User(api);
        var company = await Company(owner);
        rendezvous.Enabled = true;
        var responses = await Task.WhenAll(
            Post(admin, CyclesPath(company), Registration(Now(data), Now(data).AddDays(10))),
            Post(admin, CyclesPath(company), Registration(Now(data), Now(data).AddDays(5))));
        rendezvous.Enabled = false;
        var serverErrors = responses.Where(response => (int)response.StatusCode >= 500).ToArray();
        Assert.True(serverErrors.Length == 0,
            "Unexpected API 5xx. Safe ApiExceptionHandler diagnostic: " +
            (diagnostics.Codes.Length == 0 ? "no safe log captured" : diagnostics.Codes));
        Assert.Equal(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }, responses.Select(x => x.StatusCode).Order());
        Assert.Contains(await Code(responses.Single(x => x.StatusCode == HttpStatusCode.Conflict)),
            new[] { "PAID_CYCLE_OVERLAP", "PAID_CYCLE_CONCURRENCY_RETRY" });
        Assert.Equal((1, 1, 0, 0, 1), await Facts());
    }

    [Fact]
    public async Task SimultaneousSameKeyReturnsTheSameCycleTwice()
    {
        var rendezvous = new Rendezvous(2);
        var data = NewData();
        await using var api = data.Api(rendezvous);
        using var admin = await Admin(api);
        using var owner = await ManualReceiptTestData.User(api);
        var company = await Company(owner);
        var body = Registration(Now(data), Now(data).AddDays(10));
        rendezvous.Enabled = true;
        var responses = await Task.WhenAll(Post(admin, CyclesPath(company), body), Post(admin, CyclesPath(company), body));
        rendezvous.Enabled = false;
        Assert.All(responses, x => Assert.Equal(HttpStatusCode.OK, x.StatusCode));
        Assert.Equal(await responses[0].Content.ReadAsStringAsync(), await responses[1].Content.ReadAsStringAsync());
        Assert.Equal((1, 1, 0, 0, 1), await Facts());
    }

    [Fact]
    public async Task SimultaneousSameEvidenceInDifferentCompaniesPersistsOneCycle()
    {
        var rendezvous = new Rendezvous(2);
        var data = NewData();
        await using var api = data.Api(rendezvous);
        using var admin = await Admin(api);
        using var owner = await ManualReceiptTestData.User(api);
        var first = await Company(owner, "Evidência A");
        var second = await Company(owner, "Evidência B");
        rendezvous.Enabled = true;
        var responses = await Task.WhenAll(
            Post(admin, CyclesPath(first), Registration(Now(data), Now(data).AddDays(10), evidence: "SINT-DISPUTA-1")),
            Post(admin, CyclesPath(second), Registration(Now(data), Now(data).AddDays(10), evidence: "SINT-DISPUTA-1")));
        rendezvous.Enabled = false;
        Assert.Equal(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }, responses.Select(x => x.StatusCode).Order());
        Assert.Equal("PAID_CYCLE_EVIDENCE_DUPLICATE", await Code(responses.Single(x => x.StatusCode == HttpStatusCode.Conflict)));
        Assert.Equal((1, 1, 0, 0, 1), await Facts());
    }

    [Fact]
    public async Task SimultaneousRegistrationAndAnnulmentWithOneKeyKeepOneOperation()
    {
        var rendezvous = new Rendezvous(2);
        var data = NewData();
        await using var api = data.Api(rendezvous);
        using var admin = await Admin(api);
        using var owner = await ManualReceiptTestData.User(api);
        var company = await Company(owner);
        var current = await Register(admin, company, Registration(Now(data), Now(data).AddDays(10)));
        var key = Guid.NewGuid();
        rendezvous.Enabled = true;
        var responses = await Task.WhenAll(
            Post(admin, CyclesPath(company), Registration(Now(data).AddDays(10), Now(data).AddDays(20), command: key)),
            Post(admin, AnnulPath(company, current.Id), Annulment(command: key)));
        rendezvous.Enabled = false;
        Assert.Equal(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }, responses.Select(x => x.StatusCode).Order());
        Assert.Equal("PAID_CYCLE_COMMAND_MISMATCH", await Code(responses.Single(x => x.StatusCode == HttpStatusCode.Conflict)));
        await using var db = Fixture.CreateContext();
        Assert.Equal(1, await db.Set<CompanyPaidCycleCommand>().CountAsync(x => x.CommandId == key) +
            await db.Set<CompanyPaidCycleAnnulment>().CountAsync(x => x.CommandId == key));
    }

    [Fact]
    public async Task SimultaneousAnnulmentsOfOneCycleKeepOneAnnulment()
    {
        var rendezvous = new Rendezvous(2);
        var data = NewData();
        await using var api = data.Api(rendezvous);
        using var admin = await Admin(api);
        using var other = await Admin(api);
        using var owner = await ManualReceiptTestData.User(api);
        var company = await Company(owner);
        var current = await Register(admin, company, Registration(Now(data), Now(data).AddDays(10)));
        rendezvous.Enabled = true;
        var responses = await Task.WhenAll(
            Post(admin, AnnulPath(company, current.Id), Annulment("Primeiro motivo sintético")),
            Post(other, AnnulPath(company, current.Id), Annulment("Segundo motivo sintético")));
        rendezvous.Enabled = false;
        Assert.Equal(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }, responses.Select(x => x.StatusCode).Order());
        Assert.Contains(await Code(responses.Single(x => x.StatusCode == HttpStatusCode.Conflict)),
            new[] { "PAID_CYCLE_ALREADY_ANNULLED", "PAID_CYCLE_CONCURRENCY_RETRY" });
        Assert.Equal((1, 1, 1, 1, 2), await Facts());
    }

    [Fact]
    public async Task CorrectRegistrationWaitsForTheCompanyLockHeldByAnnulment()
    {
        var observer = new CycleObserver();
        var data = NewData();
        await using var api = data.Api(observer);
        using var admin = await Admin(api);
        using var owner = await ManualReceiptTestData.User(api);
        var company = await Company(owner);
        var wrong = await Register(admin, company, Registration(Now(data), Now(data).AddDays(10), evidence: "SINT-TROCA-1"));
        observer.Marker = "FROM \"SubscriptionPaidCycles\"";
        observer.Lock = "FOR NO KEY UPDATE";
        observer.PauseAfterLock = true;
        observer.Enabled = true;
        var annul = Post(admin, AnnulPath(company, wrong.Id), Annulment());
        await observer.Locked.Task.WaitAsync(TimeSpan.FromSeconds(15));
        var correct = Post(admin, CyclesPath(company), Registration(Now(data), Now(data).AddDays(10), evidence: "SINT-TROCA-1"));
        try
        {
            await WaitForAnyLock(correct);
            observer.Continue.TrySetResult();
            await Ok(await annul.WaitAsync(TimeSpan.FromSeconds(15)));
            var concurrent = await correct.WaitAsync(TimeSpan.FromSeconds(15));
            observer.Enabled = false;
            if (concurrent.StatusCode != HttpStatusCode.OK)
            {
                Assert.Equal(HttpStatusCode.Conflict, concurrent.StatusCode);
                Assert.Contains(await Code(concurrent),
                    new[] { "PAID_CYCLE_OVERLAP", "PAID_CYCLE_EVIDENCE_DUPLICATE", "PAID_CYCLE_CONCURRENCY_RETRY" });
                await Register(admin, company, Registration(Now(data), Now(data).AddDays(10), evidence: "SINT-TROCA-1"));
            }
            await using var db = Fixture.CreateContext();
            var valid = await db.Set<SubscriptionPaidCycle>().Where(x => x.CompanyId == company).ToArrayAsync();
            Assert.NotEqual(wrong.Id, Assert.Single(valid).Id);
        }
        finally
        {
            observer.Continue.TrySetResult();
            observer.Enabled = false;
            await annul.WaitAsync(TimeSpan.FromSeconds(15));
            await correct.WaitAsync(TimeSpan.FromSeconds(15));
        }
    }

    [Theory]
    [InlineData("register")]
    [InlineData("annul")]
    public async Task RejectedCommitReturnsRetryWithoutPartialFactsAndAllowsTheSameCommand(string operation)
    {
        var data = NewData();
        await using var api = data.Api();
        using var admin = await Admin(api);
        using var owner = await ManualReceiptTestData.User(api);
        var company = await Company(owner);
        var existing = await Register(admin, company, Registration(Now(data), Now(data).AddDays(10)));
        var body = operation == "register" ? Registration(Now(data).AddDays(10), Now(data).AddDays(20)) : Annulment();
        var path = operation == "register" ? CyclesPath(company) : AnnulPath(company, existing.Id);
        var table = operation == "register" ? "CompanyPaidCycleCommands" : "CompanyPaidCycleAnnulments";
        var before = await Facts();
        await using var db = Fixture.CreateContext();
        var script1 = $$"""
            CREATE FUNCTION test_a2_commit_conflict() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN RAISE EXCEPTION 'Synthetic deferred A2 commit conflict' USING ERRCODE = '40001'; END $$;
            CREATE CONSTRAINT TRIGGER test_a2_commit_conflict AFTER INSERT ON "{{table}}"
                DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION test_a2_commit_conflict();
            """;
        await db.Database.ExecuteSqlRawAsync(script1);
        HttpResponseMessage failed;
        try
        {
            failed = await Post(admin, path, body);
        }
        finally
        {
            var script2 = $$"""
                DROP TRIGGER test_a2_commit_conflict ON "{{table}}";
                DROP FUNCTION test_a2_commit_conflict();
                """;
            await db.Database.ExecuteSqlRawAsync(script2);
        }
        await Rejected(failed, HttpStatusCode.Conflict, "PAID_CYCLE_CONCURRENCY_RETRY");
        Assert.Equal(before, await Facts());
        Assert.Null((await Row(existing.Id)).AnnulmentId);
        Assert.Equal("NotFound", (await Lookup(admin, company, body["commandId"]!.GetValue<Guid>())).State);
        var first = await Post(admin, path, body);
        var raw = await first.Content.ReadAsStringAsync();
        await Ok(first);
        Assert.Equal(raw, await (await Post(admin, path, body)).Content.ReadAsStringAsync());
        var after = await Facts();
        Assert.Equal(before.Audits + 1, after.Audits);
        Assert.Equal(operation == "register" ? before.Commands + 1 : before.Annulments + 1,
            operation == "register" ? after.Commands : after.Annulments);
    }

    [Theory]
    [InlineData("register-audit")]
    [InlineData("annul-audit")]
    [InlineData("annul-marker")]
    public async Task FailureInsideTheTransactionLeavesNoFact(string failure)
    {
        var breaker = new MarkerBreaker();
        var data = NewData();
        await using var api = data.Api(breaker);
        using var admin = await Admin(api);
        using var owner = await ManualReceiptTestData.User(api);
        var company = await Company(owner);
        var existing = await Register(admin, company, Registration(Now(data), Now(data).AddDays(10)));
        var register = failure == "register-audit";
        var body = register ? Registration(Now(data).AddDays(10), Now(data).AddDays(20)) : Annulment();
        var path = register ? CyclesPath(company) : AnnulPath(company, existing.Id);
        var action = register ? CompanyPaidCycleAuditActions.Registered : CompanyPaidCycleAuditActions.Annulled;
        var before = await Facts();
        await using var db = Fixture.CreateContext();
        HttpResponseMessage failed;
        if (failure == "annul-marker")
        {
            breaker.Enabled = true;
            failed = await Post(admin, path, body);
            breaker.Enabled = false;
        }
        else
        {
            var script3 = $$"""
                CREATE FUNCTION test_a2_audit_failure() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                  IF NEW."Action" = '{{action}}' THEN RAISE EXCEPTION 'Synthetic A2 audit failure'; END IF;
                  RETURN NEW;
                END $$;
                CREATE TRIGGER test_a2_audit_failure BEFORE INSERT ON "AuditEvents"
                  FOR EACH ROW EXECUTE FUNCTION test_a2_audit_failure();
                """;
            await db.Database.ExecuteSqlRawAsync(script3);
            try
            {
                failed = await Post(admin, path, body);
            }
            finally
            {
                await db.Database.ExecuteSqlRawAsync("""
                    DROP TRIGGER test_a2_audit_failure ON "AuditEvents";
                    DROP FUNCTION test_a2_audit_failure();
                    """);
            }
        }
        await Rejected(failed, HttpStatusCode.InternalServerError, "ERRO_INTERNO");
        Assert.Equal(before, await Facts());
        Assert.Null((await Row(existing.Id)).AnnulmentId);
        Assert.Equal("NotFound", (await Lookup(admin, company, body["commandId"]!.GetValue<Guid>())).State);
        await Ok(await Post(admin, path, body));
    }

    private async Task WaitForLock(int backend, Task pending)
    {
        await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync();
        await using var check = new NpgsqlCommand("SELECT EXISTS (SELECT 1 FROM pg_stat_activity WHERE pid = @pid AND wait_event_type = 'Lock')", connection);
        check.Parameters.AddWithValue("pid", backend);
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            Assert.False(pending.IsCompleted);
            if ((bool)(await check.ExecuteScalarAsync())!) return;
            await Task.Delay(20);
        }
        Assert.Fail("The concurrent PostgreSQL statement did not wait for the held A2 lock.");
    }

    private async Task WaitForAnyLock(Task pending)
    {
        await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync();
        await using var check = new NpgsqlCommand(
            "SELECT EXISTS (SELECT 1 FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock' AND query LIKE '%FROM \"Empresas\"%')", connection);
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            Assert.False(pending.IsCompleted);
            if ((bool)(await check.ExecuteScalarAsync())!) return;
            await Task.Delay(20);
        }
        Assert.Fail("The concurrent registration did not wait for the company lock held by the annulment.");
    }

    private sealed class CycleObserver : DbCommandInterceptor
    {
        private int _invoked;
        private int _read;
        public bool Enabled { get; set; }
        public string Marker { get; set; } = "";
        public string Lock { get; set; } = "FOR SHARE";
        public string ReadMarker { get; set; } = "\"CompanyPaidCycleAnnulments\"";
        public bool PauseAfterLock { get; set; }
        public Func<Task>? BeforeLock { get; set; }
        public Action? OnRead { get; set; }
        public Action? OnWrite { get; set; }
        public bool Invoked => _invoked == 1;
        public bool Read => _read == 1;
        public TaskCompletionSource Locked { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Continue { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Reset(string marker)
        {
            Marker = marker;
            _invoked = 0;
        }

        private bool Selected(DbCommand command) => Enabled && Marker.Length > 0 &&
            command.CommandText.Contains(Marker, StringComparison.Ordinal) &&
            command.CommandText.Contains(Lock, StringComparison.Ordinal) &&
            command.Transaction?.IsolationLevel == IsolationLevel.Serializable;

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
        {
            if (Selected(command) && BeforeLock is not null && Interlocked.Exchange(ref _invoked, 1) == 0)
                await BeforeLock();
            return result;
        }

        public override async ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
            int result, CancellationToken ct = default)
        {
            if (Selected(command) && PauseAfterLock && Interlocked.Exchange(ref _invoked, 1) == 0)
            {
                Locked.TrySetResult();
                await Continue.Task.WaitAsync(TimeSpan.FromSeconds(20), ct);
            }
            return result;
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            if (Enabled && OnWrite is not null && Marker.Length > 0 && command.CommandText.Contains(Marker, StringComparison.Ordinal) &&
                Interlocked.Exchange(ref _invoked, 1) == 0)
                OnWrite();
            return ValueTask.FromResult(result);
        }

        public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
            DbDataReader result, CancellationToken ct = default)
        {
            if (Enabled && OnRead is not null && command.Transaction is not null &&
                command.CommandText.Contains(ReadMarker, StringComparison.Ordinal) &&
                Interlocked.Exchange(ref _read, 1) == 0)
                OnRead();
            return ValueTask.FromResult(result);
        }
    }

    private sealed class Rendezvous(int parties) : DbCommandInterceptor
    {
        private int _arrived;
        private readonly TaskCompletionSource _all = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool Enabled { get; set; }

        public override async ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
            int result, CancellationToken ct = default)
        {
            if (Enabled && command.Transaction?.IsolationLevel == IsolationLevel.Serializable &&
                command.CommandText.Contains("FROM \"AspNetUsers\"", StringComparison.Ordinal) &&
                command.CommandText.Contains("FOR SHARE", StringComparison.Ordinal))
            {
                var arrived = Interlocked.Increment(ref _arrived);
                if (arrived <= parties)
                {
                    if (arrived == parties) _all.TrySetResult();
                    await _all.Task.WaitAsync(TimeSpan.FromSeconds(20), ct);
                }
            }
            return result;
        }
    }

    private sealed class MarkerBreaker : DbCommandInterceptor
    {
        public bool Enabled { get; set; }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
        {
            if (Enabled && command.CommandText.Contains("SET \"AnnulmentId\"", StringComparison.Ordinal))
                throw new InvalidOperationException("Synthetic A2 marker failure.");
            return ValueTask.FromResult(result);
        }
    }
}

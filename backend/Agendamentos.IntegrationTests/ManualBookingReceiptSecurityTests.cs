using System.Data;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Finance;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class ManualBookingReceiptSecurityTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    [Theory]
    [InlineData("/api/v2/financeiro/recebimentos/atendimentos?context=Personal", 401)]
    [InlineData("/api/v2/financeiro/atendimentos/00000000-0000-0000-0000-000000000001/recebimento", 401)]
    [InlineData("/api/v2/financeiro/recebimentos/comandos/00000000-0000-0000-0000-000000000001", 401)]
    [InlineData("/api/v2/financeiro/atendimentos/00000000-0000-0000-0000-000000000001/snapshot", 401)]
    [InlineData("/api/v2/financeiro/atendimentos/not-a-guid/recebimento", 404)]
    [InlineData("/api/v2/financeiro/atendimentos/not-a-guid/snapshot", 404)]
    [InlineData("/api/v2/financeiro/unmatched", 404)]
    public async Task AnonymousAndUnmatchedFinancialRoutesAlwaysPreventResponseStorage(string route, int status)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var actor = status == 404 ? await ManualReceiptTestData.User(api) : null;
        using var anonymous = api.CreateClient();
        var response = await (actor?.Client ?? anonymous).GetAsync(route);
        Assert.Equal((HttpStatusCode)status, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Theory]
    [InlineData("account")]
    [InlineData("stamp")]
    [InlineData("session")]
    [InlineData("booking")]
    [InlineData("customer")]
    [InlineData("owner")]
    [InlineData("membership")]
    [InlineData("grant")]
    [InlineData("cycle")]
    [InlineData("annulment")]
    [InlineData("benefit")]
    public async Task RevocationCommittedBeforeSelectedProofLockRejectsAndRollsBack(string change)
    {
        var observer = new LockObserver();
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api(observer);
        using var setup = await Setup(api, data, change);
        observer.Table = Table(change);
        observer.BeforeLock = async () =>
        {
            if (change == "cycle")
            {
                data.Clock.Now = new DateTimeOffset(setup.Cycle.EndsAtUtc);
                return;
            }
            await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
            await connection.OpenAsync();
            await using var mutation = Mutation(connection, change, setup, data);
            Assert.Equal(Rows(change), await mutation.ExecuteNonQueryAsync());
        };
        observer.Enabled = true;
        var response = await setup.Actor.Client.PostAsJsonAsync(ManualReceiptTestData.ReceiptPath(setup.Booking), setup.Input);
        observer.Enabled = false;
        Assert.True(observer.Invoked);
        Assert.Contains(response.StatusCode, change is "account" or "stamp" or "session"
            ? new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Conflict }
            : change is "cycle" or "annulment" or "benefit"
                ? new[] { HttpStatusCode.Forbidden, HttpStatusCode.Conflict }
                : new[] { HttpStatusCode.NotFound, HttpStatusCode.Conflict });
        await AssertRolledBack(setup.Booking);
    }

    [Theory]
    [InlineData("account")]
    [InlineData("stamp")]
    [InlineData("session")]
    [InlineData("booking")]
    [InlineData("customer")]
    [InlineData("owner")]
    [InlineData("membership")]
    [InlineData("grant")]
    [InlineData("annulment")]
    [InlineData("benefit")]
    public async Task RevocationAfterSelectedProofLockWaitsForConfirmationCommitAndBlocksNextWriting(string change)
    {
        var observer = new LockObserver();
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api(observer);
        using var setup = await Setup(api, data, change);
        var second = await data.Book(setup.Scope, "11:00");
        var nextInput = ManualReceiptTestData.Input(await ManualReceiptTestData.Preview(setup.Actor, second), setup.Actor, setup.Input.ReceiverKind!);
        observer.Table = Table(change);
        observer.PauseAfterLock = true;
        observer.Enabled = true;
        var confirmation = setup.Actor.Client.PostAsJsonAsync(ManualReceiptTestData.ReceiptPath(setup.Booking), setup.Input);
        await observer.Locked.Task.WaitAsync(TimeSpan.FromSeconds(15));
        await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync();
        await using var mutation = Mutation(connection, change, setup, data);
        var revocation = mutation.ExecuteNonQueryAsync();
        try
        {
            await AssertWaitingForLock(connection.ProcessID, revocation);
            Assert.False(confirmation.IsCompleted);
            observer.Continue.TrySetResult();
            var response = await confirmation.WaitAsync(TimeSpan.FromSeconds(15));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
            var receipt = (await response.Content.ReadFromJsonAsync<ManualBookingReceiptDto>())!;
            Assert.Equal(Rows(change), await revocation.WaitAsync(TimeSpan.FromSeconds(15)));
            observer.Enabled = false;
            await using var evidence = Fixture.CreateContext();
            Assert.Equal(receipt.Id, Assert.Single(await evidence.Set<ManualBookingReceipt>().ToArrayAsync()).Id);
            Assert.Single(await evidence.AuditEvents.Where(x => x.Action == "RecebimentoManual.Confirmado").ToArrayAsync());
            Assert.Equal("Cliente recebido", (await evidence.Set<ManualBookingReceipt>().SingleAsync()).CustomerName);
            if (change == "booking") nextInput = setup.Input with { CommandId = Guid.NewGuid() };
            var nextResponse = await setup.Actor.Client.PostAsJsonAsync(
                ManualReceiptTestData.ReceiptPath(change == "booking" ? setup.Booking : second), nextInput);
            Assert.Contains(nextResponse.StatusCode, new[] { HttpStatusCode.Unauthorized, HttpStatusCode.NotFound,
                HttpStatusCode.Forbidden, HttpStatusCode.Conflict });
            Assert.Equal(1, await evidence.Set<ManualBookingReceipt>().CountAsync());
        }
        finally
        {
            observer.Continue.TrySetResult();
            observer.Enabled = false;
            await confirmation.WaitAsync(TimeSpan.FromSeconds(15));
            await revocation.WaitAsync(TimeSpan.FromSeconds(15));
        }
    }

    [Theory]
    [InlineData("token")]
    [InlineData("session")]
    [InlineData("cycle")]
    [InlineData("benefit")]
    public async Task ReliableFinalInstantRejectsExpiredTokenSessionCycleOrBenefitAndRollsBack(string expiry)
    {
        var observer = new LockObserver();
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api(observer);
        using var setup = await Setup(api, data, expiry == "benefit" ? "benefit" : expiry == "session" ? "session" : "cycle");
        DateTime instant;
        if (expiry == "token") instant = setup.Actor.TokenExpiresAtUtc;
        else if (expiry == "session")
        {
            instant = data.Clock.Now.UtcDateTime.AddMinutes(1);
            await using var db = Fixture.CreateContext();
            await db.BrowserSessions.Where(x => x.Id == setup.Actor.SessionId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.ExpiresAt, instant));
        }
        else instant = setup.Cycle.EndsAtUtc;
        observer.OnFinalResourceRead = () => data.Clock.Now = new DateTimeOffset(instant);
        observer.Enabled = true;
        var response = await setup.Actor.Client.PostAsJsonAsync(ManualReceiptTestData.ReceiptPath(setup.Booking), setup.Input);
        observer.Enabled = false;
        Assert.True(observer.FinalResourceObserved);
        Assert.Equal(expiry is "token" or "session" ? HttpStatusCode.Unauthorized : HttpStatusCode.Forbidden, response.StatusCode);
        await AssertRolledBack(setup.Booking);
    }

    [Fact]
    public async Task FinalValidationCannotReplaceExpiredLockedPersonalCycleWithDifferentActiveCompanyBenefit()
    {
        var observer = new LockObserver();
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api(observer);
        using var setup = await Setup(api, data, "cycle");
        var response = await setup.Actor.Client.PostAsJsonAsync("/api/v2/empresas", new { nome = "Prova alternativa não escolhida" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var company = (await response.Content.ReadFromJsonAsync<EmpresaDto>())!;
        await data.Paid(null, company.Id);
        observer.OnFinalResourceRead = () => data.Clock.Now = new DateTimeOffset(setup.Cycle.EndsAtUtc);
        observer.Enabled = true;
        var confirmation = await setup.Actor.Client.PostAsJsonAsync(ManualReceiptTestData.ReceiptPath(setup.Booking), setup.Input);
        observer.Enabled = false;
        Assert.True(observer.FinalResourceObserved);
        Assert.Equal(HttpStatusCode.Forbidden, confirmation.StatusCode);
        var rights = (await setup.Actor.Client.GetFromJsonAsync<PlanEntitlementDto>("/api/v2/particular/direitos"))!;
        Assert.True(rights.CanCreateFinancialEntries);
        Assert.Equal(company.Id, rights.BenefitFromCompanyId);
        await AssertRolledBack(setup.Booking);
    }

    [Fact]
    public async Task DatabaseAuditFailureRollsBackReceiptAndPreservesSnapshotAndBookingOutcome()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Personal(api);
        await data.Paid(scope.Owner.Id, null);
        var booking = await data.Book(scope);
        var snapshotPath = $"/api/v2/financeiro/atendimentos/{booking}/snapshot";
        var before = await scope.Owner.Client.GetFromJsonAsync<BookingFinancialSnapshotDto>(snapshotPath);
        var input = ManualReceiptTestData.Input(await ManualReceiptTestData.Preview(scope.Owner, booking), scope.Owner, "Personal");
        await using var db = Fixture.CreateContext();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE FUNCTION f1_test_fail_receipt_audit() RETURNS trigger LANGUAGE plpgsql AS $body$
            BEGIN
              IF NEW."Action" = 'RecebimentoManual.Confirmado' THEN
                RAISE EXCEPTION 'Synthetic receipt audit failure';
              END IF;
              RETURN NEW;
            END;
            $body$;
            CREATE TRIGGER f1_test_fail_receipt_audit BEFORE INSERT ON "AuditEvents"
              FOR EACH ROW EXECUTE FUNCTION f1_test_fail_receipt_audit();
            """);
        try
        {
            Assert.Equal(HttpStatusCode.InternalServerError, (await scope.Owner.Client.PostAsJsonAsync(ManualReceiptTestData.ReceiptPath(booking), input)).StatusCode);
            await AssertRolledBack(booking);
            Assert.Equal(before, await scope.Owner.Client.GetFromJsonAsync<BookingFinancialSnapshotDto>(snapshotPath));
            Assert.Equal(ContextBookingStatus.Concluido, await db.ContextBookings.Where(x => x.Id == booking).Select(x => x.Status).SingleAsync());
            var command = (await scope.Owner.Client.GetFromJsonAsync<ManualBookingReceiptCommandDto>(ManualReceiptTestData.CommandPath(input.CommandId!.Value)))!;
            Assert.Equal("NotFound", command.State);
            Assert.Null(command.Receipt);
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("""
                DROP TRIGGER f1_test_fail_receipt_audit ON "AuditEvents";
                DROP FUNCTION f1_test_fail_receipt_audit();
                """);
        }
        await ManualReceiptTestData.Confirm(scope.Owner, booking, input);
    }

    [Theory]
    [InlineData("account")]
    [InlineData("stamp")]
    [InlineData("session")]
    public async Task PersistedOwnCommandDoesNotBypassRevokedCredential(string change)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var setup = await Setup(api, data, change);
        await ManualReceiptTestData.Confirm(setup.Actor, setup.Booking, setup.Input);
        await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync();
        await using var mutation = Mutation(connection, change, setup, data);
        Assert.Equal(1, await mutation.ExecuteNonQueryAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, (await setup.Actor.Client.GetAsync(ManualReceiptTestData.CommandPath(setup.Input.CommandId!.Value))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await setup.Actor.Client.PostAsJsonAsync(ManualReceiptTestData.ReceiptPath(setup.Booking), setup.Input)).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.Single(await db.Set<ManualBookingReceipt>().ToArrayAsync());
        Assert.Single(await db.AuditEvents.Where(x => x.Action == "RecebimentoManual.Confirmado").ToArrayAsync());
    }

    private sealed record SecuritySetup(ManualReceiptTestData.Scope Scope, ManualReceiptTestData.Actor Actor,
        Guid Booking, ConfirmManualBookingReceiptInput Input, SubscriptionPaidCycle Cycle,
        Guid SuccessorId, Guid? BenefitCompanyId, Guid? ActorMembershipId) : IDisposable
    {
        public void Dispose()
        {
            Scope.Dispose();
            if (Actor.Id != Scope.Owner.Id && Actor.Id != Scope.Professional.Id) Actor.Dispose();
        }
    }

    private async Task<SecuritySetup> Setup(TestApi api, ManualReceiptTestData data, string change)
    {
        var company = change is "owner" or "membership" or "grant" or "annulment";
        var scope = company ? await data.Company(api) : await data.Personal(api, browser: change == "session");
        var actor = scope.Owner;
        Guid? membership = null;
        if (change is "membership" or "grant")
        {
            actor = await data.Attendant(api, scope);
            await data.Grant(scope, actor, FuncoesEmpresa.FinanceiroPagamentosConfirmar, true);
            await using var db = Fixture.CreateContext();
            membership = await db.VinculosEmpresa.Where(x => x.EmpresaId == scope.CompanyId && x.UsuarioId == actor.Id)
                .Select(x => x.Id).SingleAsync();
        }
        var (successor, _, _) = await api.AccountAsync();
        Guid? benefitCompany = null;
        if (change == "benefit")
        {
            var response = await actor.Client.PostAsJsonAsync("/api/v2/empresas", new { nome = "Prova benefício QA" });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            benefitCompany = (await response.Content.ReadFromJsonAsync<EmpresaDto>())!.Id;
        }
        var cycle = await data.Paid(company || benefitCompany is not null ? null : actor.Id, scope.CompanyId ?? benefitCompany,
            data.Clock.Now.UtcDateTime.AddMinutes(10),
            change == "annulment" ? PaidCycleOrigin.ApprovedPayment : PaidCycleOrigin.SyntheticTest);
        var booking = await data.Book(scope);
        var input = ManualReceiptTestData.Input(await ManualReceiptTestData.Preview(actor, booking), actor, company ? "CompanyCash" : "Personal");
        return new(scope, actor, booking, input, cycle, successor.Id, benefitCompany, membership);
    }

    private static string Table(string change) => change switch
    {
        "account" or "stamp" => "AspNetUsers",
        "session" => "BrowserSessions",
        "booking" => "AgendamentosContextuais",
        "customer" => "ClientesContextuais",
        "owner" or "benefit" => "Empresas",
        "membership" => "VinculosEmpresa",
        "grant" => "PermissoesVinculo",
        "cycle" or "annulment" => "SubscriptionPaidCycles",
        _ => throw new ArgumentOutOfRangeException(nameof(change))
    };

    private static NpgsqlCommand Mutation(NpgsqlConnection connection, string change, SecuritySetup setup, ManualReceiptTestData data)
    {
        var sql = change switch
        {
            "account" => "UPDATE \"AspNetUsers\" SET \"AccessEnabled\" = false WHERE \"Id\" = @id",
            "stamp" => "UPDATE \"AspNetUsers\" SET \"SecurityStamp\" = @value WHERE \"Id\" = @id",
            "session" => "UPDATE \"BrowserSessions\" SET \"RevokedAt\" = @value WHERE \"Id\" = @id",
            "booking" => "UPDATE \"AgendamentosContextuais\" SET \"Status\" = 'Cancelado' WHERE \"Id\" = @id",
            "customer" => "UPDATE \"ClientesContextuais\" SET \"Name\" = 'Cliente posterior' WHERE \"Id\" = @id",
            "owner" or "benefit" => "UPDATE \"Empresas\" SET \"ProprietarioId\" = @value WHERE \"Id\" = @id",
            "membership" => "UPDATE \"VinculosEmpresa\" SET \"Estado\" = 'Encerrado' WHERE \"Id\" = @id",
            "grant" => "UPDATE \"PermissoesVinculo\" SET \"Permitida\" = false WHERE \"VinculoId\" = @id AND \"Funcao\" = 'FinanceiroPagamentosConfirmar'",
            "annulment" => """
                INSERT INTO "CompanyPaidCycleAnnulments" ("Id", "CycleId", "CompanyId", "ActorId", "CommandId", "Reason", "PayloadHash", "AnnulledAtUtc")
                VALUES (@annulment, @id, @company, @actor, @command, 'Registro sintético anulado', repeat('a', 64), @value);
                UPDATE "SubscriptionPaidCycles" SET "AnnulmentId" = @annulment WHERE "Id" = @id
                """,
            _ => throw new ArgumentOutOfRangeException(nameof(change))
        };
        var id = change switch
        {
            "session" => setup.Actor.SessionId!.Value,
            "booking" => setup.Booking,
            "customer" => setup.Scope.CustomerId,
            "owner" => setup.Scope.CompanyId!.Value,
            "benefit" => setup.BenefitCompanyId!.Value,
            "membership" or "grant" => setup.ActorMembershipId!.Value,
            "annulment" => setup.Cycle.Id,
            _ => setup.Actor.Id
        };
        var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        if (change == "stamp") command.Parameters.AddWithValue("value", Guid.NewGuid().ToString("N"));
        if (change is "session" or "annulment") command.Parameters.AddWithValue("value", data.Clock.Now.UtcDateTime);
        if (change == "annulment")
        {
            command.Parameters.AddWithValue("annulment", Guid.NewGuid());
            command.Parameters.AddWithValue("company", setup.Scope.CompanyId!.Value);
            command.Parameters.AddWithValue("actor", setup.Scope.Owner.Id);
            command.Parameters.AddWithValue("command", Guid.NewGuid());
        }
        if (change is "owner" or "benefit") command.Parameters.AddWithValue("value", setup.SuccessorId);
        return command;
    }

    private static int Rows(string change) => change == "annulment" ? 2 : 1;

    private async Task AssertWaitingForLock(int backend, Task revocation)
    {
        await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync();
        await using var check = new NpgsqlCommand("SELECT EXISTS (SELECT 1 FROM pg_stat_activity WHERE pid = @pid AND wait_event_type = 'Lock')", connection);
        check.Parameters.AddWithValue("pid", backend);
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            if ((bool)(await check.ExecuteScalarAsync())!)
            {
                Assert.False(revocation.IsCompleted);
                return;
            }
            Assert.False(revocation.IsCompleted);
            await Task.Delay(20);
        }
        Assert.Fail("The real PostgreSQL revocation did not wait for the held confirmation lock.");
    }

    private async Task AssertRolledBack(Guid booking)
    {
        await using var db = Fixture.CreateContext();
        Assert.False(await db.Set<ManualBookingReceipt>().AnyAsync(x => x.BookingId == booking));
        Assert.Empty(await db.AuditEvents.Where(x => x.Action == "RecebimentoManual.Confirmado").ToArrayAsync());
    }

    private sealed class LockObserver : DbCommandInterceptor
    {
        private int _invoked;
        private int _fresh;
        public bool Enabled { get; set; }
        public string? Table { get; set; }
        public bool Invoked => _invoked == 1;
        public bool FinalResourceObserved => _fresh == 1;
        public bool PauseAfterLock { get; set; }
        public Func<Task>? BeforeLock { get; set; }
        public Action? OnFinalResourceRead { get; set; }
        public TaskCompletionSource Locked { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Continue { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private bool Selected(DbCommand command) => Enabled && Table is not null &&
            command.CommandText.Contains($"FROM \"{Table}\"", StringComparison.Ordinal) &&
            command.CommandText.Contains("FOR SHARE", StringComparison.Ordinal);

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
                Assert.Equal(IsolationLevel.Serializable, command.Transaction!.IsolationLevel);
                Locked.TrySetResult();
                await Continue.Task.WaitAsync(TimeSpan.FromSeconds(20), ct);
            }
            return result;
        }

        public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
            DbDataReader result, CancellationToken ct = default)
        {
            if (Enabled && OnFinalResourceRead is not null && command.Transaction is null &&
                command.CommandText.Contains("\"BookingFinancialSnapshots\"", StringComparison.Ordinal) && Interlocked.Exchange(ref _fresh, 1) == 0)
                OnFinalResourceRead();
            return ValueTask.FromResult(result);
        }
    }
}

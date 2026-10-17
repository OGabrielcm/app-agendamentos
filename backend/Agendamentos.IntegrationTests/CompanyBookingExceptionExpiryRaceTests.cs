using System.Data.Common;
using System.Net;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Finance;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed partial class CompanyBookingExceptionCreationTests
{
    [Fact]
    public async Task ExpiryWorkerHoldingProposalRowWinsAgainstFinalAcceptanceOnSeparateConnection()
    {
        var data = new ManualReceiptTestData(Fixture);
        var gate = new ExpiryRaceWorkerReadGate();
        await using var api = data.Api(gate);
        using var scope = await data.Company(api);
        var proposal = await Create(scope, await ExpiryInput(scope, data));
        await Accept(scope, proposal, true);
        var workerClock = new ManualReceiptTestData.MutableClock(new DateTimeOffset(proposal.StartsAtUtc));
        data.Clock.Now = new DateTimeOffset(proposal.StartsAtUtc).AddTicks(-10);
        Assert.True(data.Clock.Now < workerClock.Now);
        using var worker = Expiry(api, workerClock);
        gate.Enabled = true;
        var expiry = worker.ExpireDueAsync(default);
        Task<HttpResponseMessage>? finalAcceptance = null;
        try
        {
            await gate.WorkerLockedProposal.Task.WaitAsync(TimeSpan.FromSeconds(30));
            finalAcceptance = SlotRaceAcceptFinal(scope, proposal);
            await gate.FinalAcceptanceStarted.Task.WaitAsync(TimeSpan.FromSeconds(30));
            Assert.NotEqual(gate.WorkerPid, gate.FinalAcceptancePid);
            await ExpiryRaceWaitForDatabaseLock(gate.FinalAcceptancePid);
        }
        finally
        {
            gate.ReleaseWorker.TrySetResult();
        }

        Assert.Equal(1, await expiry);
        using var response = await finalAcceptance!;
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains(new[] { "M2_CONCORRENCIA_REVALIDAR", "M2_PROPOSTA_EXPIRADA", "M2_PROPOSTA_ENCERRADA" },
            code => body.Contains(code, StringComparison.Ordinal));
        await using var db = Fixture.CreateContext();
        var stored = await db.CompanyBookingExceptionProposals.SingleAsync();
        Assert.Equal(CompanyBookingExceptionStatus.Expired, stored.Status);
        Assert.Null(stored.BookingId);
        Assert.Equal(proposal.StartsAtUtc, stored.TerminalCausalAtUtc);
        Assert.Equal(proposal.StartsAtUtc, stored.TerminalAtUtc);
        Assert.Equal(3, await db.CompanyBookingExceptionDecisions.CountAsync());
        Assert.Single(await db.CompanyBookingExceptionDecisions.Where(x =>
            x.Kind == CompanyBookingExceptionDecisionKind.Expire).ToArrayAsync());
        Assert.Empty(await db.CompanyBookingExceptionDecisions.Where(x =>
            x.Kind == CompanyBookingExceptionDecisionKind.AcceptProfessional ||
            x.Kind == CompanyBookingExceptionDecisionKind.Effectivate).ToArrayAsync());
        Assert.Single(await db.AuditEvents.Where(x => x.ResourceId == proposal.Id &&
            x.Action == "ExcecaoAgenda.Expirada").ToArrayAsync());
        Assert.Empty(await db.AuditEvents.Where(x => x.Action == "ExcecaoAgenda.Efetivada").ToArrayAsync());
        Assert.Empty(await db.ContextBookings.ToArrayAsync());
        Assert.Empty(await db.Set<BookingFinancialSnapshot>().ToArrayAsync());
    }

    private async Task ExpiryRaceWaitForDatabaseLock(int pid)
    {
        await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT EXISTS (SELECT 1 FROM pg_stat_activity WHERE pid = @pid AND wait_event_type = 'Lock')",
            connection);
        command.Parameters.AddWithValue("pid", pid);
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            if ((bool)(await command.ExecuteScalarAsync())!) return;
            await Task.Delay(50);
        }
        Assert.Fail($"PostgreSQL backend {pid} did not wait on the proposal row lock.");
    }

    private sealed class ExpiryRaceWorkerReadGate : DbCommandInterceptor
    {
        private int entered;
        public bool Enabled { get; set; }
        public int WorkerPid { get; private set; }
        public int FinalAcceptancePid { get; private set; }
        public TaskCompletionSource WorkerLockedProposal { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource FinalAcceptanceStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ReleaseWorker { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (Enabled && command.CommandText.Contains("FROM \"PropostasExcecaoAgenda\"", StringComparison.Ordinal) &&
                eventData.Connection is NpgsqlConnection connection)
            {
                if (command.CommandText.Contains("FOR UPDATE SKIP LOCKED", StringComparison.Ordinal))
                    WorkerPid = connection.ProcessID;
                else if (command.CommandText.Contains("FOR UPDATE", StringComparison.Ordinal))
                {
                    FinalAcceptancePid = connection.ProcessID;
                    FinalAcceptanceStarted.TrySetResult();
                }
            }
            return ValueTask.FromResult(result);
        }

        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command,
            CommandExecutedEventData eventData, DbDataReader result,
            CancellationToken cancellationToken = default)
        {
            if (Enabled && command.CommandText.Contains("FROM \"PropostasExcecaoAgenda\"", StringComparison.Ordinal) &&
                command.CommandText.Contains("FOR UPDATE SKIP LOCKED", StringComparison.Ordinal) &&
                Interlocked.CompareExchange(ref entered, 1, 0) == 0)
            {
                WorkerLockedProposal.TrySetResult();
                await ReleaseWorker.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            }
            return result;
        }
    }
}

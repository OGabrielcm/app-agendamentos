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

public sealed partial class CompanyBookingExceptionCreationTests
{
    [Fact]
    public async Task FinalAcceptanceRacingWithCompanyBookingLeavesOnlyTheCommittedBooking()
    {
        var data = new ManualReceiptTestData(Fixture);
        var gate = new SlotRaceEffectuationGate();
        await using var api = data.Api(gate);
        using var scope = await data.Company(api);
        var proposal = await SlotRaceCreateProposal(scope);
        await Accept(scope, proposal, true);
        gate.Enabled = true;
        var final = SlotRaceAcceptFinal(scope, proposal);
        HttpResponseMessage bookingResponse;
        try
        {
            await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30));
            bookingResponse = await scope.Owner.Client.PostAsJsonAsync(scope.BookingsPath, new
            {
                customerId = scope.CustomerId,
                serviceId = scope.ServiceId,
                professionalId = scope.Professional.Id,
                spaceId = scope.SpaceId,
                date = scope.Date,
                startTime = "17:00"
            });
        }
        finally
        {
            gate.Release.TrySetResult();
        }
        using (bookingResponse)
        using (var finalResponse = await final)
        {
            Assert.True(bookingResponse.StatusCode == HttpStatusCode.Created,
                $"{bookingResponse.StatusCode}: {await bookingResponse.Content.ReadAsStringAsync()}");
            await SlotRaceAssertConflict(finalResponse, "M2_HORARIO_INDISPONIVEL", "M2_CONCORRENCIA_REVALIDAR");
        }
        Assert.NotEqual(gate.EffectuationPid, gate.CompetitorPids.Single());
        await using var db = Fixture.CreateContext();
        Assert.Single(await db.ContextBookings.ToArrayAsync());
        Assert.Single(await db.Set<BookingFinancialSnapshot>().ToArrayAsync());
        Assert.Equal(2, await db.CompanyBookingExceptionDecisions.CountAsync());
        var stored = await db.CompanyBookingExceptionProposals.SingleAsync();
        Assert.Equal(CompanyBookingExceptionStatus.AwaitingProfessional, stored.Status);
        Assert.Null(stored.BookingId);
        Assert.Empty(await db.CompanyBookingExceptionDecisions.Where(x =>
            x.Kind == CompanyBookingExceptionDecisionKind.Effectivate).ToArrayAsync());
        Assert.Empty(await db.AuditEvents.Where(x => x.Action == "ExcecaoAgenda.Efetivada").ToArrayAsync());
    }

    [Fact]
    public async Task FinalAcceptanceRacingWithCompanySeriesLeavesTheSeriesAtomic()
    {
        var data = new ManualReceiptTestData(Fixture);
        var gate = new SlotRaceEffectuationGate();
        await using var api = data.Api(gate);
        using var scope = await data.Company(api);
        var proposal = await SlotRaceCreateProposal(scope);
        await Accept(scope, proposal, true);
        gate.Enabled = true;
        var final = SlotRaceAcceptFinal(scope, proposal);
        HttpResponseMessage seriesResponse;
        try
        {
            await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30));
            seriesResponse = await scope.Owner.Client.PostAsJsonAsync($"{scope.BookingsPath}/serie", new
            {
                customerId = scope.CustomerId,
                serviceId = scope.ServiceId,
                professionalId = scope.Professional.Id,
                spaceId = scope.SpaceId,
                occurrences = new[]
                {
                    new { date = scope.Date, startTime = "17:00" },
                    new { date = scope.Date.AddDays(7), startTime = "17:00" }
                }
            });
        }
        finally
        {
            gate.Release.TrySetResult();
        }
        using (seriesResponse)
        using (var finalResponse = await final)
        {
            Assert.True(seriesResponse.StatusCode == HttpStatusCode.Created,
                $"{seriesResponse.StatusCode}: {await seriesResponse.Content.ReadAsStringAsync()}");
            var series = (await seriesResponse.Content.ReadFromJsonAsync<CompanySeriesCreatedDto>())!;
            Assert.Equal(2, series.Bookings.Count);
            Assert.Equal(new[] { scope.Date, scope.Date.AddDays(7) }, series.Bookings.Select(x => x.Date));
            await SlotRaceAssertConflict(finalResponse, "M2_HORARIO_INDISPONIVEL", "M2_CONCORRENCIA_REVALIDAR");
        }
        Assert.NotEqual(gate.EffectuationPid, gate.CompetitorPids.Single());
        await using var db = Fixture.CreateContext();
        Assert.Equal(2, await db.ContextBookings.CountAsync());
        Assert.Equal(2, await db.Set<BookingFinancialSnapshot>().CountAsync());
        Assert.Equal(2, await db.ContextBookings.Where(x => x.SeriesId != null).CountAsync());
        Assert.Single(await db.ContextBookings.Where(x => x.SeriesId != null)
            .Select(x => x.SeriesId).Distinct().ToArrayAsync());
        Assert.Equal(2, await db.CompanyBookingExceptionDecisions.CountAsync());
        var stored = await db.CompanyBookingExceptionProposals.SingleAsync();
        Assert.Equal(CompanyBookingExceptionStatus.AwaitingProfessional, stored.Status);
        Assert.Null(stored.BookingId);
        Assert.Empty(await db.CompanyBookingExceptionDecisions.Where(x =>
            x.Kind == CompanyBookingExceptionDecisionKind.Effectivate).ToArrayAsync());
        Assert.Empty(await db.AuditEvents.Where(x => x.Action == "ExcecaoAgenda.Efetivada").ToArrayAsync());
    }

    [Fact]
    public async Task FinalAcceptanceRacingWithCompanyChangeProposalLeavesTheHoldAndNoPartialBooking()
    {
        var data = new ManualReceiptTestData(Fixture);
        var gate = new SlotRaceEffectuationGate();
        await using var api = data.Api(gate);
        using var scope = await data.Company(api);
        var originalBooking = await SlotRaceCreateCompanyBooking(scope, "16:00");
        var proposal = await SlotRaceCreateProposal(scope);
        await Accept(scope, proposal, true);
        gate.Enabled = true;
        var final = SlotRaceAcceptFinal(scope, proposal);
        HttpResponseMessage holdResponse;
        try
        {
            await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30));
            holdResponse = await scope.Owner.Client.PostAsJsonAsync(
                $"{scope.BookingsPath}/{originalBooking}/propostas",
                new { date = scope.Date, startTime = "17:00" });
        }
        finally
        {
            gate.Release.TrySetResult();
        }
        using (holdResponse)
        using (var finalResponse = await final)
        {
            Assert.Equal(HttpStatusCode.Created, holdResponse.StatusCode);
            var hold = (await holdResponse.Content.ReadFromJsonAsync<BookingChangeProposalDto>())!;
            Assert.Equal("Pending", hold.Status);
            await SlotRaceAssertConflict(finalResponse, "M2_HORARIO_INDISPONIVEL", "M2_CONCORRENCIA_REVALIDAR");
        }
        Assert.NotEqual(gate.EffectuationPid, gate.CompetitorPids.Single());
        await using var db = Fixture.CreateContext();
        Assert.Single(await db.ContextBookings.ToArrayAsync());
        Assert.Single(await db.Set<BookingFinancialSnapshot>().ToArrayAsync());
        Assert.Single(await db.BookingChangeProposals.Where(x => x.Status == BookingProposalStatus.Pending).ToArrayAsync());
        Assert.Equal(2, await db.CompanyBookingExceptionDecisions.CountAsync());
        var stored = await db.CompanyBookingExceptionProposals.SingleAsync();
        Assert.Equal(CompanyBookingExceptionStatus.AwaitingProfessional, stored.Status);
        Assert.Null(stored.BookingId);
        Assert.Empty(await db.CompanyBookingExceptionDecisions.Where(x =>
            x.Kind == CompanyBookingExceptionDecisionKind.Effectivate).ToArrayAsync());
        Assert.Empty(await db.AuditEvents.Where(x => x.Action == "ExcecaoAgenda.Efetivada").ToArrayAsync());
    }

    [Fact]
    public async Task CompetingFinalAcceptancesForSameProposalSerializeOnTheProposalRow()
    {
        var data = new ManualReceiptTestData(Fixture);
        var gate = new SlotRaceProposalRowGate();
        await using var api = data.Api(gate);
        using var scope = await data.Company(api);
        var proposal = await SlotRaceCreateProposal(scope);
        await Accept(scope, proposal, true);
        gate.Enabled = true;
        var first = SlotRaceAcceptFinal(scope, proposal);
        Task<HttpResponseMessage>? second = null;
        try
        {
            await gate.FirstLockReader.Task.WaitAsync(TimeSpan.FromSeconds(30));
            second = SlotRaceAcceptFinal(scope, proposal);
            await gate.SecondLockReader.Task.WaitAsync(TimeSpan.FromSeconds(30));
            var firstPid = gate.LockReaderPids.ElementAt(0);
            var secondPid = gate.LockReaderPids.ElementAt(1);
            Assert.NotEqual(firstPid, secondPid);
            await SlotRaceWaitForDatabaseLock(secondPid);
        }
        finally
        {
            gate.ReleaseFirst.TrySetResult();
        }
        using var firstResponse = await first;
        using var secondResponse = await second!;
        Assert.Single(new[] { firstResponse, secondResponse }, x => x.StatusCode == HttpStatusCode.OK);
        var loser = firstResponse.StatusCode == HttpStatusCode.Conflict ? firstResponse : secondResponse;
        await SlotRaceAssertConflict(loser, "M2_LADO_JA_ACEITO", "M2_CONCORRENCIA_REVALIDAR");
        await using var db = Fixture.CreateContext();
        Assert.Single(await db.ContextBookings.ToArrayAsync());
        Assert.Single(await db.Set<BookingFinancialSnapshot>().ToArrayAsync());
        Assert.Equal(CompanyBookingExceptionStatus.Effective,
            await db.CompanyBookingExceptionProposals.Select(x => x.Status).SingleAsync());
        Assert.Equal(4, await db.CompanyBookingExceptionDecisions.CountAsync());
        Assert.Single(await db.CompanyBookingExceptionDecisions.Where(x =>
            x.Kind == CompanyBookingExceptionDecisionKind.Effectivate).ToArrayAsync());
    }

    [Fact]
    public async Task CompetingFinalAcceptancesForDifferentProposalsUseSeparatePostgresConnections()
    {
        var data = new ManualReceiptTestData(Fixture);
        var gate = new SlotRaceEffectuationGate { RendezvousTwoEffectuations = true };
        await using var api = data.Api(gate);
        using var scope = await data.Company(api);
        var first = await SlotRaceCreateProposal(scope);
        var second = await SlotRaceCreateProposal(scope, first.SpaceId);
        await Accept(scope, first, true);
        await Accept(scope, second, true);
        gate.Enabled = true;
        var tasks = new[] { SlotRaceAcceptFinal(scope, first), SlotRaceAcceptFinal(scope, second) };
        try
        {
            await gate.BothEffectuationsReached.Task.WaitAsync(TimeSpan.FromSeconds(30));
            Assert.Equal(2, gate.EffectuationPids.Distinct().Count());
        }
        finally
        {
            gate.ReleaseBoth.TrySetResult();
        }
        using var firstResponse = await tasks[0];
        using var secondResponse = await tasks[1];
        Assert.Single(new[] { firstResponse, secondResponse }, x => x.StatusCode == HttpStatusCode.OK);
        var loser = firstResponse.StatusCode == HttpStatusCode.Conflict ? firstResponse : secondResponse;
        await SlotRaceAssertConflict(loser, "M2_HORARIO_INDISPONIVEL", "M2_CONCORRENCIA_REVALIDAR");
        await using var db = Fixture.CreateContext();
        Assert.Single(await db.ContextBookings.ToArrayAsync());
        Assert.Single(await db.Set<BookingFinancialSnapshot>().ToArrayAsync());
        Assert.Equal(1, await db.CompanyBookingExceptionDecisions.CountAsync(x =>
            x.Kind == CompanyBookingExceptionDecisionKind.Effectivate));
        Assert.Equal(1, await db.CompanyBookingExceptionProposals.CountAsync(x =>
            x.Status == CompanyBookingExceptionStatus.Effective && x.BookingId != null));
        Assert.Equal(1, await db.CompanyBookingExceptionProposals.CountAsync(x =>
            x.Status == CompanyBookingExceptionStatus.AwaitingProfessional && x.BookingId == null));
        Assert.Equal(6, await db.CompanyBookingExceptionDecisions.CountAsync());
        Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.Action == "ExcecaoAgenda.Efetivada"));
    }

    private static async Task<CompanyBookingExceptionProposalDto> SlotRaceCreateProposal(
        ManualReceiptTestData.Scope scope, Guid? targetSpaceId = null)
    {
        var spaceId = targetSpaceId;
        if (spaceId is null)
        {
            using var spaceResponse = await scope.Owner.Client.PostAsJsonAsync(
                $"/api/v2/empresas/{scope.CompanyId}/espacos", new { nome = "Sala exceção disputa" });
            Assert.Equal(HttpStatusCode.Created, spaceResponse.StatusCode);
            spaceId = (await spaceResponse.Content.ReadFromJsonAsync<EspacoDto>())!.Id;
        }
        using var previewResponse = await scope.Owner.Client.PostAsJsonAsync($"{scope.BookingsPath}/excecoes/previa",
            new CompanyBookingExceptionPreviewInput(scope.Professional.Id, spaceId, scope.ServiceId,
                scope.Date, new TimeOnly(17, 0)), Json);
        Assert.True(previewResponse.StatusCode == HttpStatusCode.OK,
            $"{previewResponse.StatusCode}: {await previewResponse.Content.ReadAsStringAsync()}");
        var preview = (await previewResponse.Content.ReadFromJsonAsync<CompanyBookingExceptionPreviewDto>())!;
        Assert.False(preview.WithinAgreement);
        Assert.True(preview.CanPrepareException);
        var input = new CreateCompanyBookingExceptionProposalInput(Guid.NewGuid(), scope.CustomerId,
            scope.Professional.Id, spaceId, scope.ServiceId, scope.Date, new TimeOnly(17, 0),
            preview.PreviewDigest, false);
        return await Create(scope, input);
    }

    private static async Task<Guid> SlotRaceCreateCompanyBooking(ManualReceiptTestData.Scope scope, string start)
    {
        using var response = await scope.Owner.Client.PostAsJsonAsync(scope.BookingsPath,
            new
            {
                customerId = scope.CustomerId,
                serviceId = scope.ServiceId,
                professionalId = scope.Professional.Id,
                spaceId = scope.SpaceId,
                date = scope.Date,
                startTime = start
            });
        Assert.True(response.StatusCode == HttpStatusCode.Created,
            $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<CompanyBookingDto>())!.Id;
    }

    private static Task<HttpResponseMessage> SlotRaceAcceptFinal(ManualReceiptTestData.Scope scope,
        CompanyBookingExceptionProposalDto proposal) => scope.Professional.Client.PostAsJsonAsync(
        $"{scope.BookingsPath}/excecoes/propostas/{proposal.Id}/aceitar-profissional",
        new CompanyBookingExceptionCommandInput(Guid.NewGuid(), proposal.FactsDigest));

    private static async Task SlotRaceAssertConflict(HttpResponseMessage response, params string[] codes)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains(codes, code => body.Contains(code, StringComparison.Ordinal));
    }

    private async Task SlotRaceWaitForDatabaseLock(int pid)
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
        Assert.Fail($"PostgreSQL backend {pid} did not wait on a row lock.");
    }

    private sealed class SlotRaceEffectuationGate : SaveChangesInterceptor
    {
        private int entered;
        private int effectuationArrivals;
        private readonly List<int> effectuationPids = [];
        private readonly List<int> competitorPids = [];
        public bool Enabled { get; set; }
        public bool RendezvousTwoEffectuations { get; init; }
        public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource BothEffectuationsReached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ReleaseBoth { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int EffectuationPid { get; private set; }
        public IReadOnlyList<int> EffectuationPids { get { lock (effectuationPids) return effectuationPids.ToArray(); } }
        public IReadOnlyList<int> CompetitorPids { get { lock (competitorPids) return competitorPids.ToArray(); } }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!Enabled) return result;
            var context = eventData.Context!;
            var pid = ((NpgsqlConnection)context.Database.GetDbConnection()).ProcessID;
            var effectuation = context.ChangeTracker.Entries<CompanyBookingExceptionProposal>().Any(x =>
                x.State == EntityState.Modified && x.Entity.Status == CompanyBookingExceptionStatus.Effective);
            if (effectuation)
            {
                lock (effectuationPids) effectuationPids.Add(pid);
                if (RendezvousTwoEffectuations)
                {
                    if (Interlocked.Increment(ref effectuationArrivals) == 2)
                        BothEffectuationsReached.TrySetResult();
                    await ReleaseBoth.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
                }
                else if (Interlocked.CompareExchange(ref entered, 1, 0) == 0)
                {
                    EffectuationPid = pid;
                    Reached.TrySetResult();
                    await Release.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
                }
            }
            else if (context.ChangeTracker.Entries<ContextBooking>().Any(x => x.State == EntityState.Added))
            {
                lock (competitorPids) competitorPids.Add(pid);
            }
            else if (context.ChangeTracker.Entries<BookingChangeProposal>().Any(x => x.State == EntityState.Added))
            {
                lock (competitorPids) competitorPids.Add(pid);
            }
            return result;
        }
    }

    private sealed class SlotRaceProposalRowGate : DbCommandInterceptor
    {
        private int entered;
        private int lockReaders;
        private readonly List<int> lockReaderPids = [];
        public bool Enabled { get; set; }
        public TaskCompletionSource FirstLockReader { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource SecondLockReader { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ReleaseFirst { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public IReadOnlyList<int> LockReaderPids { get { lock (lockReaderPids) return lockReaderPids.ToArray(); } }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (Enabled && command.CommandText.Contains("FROM \"PropostasExcecaoAgenda\"", StringComparison.Ordinal) &&
                command.CommandText.Contains("FOR UPDATE", StringComparison.Ordinal))
            {
                var arrival = Interlocked.Increment(ref lockReaders);
                lock (lockReaderPids) lockReaderPids.Add(((NpgsqlConnection)eventData.Connection!).ProcessID);
                if (arrival == 1) FirstLockReader.TrySetResult();
                if (arrival == 2) SecondLockReader.TrySetResult();
            }
            return ValueTask.FromResult(result);
        }

        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command,
            CommandExecutedEventData eventData, DbDataReader result,
            CancellationToken cancellationToken = default)
        {
            if (Enabled && command.CommandText.Contains("FROM \"PropostasExcecaoAgenda\"", StringComparison.Ordinal) &&
                command.CommandText.Contains("FOR UPDATE", StringComparison.Ordinal) &&
                Interlocked.CompareExchange(ref entered, 1, 0) == 0)
                await ReleaseFirst.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            return result;
        }
    }
}

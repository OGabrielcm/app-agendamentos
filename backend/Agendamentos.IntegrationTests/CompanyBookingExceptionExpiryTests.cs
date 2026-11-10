using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed partial class CompanyBookingExceptionCreationTests
{
    private static CompanyBookingExceptionExpiryWorker Expiry(TestApi api, TimeProvider clock) =>
        new(api.Services.GetRequiredService<IDbContextFactory<AppDbContext>>(), clock,
            NullLogger<CompanyBookingExceptionExpiryWorker>.Instance);

    private static DateTime SoonStart(ManualReceiptTestData data)
    {
        var target = data.Clock.Now.UtcDateTime.AddMinutes(20);
        var start = new DateTime(target.Year, target.Month, target.Day, target.Hour, target.Minute, 0, DateTimeKind.Utc);
        return start.AddMinutes(30).Date == start.Date ? start : start.Date.AddDays(1);
    }

    private async Task<CreateCompanyBookingExceptionProposalInput> ExpiryInput(ManualReceiptTestData.Scope scope,
        ManualReceiptTestData data)
    {
        var target = SoonStart(data);
        var date = DateOnly.FromDateTime(target);
        await using var db = Fixture.CreateContext();
        await db.ContractedPeriods.Where(x => x.InvitationId == scope.AgreementId).ExecuteUpdateAsync(s =>
            s.SetProperty(x => x.DayOfWeek, (int)date.DayOfWeek).SetProperty(x => x.StartsAt, new TimeOnly(0, 0))
                .SetProperty(x => x.EndsAt, new TimeOnly(0, 1)));
        return await Input(scope, date: date, start: new TimeOnly(target.Hour, target.Minute));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(123456789)]
    public async Task ExpiryWorkerPreservesCausalTimeSystemProofAndAlreadyClosedHistory(long delayTicks)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var input = await ExpiryInput(scope, data);
        var first = await Create(scope, input);
        var second = await Create(scope, input with { CommandId = Guid.NewGuid() });
        var withdrawn = await Create(scope, input with { CommandId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.OK, (await scope.Owner.Client.PostAsJsonAsync(
            $"{Path(scope)}/propostas/{withdrawn.Id}/desistir",
            new CompanyBookingExceptionCommandInput(Guid.NewGuid(), withdrawn.FactsDigest))).StatusCode);
        await using var db = Fixture.CreateContext();
        var notices = await db.NotificationJobs.CountAsync();
        data.Clock.Now = new DateTimeOffset(first.StartsAtUtc.AddTicks(delayTicks));
        var recorded = CompanyBookingExceptionDigests.PersistedInstant(data.Clock.Now.UtcDateTime);
        using var worker = Expiry(api, data.Clock);
        Assert.Equal(2, await worker.ExpireDueAsync(default));
        Assert.Equal(0, await worker.ExpireDueAsync(default));
        foreach (var proposal in new[] { first, second })
        {
            var stored = await db.CompanyBookingExceptionProposals.AsNoTracking().SingleAsync(x => x.Id == proposal.Id);
            var decision = await db.CompanyBookingExceptionDecisions.SingleAsync(x => x.ProposalId == proposal.Id &&
                x.Kind == CompanyBookingExceptionDecisionKind.Expire);
            var audit = await db.AuditEvents.SingleAsync(x => x.ResourceId == proposal.Id && x.Action == "ExcecaoAgenda.Expirada");
            Assert.Equal(CompanyBookingExceptionStatus.Expired, stored.Status);
            Assert.Equal(proposal.StartsAtUtc, stored.TerminalCausalAtUtc);
            Assert.Equal(recorded, stored.TerminalAtUtc);
            Assert.Equal(proposal.StartsAtUtc, decision.CausalAtUtc);
            Assert.Equal(recorded, decision.RecordedAtUtc);
            Assert.Equal(proposal.FactsDigest, decision.FactsDigest);
            Assert.Null(decision.ActorId);
            Assert.Null(decision.CommandId);
            Assert.Null(decision.PayloadHash);
            Assert.Null(decision.ObservedOwnerId);
            Assert.Null(decision.ObservedMembershipId);
            Assert.Null(decision.ObservedCurrentInvitationId);
            Assert.Null(decision.ObservedRootInvitationId);
            Assert.Null(decision.ObservedIdentityReviewId);
            Assert.False(decision.ActedAsOwner);
            Assert.False(decision.ActedAsProfessional);
            Assert.Null(audit.ActorId);
            Assert.Null(audit.Reason);
            Assert.Equal(proposal.StartsAtUtc, audit.OccurredAt);
        }
        Assert.Equal(CompanyBookingExceptionStatus.Withdrawn, await db.CompanyBookingExceptionProposals
            .Where(x => x.Id == withdrawn.Id).Select(x => x.Status).SingleAsync());
        Assert.Equal(notices, await db.NotificationJobs.CountAsync());
        Assert.Empty(await db.ContextBookings.ToArrayAsync());
        Assert.Empty((await List(scope, "pending")).Items);
        Assert.Equal(3, (await List(scope, "closed")).Items.Count);
    }

    [Fact]
    public async Task ExpiryWorkerDoesNotMaterializeBeforeStartAndRollsBackWholeFailedBatch()
    {
        var data = new ManualReceiptTestData(Fixture);
        var failure = new FailAfterWrite();
        await using var api = data.Api(failure);
        using var scope = await data.Company(api);
        var input = await ExpiryInput(scope, data);
        var first = await Create(scope, input);
        await Create(scope, input with { CommandId = Guid.NewGuid() });
        using var worker = Expiry(api, data.Clock);
        data.Clock.Now = new DateTimeOffset(first.StartsAtUtc.AddTicks(-1));
        Assert.Equal(0, await worker.ExpireDueAsync(default));
        data.Clock.Now = new DateTimeOffset(first.StartsAtUtc.AddHours(2));
        failure.Enabled = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => worker.ExpireDueAsync(default));
        await using var db = Fixture.CreateContext();
        Assert.Equal(2, await db.CompanyBookingExceptionProposals.CountAsync(x => x.Status == CompanyBookingExceptionStatus.AwaitingBoth));
        Assert.Equal(2, await db.CompanyBookingExceptionDecisions.CountAsync());
        Assert.False(await db.AuditEvents.AnyAsync(x => x.Action == "ExcecaoAgenda.Expirada"));
        failure.Enabled = false;
        Assert.Equal(2, await worker.ExpireDueAsync(default));
        Assert.Equal(0, await worker.ExpireDueAsync(default));
    }

    [Fact]
    public async Task ExpiryWorkerLimitsBatchToOneHundredWithoutSkippingRemainder()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var input = await ExpiryInput(scope, data);
        var first = await Create(scope, input);
        for (var i = 1; i < 101; i++) await Create(scope, input with { CommandId = Guid.NewGuid() });
        data.Clock.Now = new DateTimeOffset(first.StartsAtUtc);
        using var worker = Expiry(api, data.Clock);
        Assert.Equal(100, await worker.ExpireDueAsync(default));
        Assert.Equal(1, await worker.ExpireDueAsync(default));
        Assert.Equal(0, await worker.ExpireDueAsync(default));
        await using var db = Fixture.CreateContext();
        Assert.Equal(101, await db.CompanyBookingExceptionProposals.CountAsync(x => x.Status == CompanyBookingExceptionStatus.Expired));
        Assert.Equal(101, await db.CompanyBookingExceptionDecisions.CountAsync(x => x.Kind == CompanyBookingExceptionDecisionKind.Expire));
        Assert.Equal(101, await db.AuditEvents.CountAsync(x => x.Action == "ExcecaoAgenda.Expirada"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompetingExpiryWorkersAndAuthorizedCommandKeepExactlyOneExpiry(bool withCommand)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var proposal = await Create(scope, await ExpiryInput(scope, data));
        data.Clock.Now = new DateTimeOffset(proposal.StartsAtUtc);
        using var first = Expiry(api, data.Clock);
        using var second = Expiry(api, data.Clock);
        async Task Run(CompanyBookingExceptionExpiryWorker worker)
        {
            var error = await Record.ExceptionAsync(() => worker.ExpireDueAsync(default));
            if (error is null) return;
            var concurrent = false;
            for (var current = error; current is not null; current = current.InnerException)
                concurrent |= current is PostgresException { SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected };
            Assert.True(concurrent, error.ToString());
        }
        async Task Command()
        {
            var result = await scope.Owner.Client.PostAsJsonAsync($"{Path(scope)}/propostas/{proposal.Id}/desistir",
                new CompanyBookingExceptionCommandInput(Guid.NewGuid(), proposal.FactsDigest));
            Assert.Equal(HttpStatusCode.Conflict, result.StatusCode);
        }
        await Task.WhenAll(Run(first), withCommand ? Command() : Run(second));
        Assert.Equal(0, await first.ExpireDueAsync(default));
        await using var db = Fixture.CreateContext();
        Assert.Equal(CompanyBookingExceptionStatus.Expired, await db.CompanyBookingExceptionProposals.Select(x => x.Status).SingleAsync());
        Assert.Single(await db.CompanyBookingExceptionDecisions.Where(x => x.Kind == CompanyBookingExceptionDecisionKind.Expire).ToArrayAsync());
        Assert.Single(await db.AuditEvents.Where(x => x.Action == "ExcecaoAgenda.Expirada").ToArrayAsync());
        Assert.Empty(await db.ContextBookings.ToArrayAsync());
    }
}

using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Finance;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed partial class CompanyBookingExceptionCreationTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RecedingClockCannotBackdateFinalAcceptanceBeforeTheFirst(bool ownerFirst)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var proposal = await Create(scope, await Input(scope));
        data.Clock.Now = new DateTimeOffset(proposal.CreatedAtUtc.AddMinutes(1));
        await Accept(scope, proposal, ownerFirst);
        data.Clock.Now = new DateTimeOffset(proposal.CreatedAtUtc.AddSeconds(30));
        var commandId = Guid.NewGuid();
        var response = await (ownerFirst ? scope.Professional.Client : scope.Owner.Client).PostAsJsonAsync(
            $"{Path(scope)}/propostas/{proposal.Id}/aceitar-{(ownerFirst ? "profissional" : "empresa")}",
            new CompanyBookingExceptionCommandInput(commandId, proposal.FactsDigest));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("M2_CONCORRENCIA_REVALIDAR", await response.Content.ReadAsStringAsync());
        await using var db = Fixture.CreateContext();
        Assert.Equal(2, await db.CompanyBookingExceptionDecisions.CountAsync());
        Assert.Empty(await db.ContextBookings.ToArrayAsync());
        Assert.Empty(await db.Set<BookingFinancialSnapshot>().ToArrayAsync());
        data.Clock.Now = new DateTimeOffset(proposal.CreatedAtUtc.AddMinutes(2));
        Assert.Equal("Effective", (await Accept(scope, proposal, !ownerFirst, commandId)).Status);
    }

    [Fact]
    public async Task FinancialVersionAcceptedAfterProposalIsCapturedWithoutRewritingConsentFacts()
    {
        var data = new ManualReceiptTestData(Fixture);
        var diagnostics = new AcceptanceDatabaseFailure();
        await using var api = data.Api(diagnostics);
        using var scope = await data.Company(api);
        var proposal = await Create(scope, await Input(scope));
        Assert.Equal("Unknown", proposal.FinancialTermsState);
        await Accept(scope, proposal, true);
        var response = await scope.Owner.Client.PostAsJsonAsync(scope.TermsPath, new
        {
            effectiveFrom = scope.Date,
            requiresAbsenceApproval = true,
            monetaryTerms = new
            {
                rentCents = 12345L,
                rentPeriod = "Monthly",
                commissionPercent = 12.3456m,
                commissionBasis = "Received",
                settlementPeriod = "Fortnightly"
            }
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var version = (await response.Content.ReadFromJsonAsync<FinancialTermsDto>())!;
        Assert.Equal(HttpStatusCode.OK, (await scope.Professional.Client.PostAsync($"{scope.TermsPath}/{version.Id}/aceitar", null)).StatusCode);
        CompanyBookingExceptionProposalDto? result = null;
        var error = await Record.ExceptionAsync(async () => result = await Accept(scope, proposal, false));
        Assert.True(error is null, $"{diagnostics.Codes}: {error}");
        Assert.Equal("Unknown", result!.FinancialTermsState);
        Assert.Equal(proposal.FactsDigest, result.FactsDigest);
        await using var db = Fixture.CreateContext();
        var snapshot = await db.Set<BookingFinancialSnapshot>().SingleAsync();
        Assert.Equal(BookingFinancialState.Known, snapshot.State);
        Assert.Equal(version.Id, snapshot.FinancialTermsVersionId);
        Assert.Equal(scope.AgreementId, snapshot.AgreementInvitationId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OwnerWhoAlsoPerformsServiceNeedsTwoExplicitAcceptanceCommands(bool ownerFirst)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var response = await scope.Owner.Client.PostAsJsonAsync($"/api/v2/convites-empresa/empresa/{scope.CompanyId}/proprio-profissional", new
        {
            periods = new[] { new { spaceId = scope.SpaceId, dayOfWeek = (int)scope.Date.DayOfWeek, startsAt = "18:00", endsAt = "18:30" } }
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var invitation = (await response.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        Assert.Equal(HttpStatusCode.OK, (await scope.Owner.Client.PostAsync($"/api/v2/convites-empresa/{invitation.Id}/aceitar", null)).StatusCode);
        await using var db = Fixture.CreateContext();
        var membership = await db.VinculosEmpresa.Where(x => x.EmpresaId == scope.CompanyId && x.UsuarioId == scope.Owner.Id)
            .Select(x => x.Id).SingleAsync();
        var self = scope with { Professional = scope.Owner, MembershipId = membership, AgreementId = invitation.Id };
        var proposal = await Create(self, await Input(self));
        var first = await Accept(self, proposal, ownerFirst);
        Assert.Equal(ownerFirst, first.Company.Accepted);
        Assert.Equal(!ownerFirst, first.Professional.Accepted);
        Assert.Empty(await db.ContextBookings.ToArrayAsync());
        Assert.Equal("Effective", (await Accept(self, proposal, !ownerFirst)).Status);
        Assert.Equal(2, await db.CompanyBookingExceptionDecisions.CountAsync(x =>
            x.Kind == CompanyBookingExceptionDecisionKind.AcceptCompany || x.Kind == CompanyBookingExceptionDecisionKind.AcceptProfessional));
        Assert.Single(await db.ContextBookings.ToArrayAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompetingFinalAcceptancesHaveOneBookingAndPreserveLosingConsent(bool differentProposals)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var input = await Input(scope);
        var first = await Create(scope, input);
        var second = differentProposals ? await Create(scope, input with { CommandId = Guid.NewGuid() }) : first;
        await Accept(scope, first, true);
        if (differentProposals) await Accept(scope, second, true);
        var responses = await Task.WhenAll(new[] { first, second }.Select(p => scope.Professional.Client.PostAsJsonAsync(
            $"{Path(scope)}/propostas/{p.Id}/aceitar-profissional", new CompanyBookingExceptionCommandInput(Guid.NewGuid(), p.FactsDigest))));
        Assert.Single(responses, x => x.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, x => x.StatusCode == HttpStatusCode.Conflict);
        await using var db = Fixture.CreateContext();
        Assert.Single(await db.ContextBookings.ToArrayAsync());
        Assert.Single(await db.Set<BookingFinancialSnapshot>().ToArrayAsync());
        Assert.Single(await db.CompanyBookingExceptionDecisions.Where(x => x.Kind == CompanyBookingExceptionDecisionKind.Effectivate).ToArrayAsync());
        if (differentProposals)
            Assert.Single(await db.CompanyBookingExceptionProposals.Where(x => x.Status == CompanyBookingExceptionStatus.AwaitingProfessional).ToArrayAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExpiryAndFinalAcceptanceAtBoundaryCommitExactlyOneTerminalOutcome(bool ownerFirst)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var proposal = await Create(scope, await ExpiryInput(scope, data));
        await Accept(scope, proposal, ownerFirst);
        data.Clock.Now = new DateTimeOffset(proposal.StartsAtUtc.AddTicks(-10));
        var expiryClock = new ManualReceiptTestData.MutableClock(new DateTimeOffset(proposal.StartsAtUtc));
        using var worker = Expiry(api, expiryClock);
        async Task Expire()
        {
            var error = await Record.ExceptionAsync(() => worker.ExpireDueAsync(default));
            if (error is null) return;
            var concurrent = false;
            for (var current = error; current is not null; current = current.InnerException)
                concurrent |= current is PostgresException { SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected };
            Assert.True(concurrent, error.ToString());
        }
        var final = (ownerFirst ? scope.Professional.Client : scope.Owner.Client).PostAsJsonAsync(
            $"{Path(scope)}/propostas/{proposal.Id}/aceitar-{(ownerFirst ? "profissional" : "empresa")}",
            new CompanyBookingExceptionCommandInput(Guid.NewGuid(), proposal.FactsDigest));
        await Task.WhenAll(Expire(), final);
        var result = await final;
        Assert.True(result.StatusCode is HttpStatusCode.OK or HttpStatusCode.Conflict);
        await worker.ExpireDueAsync(default);
        await using var db = Fixture.CreateContext();
        var stored = await db.CompanyBookingExceptionProposals.SingleAsync();
        Assert.Contains(stored.Status, new[] { CompanyBookingExceptionStatus.Effective, CompanyBookingExceptionStatus.Expired });
        Assert.Single(await db.CompanyBookingExceptionDecisions.Where(x => x.Kind == CompanyBookingExceptionDecisionKind.Effectivate ||
            x.Kind == CompanyBookingExceptionDecisionKind.Expire).ToArrayAsync());
        Assert.Equal(stored.Status == CompanyBookingExceptionStatus.Effective ? 1 : 0, await db.ContextBookings.CountAsync());
        Assert.Equal(stored.Status == CompanyBookingExceptionStatus.Effective ? 1 : 0, await db.Set<BookingFinancialSnapshot>().CountAsync());
    }
}

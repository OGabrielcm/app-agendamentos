using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Finance;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed partial class CompanyBookingExceptionCreationTests
{
    private static async Task<CompanyBookingExceptionProposalDto> Accept(ManualReceiptTestData.Scope scope,
        CompanyBookingExceptionProposalDto proposal, bool owner, Guid? commandId = null)
    {
        var response = await (owner ? scope.Owner.Client : scope.Professional.Client).PostAsJsonAsync(
            $"{Path(scope)}/propostas/{proposal.Id}/aceitar-{(owner ? "empresa" : "profissional")}",
            new CompanyBookingExceptionCommandInput(commandId ?? Guid.NewGuid(), proposal.FactsDigest));
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{response.StatusCode}: {body}");
        Assert.True(response.Headers.CacheControl?.NoStore);
        return JsonSerializer.Deserialize<CompanyBookingExceptionProposalDto>(body, Json)!;
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public async Task ExplicitAcceptancesInBothOrdersCreateOneFrozenBookingSnapshotAndLocalNotice(bool ownerFirst, bool known)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api, known);
        var proposal = await Create(scope, await Input(scope));
        var firstKey = Guid.NewGuid();
        var partial = await Accept(scope, proposal, ownerFirst, firstKey);
        Assert.Equal(ownerFirst ? "AwaitingProfessional" : "AwaitingOwner", partial.Status);
        Assert.Equal(ownerFirst, partial.Company.Accepted);
        Assert.Equal(!ownerFirst, partial.Professional.Accepted);
        Assert.Null(partial.BookingId);
        Assert.Null(partial.TerminalAtUtc);
        await using var db = Fixture.CreateContext();
        Assert.Empty(await db.ContextBookings.ToArrayAsync());
        Assert.Empty(await db.Set<BookingFinancialSnapshot>().ToArrayAsync());
        var noticesBefore = await db.NotificationJobs.CountAsync();
        var lastKey = Guid.NewGuid();
        var effective = await Accept(scope, partial, !ownerFirst, lastKey);
        Assert.Equal("Effective", effective.Status);
        Assert.Equal(effective.Status, effective.EffectiveStatus);
        Assert.True(effective.Company.Accepted);
        Assert.True(effective.Professional.Accepted);
        Assert.Empty(effective.AllowedActions);
        Assert.False(effective.ReservationHeld);
        var booking = await db.ContextBookings.SingleAsync();
        var snapshot = await db.Set<BookingFinancialSnapshot>().SingleAsync();
        var final = await db.CompanyBookingExceptionDecisions.SingleAsync(x => x.CommandId == lastKey);
        var effect = await db.CompanyBookingExceptionDecisions.SingleAsync(x => x.Kind == CompanyBookingExceptionDecisionKind.Effectivate);
        Assert.Equal(booking.Id, effective.BookingId);
        Assert.Equal(proposal.CustomerId, booking.CustomerId);
        Assert.Equal(proposal.IdentityCustomerId, booking.IdentityCustomerId);
        Assert.Equal(proposal.StartsAtUtc, booking.StartsAtUtc);
        Assert.Equal(proposal.EndsAtUtc, booking.EndsAtUtc);
        Assert.Equal(proposal.Price, booking.Price);
        Assert.Equal(proposal.DurationMinutes, booking.DurationMinutes);
        Assert.Equal(proposal.ServiceName, booking.ServiceName);
        Assert.Equal(effective.TerminalAtUtc, booking.CreatedAtUtc);
        Assert.Equal(booking.CreatedAtUtc, snapshot.CapturedAtUtc);
        Assert.Equal(booking.CreatedAtUtc, final.CausalAtUtc);
        Assert.Equal(booking.CreatedAtUtc, effect.CausalAtUtc);
        Assert.Equal(final.Id, effect.TriggeredByDecisionId);
        Assert.Equal(proposal.FactsDigest, final.FactsDigest);
        Assert.Equal(proposal.FactsDigest, effect.FactsDigest);
        Assert.Equal(scope.AgreementId, snapshot.AgreementInvitationId);
        Assert.Equal(known ? BookingFinancialState.Known : BookingFinancialState.Unknown, snapshot.State);
        Assert.True(await db.NotificationJobs.CountAsync() > noticesBefore);
        Assert.Single(await db.AuditEvents.Where(x => x.Action == "AgendamentoEmpresa.Criado").ToArrayAsync());
        Assert.Single(await db.AuditEvents.Where(x => x.Action == "ExcecaoAgenda.Efetivada").ToArrayAsync());
        var noticesAfter = await db.NotificationJobs.CountAsync();
        Assert.Equal("Effective", (await Accept(scope, proposal, ownerFirst, firstKey)).Status);
        Assert.Equal("Effective", (await Accept(scope, partial, !ownerFirst, lastKey)).Status);
        Assert.Equal(4, await db.CompanyBookingExceptionDecisions.CountAsync());
        Assert.Equal(noticesAfter, await db.NotificationJobs.CountAsync());
    }

    [Fact]
    public async Task FinalAcceptanceUsesConsentDurationAndPriceAfterCatalogChanges()
    {
        var data = new ManualReceiptTestData(Fixture);
        var diagnostics = new AcceptanceDatabaseFailure();
        await using var api = data.Api(diagnostics);
        using var scope = await data.Company(api);
        var proposal = await Create(scope, await Input(scope));
        await Accept(scope, proposal, true);
        await using var db = Fixture.CreateContext();
        await db.ContextServices.Where(x => x.Id == scope.ServiceId).ExecuteUpdateAsync(s =>
            s.SetProperty(x => x.Name, "Serviço renomeado").SetProperty(x => x.DurationMinutes, 15).SetProperty(x => x.Price, 999m));
        CompanyBookingExceptionProposalDto? result = null;
        var error = await Record.ExceptionAsync(async () => result = await Accept(scope, proposal, false));
        Assert.True(error is null, $"{diagnostics.Codes}: {error}");
        var booking = await db.ContextBookings.SingleAsync();
        Assert.Equal(proposal.FactsDigest, result!.FactsDigest);
        Assert.Equal(proposal.Price, booking.Price);
        Assert.Equal(proposal.DurationMinutes, booking.DurationMinutes);
        Assert.Equal(proposal.EndsAtUtc, booking.EndsAtUtc);
        Assert.Equal(proposal.ServiceName, booking.ServiceName);
    }

    private sealed class AcceptanceDatabaseFailure : SaveChangesInterceptor
    {
        public string Codes { get; private set; } = string.Empty;
        public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
        {
            for (var current = eventData.Exception; current is not null; current = current.InnerException)
                Codes += current is PostgresException postgres ? $" {postgres.SqlState}/{postgres.ConstraintName}" : $" {current.GetType().Name}";
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task WrongSideAndRepeatedSideCannotSupplyTheOtherAcceptance()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var proposal = await Create(scope, await Input(scope));
        var input = new CompanyBookingExceptionCommandInput(Guid.NewGuid(), proposal.FactsDigest);
        var wrong = await scope.Owner.Client.PostAsJsonAsync($"{Path(scope)}/propostas/{proposal.Id}/aceitar-profissional", input);
        Assert.Equal(HttpStatusCode.Forbidden, wrong.StatusCode);
        Assert.Contains("M2_LADO_NAO_AUTORIZADO", await wrong.Content.ReadAsStringAsync());
        await Accept(scope, proposal, true);
        var repeated = await scope.Owner.Client.PostAsJsonAsync($"{Path(scope)}/propostas/{proposal.Id}/aceitar-empresa", input);
        Assert.Equal(HttpStatusCode.Conflict, repeated.StatusCode);
        Assert.Contains("M2_LADO_JA_ACEITO", await repeated.Content.ReadAsStringAsync());
        await using var db = Fixture.CreateContext();
        Assert.Equal(2, await db.CompanyBookingExceptionDecisions.CountAsync());
        Assert.Empty(await db.ContextBookings.ToArrayAsync());
    }

    [Fact]
    public async Task ReversibleServiceFailurePreservesFirstAcceptanceAndSameFinalCommandCanBeRetried()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var proposal = await Create(scope, await Input(scope));
        await Accept(scope, proposal, true);
        await using var db = Fixture.CreateContext();
        await db.ContextServices.Where(x => x.Id == scope.ServiceId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Active, false));
        var commandId = Guid.NewGuid();
        var failed = await scope.Professional.Client.PostAsJsonAsync($"{Path(scope)}/propostas/{proposal.Id}/aceitar-profissional",
            new CompanyBookingExceptionCommandInput(commandId, proposal.FactsDigest));
        Assert.Equal(HttpStatusCode.Conflict, failed.StatusCode);
        Assert.Contains("SERVICO_INDISPONIVEL", await failed.Content.ReadAsStringAsync());
        Assert.Equal(2, await db.CompanyBookingExceptionDecisions.CountAsync());
        Assert.Empty(await db.ContextBookings.ToArrayAsync());
        await db.ContextServices.Where(x => x.Id == scope.ServiceId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Active, true));
        Assert.Equal("Effective", (await Accept(scope, proposal, false, commandId)).Status);
    }

    [Fact]
    public async Task FinalAcceptanceFailureAfterSqlRollsBackBookingSnapshotDecisionsAndNotice()
    {
        var data = new ManualReceiptTestData(Fixture);
        var failure = new FailAfterWrite();
        await using var api = data.Api(failure);
        using var scope = await data.Company(api);
        var proposal = await Create(scope, await Input(scope));
        await Accept(scope, proposal, true);
        await using var db = Fixture.CreateContext();
        var notices = await db.NotificationJobs.CountAsync();
        failure.Enabled = true;
        var response = await scope.Professional.Client.PostAsJsonAsync($"{Path(scope)}/propostas/{proposal.Id}/aceitar-profissional",
            new CompanyBookingExceptionCommandInput(Guid.NewGuid(), proposal.FactsDigest));
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(2, await db.CompanyBookingExceptionDecisions.CountAsync());
        Assert.Equal(CompanyBookingExceptionStatus.AwaitingProfessional, await db.CompanyBookingExceptionProposals.Select(x => x.Status).SingleAsync());
        Assert.Empty(await db.ContextBookings.ToArrayAsync());
        Assert.Empty(await db.Set<BookingFinancialSnapshot>().ToArrayAsync());
        Assert.False(await db.AuditEvents.AnyAsync(x => x.Action == "ExcecaoAgenda.Efetivada"));
        Assert.Equal(notices, await db.NotificationJobs.CountAsync());
    }
}

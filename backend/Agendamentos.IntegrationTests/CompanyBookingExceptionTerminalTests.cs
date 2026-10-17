using System.Data;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Agendamentos.IntegrationTests;

public sealed partial class CompanyBookingExceptionCreationTests
{
    [Theory]
    [InlineData("recusar", "owner", "Declined", "ExcecaoAgenda.Recusada")]
    [InlineData("recusar", "professional", "Declined", "ExcecaoAgenda.Recusada")]
    [InlineData("desistir", "owner", "Withdrawn", "ExcecaoAgenda.Desistida")]
    [InlineData("desistir", "professional", "Withdrawn", "ExcecaoAgenda.Desistida")]
    public async Task ClosingWithoutPriorAcceptanceIsAtomicAndReplaysWithoutDuplicateHistory(string route,
        string actor, string status, string action)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var proposal = await Create(scope, await Input(scope));
        var client = actor == "owner" ? scope.Owner.Client : scope.Professional.Client;
        var actorId = actor == "owner" ? scope.Owner.Id : scope.Professional.Id;
        var input = new CompanyBookingExceptionCommandInput(Guid.NewGuid(), proposal.FactsDigest);
        var path = $"{Path(scope)}/propostas/{proposal.Id}/{route}";
        var response = await client.PostAsJsonAsync(path, input);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var closed = (await response.Content.ReadFromJsonAsync<CompanyBookingExceptionProposalDto>(Json))!;
        Assert.Equal(status, closed.Status);
        Assert.Equal(status, closed.EffectiveStatus);
        Assert.Empty(closed.AllowedActions);
        Assert.Equal(proposal.FactsDigest, closed.FactsDigest);
        Assert.False(closed.Professional.Accepted);
        Assert.False(closed.Company.Accepted);
        Assert.False(closed.ReservationHeld);
        Assert.Equal(proposal.Id, Assert.Single((await List(scope, "closed")).Items).Id);
        Assert.Empty((await List(scope, "pending")).Items);
        var replay = await client.PostAsJsonAsync(path, input);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        var conflicting = await client.PostAsJsonAsync(path, input with { CommandId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.Conflict, conflicting.StatusCode);
        Assert.Contains("M2_PROPOSTA_ENCERRADA", await conflicting.Content.ReadAsStringAsync());
        var command = await client.GetFromJsonAsync<CompanyBookingExceptionCommandDto>($"{Path(scope)}/comandos/{input.CommandId}");
        Assert.Equal("Applied", command!.State);
        Assert.Equal(route == "recusar" ? "Decline" : "Withdraw", command.Kind);
        await using var db = Fixture.CreateContext();
        Assert.Equal(2, await db.CompanyBookingExceptionDecisions.CountAsync());
        var decision = await db.CompanyBookingExceptionDecisions.SingleAsync(x => x.CommandId == input.CommandId);
        var audit = await db.AuditEvents.SingleAsync(x => x.Action == action);
        Assert.Equal(actorId, decision.ActorId);
        Assert.Equal(actorId, audit.ActorId);
        Assert.Equal(closed.TerminalAtUtc, audit.OccurredAt);
        Assert.Equal(decision.CausalAtUtc, audit.OccurredAt);
        Assert.Null(audit.Reason);
        Assert.Empty(await db.ContextBookings.ToArrayAsync());
    }

    [Fact]
    public async Task CreatorWithOnlyAgendaManagementCannotDecideOrMaterializeATerminalState()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        using var attendant = await data.Attendant(api, scope);
        await data.Grant(scope, attendant, FuncoesEmpresa.AgendaGerir, true);
        var proposal = await Create(scope, await Input(scope, attendant.Client), attendant.Client);
        var response = await attendant.Client.PostAsJsonAsync($"{Path(scope)}/propostas/{proposal.Id}/desistir",
            new CompanyBookingExceptionCommandInput(Guid.NewGuid(), proposal.FactsDigest));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("M2_LADO_NAO_AUTORIZADO", await response.Content.ReadAsStringAsync());
        await using var db = Fixture.CreateContext();
        Assert.Equal(CompanyBookingExceptionStatus.AwaitingBoth, await db.CompanyBookingExceptionProposals.Select(x => x.Status).SingleAsync());
        Assert.Single(await db.CompanyBookingExceptionDecisions.ToArrayAsync());
    }

    [Fact]
    public async Task DecisionDigestMismatchDoesNotEndProposalAndOneKeyCannotChangeCommandKind()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var proposal = await Create(scope, await Input(scope));
        var path = $"{Path(scope)}/propostas/{proposal.Id}";
        var input = new CompanyBookingExceptionCommandInput(Guid.NewGuid(), new string('F', 64));
        var invalid = await scope.Owner.Client.PostAsJsonAsync($"{path}/desistir", input);
        Assert.Equal(HttpStatusCode.Conflict, invalid.StatusCode);
        Assert.Contains("M2_FATOS_DIVERGENTES", await invalid.Content.ReadAsStringAsync());
        await using var db = Fixture.CreateContext();
        Assert.Single(await db.CompanyBookingExceptionDecisions.ToArrayAsync());
        input = input with { FactsDigest = proposal.FactsDigest };
        Assert.Equal(HttpStatusCode.OK, (await scope.Owner.Client.PostAsJsonAsync($"{path}/desistir", input)).StatusCode);
        var divergent = await scope.Owner.Client.PostAsJsonAsync($"{path}/recusar", input);
        Assert.Equal(HttpStatusCode.Conflict, divergent.StatusCode);
        Assert.Contains("M2_COMANDO_DIVERGENTE", await divergent.Content.ReadAsStringAsync());
        Assert.Equal(2, await db.CompanyBookingExceptionDecisions.CountAsync());
    }

    [Fact]
    public async Task CompetingClosingCommandsHaveExactlyOneTerminalDecisionAndEvent()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var proposal = await Create(scope, await Input(scope));
        var responses = await Task.WhenAll(
            scope.Owner.Client.PostAsJsonAsync($"{Path(scope)}/propostas/{proposal.Id}/recusar",
                new CompanyBookingExceptionCommandInput(Guid.NewGuid(), proposal.FactsDigest)),
            scope.Professional.Client.PostAsJsonAsync($"{Path(scope)}/propostas/{proposal.Id}/desistir",
                new CompanyBookingExceptionCommandInput(Guid.NewGuid(), proposal.FactsDigest)));
        Assert.Single(responses, x => x.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, x => x.StatusCode == HttpStatusCode.Conflict);
        await using var db = Fixture.CreateContext();
        Assert.Equal(2, await db.CompanyBookingExceptionDecisions.CountAsync());
        Assert.Single(await db.AuditEvents.Where(x => x.Action == "ExcecaoAgenda.Recusada" || x.Action == "ExcecaoAgenda.Desistida").ToArrayAsync());
        Assert.Empty(await db.ContextBookings.ToArrayAsync());
    }

    [Fact]
    public async Task ClosingAtExactStartCommitsSystemExpiryBeforeReturningConflict()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var target = data.Clock.Now.UtcDateTime.AddMinutes(20);
        var date = DateOnly.FromDateTime(target);
        await using var db = Fixture.CreateContext();
        await db.ContractedPeriods.Where(x => x.InvitationId == scope.AgreementId).ExecuteUpdateAsync(s =>
            s.SetProperty(x => x.DayOfWeek, (int)date.DayOfWeek).SetProperty(x => x.StartsAt, new TimeOnly(0, 0))
                .SetProperty(x => x.EndsAt, new TimeOnly(0, 1)));
        var proposal = await Create(scope, await Input(scope, date: date, start: new TimeOnly(target.Hour, target.Minute)));
        data.Clock.Now = new DateTimeOffset(proposal.StartsAtUtc);
        var commandId = Guid.NewGuid();
        var response = await scope.Owner.Client.PostAsJsonAsync($"{Path(scope)}/propostas/{proposal.Id}/desistir",
            new CompanyBookingExceptionCommandInput(commandId, proposal.FactsDigest));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("M2_PROPOSTA_EXPIRADA", await response.Content.ReadAsStringAsync());
        Assert.True(response.Headers.CacheControl?.NoStore);
        var stored = await db.CompanyBookingExceptionProposals.SingleAsync();
        Assert.Equal(CompanyBookingExceptionStatus.Expired, stored.Status);
        var expiry = await db.CompanyBookingExceptionDecisions.SingleAsync(x => x.Kind == CompanyBookingExceptionDecisionKind.Expire);
        Assert.Null(expiry.ActorId);
        Assert.Null(expiry.CommandId);
        Assert.Null(expiry.PayloadHash);
        Assert.Equal(proposal.StartsAtUtc, expiry.CausalAtUtc);
        Assert.Equal(stored.TerminalAtUtc, expiry.RecordedAtUtc);
        var detail = (await scope.Owner.Client.GetFromJsonAsync<CompanyBookingExceptionProposalDto>(
            $"{Path(scope)}/propostas/{proposal.Id}", Json))!;
        Assert.Equal("Expired", detail.EffectiveStatus);
        Assert.Equal("EXPIRADA", detail.EffectiveReason);
        var audit = await db.AuditEvents.SingleAsync(x => x.Action == "ExcecaoAgenda.Expirada");
        Assert.Null(audit.ActorId);
        Assert.Equal(expiry.CausalAtUtc, audit.OccurredAt);
        var command = await scope.Owner.Client.GetFromJsonAsync<CompanyBookingExceptionCommandDto>($"{Path(scope)}/comandos/{commandId}");
        Assert.Equal("NotFound", command!.State);
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("professional")]
    public async Task StructuralChangeIsMaterializedByAuthorizedCommandWithoutRecordingRejectedCommand(string change)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var proposal = await Create(scope, await Input(scope));
        await using var db = Fixture.CreateContext();
        if (change == "owner")
            await db.Empresas.Where(x => x.Id == scope.CompanyId).ExecuteUpdateAsync(s => s.SetProperty(x => x.ProprietarioId, scope.Professional.Id));
        else await db.VinculosEmpresa.Where(x => x.Id == scope.MembershipId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Estado, EstadoVinculo.Encerrado));
        var client = change == "owner" ? scope.Professional.Client : scope.Owner.Client;
        var actor = change == "owner" ? scope.Professional.Id : scope.Owner.Id;
        var commandId = Guid.NewGuid();
        var response = await client.PostAsJsonAsync($"{Path(scope)}/propostas/{proposal.Id}/desistir",
            new CompanyBookingExceptionCommandInput(commandId, proposal.FactsDigest));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("M2_PROPOSTA_INVALIDADA", await response.Content.ReadAsStringAsync());
        var stored = await db.CompanyBookingExceptionProposals.SingleAsync();
        Assert.Equal(CompanyBookingExceptionStatus.Invalidated, stored.Status);
        Assert.Equal(change == "owner" ? "PROPRIETARIO_ALTERADO" : "PROFISSIONAL_INDISPONIVEL", stored.TerminalReason);
        var detail = (await client.GetFromJsonAsync<CompanyBookingExceptionProposalDto>(
            $"{Path(scope)}/propostas/{proposal.Id}", Json))!;
        Assert.Equal("Invalidated", detail.EffectiveStatus);
        Assert.Equal(stored.TerminalReason, detail.EffectiveReason);
        var invalidation = await db.CompanyBookingExceptionDecisions.SingleAsync(x => x.Kind == CompanyBookingExceptionDecisionKind.Invalidate);
        Assert.Equal(actor, invalidation.ActorId);
        Assert.Null(invalidation.CommandId);
        Assert.Null(invalidation.PayloadHash);
        Assert.Equal(stored.TerminalReason, invalidation.ReasonCode);
        Assert.Equal(stored.TerminalAtUtc, invalidation.CausalAtUtc);
        var audit = await db.AuditEvents.SingleAsync(x => x.Action == "ExcecaoAgenda.Invalidada");
        Assert.Equal(actor, audit.ActorId);
        Assert.Null(audit.Reason);
        Assert.Equal(invalidation.CausalAtUtc, audit.OccurredAt);
        Assert.Equal(proposal.FactsDigest, stored.FactsDigest);
        Assert.Equal(2, await db.CompanyBookingExceptionDecisions.CountAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task IdentityMergeAtCreationMicrosecondIsMaterializedForSourceAndSurvivor(bool originalSurvives)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var proposal = await Create(scope, await Input(scope));
        var other = (await (await scope.Owner.Client.PostAsJsonAsync($"/api/v2/empresas/{scope.CompanyId}/clientes",
            new { name = "Cadastro alternativo QA", email = "receipt-private@example.test", mobile = "11912345678" }))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var reviews = $"/api/v2/empresas/{scope.CompanyId}/clientes/revisoes";
        var review = Assert.Single((await scope.Owner.Client.GetFromJsonAsync<CustomerDuplicateReviewPage>(reviews))!.Items);
        var survivor = originalSurvives ? scope.CustomerId : other.Id;
        var fields = new CustomerMergeFieldSources(survivor, survivor, survivor, survivor);
        var preview = (await (await scope.Owner.Client.PostAsJsonAsync($"{reviews}/{review.Id}/previa-unificacao",
            new CustomerMergePreviewInput(review.ReviewFingerprint, survivor, fields)))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<CustomerMergePreview>())!;
        (await scope.Owner.Client.PostAsJsonAsync($"{reviews}/{review.Id}/confirmar-unificacao",
            new CustomerMergeConfirmationInput(preview.ReviewFingerprint, preview.PreviewDigest, survivor, fields)))
            .EnsureSuccessStatusCode();
        await using var db = Fixture.CreateContext();
        var creation = await db.CompanyBookingExceptionDecisions.AsNoTracking().SingleAsync();
        Assert.Null(creation.ObservedIdentityReviewId);
        Assert.Equal(proposal.CreatedAtUtc, await db.CustomerDuplicateReviews.Where(x => x.Id == review.Id).Select(x => x.DecidedAtUtc).SingleAsync());
        Assert.Equal(review.Id, await db.CustomerIdentityMergeMembers.Where(x => x.CustomerId == scope.CustomerId).Select(x => x.ReviewId).SingleAsync());
        var response = await scope.Owner.Client.PostAsJsonAsync($"{Path(scope)}/propostas/{proposal.Id}/desistir",
            new CompanyBookingExceptionCommandInput(Guid.NewGuid(), proposal.FactsDigest));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("M2_PROPOSTA_INVALIDADA", await response.Content.ReadAsStringAsync());
        var stored = await db.CompanyBookingExceptionProposals.SingleAsync();
        Assert.Equal(CompanyBookingExceptionStatus.Invalidated, stored.Status);
        Assert.Equal("IDENTIDADE_CLIENTE_ALTERADA", stored.TerminalReason);
        Assert.Equal(scope.CustomerId, stored.CustomerId);
        Assert.Equal(survivor, stored.IdentityCustomerId);
        Assert.Equal(proposal.FactsDigest, stored.FactsDigest);
        var invalidation = await db.CompanyBookingExceptionDecisions.SingleAsync(x => x.Kind == CompanyBookingExceptionDecisionKind.Invalidate);
        Assert.Null(invalidation.ObservedIdentityReviewId);
        Assert.Equal(creation.FactsDigest, invalidation.FactsDigest);
        Assert.Single(await db.AuditEvents.Where(x => x.Action == "ExcecaoAgenda.Invalidada").ToArrayAsync());
        Assert.Empty(await db.ContextBookings.ToArrayAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CrossingStartDuringStructuralReadExpiresInsteadOfAttemptingLateWithdrawal(bool duringObservation)
    {
        var data = new ManualReceiptTestData(Fixture);
        DateTime startsAt = default;
        var observer = new TerminalClockObserver(() => data.Clock.Now = new DateTimeOffset(startsAt), duringObservation);
        await using var api = data.Api(observer);
        using var scope = await data.Company(api);
        var target = data.Clock.Now.UtcDateTime.AddMinutes(20);
        var date = DateOnly.FromDateTime(target);
        await using var db = Fixture.CreateContext();
        await db.ContractedPeriods.Where(x => x.InvitationId == scope.AgreementId).ExecuteUpdateAsync(s =>
            s.SetProperty(x => x.DayOfWeek, (int)date.DayOfWeek).SetProperty(x => x.StartsAt, new TimeOnly(0, 0))
                .SetProperty(x => x.EndsAt, new TimeOnly(0, 1)));
        var proposal = await Create(scope, await Input(scope, date: date, start: new TimeOnly(target.Hour, target.Minute)));
        startsAt = proposal.StartsAtUtc;
        observer.Enabled = true;
        var response = await scope.Owner.Client.PostAsJsonAsync($"{Path(scope)}/propostas/{proposal.Id}/desistir",
            new CompanyBookingExceptionCommandInput(Guid.NewGuid(), proposal.FactsDigest));
        Assert.True(observer.Invoked);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("M2_PROPOSTA_EXPIRADA", await response.Content.ReadAsStringAsync());
        Assert.Equal(CompanyBookingExceptionStatus.Expired, await db.CompanyBookingExceptionProposals.Select(x => x.Status).SingleAsync());
        Assert.Single(await db.CompanyBookingExceptionDecisions.Where(x => x.Kind == CompanyBookingExceptionDecisionKind.Expire).ToArrayAsync());
        Assert.Empty(await db.CompanyBookingExceptionDecisions.Where(x => x.Kind == CompanyBookingExceptionDecisionKind.Withdraw).ToArrayAsync());
    }

    private sealed class TerminalClockObserver(Action advance, bool duringObservation) : DbCommandInterceptor
    {
        public bool Enabled { get; set; }
        public bool Invoked { get; private set; }
        private int termReads;
        public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
            DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (Enabled && !Invoked && command.Transaction?.IsolationLevel == IsolationLevel.Serializable)
            {
                var structural = command.CommandText.Contains("\"DecisoesExcecaoAgenda\"", StringComparison.Ordinal) &&
                    command.CommandText.Contains("'Create'", StringComparison.Ordinal);
                var observation = command.CommandText.Contains("\"FinancialTermsVersions\"", StringComparison.Ordinal) && ++termReads == 2;
                if (duringObservation ? observation : structural)
                {
                    Invoked = true;
                    advance();
                }
            }
            return ValueTask.FromResult(result);
        }
    }

    [Fact]
    public async Task TerminalWriteFailureRollsBackProjectionDecisionAndAudit()
    {
        var data = new ManualReceiptTestData(Fixture);
        var failure = new FailAfterWrite();
        await using var api = data.Api(failure);
        using var scope = await data.Company(api);
        var proposal = await Create(scope, await Input(scope));
        failure.Enabled = true;
        var response = await scope.Owner.Client.PostAsJsonAsync($"{Path(scope)}/propostas/{proposal.Id}/desistir",
            new CompanyBookingExceptionCommandInput(Guid.NewGuid(), proposal.FactsDigest));
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.Equal(CompanyBookingExceptionStatus.AwaitingBoth, await db.CompanyBookingExceptionProposals.Select(x => x.Status).SingleAsync());
        Assert.Single(await db.CompanyBookingExceptionDecisions.ToArrayAsync());
        Assert.Empty(await db.AuditEvents.Where(x => x.Action == "ExcecaoAgenda.Desistida").ToArrayAsync());
    }
}

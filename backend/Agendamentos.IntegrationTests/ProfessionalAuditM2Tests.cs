using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Configuration;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.IntegrationTests;

public sealed class ProfessionalAuditM2Tests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new TimeOnlyJsonConverter() }
    };

    private sealed record AuditItem(Guid Id, string Acao, string RecursoTipo, Guid RecursoId,
        Guid PessoaAfetadaId, Guid AgreementInvitationId, DateTime OcorridoEm, string CategoriaAutor);
    private sealed record AuditPage(IReadOnlyList<AuditItem> Items, string? NextCursor);

    private static string ExceptionPath(ManualReceiptTestData.Scope scope) => $"{scope.BookingsPath}/excecoes";
    private static string AuditPath(ManualReceiptTestData.Scope scope, int limit = 100, string? cursor = null) =>
        $"/api/v2/empresas/{scope.CompanyId}/auditoria-profissional?limit={limit}" +
        (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}");

    private async Task<CompanyBookingExceptionProposalDto> Create(ManualReceiptTestData.Scope scope,
        TimeOnly? startTime = null, bool confirmSimultaneous = false, DateOnly? date = null)
    {
        var start = startTime ?? new TimeOnly(19, 0);
        var bookingDate = date ?? scope.Date;
        var previewResponse = await scope.Owner.Client.PostAsJsonAsync($"{ExceptionPath(scope)}/previa",
            new CompanyBookingExceptionPreviewInput(scope.Professional.Id, scope.SpaceId, scope.ServiceId,
                bookingDate, start), Json);
        Assert.Equal(HttpStatusCode.OK, previewResponse.StatusCode);
        var preview = (await previewResponse.Content.ReadFromJsonAsync<CompanyBookingExceptionPreviewDto>(Json))!;
        var input = new CreateCompanyBookingExceptionProposalInput(Guid.NewGuid(), scope.CustomerId,
            scope.Professional.Id, scope.SpaceId, scope.ServiceId, bookingDate, start,
            preview.PreviewDigest, confirmSimultaneous);
        var createResponse = await scope.Owner.Client.PostAsJsonAsync($"{ExceptionPath(scope)}/propostas", input, Json);
        Assert.Equal(HttpStatusCode.OK, createResponse.StatusCode);
        return (await createResponse.Content.ReadFromJsonAsync<CompanyBookingExceptionProposalDto>(Json))!;
    }

    private static async Task<CompanyBookingExceptionProposalDto> Decide(ManualReceiptTestData.Scope scope,
        CompanyBookingExceptionProposalDto proposal, bool company)
    {
        var response = await (company ? scope.Owner.Client : scope.Professional.Client).PostAsJsonAsync(
            $"{ExceptionPath(scope)}/propostas/{proposal.Id}/aceitar-{(company ? "empresa" : "profissional")}",
            new CompanyBookingExceptionCommandInput(Guid.NewGuid(), proposal.FactsDigest), Json);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CompanyBookingExceptionProposalDto>(Json))!;
    }

    private static async Task<AuditPage> Read(ManualReceiptTestData.Scope scope, int limit = 100, string? cursor = null)
    {
        var response = await scope.Professional.Client.GetAsync(AuditPath(scope, limit, cursor));
        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"Expected OK but received {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Contains(response.Headers.Pragma, x => x.Name == "no-cache");
        return (await response.Content.ReadFromJsonAsync<AuditPage>())!;
    }

    private static async Task AssertInconsistent(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("\"items\"", body);
        using var document = JsonDocument.Parse(body);
        Assert.Equal("AUDITORIA_DADOS_INCONSISTENTES", document.RootElement.GetProperty("codigo").GetString());
    }

    [Fact]
    public async Task EffectiveM2HistoryIncludesEightActionSetAndOnlyNeutralProjection()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var proposal = await Create(scope);
        await Decide(scope, proposal, company: false);
        var effective = await Decide(scope, proposal, company: true);

        var response = await scope.Professional.Client.GetAsync(AuditPath(scope));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        var page = JsonSerializer.Deserialize<AuditPage>(raw, Json)!;
        var actions = page.Items.Select(x => x.Acao).ToHashSet(StringComparer.Ordinal);
        Assert.Contains("ExcecaoAgenda.Proposta", actions);
        Assert.Contains("ExcecaoAgenda.AceitaProfissional", actions);
        Assert.Contains("ExcecaoAgenda.AceitaEmpresa", actions);
        Assert.Contains("ExcecaoAgenda.Efetivada", actions);
        Assert.Contains("AgendamentoEmpresa.Criado", actions);
        var proposalEvents = page.Items.Where(x => x.RecursoId == proposal.Id).ToArray();
        Assert.Equal(4, proposalEvents.Length);
        Assert.All(proposalEvents, x =>
        {
            Assert.Equal("excecao_pontual", x.RecursoTipo);
            Assert.Equal(scope.Professional.Id, x.PessoaAfetadaId);
            Assert.Equal(scope.AgreementId, x.AgreementInvitationId);
        });
        var created = Assert.Single(page.Items, x => x.Acao == "AgendamentoEmpresa.Criado");
        Assert.Equal("atendimento", created.RecursoTipo);
        Assert.Equal(effective.BookingId, created.RecursoId);
        foreach (var secret in new[] { scope.Owner.Id.ToString(), scope.CustomerId.ToString(), scope.ServiceId.ToString(),
                     "Cliente recebido", "receipt-private@example.test", "11912345678", "Serviço recebido", "70.01", "7001",
                     "price", "customerId", "serviceId", "reason", "motivo" })
            Assert.DoesNotContain(secret, raw, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CompanyFirstAcceptanceCanEffectuateAndRemainAuditable()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var proposal = await Create(scope);
        await Decide(scope, proposal, company: true);
        var effective = await Decide(scope, proposal, company: false);

        Assert.NotNull(effective.BookingId);
        var page = await Read(scope);
        Assert.Contains(page.Items, x => x.Acao == "ExcecaoAgenda.AceitaEmpresa" && x.RecursoId == proposal.Id);
        Assert.Contains(page.Items, x => x.Acao == "ExcecaoAgenda.AceitaProfissional" && x.RecursoId == proposal.Id);
        Assert.Contains(page.Items, x => x.Acao == "ExcecaoAgenda.Efetivada" && x.RecursoId == proposal.Id);
        Assert.Contains(page.Items, x => x.Acao == "AgendamentoEmpresa.Criado" && x.RecursoId == effective.BookingId);
    }

    [Fact]
    public async Task CreateAndAcceptanceRemainInHistoryAfterWithdrawal()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var proposal = await Create(scope);
        await Decide(scope, proposal, company: false);
        var withdraw = await scope.Owner.Client.PostAsJsonAsync(
            $"{ExceptionPath(scope)}/propostas/{proposal.Id}/desistir",
            new CompanyBookingExceptionCommandInput(Guid.NewGuid(), proposal.FactsDigest), Json);
        Assert.Equal(HttpStatusCode.OK, withdraw.StatusCode);

        var page = await Read(scope);
        Assert.Contains(page.Items, x => x.Acao == "ExcecaoAgenda.Proposta" && x.RecursoId == proposal.Id);
        Assert.Contains(page.Items, x => x.Acao == "ExcecaoAgenda.AceitaProfissional" && x.RecursoId == proposal.Id);
        Assert.Contains(page.Items, x => x.Acao == "ExcecaoAgenda.Desistida" && x.RecursoId == proposal.Id);
    }

    [Fact]
    public async Task M2HistoryIsFullyValidatedBeforePagination()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var proposal = await Create(scope);
        await using (var db = Fixture.CreateContext())
        {
            var creation = await db.AuditEvents.AsNoTracking()
                .SingleAsync(x => x.ResourceId == proposal.Id && x.Action == "ExcecaoAgenda.Proposta");
            db.AuditEvents.Add(new AuditEvent
            {
                EmpresaId = creation.EmpresaId,
                ResourceId = creation.ResourceId,
                ActorId = creation.ActorId,
                Action = creation.Action,
                OccurredAt = creation.OccurredAt
            });
            await db.SaveChangesAsync();
        }

        await AssertInconsistent(await scope.Professional.Client.GetAsync(AuditPath(scope, 1)));
    }

    [Fact]
    public async Task M2AndLegacyHistoryPagesMatchTheGlobalDescendingOrder()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        foreach (var start in new[] { new TimeOnly(19, 0), new TimeOnly(20, 0), new TimeOnly(21, 0) })
        {
            var proposal = await Create(scope, start);
            await Decide(scope, proposal, company: false);
            await Decide(scope, proposal, company: true);
        }

        var expected = (await Read(scope, 100)).Items.Select(x => x.Id).ToArray();
        Assert.Contains((await Read(scope)).Items,
            x => x.Acao.StartsWith("ConviteEmpresa.", StringComparison.Ordinal));
        foreach (var limit in new[] { 1, 2 })
        {
            var actual = new List<Guid>();
            string? cursor = null;
            do
            {
                var page = await Read(scope, limit, cursor);
                actual.AddRange(page.Items.Select(x => x.Id));
                cursor = page.NextCursor;
            } while (cursor is not null);
            Assert.Equal(expected, actual);
        }
    }

    [Fact]
    public async Task MissingM2AuditProofIsRejectedBeforePagination()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var proposal = await Create(scope);
        await using (var db = Fixture.CreateContext())
        {
            var creation = await db.AuditEvents.SingleAsync(x => x.ResourceId == proposal.Id &&
                x.Action == "ExcecaoAgenda.Proposta");
            db.AuditEvents.Remove(creation);
            await db.SaveChangesAsync();
        }

        await AssertInconsistent(await scope.Professional.Client.GetAsync(AuditPath(scope, 1)));
    }

    [Fact]
    public async Task DivergentM2AuditProofIsRejectedBeforePagination()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var proposal = await Create(scope);
        await using (var db = Fixture.CreateContext())
        {
            var creation = await db.AuditEvents.SingleAsync(x => x.ResourceId == proposal.Id &&
                x.Action == "ExcecaoAgenda.Proposta");
            creation.ActorId = scope.Professional.Id;
            await db.SaveChangesAsync();
        }

        await AssertInconsistent(await scope.Professional.Client.GetAsync(AuditPath(scope, 1)));
    }

    [Fact]
    public async Task UnknownToKnownFinancialCaptureKeepsProposalHistoryValid()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var proposal = await Create(scope);
        Assert.Equal("Unknown", proposal.FinancialTermsState);
        await Decide(scope, proposal, company: false);
        var termsResponse = await scope.Owner.Client.PostAsJsonAsync(scope.TermsPath, new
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
        Assert.Equal(HttpStatusCode.Created, termsResponse.StatusCode);
        var terms = (await termsResponse.Content.ReadFromJsonAsync<FinancialTermsDto>())!;
        Assert.Equal(HttpStatusCode.OK, (await scope.Professional.Client.PostAsync(
            $"{scope.TermsPath}/{terms.Id}/aceitar", null)).StatusCode);
        var effective = await Decide(scope, proposal, company: true);

        var page = await Read(scope);
        Assert.Contains(page.Items, x => x.Acao == "ExcecaoAgenda.Efetivada" && x.RecursoId == proposal.Id);
        await using var db = Fixture.CreateContext();
        var snapshot = await db.Set<BookingFinancialSnapshot>()
            .SingleAsync(x => x.BookingId == effective.BookingId);
        Assert.Equal(BookingFinancialState.Known, snapshot.State);
        Assert.Equal(terms.Id, snapshot.FinancialTermsVersionId);
    }

    [Fact]
    public async Task DeclinedM2DecisionHasItsExactActionAndHistoricalProof()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var proposal = await Create(scope);
        var response = await scope.Professional.Client.PostAsJsonAsync(
            $"{ExceptionPath(scope)}/propostas/{proposal.Id}/recusar",
            new CompanyBookingExceptionCommandInput(Guid.NewGuid(), proposal.FactsDigest), Json);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var page = await Read(scope);
        Assert.Contains(page.Items, x => x.Acao == "ExcecaoAgenda.Proposta" && x.RecursoId == proposal.Id);
        Assert.Contains(page.Items, x => x.Acao == "ExcecaoAgenda.Recusada" && x.RecursoId == proposal.Id);
    }

    [Fact]
    public async Task ExpiredM2DecisionKeepsItsCausalStartAndLaterRecordedTime()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var upcoming = data.SoonStart();
        var start = new TimeOnly(upcoming.Hour, upcoming.Minute);
        await using (var periodDb = Fixture.CreateContext())
            await periodDb.ContractedPeriods.Where(x => x.InvitationId == scope.AgreementId)
                .ExecuteUpdateAsync(update => update.SetProperty(x => x.DayOfWeek, (int)upcoming.DayOfWeek)
                    .SetProperty(x => x.StartsAt, new TimeOnly(0, 0)).SetProperty(x => x.EndsAt, new TimeOnly(0, 1)));
        var nearProposal = await Create(scope, start, date: DateOnly.FromDateTime(upcoming));
        data.Clock.Now = new DateTimeOffset(nearProposal.StartsAtUtc.AddMinutes(1));
        data.AgendaTime.Now = data.Clock.Now;
        var response = await scope.Owner.Client.PostAsJsonAsync(
            $"{ExceptionPath(scope)}/propostas/{nearProposal.Id}/desistir",
            new CompanyBookingExceptionCommandInput(Guid.NewGuid(), nearProposal.FactsDigest), Json);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("M2_PROPOSTA_EXPIRADA", await response.Content.ReadAsStringAsync());

        await using var evidenceDb = Fixture.CreateContext();
        var expiry = await evidenceDb.CompanyBookingExceptionDecisions.SingleAsync(x =>
            x.ProposalId == nearProposal.Id && x.Kind == CompanyBookingExceptionDecisionKind.Expire);
        Assert.Equal(nearProposal.StartsAtUtc, expiry.CausalAtUtc);
        Assert.True(expiry.RecordedAtUtc > expiry.CausalAtUtc);
        var page = await Read(scope);
        Assert.Contains(page.Items, x => x.Acao == "ExcecaoAgenda.Expirada" && x.RecursoId == nearProposal.Id);
    }

    [Fact]
    public async Task IdentityChangeInvalidationRemainsReadableAfterProjectionChanges()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var proposal = await Create(scope);
        var other = (await (await scope.Owner.Client.PostAsJsonAsync($"/api/v2/empresas/{scope.CompanyId}/clientes",
            new { name = "Cadastro alternativo QA", email = "receipt-private@example.test", mobile = "11912345678" }))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var reviewsPath = $"/api/v2/empresas/{scope.CompanyId}/clientes/revisoes";
        var review = Assert.Single((await scope.Owner.Client.GetFromJsonAsync<CustomerDuplicateReviewPage>(reviewsPath))!.Items);
        var fields = new CustomerMergeFieldSources(scope.CustomerId, scope.CustomerId, scope.CustomerId, scope.CustomerId);
        var preview = (await (await scope.Owner.Client.PostAsJsonAsync($"{reviewsPath}/{review.Id}/previa-unificacao",
            new CustomerMergePreviewInput(review.ReviewFingerprint, scope.CustomerId, fields)))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<CustomerMergePreview>())!;
        (await scope.Owner.Client.PostAsJsonAsync($"{reviewsPath}/{review.Id}/confirmar-unificacao",
            new CustomerMergeConfirmationInput(preview.ReviewFingerprint, preview.PreviewDigest, scope.CustomerId, fields)))
            .EnsureSuccessStatusCode();
        Assert.NotEqual(scope.CustomerId, other.Id);
        var invalidate = await scope.Owner.Client.PostAsJsonAsync(
            $"{ExceptionPath(scope)}/propostas/{proposal.Id}/desistir",
            new CompanyBookingExceptionCommandInput(Guid.NewGuid(), proposal.FactsDigest), Json);
        Assert.Equal(HttpStatusCode.Conflict, invalidate.StatusCode);
        Assert.Contains("M2_PROPOSTA_INVALIDADA", await invalidate.Content.ReadAsStringAsync());

        var page = await Read(scope);
        Assert.Contains(page.Items, x => x.Acao == "ExcecaoAgenda.Proposta" && x.RecursoId == proposal.Id);
        Assert.Contains(page.Items, x => x.Acao == "ExcecaoAgenda.Invalidada" && x.RecursoId == proposal.Id);
    }

    [Fact]
    public async Task PriorRootHistoryIsValidatedButHiddenAfterMembershipReentry()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var oldProposal = await Create(scope);
        var withdraw = await scope.Owner.Client.PostAsJsonAsync(
            $"{ExceptionPath(scope)}/propostas/{oldProposal.Id}/desistir",
            new CompanyBookingExceptionCommandInput(Guid.NewGuid(), oldProposal.FactsDigest), Json);
        Assert.Equal(HttpStatusCode.OK, withdraw.StatusCode);
        await using (var db = Fixture.CreateContext())
            await db.VinculosEmpresa.Where(x => x.Id == scope.MembershipId)
                .ExecuteUpdateAsync(update => update.SetProperty(x => x.Estado, EstadoVinculo.Encerrado));
        var newRoot = await ManualReceiptTestData.Join(scope.Owner, scope.Professional,
            scope.CompanyId!.Value, scope.SpaceId!.Value, scope.Date);
        var currentProposal = await Create(scope, new TimeOnly(20, 0));
        Assert.Equal(newRoot, currentProposal.RootInvitationId);

        var page = await Read(scope);
        Assert.DoesNotContain(page.Items, x => x.RecursoId == oldProposal.Id && x.Acao.StartsWith("ExcecaoAgenda.", StringComparison.Ordinal));
        Assert.Contains(page.Items, x => x.RecursoId == currentProposal.Id && x.Acao == "ExcecaoAgenda.Proposta");
        Assert.All(page.Items, x => Assert.Equal(newRoot, x.AgreementInvitationId));
    }

    [Fact]
    public async Task ConsentBoundM2SimultaneityIsIncludedForTheEffectiveBooking()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        using var secondProfessional = await ManualReceiptTestData.User(api);
        var spaceResponse = await scope.Owner.Client.PostAsJsonAsync($"/api/v2/empresas/{scope.CompanyId}/espacos",
            new { nome = "Sala paralela QA" });
        Assert.Equal(HttpStatusCode.Created, spaceResponse.StatusCode);
        var secondSpace = (await spaceResponse.Content.ReadFromJsonAsync<EspacoDto>())!;
        var invitationResponse = await scope.Owner.Client.PostAsJsonAsync($"/api/v2/convites-empresa/empresa/{scope.CompanyId}", new
        {
            email = secondProfessional.Email,
            role = "Profissional",
            periods = new[] { new { spaceId = secondSpace.Id, dayOfWeek = (int)scope.Date.DayOfWeek, startsAt = "08:00", endsAt = "22:00" } }
        });
        Assert.Equal(HttpStatusCode.Created, invitationResponse.StatusCode);
        var invitation = (await invitationResponse.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        Assert.Equal(HttpStatusCode.OK, (await secondProfessional.Client.PostAsync(
            $"/api/v2/convites-empresa/{invitation.Id}/aceitar", null)).StatusCode);
        await using (var db = Fixture.CreateContext())
            await db.Empresas.Where(x => x.Id == scope.CompanyId)
                .ExecuteUpdateAsync(update => update.SetProperty(x => x.AllowCustomerOverlap, true));
        var competingBooking = await scope.Owner.Client.PostAsJsonAsync(scope.BookingsPath, new
        {
            customerId = scope.CustomerId,
            serviceId = scope.ServiceId,
            professionalId = secondProfessional.Id,
            spaceId = secondSpace.Id,
            date = scope.Date,
            startTime = "19:00"
        });
        Assert.Equal(HttpStatusCode.Created, competingBooking.StatusCode);

        var proposal = await Create(scope, confirmSimultaneous: true);
        await Decide(scope, proposal, company: false);
        var effective = await Decide(scope, proposal, company: true);
        Assert.NotNull(effective.BookingId);

        var page = await Read(scope);
        var simultaneous = Assert.Single(page.Items, x => x.Acao == "AgendamentoEmpresa.SimultaneidadeConfirmada");
        Assert.Equal(effective.BookingId, simultaneous.RecursoId);
        Assert.Equal("atendimento", simultaneous.RecursoTipo);
    }

    [Fact]
    public async Task GenericSimultaneityWithoutM2ProposalProofIsOutsideCoverage()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        await using (var db = Fixture.CreateContext())
        {
            db.AuditEvents.Add(new AuditEvent
            {
                EmpresaId = scope.CompanyId,
                ResourceId = Guid.NewGuid(),
                ActorId = scope.Owner.Id,
                Action = "AgendamentoEmpresa.SimultaneidadeConfirmada",
                OccurredAt = data.Clock.Now.UtcDateTime
            });
            await db.SaveChangesAsync();
        }

        var page = await Read(scope);
        Assert.DoesNotContain(page.Items, x => x.Acao == "AgendamentoEmpresa.SimultaneidadeConfirmada");
    }

    [Fact]
    public async Task HistoricalTerminalDoesNotBecomeInvalidWhenCompanyOwnerChangesLater()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var proposal = await Create(scope);
        var withdraw = await scope.Owner.Client.PostAsJsonAsync(
            $"{ExceptionPath(scope)}/propostas/{proposal.Id}/desistir",
            new CompanyBookingExceptionCommandInput(Guid.NewGuid(), proposal.FactsDigest), Json);
        Assert.Equal(HttpStatusCode.OK, withdraw.StatusCode);
        await using (var db = Fixture.CreateContext())
            await db.Empresas.Where(x => x.Id == scope.CompanyId)
                .ExecuteUpdateAsync(update => update.SetProperty(x => x.ProprietarioId, scope.Professional.Id));

        var page = await Read(scope);
        Assert.Contains(page.Items, x => x.Acao == "ExcecaoAgenda.Proposta" && x.RecursoId == proposal.Id);
        Assert.Contains(page.Items, x => x.Acao == "ExcecaoAgenda.Desistida" && x.RecursoId == proposal.Id);
    }
}

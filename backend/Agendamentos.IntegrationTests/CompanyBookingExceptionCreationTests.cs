using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Configuration;
using System.Globalization;
using Agendamentos.Api.Contexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed partial class CompanyBookingExceptionCreationTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static string Path(ManualReceiptTestData.Scope scope) => $"{scope.BookingsPath}/excecoes";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new TimeOnlyJsonConverter() }
    };

    private static Dictionary<string, JsonElement> Wire(CreateCompanyBookingExceptionProposalInput input)
    {
        var values = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(JsonSerializer.Serialize(input, Json))!;
        if (input.StartTime is TimeOnly time && time.Ticks % TimeSpan.TicksPerMinute != 0)
            values["startTime"] = JsonSerializer.SerializeToElement(time.ToString("HH:mm:ss.fffffff", CultureInfo.InvariantCulture));
        return values;
    }

    private static async Task<CreateCompanyBookingExceptionProposalInput> Input(ManualReceiptTestData.Scope scope,
        HttpClient? client = null, DateOnly? date = null, TimeOnly? start = null)
    {
        var response = await (client ?? scope.Owner.Client).PostAsJsonAsync($"{Path(scope)}/previa",
            new CompanyBookingExceptionPreviewInput(scope.Professional.Id, scope.SpaceId, scope.ServiceId,
                date ?? scope.Date, start ?? new TimeOnly(19, 0)), Json);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var preview = (await response.Content.ReadFromJsonAsync<CompanyBookingExceptionPreviewDto>(Json))!;
        Assert.True(preview.CanPrepareException);
        return new(Guid.NewGuid(), scope.CustomerId, scope.Professional.Id, scope.SpaceId, scope.ServiceId,
            date ?? scope.Date, start ?? new TimeOnly(19, 0), preview.PreviewDigest, false);
    }

    private static async Task<CompanyBookingExceptionProposalDto> Create(ManualReceiptTestData.Scope scope,
        CreateCompanyBookingExceptionProposalInput input, HttpClient? client = null)
    {
        var response = await (client ?? scope.Owner.Client).PostAsJsonAsync($"{Path(scope)}/propostas", Wire(input));
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{response.StatusCode}: {body}");
        Assert.True(response.Headers.CacheControl?.NoStore);
        return JsonSerializer.Deserialize<CompanyBookingExceptionProposalDto>(body, Json)!;
    }

    [Fact]
    public async Task CreationPersistsOnlyProposalDecisionAndAtomicAuditWithExactReloadedDigest()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var input = await Input(scope);
        var created = await Create(scope, input);
        Assert.Equal("m2-write-v0.4", created.ContractVersion);
        Assert.Equal("AwaitingBoth", created.Status);
        Assert.Equal(created.Status, created.EffectiveStatus);
        Assert.Equal(created.StartsAtUtc, created.ExpiresAtUtc);
        Assert.False(created.ReservationHeld);
        Assert.False(created.Professional.Accepted);
        Assert.False(created.Company.Accepted);
        Assert.Equal(new[] { "AcceptCompany", "Decline", "Withdraw" }, created.AllowedActions);
        await using var db = Fixture.CreateContext();
        var stored = await db.CompanyBookingExceptionProposals.SingleAsync();
        var decision = await db.CompanyBookingExceptionDecisions.SingleAsync();
        var audit = await db.AuditEvents.SingleAsync(x => x.Action == "ExcecaoAgenda.Proposta");
        Assert.Equal(created.FactsDigest, CompanyBookingExceptionDigests.Facts(stored));
        Assert.Equal(created.FactsDigest, decision.FactsDigest);
        Assert.Equal(stored.CreatedAtUtc, created.CreatedAtUtc);
        Assert.Equal(stored.CreatedAtUtc, decision.RecordedAtUtc);
        Assert.Equal(stored.CreatedAtUtc, audit.OccurredAt);
        Assert.Equal(stored.Id, audit.ResourceId);
        Assert.Equal(scope.CompanyId, audit.EmpresaId);
        Assert.Equal(scope.Owner.Id, audit.ActorId);
        Assert.Null(audit.Reason);
        Assert.Equal(input.CommandId, decision.CommandId);
        Assert.Null(decision.ObservedIdentityReviewId);
        Assert.Null(stored.BookingId);
        Assert.Empty(await db.ContextBookings.ToArrayAsync());
        Assert.Empty(await db.BookingChangeProposals.ToArrayAsync());
        var detail = await scope.Owner.Client.GetFromJsonAsync<CompanyBookingExceptionProposalDto>($"{Path(scope)}/propostas/{created.Id}", Json);
        Assert.Equal(JsonSerializer.Serialize(created), JsonSerializer.Serialize(detail));
    }

    [Fact]
    public async Task ReplayKeepsOriginalSnapshotEvenWhenPreviewFactsHaveChanged()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var input = await Input(scope);
        var first = await Create(scope, input);
        await using var db = Fixture.CreateContext();
        await db.ContextServices.Where(x => x.Id == scope.ServiceId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Price, 999m));
        var replay = await Create(scope, input);
        Assert.Equal(first.Id, replay.Id);
        Assert.Equal(first.Price, replay.Price);
        Assert.Equal(first.FactsDigest, replay.FactsDigest);
        Assert.Single(await db.CompanyBookingExceptionProposals.ToArrayAsync());
        Assert.Single(await db.CompanyBookingExceptionDecisions.ToArrayAsync());
        Assert.Single(await db.AuditEvents.Where(x => x.Action == "ExcecaoAgenda.Proposta").ToArrayAsync());
        var command = await scope.Owner.Client.GetFromJsonAsync<CompanyBookingExceptionCommandDto>($"{Path(scope)}/comandos/{input.CommandId}");
        Assert.Equal(new(input.CommandId!.Value, "Applied", "Create", first.Id), command);
        var foreignCommand = await scope.Professional.Client.GetFromJsonAsync<CompanyBookingExceptionCommandDto>($"{Path(scope)}/comandos/{input.CommandId}");
        Assert.Equal(new(input.CommandId.Value, "NotFound", null, null), foreignCommand);
        var divergent = await scope.Owner.Client.PostAsJsonAsync($"{Path(scope)}/propostas", Wire(input with { ConfirmSimultaneous = true }));
        Assert.Equal(HttpStatusCode.Conflict, divergent.StatusCode);
        Assert.Contains("M2_COMANDO_DIVERGENTE", await divergent.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SimultaneousReplayConvergesWithoutDuplicateFactsOrEvents()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var input = await Input(scope);
        var responses = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ =>
            scope.Owner.Client.PostAsJsonAsync($"{Path(scope)}/propostas", Wire(input))));
        Assert.All(responses, x => Assert.Equal(HttpStatusCode.OK, x.StatusCode));
        var bodies = await Task.WhenAll(responses.Select(x => x.Content.ReadFromJsonAsync<CompanyBookingExceptionProposalDto>(Json)));
        Assert.Equal(bodies[0]!.Id, bodies[1]!.Id);
        await using var db = Fixture.CreateContext();
        Assert.Single(await db.CompanyBookingExceptionProposals.ToArrayAsync());
        Assert.Single(await db.CompanyBookingExceptionDecisions.ToArrayAsync());
        Assert.Single(await db.AuditEvents.Where(x => x.Action == "ExcecaoAgenda.Proposta").ToArrayAsync());
    }

    [Fact]
    public async Task DifferentCommandsForTheSameIntervalCreateNoHold()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var input = await Input(scope);
        var first = await Create(scope, input);
        var second = await Create(scope, input with { CommandId = Guid.NewGuid() });
        Assert.NotEqual(first.Id, second.Id);
        var preview = await Input(scope);
        Assert.Equal(input.PreviewDigest, preview.PreviewDigest);
    }

    [Theory]
    [InlineData("price")]
    [InlineData("digest")]
    public async Task OutdatedPreviewCannotWriteAnything(string mutation)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var input = await Input(scope);
        await using var db = Fixture.CreateContext();
        if (mutation == "price")
            await db.ContextServices.Where(x => x.Id == scope.ServiceId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Price, 80m));
        else input = input with { PreviewDigest = new string('F', 64) };
        var response = await scope.Owner.Client.PostAsJsonAsync($"{Path(scope)}/propostas", Wire(input));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("PREVIA_EXCECAO_DESATUALIZADA", await response.Content.ReadAsStringAsync());
        Assert.Empty(await db.CompanyBookingExceptionProposals.ToArrayAsync());
        Assert.Empty(await db.CompanyBookingExceptionDecisions.ToArrayAsync());
        Assert.Empty(await db.AuditEvents.Where(x => x.Action == "ExcecaoAgenda.Proposta").ToArrayAsync());
    }

    [Theory]
    [InlineData("command")]
    [InlineData("customer")]
    [InlineData("professional")]
    [InlineData("space")]
    [InlineData("service")]
    [InlineData("date")]
    [InlineData("seconds")]
    [InlineData("digest")]
    [InlineData("confirmation")]
    public async Task MissingOrMalformedConsentIsRejectedWithoutWrites(string field)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var input = await Input(scope);
        input = field switch
        {
            "command" => input with { CommandId = Guid.Empty },
            "customer" => input with { CustomerId = null },
            "professional" => input with { ProfessionalId = null },
            "space" => input with { SpaceId = Guid.Empty },
            "service" => input with { ServiceId = Guid.Empty },
            "date" => input with { Date = null },
            "seconds" => input with { StartTime = new TimeOnly(19, 0, 1) },
            "digest" => input with { PreviewDigest = "bad" },
            _ => input with { ConfirmSimultaneous = null }
        };
        var response = await scope.Owner.Client.PostAsJsonAsync($"{Path(scope)}/propostas", Wire(input));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        await using var db = Fixture.CreateContext();
        Assert.Empty(await db.CompanyBookingExceptionProposals.ToArrayAsync());
    }

    [Theory]
    [InlineData("actorId")]
    [InlineData("ownerId")]
    [InlineData("price")]
    [InlineData("status")]
    public async Task CallerCannotInjectAuthorityOrFrozenFacts(string field)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var input = await Input(scope);
        var values = Wire(input);
        values[field] = JsonSerializer.SerializeToElement("injected");
        var response = await scope.Owner.Client.PostAsJsonAsync($"{Path(scope)}/propostas", values);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.Empty(await db.CompanyBookingExceptionProposals.ToArrayAsync());
    }

    [Fact]
    public async Task DefaultAttendantGrantPermitsCreationButRevocationRemovesDetailReplayAndCommandVisibility()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        using var attendant = await ManualReceiptTestData.User(api);
        var invitationResponse = await scope.Owner.Client.PostAsJsonAsync($"/api/v2/convites-empresa/empresa/{scope.CompanyId}",
            new { email = attendant.Email, role = "Atendente", periods = Array.Empty<object>() });
        Assert.Equal(HttpStatusCode.Created, invitationResponse.StatusCode);
        var invitation = (await invitationResponse.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        Assert.Equal(HttpStatusCode.OK, (await attendant.Client.PostAsync($"/api/v2/convites-empresa/{invitation.Id}/aceitar", null)).StatusCode);
        var input = await Input(scope, attendant.Client);
        var proposal = await Create(scope, input, attendant.Client);
        Assert.Empty(proposal.AllowedActions);
        await data.Grant(scope, attendant, FuncoesEmpresa.AgendaGerir, false);
        Assert.Equal(HttpStatusCode.NotFound, (await attendant.Client.GetAsync($"{Path(scope)}/propostas/{proposal.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await attendant.Client.PostAsJsonAsync($"{Path(scope)}/propostas", Wire(input))).StatusCode);
        var command = await attendant.Client.GetFromJsonAsync<CompanyBookingExceptionCommandDto>($"{Path(scope)}/comandos/{input.CommandId}");
        Assert.Equal("NotFound", command!.State);
        Assert.Equal(HttpStatusCode.OK, (await scope.Owner.Client.GetAsync($"{Path(scope)}/propostas/{proposal.Id}")).StatusCode);
    }

    [Fact]
    public async Task ProfessionalNeedsOwnVisibleCustomerAndNeverGetsOwnerAcceptance()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var input = await Input(scope, scope.Professional.Client);
        Assert.Equal(HttpStatusCode.NotFound,
            (await scope.Professional.Client.PostAsJsonAsync($"{Path(scope)}/propostas", Wire(input))).StatusCode);
        await data.Grant(scope, scope.Professional, FuncoesEmpresa.ClientesGerir, true);
        var proposal = await Create(scope, input, scope.Professional.Client);
        Assert.Equal(new[] { "AcceptProfessional", "Decline", "Withdraw" }, proposal.AllowedActions);
        Assert.True(proposal.CreatedByViewer);
    }

    [Theory]
    [InlineData("customer")]
    [InlineData("company")]
    public async Task ForeignContextRemainsIndistinguishableFromMissingResource(string foreign)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        using var other = await data.Company(api);
        var input = await Input(scope);
        var path = Path(scope);
        if (foreign == "customer") input = input with { CustomerId = other.CustomerId };
        else path = Path(other);
        var response = await scope.Owner.Client.PostAsJsonAsync($"{path}/propostas", Wire(input));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.Empty(await db.CompanyBookingExceptionProposals.ToArrayAsync());
    }

    [Fact]
    public async Task UnauthenticatedOrRevokedCredentialReturnsNoStoreWithoutWrites()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var input = await Input(scope);
        using var anonymous = api.CreateClient();
        var response = await anonymous.PostAsJsonAsync($"{Path(scope)}/propostas", Wire(input));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        await using var db = Fixture.CreateContext();
        await db.Users.Where(x => x.Id == scope.Owner.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.AccessEnabled, false));
        var revoked = await scope.Owner.Client.PostAsJsonAsync($"{Path(scope)}/propostas", Wire(input));
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
        Assert.True(revoked.Headers.CacheControl?.NoStore);
        Assert.Empty(await db.CompanyBookingExceptionProposals.ToArrayAsync());
    }

    [Fact]
    public async Task FailureAfterSqlWriteRollsBackProposalDecisionAndAudit()
    {
        var data = new ManualReceiptTestData(Fixture);
        var failure = new FailAfterWrite();
        await using var api = data.Api(failure);
        using var scope = await data.Company(api);
        var input = await Input(scope);
        failure.Enabled = true;
        var response = await scope.Owner.Client.PostAsJsonAsync($"{Path(scope)}/propostas", Wire(input));
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.Empty(await db.CompanyBookingExceptionProposals.ToArrayAsync());
        Assert.Empty(await db.CompanyBookingExceptionDecisions.ToArrayAsync());
        Assert.Empty(await db.AuditEvents.Where(x => x.Action == "ExcecaoAgenda.Proposta").ToArrayAsync());
    }

    [Fact]
    public async Task ActorCommandKeyCannotBeReusedInAnotherCompany()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var input = await Input(scope);
        await Create(scope, input);
        var otherCompany = (await (await scope.Owner.Client.PostAsJsonAsync("/api/v2/empresas", new { nome = "Outra empresa QA" }))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<EmpresaDto>())!;
        var response = await scope.Owner.Client.PostAsJsonAsync(
            $"/api/v2/empresas/{otherCompany.Id}/agendamentos/excecoes/propostas", Wire(input));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("M2_COMANDO_DIVERGENTE", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("40001")]
    [InlineData("40P01")]
    [InlineData("23505")]
    [InlineData("23P01")]
    public async Task NestedProviderConflictRollsBackAndDoesNotRetryAutomatically(string sqlState)
    {
        var data = new ManualReceiptTestData(Fixture);
        var failure = new FailAfterWrite
        {
            Error = () => new DbUpdateException("Synthetic wrapper",
                new InvalidOperationException("Nested provider", new PostgresException("Synthetic M2", "ERROR", "ERROR", sqlState)))
        };
        await using var api = data.Api(failure);
        using var scope = await data.Company(api);
        var input = await Input(scope);
        failure.Enabled = true;
        var response = await scope.Owner.Client.PostAsJsonAsync($"{Path(scope)}/propostas", Wire(input));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains(sqlState == "23P01" ? "M2_HORARIO_INDISPONIVEL" : "M2_CONCORRENCIA_REVALIDAR",
            await response.Content.ReadAsStringAsync());
        Assert.Equal(1, failure.Attempts);
        await using var db = Fixture.CreateContext();
        Assert.Empty(await db.CompanyBookingExceptionProposals.ToArrayAsync());
        Assert.Empty(await db.CompanyBookingExceptionDecisions.ToArrayAsync());
        Assert.Empty(await db.AuditEvents.Where(x => x.Action == "ExcecaoAgenda.Proposta").ToArrayAsync());
        var command = await scope.Owner.Client.GetFromJsonAsync<CompanyBookingExceptionCommandDto>($"{Path(scope)}/comandos/{input.CommandId}");
        Assert.Equal("NotFound", command!.State);
    }

    [Fact]
    public async Task ReadAtStartCalculatesExpiryWithoutWritingDecisionOrEvent()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var startInstant = data.Clock.Now.UtcDateTime.AddMinutes(20);
        var date = DateOnly.FromDateTime(startInstant);
        var time = new TimeOnly(startInstant.Hour, startInstant.Minute);
        await using var db = Fixture.CreateContext();
        await db.ContractedPeriods.Where(x => x.InvitationId == scope.AgreementId).ExecuteUpdateAsync(s =>
            s.SetProperty(x => x.DayOfWeek, (int)date.DayOfWeek).SetProperty(x => x.StartsAt, new TimeOnly(0, 0))
                .SetProperty(x => x.EndsAt, new TimeOnly(0, 1)));
        var input = await Input(scope, date: date, start: time);
        var created = await Create(scope, input);
        data.Clock.Now = new DateTimeOffset(created.StartsAtUtc);
        var detail = (await scope.Owner.Client.GetFromJsonAsync<CompanyBookingExceptionProposalDto>(
            $"{Path(scope)}/propostas/{created.Id}", Json))!;
        Assert.Equal("AwaitingBoth", detail.Status);
        Assert.Equal("Expired", detail.EffectiveStatus);
        Assert.Equal("EXPIRADA", detail.EffectiveReason);
        Assert.Empty(detail.AllowedActions);
        Assert.Equal(CompanyBookingExceptionStatus.AwaitingBoth, await db.CompanyBookingExceptionProposals.Select(x => x.Status).SingleAsync());
        Assert.Single(await db.CompanyBookingExceptionDecisions.ToArrayAsync());
        Assert.Single(await db.AuditEvents.Where(x => x.Action == "ExcecaoAgenda.Proposta").ToArrayAsync());
        Assert.Empty(await db.AuditEvents.Where(x => x.Action == "ExcecaoAgenda.Expirada").ToArrayAsync());
    }

    [Fact]
    public async Task CreatingFromMergedSourceResolvesCustomerAndCapturesCurrentIdentityReview()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        (await scope.Owner.Client.PostAsJsonAsync($"/api/v2/empresas/{scope.CompanyId}/clientes",
            new { name = "Cadastro alternativo QA", email = "receipt-private@example.test", mobile = "11912345678" }))
            .EnsureSuccessStatusCode();
        var reviews = $"/api/v2/empresas/{scope.CompanyId}/clientes/revisoes";
        var review = Assert.Single((await scope.Owner.Client.GetFromJsonAsync<CustomerDuplicateReviewPage>(reviews))!.Items);
        var survivor = review.FirstCustomer.Id == scope.CustomerId ? review.SecondCustomer.Id : review.FirstCustomer.Id;
        var fields = new CustomerMergeFieldSources(survivor, survivor, survivor, survivor);
        var mergeInput = new CustomerMergePreviewInput(review.ReviewFingerprint, survivor, fields);
        var preview = (await (await scope.Owner.Client.PostAsJsonAsync($"{reviews}/{review.Id}/previa-unificacao", mergeInput))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<CustomerMergePreview>())!;
        (await scope.Owner.Client.PostAsJsonAsync($"{reviews}/{review.Id}/confirmar-unificacao",
            new CustomerMergeConfirmationInput(preview.ReviewFingerprint, preview.PreviewDigest, survivor, fields)))
            .EnsureSuccessStatusCode();
        var input = await Input(scope);
        var created = await Create(scope, input);
        Assert.Equal(survivor, created.CustomerId);
        Assert.Equal(survivor, created.IdentityCustomerId);
        await using var db = Fixture.CreateContext();
        Assert.Equal(review.Id, await db.CompanyBookingExceptionDecisions.Select(x => x.ObservedIdentityReviewId).SingleAsync());
        Assert.Equal("AwaitingBoth", created.EffectiveStatus);
    }

    private sealed class FailAfterWrite : SaveChangesInterceptor
    {
        public bool Enabled { get; set; }
        public int Attempts { get; private set; }
        public Func<Exception> Error { get; init; } = () => new InvalidOperationException("Synthetic M2 failure after SQL write");
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
            CancellationToken cancellationToken = default)
        {
            if (Enabled && eventData.Context!.ChangeTracker.Entries<CompanyBookingExceptionProposal>().Any())
            {
                Attempts++;
                throw Error();
            }
            return ValueTask.FromResult(result);
        }
    }
}

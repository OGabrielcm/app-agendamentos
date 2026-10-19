using System.Data;
using System.Data.Common;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class CompanyBookingExceptionPreviewTests(PostgresFixture fixture) : DatabaseTest(fixture),
    IClassFixture<PostgresFixture>
{
    private sealed record Actor(HttpClient Client, Guid Id, string Email, Guid SessionId) : IDisposable
    {
        public void Dispose() => Client.Dispose();
    }

    private sealed record Scenario(Actor Owner, Actor Professional, Guid CompanyId, Guid MembershipId,
        Guid InvitationId, Guid SpaceId, Guid OtherSpaceId, Guid ServiceId, Guid CustomerId, DateOnly Date) : IDisposable
    {
        public string BookingsPath => $"/api/v2/empresas/{CompanyId}/agendamentos";
        public string Path => $"{BookingsPath}/excecoes";
        public string Options(DateOnly? date = null) => $"{Path}/opcoes?date={date ?? Date:yyyy-MM-dd}";
        public string TermsPath => $"/api/v2/empresas/{CompanyId}/vinculos/{MembershipId}/termos-financeiros";
        public void Dispose()
        {
            Owner.Dispose();
            Professional.Dispose();
        }
    }

    private TestApi Api(SqlObserver? observer = null) => new(Fixture.ConnectionString, services =>
    {
        if (observer is null) return;
        services.RemoveAll<IDbContextFactory<AppDbContext>>();
        services.AddSingleton<IDbContextFactory<AppDbContext>>(new ObservedFactory(Fixture.ConnectionString, observer));
        services.RemoveAll<AppDbContext>();
        services.AddScoped(sp => sp.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext());
    });

    private static async Task<Actor> User(TestApi api, bool cookie = false)
    {
        var (user, email, password) = await api.AccountAsync();
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Add("X-Agenda-Request", "1");
        var token = await api.LoginAsync(client, email, password);
        if (!cookie) client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        var sessionId = Guid.Parse(new JwtSecurityTokenHandler().ReadJwtToken(token).Claims.Single(x => x.Type == "sid").Value);
        return new(client, user.Id, email, sessionId);
    }

    private async Task<Scenario> Setup(TestApi api)
    {
        var owner = await User(api);
        var professional = await User(api);
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(35);
        var companyResponse = await owner.Client.PostAsJsonAsync("/api/v2/empresas", new { nome = "Empresa M2 QA" });
        Assert.Equal(HttpStatusCode.Created, companyResponse.StatusCode);
        var company = (await companyResponse.Content.ReadFromJsonAsync<EmpresaDto>())!;
        var space = (await (await owner.Client.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos",
            new { nome = "Sala M2" })).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<EspacoDto>())!;
        var otherSpace = (await (await owner.Client.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos",
            new { nome = "Sala alternativa M2" })).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<EspacoDto>())!;
        await using (var db = Fixture.CreateContext())
            await db.Empresas.Where(x => x.Id == company.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.PilotoAtivo, true));
        var invitation = await Join(owner, professional, company.Id, space.Id, date);
        var customer = (await (await owner.Client.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/clientes",
            new { name = "Cliente privado M2", email = "customer-m2@example.test", mobile = "11987654321" }))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await owner.Client.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/servicos",
            new { name = "Serviço M2", durationMinutes = 30, price = 70.01m }))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<ContextServiceDto>())!;
        await using var evidence = Fixture.CreateContext();
        var membershipId = await evidence.VinculosEmpresa.Where(x => x.EmpresaId == company.Id && x.UsuarioId == professional.Id)
            .Select(x => x.Id).SingleAsync();
        return new(owner, professional, company.Id, membershipId, invitation.Id, space.Id, otherSpace.Id,
            service.Id, customer.Id, date);
    }

    private static async Task<CompanyInvitationDto> Join(Actor owner, Actor member, Guid companyId,
        Guid spaceId, DateOnly date, string role = "Profissional")
    {
        var periods = role == "Profissional"
            ? new[] { new { spaceId, dayOfWeek = (int)date.DayOfWeek, startsAt = "08:00", endsAt = "15:00" } }
            : [];
        var response = await owner.Client.PostAsJsonAsync($"/api/v2/convites-empresa/empresa/{companyId}",
            new { email = member.Email, role, periods });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var invitation = (await response.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        Assert.Equal(HttpStatusCode.OK, (await member.Client.PostAsync($"/api/v2/convites-empresa/{invitation.Id}/aceitar", null)).StatusCode);
        return invitation;
    }

    private async Task Grant(Scenario scenario, Actor member, string permission, bool allowed)
    {
        await using var db = Fixture.CreateContext();
        var membershipId = await db.VinculosEmpresa.Where(x => x.EmpresaId == scenario.CompanyId && x.UsuarioId == member.Id)
            .Select(x => x.Id).SingleAsync();
        Assert.Equal(HttpStatusCode.OK, (await scenario.Owner.Client.PutAsJsonAsync(
            $"/api/v2/empresas/{scenario.CompanyId}/vinculos/{membershipId}/funcoes/{permission}", new { conceder = allowed })).StatusCode);
    }

    private static Dictionary<string, object?> Input(Scenario scenario, DateOnly? date = null, string start = "16:00") => new()
    {
        ["professionalId"] = scenario.Professional.Id,
        ["spaceId"] = scenario.SpaceId,
        ["serviceId"] = scenario.ServiceId,
        ["date"] = date ?? scenario.Date,
        ["startTime"] = start
    };

    private static async Task<JsonElement> Preview(Scenario scenario, HttpClient? client = null,
        Dictionary<string, object?>? input = null)
    {
        var response = await (client ?? scenario.Owner.Client).PostAsJsonAsync($"{scenario.Path}/previa", input ?? Input(scenario));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static void AssertApprovals(JsonElement preview)
    {
        Assert.Equal("m2-preview-v0.2", preview.GetProperty("contractVersion").GetString());
        Assert.Matches("^[0-9A-F]{64}$", preview.GetProperty("previewDigest").GetString()!);
        Assert.False(preview.GetProperty("reservationCreated").GetBoolean());
        var approvals = preview.GetProperty("approvals");
        Assert.Equal(new[] { "company", "professional" }, approvals.EnumerateObject().Select(x => x.Name).Order());
        foreach (var party in approvals.EnumerateObject())
        {
            Assert.Equal(new[] { "accepted", "required" }, party.Value.EnumerateObject().Select(x => x.Name).Order());
            Assert.True(party.Value.GetProperty("required").GetBoolean());
            Assert.False(party.Value.GetProperty("accepted").GetBoolean());
        }
    }

    private static void AssertPrivateFinancialBody(string body, params Guid[] versionIds)
    {
        foreach (var forbidden in new[] { "rentCents", "rentPeriod", "commissionPercent", "commissionBasis",
                     "settlementPeriod", "currency", "monetaryTerms", "requiresAbsenceApproval", "versionNumber",
                     "financialTermsVersionId", "customerId", "bookingId", "654321", "12.3456" })
            Assert.DoesNotContain(forbidden, body, StringComparison.OrdinalIgnoreCase);
        foreach (var id in versionIds) Assert.DoesNotContain(id.ToString(), body, StringComparison.OrdinalIgnoreCase);
    }

    private static void AssertConflict(JsonElement preview, string code)
    {
        AssertApprovals(preview);
        Assert.False(preview.GetProperty("canPrepareException").GetBoolean());
        Assert.Contains(preview.GetProperty("conflicts").EnumerateArray(), x => x.GetProperty("code").GetString() == code);
        Assert.All(preview.GetProperty("conflicts").EnumerateArray(), conflict =>
            Assert.Equal(new[] { "code", "message" }, conflict.EnumerateObject().Select(x => x.Name).Order()));
    }

    private static async Task<FinancialTermsDto> Terms(Scenario scenario, DateOnly date, bool known = true, bool accepted = true)
    {
        var input = new Dictionary<string, object?> { ["effectiveFrom"] = date, ["requiresAbsenceApproval"] = true };
        if (known) input["monetaryTerms"] = new
        {
            rentCents = 654321L,
            rentPeriod = "Fortnightly",
            commissionPercent = 12.3456m,
            commissionBasis = "Received",
            settlementPeriod = "Monthly"
        };
        var response = await scenario.Owner.Client.PostAsJsonAsync(scenario.TermsPath, input);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var terms = (await response.Content.ReadFromJsonAsync<FinancialTermsDto>())!;
        if (accepted) Assert.Equal(HttpStatusCode.OK,
            (await scenario.Professional.Client.PostAsync($"{scenario.TermsPath}/{terms.Id}/aceitar", null)).StatusCode);
        return terms;
    }

    [Fact]
    public async Task PreviewDigestIgnoresFreshReadTimeAndCurrentDisplayNames()
    {
        await using var api = Api();
        using var scenario = await Setup(api);
        var before = await Preview(scenario);
        var repeated = await Preview(scenario, scenario.Professional.Client);
        Assert.Equal(before.GetProperty("previewDigest").GetString(), repeated.GetProperty("previewDigest").GetString());
        await using var db = Fixture.CreateContext();
        await db.Users.Where(x => x.Id == scenario.Professional.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Nome, "Nome atualizado"));
        await db.EspacosEmpresa.Where(x => x.Id == scenario.SpaceId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Nome, "Sala renomeada"));
        var renamed = await Preview(scenario);
        Assert.Equal("Nome atualizado", renamed.GetProperty("professionalName").GetString());
        Assert.Equal("Sala renomeada", renamed.GetProperty("spaceName").GetString());
        Assert.Equal("Sala renomeada", Assert.Single(renamed.GetProperty("agreement").GetProperty("periods").EnumerateArray()).GetProperty("spaceName").GetString());
        Assert.Equal(before.GetProperty("previewDigest").GetString(), renamed.GetProperty("previewDigest").GetString());
    }

    [Theory]
    [InlineData("service-name")]
    [InlineData("price")]
    [InlineData("duration")]
    [InlineData("period")]
    [InlineData("conflict")]
    public async Task PreviewDigestChangesWhenConsentFactsChange(string change)
    {
        await using var api = Api();
        using var scenario = await Setup(api);
        var before = await Preview(scenario);
        await using var db = Fixture.CreateContext();
        switch (change)
        {
            case "service-name":
                await db.ContextServices.Where(x => x.Id == scenario.ServiceId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Name, "Serviço atualizado"));
                break;
            case "price":
                await db.ContextServices.Where(x => x.Id == scenario.ServiceId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Price, 75.02m));
                break;
            case "duration":
                await db.ContextServices.Where(x => x.Id == scenario.ServiceId).ExecuteUpdateAsync(s => s.SetProperty(x => x.DurationMinutes, 45));
                break;
            case "period":
                await db.ContractedPeriods.Where(x => x.InvitationId == scenario.InvitationId).ExecuteUpdateAsync(s => s.SetProperty(x => x.EndsAt, new TimeOnly(14, 45)));
                break;
            case "conflict":
                await db.EspacosEmpresa.Where(x => x.Id == scenario.SpaceId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Ativo, false));
                break;
        }
        var after = await Preview(scenario);
        AssertApprovals(after);
        Assert.NotEqual(before.GetProperty("previewDigest").GetString(), after.GetProperty("previewDigest").GetString());
    }

    [Fact]
    public async Task OptionsDoNotRequireAContractedPeriodOnTheSelectedDayAndKeepProfessionalScope()
    {
        await using var api = Api();
        using var scenario = await Setup(api);
        using var second = await User(api);
        await Join(scenario.Owner, second, scenario.CompanyId, scenario.OtherSpaceId, scenario.Date);
        var path = scenario.Options(scenario.Date.AddDays(1));
        var response = await scenario.Owner.Client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var options = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("m2-preview-v0.1", options.GetProperty("contractVersion").GetString());
        Assert.True(options.GetProperty("operationEnabled").GetBoolean());
        Assert.True(options.GetProperty("canPreview").GetBoolean());
        Assert.Equal("Etc/UTC", options.GetProperty("timeZoneId").GetString());
        Assert.Equal(2, options.GetProperty("professionals").GetArrayLength());
        Assert.Equal(2, options.GetProperty("spaces").GetArrayLength());
        var service = Assert.Single(options.GetProperty("services").EnumerateArray());
        Assert.Equal(scenario.ServiceId, service.GetProperty("id").GetGuid());
        Assert.Equal(70.01m, service.GetProperty("price").GetDecimal());
        var own = await scenario.Professional.Client.GetFromJsonAsync<JsonElement>(path);
        Assert.Equal(scenario.Professional.Id, Assert.Single(own.GetProperty("professionals").EnumerateArray()).GetProperty("id").GetGuid());
        var input = Input(scenario);
        input["professionalId"] = second.Id;
        Assert.Equal(HttpStatusCode.NotFound,
            (await scenario.Professional.Client.PostAsJsonAsync($"{scenario.Path}/previa", input)).StatusCode);
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("professional")]
    [InlineData("delegate")]
    public async Task AuthorizedPreviewOutsideAgreementIsAdvisoryAndAlwaysNeedsBothExplicitAcceptances(string actor)
    {
        await using var api = Api();
        using var scenario = await Setup(api);
        using var member = await User(api);
        await Join(scenario.Owner, member, scenario.CompanyId, scenario.OtherSpaceId, scenario.Date, "Atendente");
        await Grant(scenario, member, FuncoesEmpresa.AgendaGerir, true);
        var client = actor == "owner" ? scenario.Owner.Client : actor == "professional" ? scenario.Professional.Client : member.Client;
        var preview = await Preview(scenario, client);
        AssertApprovals(preview);
        Assert.True(preview.GetProperty("canPrepareException").GetBoolean());
        Assert.False(preview.GetProperty("withinAgreement").GetBoolean());
        Assert.Empty(preview.GetProperty("conflicts").EnumerateArray());
        Assert.Equal("Unknown", preview.GetProperty("financialTermsState").GetString());
        Assert.Equal(scenario.CompanyId, preview.GetProperty("companyId").GetGuid());
        Assert.Equal(scenario.Professional.Id, preview.GetProperty("professionalId").GetGuid());
        Assert.Equal(scenario.SpaceId, preview.GetProperty("spaceId").GetGuid());
        Assert.Equal(scenario.ServiceId, preview.GetProperty("serviceId").GetGuid());
        Assert.Equal(30, preview.GetProperty("durationMinutes").GetInt32());
        Assert.Equal(70.01m, preview.GetProperty("price").GetDecimal());
        Assert.Equal("16:30", preview.GetProperty("endTime").GetString());
        var agreement = preview.GetProperty("agreement");
        Assert.Equal(scenario.MembershipId, agreement.GetProperty("membershipId").GetGuid());
        Assert.Equal(scenario.InvitationId, agreement.GetProperty("currentInvitationId").GetGuid());
        Assert.Equal(scenario.InvitationId, agreement.GetProperty("rootInvitationId").GetGuid());
        var period = Assert.Single(agreement.GetProperty("periods").EnumerateArray());
        Assert.Equal(scenario.SpaceId, period.GetProperty("spaceId").GetGuid());
        Assert.Equal("Sala M2", period.GetProperty("spaceName").GetString());
        Assert.Equal((int)scenario.Date.DayOfWeek, period.GetProperty("dayOfWeek").GetInt32());
        Assert.Equal("08:00", period.GetProperty("startsAt").GetString());
        Assert.Equal("15:00", period.GetProperty("endsAt").GetString());
        AssertPrivateFinancialBody(preview.GetRawText());
        await using var db = Fixture.CreateContext();
        Assert.Empty(await db.ContextBookings.ToListAsync());
        Assert.Empty(await db.BookingChangeProposals.ToListAsync());
        Assert.Empty(await db.Set<BookingFinancialSnapshot>().ToListAsync());
    }

    [Theory]
    [InlineData(FuncoesEmpresa.AgendaCompletaLer)]
    [InlineData(FuncoesEmpresa.CatalogoGerir)]
    [InlineData(FuncoesEmpresa.EspacosGerir)]
    [InlineData(FuncoesEmpresa.FinanceiroDashboardLer)]
    [InlineData(FuncoesEmpresa.FinanceiroPagamentosConfirmar)]
    [InlineData(FuncoesEmpresa.FinanceiroRelatoriosExportar)]
    public async Task IsolatedReadCatalogSpaceAndFinancialGrantsDoNotAuthorizeExceptionPreview(string permission)
    {
        await using var api = Api();
        using var scenario = await Setup(api);
        using var member = await User(api);
        await Join(scenario.Owner, member, scenario.CompanyId, scenario.OtherSpaceId, scenario.Date, "Atendente");
        await Grant(scenario, member, FuncoesEmpresa.AgendaGerir, false);
        await Grant(scenario, member, permission, true);
        var before = await DatabaseSnapshot();
        Assert.Equal(HttpStatusCode.NotFound, (await member.Client.GetAsync(scenario.Options())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await member.Client.PostAsJsonAsync($"{scenario.Path}/previa", Input(scenario))).StatusCode);
        Assert.Equal(before, await DatabaseSnapshot());
    }

    [Theory]
    [InlineData("outsider")]
    [InlineData("former-owner")]
    [InlineData("ended-professional")]
    public async Task HistoricalContextAndOutsideIdentityCannotReadTheNewPreview(string identity)
    {
        await using var api = Api();
        using var scenario = await Setup(api);
        using var outsider = await User(api);
        await Terms(scenario, scenario.Date);
        await using (var db = Fixture.CreateContext())
        {
            if (identity == "former-owner")
                await db.Empresas.Where(x => x.Id == scenario.CompanyId).ExecuteUpdateAsync(s => s.SetProperty(x => x.ProprietarioId, outsider.Id));
            if (identity == "ended-professional")
                await db.VinculosEmpresa.Where(x => x.Id == scenario.MembershipId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Estado, EstadoVinculo.Encerrado));
        }
        var client = identity == "former-owner" ? scenario.Owner.Client : identity == "ended-professional" ? scenario.Professional.Client : outsider.Client;
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(scenario.Options())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync($"{scenario.Path}/previa", Input(scenario))).StatusCode);
        if (identity == "ended-professional")
            Assert.Equal(HttpStatusCode.OK, (await scenario.Professional.Client.GetAsync(scenario.TermsPath)).StatusCode);
    }

    [Theory]
    [InlineData("10:00", true, false)]
    [InlineData("14:45", false, true)]
    [InlineData("15:00", false, true)]
    public async Task EntireIntervalMustBeInsideTheSelectedSpaceForCommonBooking(string start, bool inside, bool canPrepare)
    {
        await using var api = Api();
        using var scenario = await Setup(api);
        var preview = await Preview(scenario, input: Input(scenario, start: start));
        AssertApprovals(preview);
        Assert.Equal(inside, preview.GetProperty("withinAgreement").GetBoolean());
        Assert.Equal(canPrepare, preview.GetProperty("canPrepareException").GetBoolean());
        if (inside) AssertConflict(preview, "DENTRO_DO_ACORDO");
        var otherSpace = Input(scenario, start: "10:00");
        otherSpace["spaceId"] = scenario.OtherSpaceId;
        var outsideSpace = await Preview(scenario, input: otherSpace);
        Assert.False(outsideSpace.GetProperty("withinAgreement").GetBoolean());
        Assert.True(outsideSpace.GetProperty("canPrepareException").GetBoolean());
    }

    [Theory]
    [InlineData("none", "Unknown")]
    [InlineData("legacy", "Unknown")]
    [InlineData("pending", "Unknown")]
    [InlineData("future", "Unknown")]
    [InlineData("known", "Known")]
    [InlineData("amendment", "Known")]
    [InlineData("reentry", "Unknown")]
    public async Task FinancialStateUsesAcceptedMonetaryTermsByDateAndAgreementRootWithoutExposingTerms(string state, string expected)
    {
        await using var api = Api();
        using var scenario = await Setup(api);
        var versionId = Guid.Empty;
        if (state != "none")
            versionId = (await Terms(scenario, state == "future" ? scenario.Date.AddDays(1) : scenario.Date,
                known: state != "legacy", accepted: state != "pending")).Id;
        if (state is "amendment" or "reentry")
        {
            await using var db = Fixture.CreateContext();
            var original = await db.CompanyInvitations.SingleAsync(x => x.Id == scenario.InvitationId);
            original.Status = InvitationStatus.Superseded;
            var replacement = new CompanyInvitation
            {
                CompanyId = scenario.CompanyId,
                InviteeId = scenario.Professional.Id,
                Role = PapelVinculo.Profissional,
                Status = InvitationStatus.Accepted,
                CreatedAtUtc = DateTime.UtcNow,
                ExpiresAtUtc = DateTime.UtcNow.AddDays(7),
                ResolvedAtUtc = DateTime.UtcNow,
                ReplacesInvitationId = state == "amendment" ? scenario.InvitationId : null,
                Periods = [new() { SpaceId = scenario.SpaceId, DayOfWeek = (int)scenario.Date.DayOfWeek, StartsAt = new(8, 0), EndsAt = new(15, 0) }]
            };
            db.CompanyInvitations.Add(replacement);
            (await db.VinculosEmpresa.SingleAsync(x => x.Id == scenario.MembershipId)).AcceptedInvitationId = replacement.Id;
            await db.SaveChangesAsync();
        }
        var before = await DatabaseSnapshot();
        var preview = await Preview(scenario);
        Assert.Equal(expected, preview.GetProperty("financialTermsState").GetString());
        Assert.True(preview.GetProperty("canPrepareException").GetBoolean());
        AssertApprovals(preview);
        AssertPrivateFinancialBody(preview.GetRawText(), versionId);
        Assert.Equal(before, await DatabaseSnapshot());
    }

    [Fact]
    public async Task PreviewShowsCurrentCatalogWhilePreservingEveryTableAndExistingFinancialCaptures()
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        using var scenario = await Setup(api);
        var terms = await Terms(scenario, scenario.Date);
        var created = await scenario.Owner.Client.PostAsJsonAsync(scenario.BookingsPath, new
        {
            customerId = scenario.CustomerId,
            serviceId = scenario.ServiceId,
            professionalId = scenario.Professional.Id,
            spaceId = scenario.SpaceId,
            date = scenario.Date,
            startTime = "10:00"
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var booking = (await created.Content.ReadFromJsonAsync<CompanyBookingDto>())!;
        Assert.Equal(HttpStatusCode.Created, (await scenario.Owner.Client.PostAsJsonAsync($"{scenario.BookingsPath}/{booking.Id}/propostas",
            new { date = scenario.Date, startTime = "11:00" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await scenario.Owner.Client.PutAsJsonAsync($"/api/v2/empresas/{scenario.CompanyId}/servicos/{scenario.ServiceId}",
            new { name = "Serviço prospectivo", durationMinutes = 45, price = 92.37m, active = true })).StatusCode);
        var before = await DatabaseSnapshot();
        observer.Enabled = true;
        var preview = await Preview(scenario);
        Assert.True(preview.GetProperty("canPrepareException").GetBoolean());
        Assert.Equal(45, preview.GetProperty("durationMinutes").GetInt32());
        Assert.Equal(92.37m, preview.GetProperty("price").GetDecimal());
        Assert.Equal("16:45", preview.GetProperty("endTime").GetString());
        Assert.Equal("Known", preview.GetProperty("financialTermsState").GetString());
        AssertPrivateFinancialBody(preview.GetRawText(), terms.Id);
        AssertConflict(await Preview(scenario, input: Input(scenario, start: "10:00")), "PROFISSIONAL_OCUPADO");
        AssertConflict(await Preview(scenario, input: Input(scenario, start: "11:00")), "HORARIO_EM_PROPOSTA");
        var invalid = Input(scenario, start: "23:50");
        Assert.Equal(HttpStatusCode.BadRequest, (await scenario.Owner.Client.PostAsJsonAsync($"{scenario.Path}/previa", invalid)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await scenario.Owner.Client.GetAsync(scenario.Options())).StatusCode);
        observer.Enabled = false;
        Assert.Equal(before, await DatabaseSnapshot());
        AssertReadOnlySnapshotAndFreshValidation(observer);
        await using var db = Fixture.CreateContext();
        var capture = Assert.Single(await db.Set<BookingFinancialSnapshot>().ToListAsync());
        Assert.Equal(7001L, capture.PriceCents);
        Assert.Equal(terms.Id, capture.FinancialTermsVersionId);
        Assert.NotEmpty(await db.Set<FinancialTermsVersion>().ToListAsync());
        Assert.NotEmpty(await db.Set<FinancialTermsNotice>().ToListAsync());
        Assert.NotEmpty(await db.CompanyInvitations.ToListAsync());
        Assert.NotEmpty(await db.ContractedPeriods.ToListAsync());
        Assert.NotEmpty(await db.AuditEvents.ToListAsync());
    }

    [Theory]
    [InlineData("customerId")]
    [InlineData("bookingId")]
    [InlineData("price")]
    [InlineData("durationMinutes")]
    [InlineData("accepted")]
    [InlineData("confirmSimultaneous")]
    [InlineData("requiresAbsenceApproval")]
    [InlineData("financialTerms")]
    [InlineData("unexpected")]
    public async Task StrictInputRejectsAdditionalCustomerBookingConsentAndFinancialFields(string field)
    {
        await using var api = Api();
        using var scenario = await Setup(api);
        var input = Input(scenario);
        input[field] = field.EndsWith("Id", StringComparison.Ordinal) ? Guid.NewGuid() : true;
        var before = await DatabaseSnapshot();
        Assert.Equal(HttpStatusCode.BadRequest, (await scenario.Owner.Client.PostAsJsonAsync($"{scenario.Path}/previa", input)).StatusCode);
        Assert.Equal(before, await DatabaseSnapshot());
    }

    [Theory]
    [InlineData("yesterday", "16:00")]
    [InlineData("today", "00:00")]
    [InlineData("future", "16:00:01")]
    [InlineData("future", "23:45")]
    [InlineData("future", "24:00")]
    [InlineData("invalid", "16:00")]
    public async Task InvalidDatesPastInstantsSecondsAndCrossDayIntervalsAreRejected(string date, string time)
    {
        await using var api = Api();
        using var scenario = await Setup(api);
        var input = Input(scenario, start: time);
        input["date"] = date switch
        {
            "yesterday" => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1).ToString("yyyy-MM-dd"),
            "today" => DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd"),
            "invalid" => "2026-02-30",
            _ => scenario.Date.ToString("yyyy-MM-dd")
        };
        Assert.Equal(HttpStatusCode.BadRequest, (await scenario.Owner.Client.PostAsJsonAsync($"{scenario.Path}/previa", input)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await scenario.Owner.Client.GetAsync($"{scenario.Path}/opcoes?date=2026-02-30")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await scenario.Owner.Client.GetAsync(
            $"{scenario.Path}/opcoes?date={DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1):yyyy-MM-dd}")).StatusCode);
    }

    [Theory]
    [InlineData("professional", HttpStatusCode.NotFound, null)]
    [InlineData("space", HttpStatusCode.NotFound, null)]
    [InlineData("service", HttpStatusCode.NotFound, null)]
    [InlineData("ended", HttpStatusCode.Conflict, "PROFISSIONAL_INDISPONIVEL")]
    [InlineData("inactive-account", HttpStatusCode.Conflict, "PROFISSIONAL_INDISPONIVEL")]
    [InlineData("pending-account", HttpStatusCode.Conflict, "PROFISSIONAL_INDISPONIVEL")]
    [InlineData("no-agreement", HttpStatusCode.Conflict, "ACORDO_INDISPONIVEL")]
    [InlineData("broken-root", HttpStatusCode.Conflict, "TERMOS_ACORDO_ALTERADO")]
    public async Task UnknownForeignOrUnavailableReferencesFailClosed(string mutation, HttpStatusCode status, string? code)
    {
        await using var api = Api();
        using var scenario = await Setup(api);
        var input = Input(scenario);
        await using (var db = Fixture.CreateContext())
        {
            if (mutation is "professional" or "space" or "service") input[mutation + "Id"] = Guid.NewGuid();
            if (mutation == "ended") await db.VinculosEmpresa.Where(x => x.Id == scenario.MembershipId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Estado, EstadoVinculo.Encerrado));
            if (mutation == "inactive-account") await db.Users.Where(x => x.Id == scenario.Professional.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.AccessEnabled, false));
            if (mutation == "pending-account") await db.Users.Where(x => x.Id == scenario.Professional.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.PendingInvitation, true));
            if (mutation == "no-agreement") await db.VinculosEmpresa.Where(x => x.Id == scenario.MembershipId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.AcceptedInvitationId, (Guid?)null));
            if (mutation == "broken-root") await db.CompanyInvitations.Where(x => x.Id == scenario.InvitationId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.ReplacesInvitationId, (Guid?)scenario.InvitationId));
        }
        var before = await DatabaseSnapshot();
        var response = await scenario.Owner.Client.PostAsJsonAsync($"{scenario.Path}/previa", input);
        Assert.Equal(status, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        if (code is not null) Assert.Contains(code, body);
        AssertPrivateFinancialBody(body);
        Assert.Equal(before, await DatabaseSnapshot());
    }

    [Theory]
    [InlineData("space", "ESPACO_INDISPONIVEL")]
    [InlineData("service", "SERVICO_INDISPONIVEL")]
    public async Task InactiveContextSpaceAndServiceReturnBlockedReadonlyPreviewAndAreAbsentFromOptions(string resource, string code)
    {
        await using var api = Api();
        using var scenario = await Setup(api);
        await using (var db = Fixture.CreateContext())
        {
            if (resource == "space") await db.EspacosEmpresa.Where(x => x.Id == scenario.SpaceId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Ativo, false));
            else await db.ContextServices.Where(x => x.Id == scenario.ServiceId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Active, false));
        }
        var before = await DatabaseSnapshot();
        AssertConflict(await Preview(scenario), code);
        var options = await scenario.Owner.Client.GetFromJsonAsync<JsonElement>(scenario.Options());
        Assert.DoesNotContain(options.GetProperty(resource == "space" ? "spaces" : "services").EnumerateArray(),
            x => x.GetProperty("id").GetGuid() == (resource == "space" ? scenario.SpaceId : scenario.ServiceId));
        Assert.Equal(before, await DatabaseSnapshot());
    }

    [Fact]
    public async Task ApprovedExitBlocksItsDateAndLaterWithoutGrantingAuthorityFromHistoricalMembership()
    {
        await using var api = Api();
        using var scenario = await Setup(api);
        await using (var db = Fixture.CreateContext())
        {
            db.MembershipExitRequests.Add(new()
            {
                MembershipId = scenario.MembershipId,
                DesiredExitDate = scenario.Date,
                Status = MembershipExitStatus.Approved,
                RequestedAtUtc = DateTime.UtcNow,
                DecidedAtUtc = DateTime.UtcNow,
                DecidedById = scenario.Owner.Id
            });
            await db.SaveChangesAsync();
        }
        Assert.True((await Preview(scenario, input: Input(scenario, scenario.Date.AddDays(-1)))).GetProperty("canPrepareException").GetBoolean());
        foreach (var date in new[] { scenario.Date, scenario.Date.AddDays(1) })
        {
            var response = await scenario.Owner.Client.PostAsJsonAsync($"{scenario.Path}/previa", Input(scenario, date));
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Contains("SAIDA_APROVADA", await response.Content.ReadAsStringAsync());
            var options = await scenario.Owner.Client.GetFromJsonAsync<JsonElement>(scenario.Options(date));
            Assert.Empty(options.GetProperty("professionals").EnumerateArray());
        }
    }

    [Theory]
    [InlineData("legacy")]
    [InlineData("expired")]
    [InlineData("future")]
    [InlineData("over-capacity")]
    public async Task IntegratedEntitlementPolicyBlocksLegacySubscriptionAndInvalidPaidCycles(string state)
    {
        await using var api = Api();
        using var scenario = await Setup(api);
        await using (var db = Fixture.CreateContext())
        {
            await db.Empresas.Where(x => x.Id == scenario.CompanyId).ExecuteUpdateAsync(s =>
                s.SetProperty(x => x.PilotoAtivo, false).SetProperty(x => x.AssinaturaAtiva, true));
            if (state != "legacy") db.Set<SubscriptionPaidCycle>().Add(new()
            {
                CompanyId = scenario.CompanyId,
                SpaceLimit = 5,
                Origin = PaidCycleOrigin.SyntheticTest,
                EvidenceReference = "m2-entitlement-" + Guid.NewGuid().ToString("N"),
                RecordedAtUtc = DateTime.UtcNow,
                StartsAtUtc = state == "future" ? DateTime.UtcNow.AddDays(1) : DateTime.UtcNow.AddDays(-2),
                EndsAtUtc = state == "expired" ? DateTime.UtcNow.AddDays(-1) : DateTime.UtcNow.AddDays(2)
            });
            if (state == "over-capacity") db.EspacosEmpresa.AddRange(Enumerable.Range(1, 4).Select(x => new EspacoEmpresa
            { EmpresaId = scenario.CompanyId, Nome = "Sala excedente " + x }));
            await db.SaveChangesAsync();
        }
        var before = await DatabaseSnapshot();
        var options = await scenario.Owner.Client.GetFromJsonAsync<JsonElement>(scenario.Options());
        Assert.False(options.GetProperty("operationEnabled").GetBoolean());
        Assert.False(options.GetProperty("canPreview").GetBoolean());
        foreach (var list in new[] { "professionals", "spaces", "services" }) Assert.Empty(options.GetProperty(list).EnumerateArray());
        AssertConflict(await Preview(scenario), "ASSINATURA_INATIVA");
        Assert.Equal(before, await DatabaseSnapshot());
    }

    [Theory]
    [InlineData("private-booking", "PROFISSIONAL_OCUPADO")]
    [InlineData("foreign-booking", "PROFISSIONAL_OCUPADO")]
    [InlineData("private-series", "PROFISSIONAL_OCUPADO")]
    [InlineData("space-booking", "ESPACO_OCUPADO")]
    [InlineData("private-proposal", "HORARIO_EM_PROPOSTA")]
    [InlineData("foreign-proposal", "HORARIO_EM_PROPOSTA")]
    [InlineData("space-proposal", "HORARIO_EM_PROPOSTA")]
    [InlineData("other-company-agreement", "PROFISSIONAL_CONTRATADO")]
    [InlineData("third-party-agreement", "ESPACO_RESERVADO")]
    [InlineData("pending-space-invitation", "ESPACO_RESERVADO")]
    [InlineData("expired-proposal", null)]
    [InlineData("expired-invitation", null)]
    [InlineData("pending-foreign-invitation", null)]
    [InlineData("cancelled-booking", null)]
    [InlineData("touching-booking", null)]
    public async Task GlobalAndSpaceConflictsAreGenericAndDoNotExposeTheirPrivateOrigin(string kind, string? expected)
    {
        await using var api = Api();
        using var scenario = await Setup(api);
        using var outsider = await User(api);
        await using var db = Fixture.CreateContext();
        var foreign = new Empresa { ProprietarioId = outsider.Id, Nome = "Empresa privada segredo", PilotoAtivo = true };
        var foreignSpace = new EspacoEmpresa { Empresa = foreign, Nome = "Espaço privado segredo" };
        db.EspacosEmpresa.Add(foreignSpace);
        await db.SaveChangesAsync();
        var professional = kind.StartsWith("space-", StringComparison.Ordinal) || kind is "third-party-agreement" or "pending-space-invitation" or "expired-invitation"
            ? outsider.Id : scenario.Professional.Id;
        var foreignContext = kind.StartsWith("foreign-", StringComparison.Ordinal) || kind is "other-company-agreement" or "pending-foreign-invitation";
        var companyId = foreignContext ? foreign.Id : kind.StartsWith("space-", StringComparison.Ordinal) ? scenario.CompanyId : (Guid?)null;
        var spaceId = foreignContext ? foreignSpace.Id : companyId == scenario.CompanyId ? scenario.SpaceId : (Guid?)null;
        var privateIds = new List<Guid> { outsider.Id, foreign.Id, foreignSpace.Id };
        if (kind.Contains("agreement", StringComparison.Ordinal) || kind.Contains("invitation", StringComparison.Ordinal))
        {
            var pending = kind.Contains("invitation", StringComparison.Ordinal);
            var invitation = new CompanyInvitation
            {
                CompanyId = foreignContext ? foreign.Id : scenario.CompanyId,
                InviteeId = professional,
                Role = PapelVinculo.Profissional,
                Status = pending ? InvitationStatus.Pending : InvitationStatus.Accepted,
                CreatedAtUtc = DateTime.UtcNow.AddDays(-2),
                ExpiresAtUtc = kind == "expired-invitation" ? DateTime.UtcNow.AddDays(-1) : DateTime.UtcNow.AddDays(7),
                ResolvedAtUtc = pending ? null : DateTime.UtcNow,
                Periods = [new()
                {
                    SpaceId = foreignContext ? foreignSpace.Id : scenario.SpaceId,
                    DayOfWeek = (int)scenario.Date.DayOfWeek, StartsAt = new(16, 0), EndsAt = new(17, 0)
                }]
            };
            db.CompanyInvitations.Add(invitation);
            privateIds.Add(invitation.Id);
            if (!pending) db.VinculosEmpresa.Add(new()
            {
                EmpresaId = invitation.CompanyId,
                UsuarioId = professional,
                Papel = PapelVinculo.Profissional,
                Estado = EstadoVinculo.Ativo,
                AcceptedInvitationId = invitation.Id
            });
        }
        else
        {
            var proposal = kind.Contains("proposal", StringComparison.Ordinal);
            var booking = SeedBooking(db, professional, companyId, spaceId, scenario.Date,
                proposal ? new(18, 0) : kind == "touching-booking" ? new(16, 30) : new(16, 0));
            privateIds.AddRange([booking.Id, booking.CustomerId, booking.ServiceId]);
            if (kind == "private-series") { booking.SeriesId = Guid.NewGuid(); booking.SeriesIndex = 1; privateIds.Add(booking.SeriesId.Value); }
            if (kind == "cancelled-booking") booking.Status = ContextBookingStatus.Cancelado;
            if (proposal)
            {
                var hold = new BookingChangeProposal
                {
                    Booking = booking,
                    PersonalOwnerId = booking.PersonalOwnerId,
                    CompanyId = companyId,
                    CustomerId = booking.CustomerId,
                    ProfessionalId = professional,
                    SpaceId = spaceId,
                    OriginalProfessionalId = professional,
                    OriginalSpaceId = spaceId,
                    OriginalDate = booking.Date,
                    OriginalStartTime = booking.StartTime,
                    OriginalEndTime = booking.EndTime,
                    OriginalStartsAtUtc = booking.StartsAtUtc,
                    OriginalEndsAtUtc = booking.EndsAtUtc,
                    Date = scenario.Date,
                    StartTime = new(16, 0),
                    EndTime = new(16, 30),
                    StartsAtUtc = scenario.Date.ToDateTime(new(16, 0), DateTimeKind.Utc),
                    EndsAtUtc = scenario.Date.ToDateTime(new(16, 30), DateTimeKind.Utc),
                    CreatedAtUtc = DateTime.UtcNow.AddDays(-2),
                    ExpiresAtUtc = kind == "expired-proposal" ? DateTime.UtcNow.AddDays(-1) : DateTime.UtcNow.AddHours(1)
                };
                db.BookingChangeProposals.Add(hold);
                privateIds.Add(hold.Id);
            }
        }
        await db.SaveChangesAsync();
        var before = await DatabaseSnapshot();
        var preview = await Preview(scenario);
        AssertApprovals(preview);
        if (expected is not null) AssertConflict(preview, expected);
        else Assert.True(preview.GetProperty("canPrepareException").GetBoolean());
        var body = preview.GetRawText();
        AssertPrivateFinancialBody(body);
        foreach (var id in privateIds) Assert.DoesNotContain(id.ToString(), body, StringComparison.OrdinalIgnoreCase);
        foreach (var secret in new[] { "segredo", "11911223344", "secret-customer@example.test" }) Assert.DoesNotContain(secret, body);
        Assert.Equal(before, await DatabaseSnapshot());
    }

    private static ContextBooking SeedBooking(AppDbContext db, Guid professionalId, Guid? companyId,
        Guid? spaceId, DateOnly date, TimeOnly start)
    {
        var customer = new ContextCustomer
        {
            CompanyId = companyId,
            PersonalOwnerId = companyId is null ? professionalId : null,
            RegisteredById = professionalId,
            Name = "Cliente privado segredo",
            Email = "secret-customer@example.test",
            Mobile = "11911223344"
        };
        var service = new ContextService
        {
            CompanyId = companyId,
            PersonalOwnerId = companyId is null ? professionalId : null,
            Name = "Serviço privado segredo",
            DurationMinutes = 30,
            Price = 987.65m
        };
        var booking = new ContextBooking
        {
            CompanyId = companyId,
            PersonalOwnerId = companyId is null ? professionalId : null,
            ProfessionalId = professionalId,
            SpaceId = spaceId,
            Customer = customer,
            CustomerId = customer.Id,
            Service = service,
            ServiceId = service.Id,
            ServiceName = service.Name,
            DurationMinutes = 30,
            Price = service.Price,
            Date = date,
            StartTime = start,
            EndTime = start.AddMinutes(30),
            StartsAtUtc = date.ToDateTime(start, DateTimeKind.Utc),
            EndsAtUtc = date.ToDateTime(start.AddMinutes(30), DateTimeKind.Utc),
            CreatedAtUtc = DateTime.UtcNow
        };
        db.ContextBookings.Add(booking);
        return booking;
    }

    [Fact]
    public async Task ForeignAndPersonalReferencesAndOtherProfessionalCatalogNeverBecomeVisibleChoices()
    {
        await using var api = Api();
        using var scenario = await Setup(api);
        using var outsider = await User(api);
        await using var db = Fixture.CreateContext();
        var foreign = new Empresa { ProprietarioId = outsider.Id, Nome = "Empresa segredo", PilotoAtivo = true };
        var foreignSpace = new EspacoEmpresa { Empresa = foreign, Nome = "Sala segredo" };
        var foreignService = new ContextService { Company = foreign, Name = "Serviço estrangeiro segredo", DurationMinutes = 30, Price = 99m };
        var personalService = new ContextService { PersonalOwnerId = scenario.Professional.Id, Name = "Particular segredo", DurationMinutes = 30, Price = 99m };
        db.AddRange(foreignSpace, foreignService, personalService);
        await db.SaveChangesAsync();
        var options = await scenario.Owner.Client.GetFromJsonAsync<JsonElement>(scenario.Options());
        AssertPrivateFinancialBody(options.GetRawText());
        Assert.DoesNotContain("segredo", options.GetRawText());
        foreach (var selection in new[] { ("spaceId", foreignSpace.Id), ("serviceId", foreignService.Id), ("serviceId", personalService.Id), ("professionalId", outsider.Id) })
        {
            var input = Input(scenario);
            input[selection.Item1] = selection.Item2;
            Assert.Equal(HttpStatusCode.NotFound, (await scenario.Owner.Client.PostAsJsonAsync($"{scenario.Path}/previa", input)).StatusCode);
        }
        await Join(scenario.Owner, outsider, scenario.CompanyId, scenario.OtherSpaceId, scenario.Date);
        await db.Empresas.Where(x => x.Id == scenario.CompanyId).ExecuteUpdateAsync(s => s.SetProperty(x => x.ModoCatalogo, ModoCatalogo.PorProfissional));
        var ownService = new ContextService { CompanyId = scenario.CompanyId, ProfessionalOwnerId = scenario.Professional.Id, Name = "Catálogo próprio", DurationMinutes = 30, Price = 81m };
        var otherService = new ContextService { CompanyId = scenario.CompanyId, ProfessionalOwnerId = outsider.Id, Name = "Catálogo de outro", DurationMinutes = 30, Price = 83m };
        db.AddRange(ownService, otherService);
        await db.SaveChangesAsync();
        var ownOptions = await scenario.Professional.Client.GetFromJsonAsync<JsonElement>(scenario.Options());
        Assert.Equal(ownService.Id, Assert.Single(ownOptions.GetProperty("services").EnumerateArray()).GetProperty("id").GetGuid());
        var wrongService = Input(scenario);
        wrongService["serviceId"] = otherService.Id;
        Assert.Equal(HttpStatusCode.NotFound, (await scenario.Owner.Client.PostAsJsonAsync($"{scenario.Path}/previa", wrongService)).StatusCode);
        wrongService["serviceId"] = ownService.Id;
        Assert.True((await Preview(scenario, scenario.Professional.Client, wrongService)).GetProperty("canPrepareException").GetBoolean());
    }

    [Theory]
    [InlineData("preview", "credential", false)]
    [InlineData("preview", "pending", true)]
    [InlineData("preview", "stamp", false)]
    [InlineData("preview", "stamp", true)]
    [InlineData("preview", "session", false)]
    [InlineData("preview", "session", true)]
    [InlineData("preview", "grant", false)]
    [InlineData("preview", "membership", false)]
    [InlineData("preview", "owner", false)]
    [InlineData("preview", "professional-membership", false)]
    [InlineData("preview", "professional-account", false)]
    [InlineData("preview", "space", false)]
    [InlineData("preview", "service", false)]
    [InlineData("preview", "service-price", false)]
    [InlineData("preview", "entitlement", false)]
    [InlineData("preview", "root", false)]
    [InlineData("preview", "exit", false)]
    [InlineData("preview", "period", false)]
    [InlineData("preview", "booking", false)]
    [InlineData("options", "credential", true)]
    [InlineData("options", "stamp", false)]
    [InlineData("options", "session", true)]
    [InlineData("options", "grant", false)]
    [InlineData("options", "membership", false)]
    [InlineData("options", "owner", false)]
    [InlineData("options", "space", false)]
    [InlineData("options", "service", false)]
    [InlineData("options", "entitlement", false)]
    [InlineData("options", "root", false)]
    public async Task CurrentCredentialAuthorityAndEligibilityAreRevalidatedAfterMaterialization(string route, string mutation, bool cookie)
    {
        var observer = new SqlObserver { TriggerTable = route == "options" ? "ServicosContextuais" : "FinancialTermsVersions" };
        await using var api = Api(observer);
        using var scenario = await Setup(api);
        using var member = await User(api, cookie);
        using var successor = await User(api);
        await Join(scenario.Owner, member, scenario.CompanyId, scenario.OtherSpaceId, scenario.Date, "Atendente");
        await Grant(scenario, member, FuncoesEmpresa.AgendaGerir, true);
        var terms = await Terms(scenario, scenario.Date);
        var actor = mutation == "owner" ? scenario.Owner : mutation is "grant" or "membership" or "credential" or "pending" or "stamp" or "session" ? member : scenario.Owner;
        observer.AfterRead = async () =>
        {
            await using var db = Fixture.CreateContext();
            switch (mutation)
            {
                case "credential":
                    await db.Users.Where(x => x.Id == actor.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.AccessEnabled, false));
                    break;
                case "pending":
                    await db.Users.Where(x => x.Id == actor.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.PendingInvitation, true));
                    break;
                case "stamp":
                    await db.Users.Where(x => x.Id == actor.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.SecurityStamp, Guid.NewGuid().ToString("N")));
                    break;
                case "session":
                    Assert.Equal(1, await db.BrowserSessions.Where(x => x.Id == actor.SessionId).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, DateTime.UtcNow)));
                    db.BrowserSessions.Add(new()
                    {
                        UserId = actor.Id,
                        TokenHash = AccountSecrets.Hash(AccountSecrets.Create())!,
                        SecurityStamp = (await db.Users.SingleAsync(x => x.Id == actor.Id)).SecurityStamp!,
                        ExpiresAt = DateTime.UtcNow.AddHours(1)
                    });
                    await db.SaveChangesAsync();
                    break;
                case "grant":
                    var memberId = await db.VinculosEmpresa.Where(x => x.EmpresaId == scenario.CompanyId && x.UsuarioId == actor.Id)
                        .Select(x => x.Id).SingleAsync();
                    var policy = new CompanyService(db, TimeProvider.System);
                    await policy.SetPermissionAsync(scenario.Owner.Id, scenario.CompanyId, memberId,
                        FuncoesEmpresa.AgendaGerir, false, CancellationToken.None);
                    Assert.False(await policy.HasPermissionAsync(actor.Id, scenario.CompanyId,
                        FuncoesEmpresa.AgendaGerir, CancellationToken.None));
                    Assert.Equal(1, await db.PermissoesVinculo.CountAsync(x => x.VinculoId == memberId &&
                        x.Funcao == FuncoesEmpresa.AgendaGerir && !x.Permitida));
                    break;
                case "membership":
                    await db.VinculosEmpresa.Where(x => x.EmpresaId == scenario.CompanyId && x.UsuarioId == actor.Id)
                        .ExecuteUpdateAsync(s => s.SetProperty(x => x.Estado, EstadoVinculo.Encerrado));
                    break;
                case "owner":
                    await db.Empresas.Where(x => x.Id == scenario.CompanyId).ExecuteUpdateAsync(s => s.SetProperty(x => x.ProprietarioId, successor.Id));
                    break;
                case "professional-membership":
                    await db.VinculosEmpresa.Where(x => x.Id == scenario.MembershipId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Estado, EstadoVinculo.Encerrado));
                    break;
                case "professional-account":
                    await db.Users.Where(x => x.Id == scenario.Professional.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.AccessEnabled, false));
                    break;
                case "space":
                    await db.EspacosEmpresa.Where(x => x.Id == scenario.SpaceId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Ativo, false));
                    break;
                case "service":
                    await db.ContextServices.Where(x => x.Id == scenario.ServiceId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Active, false));
                    break;
                case "service-price":
                    await db.ContextServices.Where(x => x.Id == scenario.ServiceId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Price, 145.67m));
                    break;
                case "entitlement":
                    await db.Empresas.Where(x => x.Id == scenario.CompanyId).ExecuteUpdateAsync(s => s.SetProperty(x => x.PilotoAtivo, false));
                    break;
                case "root":
                    await db.VinculosEmpresa.Where(x => x.Id == scenario.MembershipId).ExecuteUpdateAsync(s => s.SetProperty(x => x.AcceptedInvitationId, (Guid?)null));
                    break;
                case "exit":
                    db.MembershipExitRequests.Add(new()
                    {
                        MembershipId = scenario.MembershipId,
                        DesiredExitDate = scenario.Date,
                        Status = MembershipExitStatus.Approved,
                        RequestedAtUtc = DateTime.UtcNow,
                        DecidedAtUtc = DateTime.UtcNow,
                        DecidedById = scenario.Owner.Id
                    });
                    await db.SaveChangesAsync();
                    break;
                case "period":
                    await db.ContractedPeriods.Where(x => x.InvitationId == scenario.InvitationId).ExecuteUpdateAsync(s => s.SetProperty(x => x.EndsAt, new TimeOnly(17, 0)));
                    break;
                case "booking":
                    SeedBooking(db, scenario.Professional.Id, null, null, scenario.Date, new(16, 0));
                    await db.SaveChangesAsync();
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(mutation));
            }
        };
        observer.Enabled = true;
        var response = route == "options"
            ? await actor.Client.GetAsync(scenario.Options())
            : await actor.Client.PostAsJsonAsync($"{scenario.Path}/previa", Input(scenario));
        observer.Enabled = false;
        Assert.True(observer.Invoked);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var status = mutation is "credential" or "pending" or "stamp" or "session" ? HttpStatusCode.Unauthorized
            : mutation is "grant" or "membership" or "owner" ? HttpStatusCode.NotFound : HttpStatusCode.Conflict;
        Assert.Equal(status, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        if (status == HttpStatusCode.Conflict) Assert.Contains("PREVIA_EXCECAO_DESATUALIZADA", body);
        Assert.DoesNotContain("professionalName", body);
        Assert.DoesNotContain("services", body);
        AssertPrivateFinancialBody(body, terms.Id);
        AssertReadOnlySnapshotAndFreshValidation(observer);
    }

    private static async Task<CompanyInvitationDto> MoveAgreementToOtherSpace(Scenario scenario)
    {
        var response = await scenario.Owner.Client.PostAsJsonAsync(
            $"/api/v2/convites-empresa/empresa/{scenario.CompanyId}/profissionais/{scenario.Professional.Id}/alteracao-horarios",
            new
            {
                periods = new[] { new { spaceId = scenario.OtherSpaceId,
                    dayOfWeek = (int)scenario.Date.DayOfWeek, startsAt = "08:00", endsAt = "15:00" } }
            });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var amendment = (await response.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        Assert.Equal(scenario.InvitationId, amendment.ReplacesInvitationId);
        return amendment;
    }

    [Theory]
    [InlineData("preview")]
    [InlineData("options")]
    public async Task WeeklyAmendmentAcceptedBetweenFinalMembershipAndAgreementReloadCannotReturnOldAgreement(string route)
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        using var scenario = await Setup(api);
        var financialTerms = await Terms(scenario, scenario.Date);
        var amendment = await MoveAgreementToOtherSpace(scenario);
        string? afterAcceptance = null;
        observer.BeforeFinalAgreementReload = async () =>
        {
            await using var db = Fixture.CreateContext();
            var accepted = await new CompanyInvitationService(db, TimeProvider.System)
                .AcceptAsync(scenario.Professional.Id, amendment.Id, CancellationToken.None);
            Assert.Equal("Accepted", accepted.Status);
            Assert.Equal(scenario.InvitationId, accepted.ReplacesInvitationId);
            afterAcceptance = await DatabaseSnapshot();
        };
        observer.Enabled = true;
        var response = route == "options"
            ? await scenario.Owner.Client.GetAsync(scenario.Options())
            : await scenario.Owner.Client.PostAsJsonAsync($"{scenario.Path}/previa", Input(scenario, start: "14:30"));
        observer.Enabled = false;
        Assert.True(observer.Invoked);
        Assert.Equal(2, observer.FinalAgreementReloadOrdinal);
        Assert.NotNull(observer.FinalAgreementReloadRead);
        Assert.Null(observer.FinalAgreementReloadRead.Isolation);
        Assert.NotEqual(observer.Reads.First(x => x.Isolation == IsolationLevel.RepeatableRead).ContextId,
            observer.FinalAgreementReloadRead.ContextId);
        Assert.NotNull(afterAcceptance);
        Assert.Equal(afterAcceptance, await DatabaseSnapshot());
        AssertReadOnlySnapshotAndFreshValidation(observer);
        await using (var db = Fixture.CreateContext())
        {
            Assert.Equal(amendment.Id, await db.VinculosEmpresa.Where(x => x.Id == scenario.MembershipId)
                .Select(x => x.AcceptedInvitationId).SingleAsync());
            Assert.Equal(InvitationStatus.Superseded, await db.CompanyInvitations.Where(x => x.Id == scenario.InvitationId)
                .Select(x => x.Status).SingleAsync());
            var current = await db.CompanyInvitations.AsNoTracking().SingleAsync(x => x.Id == amendment.Id);
            Assert.Equal(InvitationStatus.Accepted, current.Status);
            Assert.Equal(scenario.InvitationId, current.ReplacesInvitationId);
            Assert.Null(await db.CompanyInvitations.Where(x => x.Id == scenario.InvitationId)
                .Select(x => x.ReplacesInvitationId).SingleAsync());
            Assert.Equal(scenario.InvitationId, await db.Set<FinancialTermsVersion>().Where(x => x.Id == financialTerms.Id)
                .Select(x => x.AgreementInvitationId).SingleAsync());
            Assert.False(await db.ContractedPeriods.AnyAsync(x => x.InvitationId == amendment.Id &&
                x.SpaceId == scenario.SpaceId && x.DayOfWeek == (int)scenario.Date.DayOfWeek &&
                x.StartsAt <= new TimeOnly(14, 30) && x.EndsAt >= new TimeOnly(15, 0)));
        }
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("PREVIA_EXCECAO_DESATUALIZADA", body);
        Assert.DoesNotContain("professionalName", body);
        Assert.DoesNotContain("currentInvitationId", body);
        Assert.DoesNotContain("withinAgreement", body);
        Assert.DoesNotContain("professionals", body);
        AssertPrivateFinancialBody(body, financialTerms.Id);
    }

    [Theory]
    [InlineData("preview")]
    [InlineData("options")]
    public async Task MembershipPointingToSupersededInvitationCannotReturnAgreement(string route)
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        using var scenario = await Setup(api);
        var amendment = await MoveAgreementToOtherSpace(scenario);
        Assert.Equal(HttpStatusCode.OK, (await scenario.Professional.Client.PostAsync(
            $"/api/v2/convites-empresa/{amendment.Id}/aceitar", null)).StatusCode);
        await using (var db = Fixture.CreateContext())
        {
            Assert.Equal(InvitationStatus.Superseded, await db.CompanyInvitations.Where(x => x.Id == scenario.InvitationId)
                .Select(x => x.Status).SingleAsync());
            Assert.Equal(1, await db.VinculosEmpresa.Where(x => x.Id == scenario.MembershipId)
                .ExecuteUpdateAsync(set => set.SetProperty(x => x.AcceptedInvitationId, scenario.InvitationId)));
        }
        var before = await DatabaseSnapshot();
        observer.Enabled = true;
        var response = route == "options"
            ? await scenario.Owner.Client.GetAsync(scenario.Options())
            : await scenario.Owner.Client.PostAsJsonAsync($"{scenario.Path}/previa", Input(scenario, start: "14:30"));
        observer.Enabled = false;
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("TERMOS_ACORDO_ALTERADO", body);
        Assert.DoesNotContain("professionalName", body);
        Assert.DoesNotContain("currentInvitationId", body);
        Assert.DoesNotContain("withinAgreement", body);
        Assert.DoesNotContain("professionals", body);
        AssertPrivateFinancialBody(body);
        Assert.Equal(before, await DatabaseSnapshot());
        Assert.DoesNotContain(observer.Commands, sql => sql.TrimStart().StartsWith("INSERT", StringComparison.OrdinalIgnoreCase) ||
            sql.TrimStart().StartsWith("UPDATE", StringComparison.OrdinalIgnoreCase) || sql.TrimStart().StartsWith("DELETE", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("options")]
    [InlineData("preview")]
    public async Task AgreementAmendmentAcceptedDuringFinalResolutionRejectsStaleOptionsAndPreview(string route)
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        using var scenario = await Setup(api);
        var terms = await Terms(scenario, scenario.Date);
        var proposal = await scenario.Owner.Client.PostAsJsonAsync(
            $"/api/v2/convites-empresa/empresa/{scenario.CompanyId}/profissionais/{scenario.Professional.Id}/alteracao-horarios",
            new
            {
                periods = new[] { new { spaceId = scenario.SpaceId, dayOfWeek = (int)scenario.Date.DayOfWeek,
                    startsAt = "08:00", endsAt = "14:00" } }
            });
        Assert.Equal(HttpStatusCode.Created, proposal.StatusCode);
        var amendment = (await proposal.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        Assert.Equal("Pending", amendment.Status);
        Assert.Equal(scenario.InvitationId, amendment.ReplacesInvitationId);
        string? afterAmendment = null;
        observer.FinalMembershipId = scenario.MembershipId;
        observer.BeforeFinalRead = async () =>
        {
            var trigger = observer.Reads[^1];
            Assert.Null(trigger.Isolation);
            Assert.Contains(observer.Reads.Take(observer.Reads.Count - 1), read =>
                read.ContextId == trigger.ContextId &&
                read.Sql.Contains("\"VinculosEmpresa\"", StringComparison.Ordinal) &&
                read.Sql.Contains("\"AspNetUsers\"", StringComparison.Ordinal) &&
                read.Sql.Contains("\"AcceptedInvitationId\"", StringComparison.Ordinal));
            Assert.DoesNotContain(observer.Reads, read => read.ContextId == trigger.ContextId &&
                read.Sql.Contains("\"FinancialTermsVersions\"", StringComparison.Ordinal));
            await using var mutation = Fixture.CreateContext();
            var accepted = await new CompanyInvitationService(mutation, TimeProvider.System)
                .AcceptAsync(scenario.Professional.Id, amendment.Id, CancellationToken.None);
            Assert.Equal("Accepted", accepted.Status);
            Assert.Equal(scenario.InvitationId, accepted.ReplacesInvitationId);
            await using var evidence = Fixture.CreateContext();
            Assert.Equal(amendment.Id, (await evidence.VinculosEmpresa.SingleAsync(x =>
                x.Id == scenario.MembershipId)).AcceptedInvitationId);
            Assert.Equal(InvitationStatus.Superseded, (await evidence.CompanyInvitations.SingleAsync(x =>
                x.Id == scenario.InvitationId)).Status);
            Assert.Equal(scenario.InvitationId, (await evidence.Set<FinancialTermsVersion>()
                .SingleAsync(x => x.Id == terms.Id)).AgreementInvitationId);
            afterAmendment = await DatabaseSnapshot();
        };
        observer.Enabled = true;
        var response = route == "options"
            ? await scenario.Owner.Client.GetAsync(scenario.Options())
            : await scenario.Owner.Client.PostAsJsonAsync($"{scenario.Path}/previa", Input(scenario));
        observer.Enabled = false;
        Assert.True(observer.Invoked);
        AssertReadOnlySnapshotAndFreshValidation(observer);
        Assert.NotNull(afterAmendment);
        Assert.Equal(afterAmendment, await DatabaseSnapshot());
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("PREVIA_EXCECAO_DESATUALIZADA", body);
        Assert.DoesNotContain("professionalName", body);
        Assert.DoesNotContain("professionals", body);
        Assert.DoesNotContain("services", body);
        AssertPrivateFinancialBody(body, terms.Id);
        if (route == "options")
        {
            var current = await scenario.Owner.Client.GetFromJsonAsync<JsonElement>(scenario.Options());
            var professional = Assert.Single(current.GetProperty("professionals").EnumerateArray());
            Assert.Equal(amendment.Id, professional.GetProperty("currentInvitationId").GetGuid());
            Assert.Equal(scenario.InvitationId, professional.GetProperty("rootInvitationId").GetGuid());
        }
        else
        {
            var current = await Preview(scenario);
            var agreement = current.GetProperty("agreement");
            Assert.Equal(amendment.Id, agreement.GetProperty("currentInvitationId").GetGuid());
            Assert.Equal(scenario.InvitationId, agreement.GetProperty("rootInvitationId").GetGuid());
            Assert.Equal("14:00", Assert.Single(agreement.GetProperty("periods").EnumerateArray())
                .GetProperty("endsAt").GetString());
            Assert.Equal("Known", current.GetProperty("financialTermsState").GetString());
            Assert.True(current.GetProperty("canPrepareException").GetBoolean());
            AssertPrivateFinancialBody(current.GetRawText(), terms.Id);
        }
        Assert.Equal(afterAmendment, await DatabaseSnapshot());
    }

    private async Task<string> DatabaseSnapshot()
    {
        await using var db = Fixture.CreateContext();
        var tables = db.Model.GetEntityTypes().Select(x => x.GetTableName()!).Distinct().Order().ToArray();
        Assert.Contains("BookingFinancialSnapshots", tables);
        Assert.Contains("FinancialTermsVersions", tables);
        Assert.Contains("FinancialTermsNotices", tables);
        Assert.Contains("ConvitesEmpresa", tables);
        Assert.Contains("PeriodosContratados", tables);
        Assert.Contains("AuditEvents", tables);
        await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync();
        var snapshot = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var table in tables)
        {
            var quoted = table.Replace("\"", "\"\"", StringComparison.Ordinal);
            await using var command = new NpgsqlCommand($"SELECT COALESCE(jsonb_agg(row_data ORDER BY row_data::text), '[]'::jsonb)::text FROM (SELECT to_jsonb(t) AS row_data FROM \"{quoted}\" t) rows", connection);
            snapshot.Add(table, (string)(await command.ExecuteScalarAsync())!);
        }
        return JsonSerializer.Serialize(snapshot);
    }

    private sealed record SqlRead(string Sql, Guid ContextId, IsolationLevel? Isolation);
    private sealed record SnapshotMode(IsolationLevel Isolation, string ReadOnly);

    private static void AssertReadOnlySnapshotAndFreshValidation(SqlObserver observer)
    {
        Assert.NotEmpty(observer.SnapshotModes);
        Assert.All(observer.SnapshotModes, mode =>
        {
            Assert.Equal(IsolationLevel.RepeatableRead, mode.Isolation);
            Assert.Equal("on", mode.ReadOnly);
        });
        var snapshot = observer.Reads.First(x => x.Isolation == IsolationLevel.RepeatableRead);
        var lastSnapshot = observer.Reads.FindLastIndex(x => x.Isolation == IsolationLevel.RepeatableRead);
        var finalReads = observer.Reads.Skip(lastSnapshot + 1).ToArray();
        Assert.NotEmpty(finalReads);
        Assert.All(finalReads, read =>
        {
            Assert.Null(read.Isolation);
            Assert.NotEqual(snapshot.ContextId, read.ContextId);
        });
        Assert.Contains(finalReads, read => read.Sql.Contains("\"AspNetUsers\"", StringComparison.Ordinal) &&
            read.Sql.Contains("\"SecurityStamp\"", StringComparison.Ordinal) && read.Sql.Contains("\"AccessEnabled\"", StringComparison.Ordinal));
        Assert.DoesNotContain(observer.Commands, sql => sql.TrimStart().StartsWith("INSERT", StringComparison.OrdinalIgnoreCase) ||
            sql.TrimStart().StartsWith("UPDATE", StringComparison.OrdinalIgnoreCase) || sql.TrimStart().StartsWith("DELETE", StringComparison.OrdinalIgnoreCase));
    }

    private sealed class ObservedFactory(string connection, SqlObserver observer) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connection).AddInterceptors(observer).Options);
        public Task<AppDbContext> CreateDbContextAsync(CancellationToken ct = default) => Task.FromResult(CreateDbContext());
    }

    private sealed class SqlObserver : DbCommandInterceptor
    {
        private int _invoked;
        private int _finalMembershipReads;
        public bool Enabled { get; set; }
        public bool Invoked => _invoked == 1;
        public string TriggerTable { get; set; } = "FinancialTermsVersions";
        public Func<Task>? AfterRead { get; set; }
        public Guid? FinalMembershipId { get; set; }
        public Func<Task>? BeforeFinalRead { get; set; }
        public Func<Task>? BeforeFinalAgreementReload { get; set; }
        public int? FinalAgreementReloadOrdinal { get; private set; }
        public SqlRead? FinalAgreementReloadRead { get; private set; }
        public List<string> Commands { get; } = [];
        public List<SqlRead> Reads { get; } = [];
        public List<SnapshotMode> SnapshotModes { get; } = [];

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            if (!Enabled) return result;
            Commands.Add(command.CommandText);
            Reads.Add(new(command.CommandText, eventData.Context!.ContextId.InstanceId, command.Transaction?.IsolationLevel));
            if (command.Transaction is not null)
            {
                await using var probe = command.Connection!.CreateCommand();
                probe.Transaction = command.Transaction;
                probe.CommandText = "SELECT current_setting('transaction_read_only')";
                SnapshotModes.Add(new(command.Transaction.IsolationLevel, (string)(await probe.ExecuteScalarAsync(ct))!));
            }
            if (command.Transaction is null && BeforeFinalAgreementReload is not null &&
                command.CommandText.Contains("FROM \"VinculosEmpresa\"", StringComparison.Ordinal) &&
                command.CommandText.Contains("\"AcceptedInvitationId\"", StringComparison.Ordinal) &&
                command.CommandText.Contains("\"AspNetUsers\"", StringComparison.Ordinal) &&
                !command.CommandText.TrimStart().StartsWith("SELECT EXISTS", StringComparison.OrdinalIgnoreCase))
            {
                var ordinal = Interlocked.Increment(ref _finalMembershipReads);
                if (ordinal == 2 && Interlocked.Exchange(ref _invoked, 1) == 0)
                {
                    FinalAgreementReloadOrdinal = ordinal;
                    FinalAgreementReloadRead = new(command.CommandText, eventData.Context!.ContextId.InstanceId,
                        command.Transaction?.IsolationLevel);
                    await BeforeFinalAgreementReload();
                }
            }
            if (command.Transaction is null && FinalMembershipId is Guid membershipId && BeforeFinalRead is not null &&
                command.CommandText.Contains("\"VinculosEmpresa\"", StringComparison.Ordinal) &&
                command.Parameters.Cast<DbParameter>().Any(x => x.Value is Guid id && id == membershipId) &&
                Interlocked.CompareExchange(ref _invoked, 1, 0) == 0)
                await BeforeFinalRead();
            return result;
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
        {
            if (Enabled) Commands.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }

        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command,
            CommandExecutedEventData eventData, DbDataReader result, CancellationToken ct = default)
        {
            if (Enabled && command.Transaction?.IsolationLevel == IsolationLevel.RepeatableRead && AfterRead is not null &&
                command.CommandText.Contains('"' + TriggerTable + '"', StringComparison.Ordinal) && Interlocked.Exchange(ref _invoked, 1) == 0)
                await AfterRead();
            return result;
        }
    }
}

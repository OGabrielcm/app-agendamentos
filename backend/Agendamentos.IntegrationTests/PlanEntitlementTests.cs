using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class PlanEntitlementTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private sealed class MutableClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private TestApi Api(MutableClock clock) => new(Fixture.ConnectionString, services =>
    {
        services.RemoveAll<TimeProvider>();
        services.AddSingleton<TimeProvider>(clock);
    });

    private static async Task<(HttpClient Client, Guid Id, string Email)> User(TestApi api)
    {
        var (user, email, password) = await api.AccountAsync();
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        return (client, user.Id, email);
    }

    private static async Task<EmpresaDto> Company(HttpClient owner) =>
        (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Empresa planos QA" }))
            .Content.ReadFromJsonAsync<EmpresaDto>())!;

    private async Task<SubscriptionPaidCycle> Cycle(Guid? user, Guid? company, DateTime start,
        DateTime end, int? spaceLimit = null)
    {
        var cycle = new SubscriptionPaidCycle
        {
            PersonalOwnerId = user,
            CompanyId = company,
            StartsAtUtc = start,
            EndsAtUtc = end,
            SpaceLimit = spaceLimit,
            Origin = PaidCycleOrigin.SyntheticTest,
            RecordedAtUtc = DateTime.UtcNow,
            EvidenceReference = Guid.NewGuid().ToString("N")
        };
        await using var db = Fixture.CreateContext();
        db.Set<SubscriptionPaidCycle>().Add(cycle);
        await db.SaveChangesAsync();
        return cycle;
    }

    [Fact]
    public async Task PilotAndUnverifiedFlagsGrantNoPaidFinanceAndOwnerBenefitDoesNotLiftQuota()
    {
        var clock = new MutableClock(DateTimeOffset.UtcNow);
        await using var api = Api(clock);
        var (owner, ownerId, _) = await User(api);
        var (outsider, _, _) = await User(api);
        using var ownerClient = owner;
        using var outsiderClient = outsider;
        var company = await Company(owner);
        var path = $"/api/v2/empresas/{company.Id}/direitos";
        await using (var db = Fixture.CreateContext())
        {
            var row = await db.Empresas.SingleAsync(x => x.Id == company.Id);
            row.PilotoAtivo = true;
            await db.SaveChangesAsync();
        }
        var pilot = (await owner.GetFromJsonAsync<PlanEntitlementDto>(path))!;
        Assert.Equal("AdministrativePilot", pilot.State);
        Assert.True(pilot.CanCreateBookings);
        Assert.False(pilot.CanCreateFinancialEntries);
        Assert.False(pilot.CanGeneratePaidFinancialReport);
        Assert.True(pilot.CanReadFinancialHistory);
        Assert.True(pilot.CanExportFinancialData);
        Assert.Equal("Unknown", pilot.DebtState);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync(path)).StatusCode);
        Assert.False((await owner.GetFromJsonAsync<PlanEntitlementDto>("/api/v2/particular/direitos"))!
            .CanCreateFinancialEntries);
        await using (var db = Fixture.CreateContext())
        {
            var row = await db.Empresas.SingleAsync(x => x.Id == company.Id);
            row.PilotoAtivo = false;
            row.AssinaturaAtiva = true;
            await db.SaveChangesAsync();
        }
        var unverified = (await owner.GetFromJsonAsync<PlanEntitlementDto>(path))!;
        Assert.Equal("Unverified", unverified.State);
        Assert.False(unverified.CanCreateBookings);
        Assert.False(unverified.CanCreateFinancialEntries);
        Assert.Contains("LEGACY_SUBSCRIPTION_UNVERIFIED", unverified.PendingReasons);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(
            $"/api/v2/empresas/{company.Id}/agendamentos", new
            {
                customerId = Guid.NewGuid(),
                serviceId = Guid.NewGuid(),
                professionalId = ownerId,
                spaceId = Guid.NewGuid(),
                date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3)),
                startTime = "10:00"
            })).StatusCode);
        await Cycle(null, company.Id, clock.Now.UtcDateTime, clock.Now.UtcDateTime.AddHours(1), 10);
        var paid = (await owner.GetFromJsonAsync<PlanEntitlementDto>(path))!;
        Assert.Equal("Paid", paid.State);
        Assert.Equal("SyntheticTest", paid.PaidCycle!.Origin);
        Assert.Contains("SYNTHETIC_PAYMENT_FACT", paid.PendingReasons);
        Assert.True(paid.CanCreateFinancialEntries);
        Assert.Equal(10, paid.SpaceLimit);
        var personal = (await owner.GetFromJsonAsync<PlanEntitlementDto>("/api/v2/particular/direitos"))!;
        Assert.True(personal.CanCreateFinancialEntries);
        Assert.Equal(company.Id, personal.BenefitFromCompanyId);
        Assert.Equal(30, personal.MonthlyBookingLimit);
        Assert.Null(personal.PaidCycle);
        clock.Now = clock.Now.AddHours(1);
        var expired = (await owner.GetFromJsonAsync<PlanEntitlementDto>(path))!;
        Assert.Equal("Expired", expired.State);
        Assert.False(expired.CanCreateBookings);
        Assert.False(expired.CanCreateInvitations);
        Assert.False(expired.CanCreateFinancialEntries);
        Assert.True(expired.CanReadFinancialHistory);
        Assert.True(expired.CanExportFinancialData);
        Assert.False((await owner.GetFromJsonAsync<EmpresaDto>($"/api/v2/empresas/{company.Id}"))!.OperacaoHabilitada);
        Assert.False((await owner.GetFromJsonAsync<PlanEntitlementDto>("/api/v2/particular/direitos"))!
            .CanCreateFinancialEntries);
        await using var check = Fixture.CreateContext();
        Assert.Single(await check.Set<SubscriptionPaidCycle>().ToListAsync());
        Assert.Equal(ownerId, (await check.Empresas.SingleAsync()).ProprietarioId);
    }

    [Fact]
    public async Task PaidPeriodControlsSingleSeriesAndProposalQuotaThenFreeHistorySurvives()
    {
        var clock = new MutableClock(DateTimeOffset.UtcNow);
        await using var api = Api(clock);
        var (client, actor, _) = await User(api);
        using var ownClient = client;
        var customer = (await (await client.PostAsJsonAsync("/api/v2/particular/clientes", new
        { name = "Cliente planos", email = "cliente@example.test", mobile = "11999999999" }))
            .Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await client.PostAsJsonAsync("/api/v2/particular/servicos", new
        { name = "Consulta", durationMinutes = 30, price = 70m })).Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var month = new DateOnly(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1).AddMonths(2);
        while (DateTime.DaysInMonth(month.Year, month.Month) < 31) month = month.AddMonths(1);
        var path = "/api/v2/particular/agendamentos";
        var input = new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            occurrences = Enumerable.Range(0, 30).Select(day => new { date = month.AddDays(day), startTime = "10:00" }).ToArray()
        };
        var thirty = (await (await client.PostAsJsonAsync($"{path}/serie", input))
            .Content.ReadFromJsonAsync<PersonalSeriesCreatedDto>())!;
        Assert.Equal(30, thirty.Bookings.Count);
        var extra = new { customerId = customer.Id, serviceId = service.Id, date = month.AddDays(30), startTime = "10:00" };
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(path, extra)).StatusCode);
        await Cycle(actor, null, clock.Now.UtcDateTime, clock.Now.UtcDateTime.AddHours(1));
        Assert.Null((await client.GetFromJsonAsync<PlanEntitlementDto>("/api/v2/particular/direitos"))!.MonthlyBookingLimit);
        var series = new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            occurrences = new[] { new { date = month.AddDays(30), startTime = "10:00" } }
        };
        Assert.True((await (await client.PostAsJsonAsync($"{path}/serie/previa", series))
            .Content.ReadFromJsonAsync<PersonalSeriesPreviewDto>())!.CanCreate);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync($"{path}/serie", series)).StatusCode);
        var beforeMonth = month.AddMonths(-1);
        var other = (await (await client.PostAsJsonAsync(path, new
        { customerId = customer.Id, serviceId = service.Id, date = beforeMonth.AddDays(2), startTime = "10:00" }))
            .Content.ReadFromJsonAsync<ContextBookingDto>())!;
        var proposal = new { date = month.AddDays(30), startTime = "11:00" };
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync($"{path}/{other.Id}/propostas", proposal)).StatusCode);
        clock.Now = clock.Now.AddHours(1);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(path,
            new { customerId = customer.Id, serviceId = service.Id, date = month.AddDays(30), startTime = "12:00" })).StatusCode);
        var history = (await client.GetFromJsonAsync<ContextBookingDto[]>($"{path}?from={month:yyyy-MM-dd}&to={month.AddDays(30):yyyy-MM-dd}"))!;
        Assert.Equal(31, history.Length);
        Assert.True((await client.GetFromJsonAsync<PlanEntitlementDto>("/api/v2/particular/direitos"))!.CanExportFinancialData);
    }

    [Fact]
    public async Task CompanyCycleExpiryBlocksNewBookingAndInviteButPreservesCancellationAndDelegation()
    {
        var clock = new MutableClock(DateTimeOffset.UtcNow);
        await using var api = Api(clock);
        var (owner, _, _) = await User(api);
        var (professional, professionalId, email) = await User(api);
        using var ownerClient = owner;
        using var professionalClient = professional;
        var company = await Company(owner);
        await Cycle(null, company.Id, clock.Now.UtcDateTime, clock.Now.UtcDateTime.AddHours(1), 10);
        var space = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos", new { nome = "Sala" }))
            .Content.ReadFromJsonAsync<EspacoDto>())!;
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        var inviteInput = new
        {
            email,
            role = "Profissional",
            periods = new[]
            { new { spaceId = space.Id, dayOfWeek = (int)date.DayOfWeek, startsAt = "08:00", endsAt = "16:00" } }
        };
        var invitation = (await (await owner.PostAsJsonAsync($"/api/v2/convites-empresa/empresa/{company.Id}", inviteInput))
            .Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        (await professional.PostAsync($"/api/v2/convites-empresa/{invitation.Id}/aceitar", null)).EnsureSuccessStatusCode();
        var member = Assert.Single((await owner.GetFromJsonAsync<VinculoDto[]>($"/api/v2/empresas/{company.Id}/vinculos"))!);
        var rightsPath = $"/api/v2/empresas/{company.Id}/direitos";
        Assert.False((await professional.GetFromJsonAsync<PlanEntitlementDto>(rightsPath))!.CanCreateFinancialEntries);
        var permissionPath = $"/api/v2/empresas/{company.Id}/vinculos/{member.Id}/funcoes/FinanceiroDespesasGerir";
        (await owner.PutAsJsonAsync(permissionPath, new { conceder = true })).EnsureSuccessStatusCode();
        Assert.True((await professional.GetFromJsonAsync<PlanEntitlementDto>(rightsPath))!.CanCreateFinancialEntries);
        (await owner.PutAsJsonAsync(permissionPath, new { conceder = false })).EnsureSuccessStatusCode();
        Assert.False((await professional.GetFromJsonAsync<PlanEntitlementDto>(rightsPath))!.CanCreateFinancialEntries);
        var customer = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/clientes", new
        { name = "Cliente", email = "cliente@example.test", mobile = "11999999999" }))
            .Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/servicos", new
        { name = "Consulta", durationMinutes = 30, price = 50m })).Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var bookingsPath = $"/api/v2/empresas/{company.Id}/agendamentos";
        var bookingInput = new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            professionalId,
            spaceId = space.Id,
            date,
            startTime = "10:00"
        };
        var bookingResponse = await owner.PostAsJsonAsync(bookingsPath, bookingInput);
        Assert.Equal(HttpStatusCode.Created, bookingResponse.StatusCode);
        var booking = (await bookingResponse.Content.ReadFromJsonAsync<CompanyBookingDto>())!;
        clock.Now = clock.Now.AddHours(1);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(bookingsPath, bookingInput)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(
            $"/api/v2/convites-empresa/empresa/{company.Id}", inviteInput)).StatusCode);
        var proposalResponse = await owner.PostAsJsonAsync($"{bookingsPath}/{booking.Id}/propostas",
            new { date, startTime = "11:00" });
        Assert.Equal(HttpStatusCode.Created, proposalResponse.StatusCode);
        var link = (await (await owner.PostAsync($"{bookingsPath}/{booking.Id}/link-cliente", null))
            .Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        using var customerBrowser = api.CreateClient();
        (await customerBrowser.PostAsJsonAsync("/api/v2/cliente/atendimento/proposta/aceitar",
            new { link.Token })).EnsureSuccessStatusCode();
        var rescheduled = (await owner.GetFromJsonAsync<CompanyBookingDto>($"{bookingsPath}/{booking.Id}"))!;
        Assert.Equal(booking.Id, rescheduled.Id);
        Assert.Equal(new TimeOnly(11, 0), rescheduled.StartTime);
        Assert.Equal(booking.Price, rescheduled.Price);
        Assert.Equal(booking.DurationMinutes, rescheduled.DurationMinutes);
        Assert.Equal(HttpStatusCode.OK, (await owner.PutAsync($"{bookingsPath}/{booking.Id}/cancelar", null)).StatusCode);
        await using var db = Fixture.CreateContext();
        (await db.VinculosEmpresa.SingleAsync(x => x.Id == member.Id)).Estado = EstadoVinculo.Encerrado;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await professional.GetAsync(rightsPath)).StatusCode);
    }

    [Fact]
    public async Task PostgreSqlRejectsOverlappingPeriodsAndRecordedCyclesCannotBeEdited()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (client, actor, _) = await User(api);
        using var ownClient = client;
        var start = DateTime.UtcNow;
        var cycle = await Cycle(actor, null, start, start.AddDays(7));
        var rejected = await Assert.ThrowsAsync<DbUpdateException>(() => Cycle(actor, null, start.AddDays(1), start.AddDays(8)));
        Assert.Equal(PostgresErrorCodes.ExclusionViolation, Assert.IsType<PostgresException>(rejected.InnerException).SqlState);
        await Cycle(actor, null, start.AddDays(7), start.AddDays(14));
        var company = await Company(client);
        await Cycle(null, company.Id, start, start.AddDays(7), 5);
        var companyRejected = await Assert.ThrowsAsync<DbUpdateException>(() =>
            Cycle(null, company.Id, start.AddDays(1), start.AddDays(8), 10));
        Assert.Equal(PostgresErrorCodes.ExclusionViolation,
            Assert.IsType<PostgresException>(companyRejected.InnerException).SqlState);
        await using var db = Fixture.CreateContext();
        var recorded = await db.Set<SubscriptionPaidCycle>().SingleAsync(x => x.Id == cycle.Id);
        recorded.EndsAtUtc = start.AddDays(6);
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task CapacityReductionBlocksNewOperationsUntilOwnerResolvesSpaces()
    {
        var clock = new MutableClock(DateTimeOffset.UtcNow);
        await using var api = Api(clock);
        var (owner, ownerId, _) = await User(api);
        var (invitee, _, email) = await User(api);
        using var ownerClient = owner;
        using var inviteeClient = invitee;
        var company = await Company(owner);
        var boundary = clock.Now.UtcDateTime.AddHours(1);
        await Cycle(null, company.Id, clock.Now.UtcDateTime, boundary, 10);
        await Cycle(null, company.Id, boundary, boundary.AddDays(7), 5);
        var spaces = new List<EspacoDto>();
        for (var index = 0; index < 6; index++)
            spaces.Add((await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos",
                new { nome = $"Sala {index}" })).Content.ReadFromJsonAsync<EspacoDto>())!);
        clock.Now = new DateTimeOffset(boundary);
        var rightsPath = $"/api/v2/empresas/{company.Id}/direitos";
        var rights = (await owner.GetFromJsonAsync<PlanEntitlementDto>(rightsPath))!;
        Assert.Equal("NeedsSpaceSelection", rights.State);
        Assert.Contains("SPACE_SELECTION_REQUIRED", rights.PendingReasons);
        Assert.False(rights.CanCreateBookings);
        Assert.False(rights.CanCreateInvitations);
        Assert.True(rights.CanReadFinancialHistory);
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        var invitation = new
        {
            email,
            role = "Profissional",
            periods = new[]
            { new { spaceId = spaces[0].Id, dayOfWeek = (int)date.DayOfWeek, startsAt = "08:00", endsAt = "16:00" } }
        };
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(
            $"/api/v2/convites-empresa/empresa/{company.Id}", invitation)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(
            $"/api/v2/empresas/{company.Id}/agendamentos", new
            {
                customerId = Guid.NewGuid(),
                serviceId = Guid.NewGuid(),
                professionalId = ownerId,
                spaceId = spaces[0].Id,
                date,
                startTime = "10:00"
            })).StatusCode);
        (await owner.PutAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos/{spaces[5].Id}",
            new { nome = spaces[5].Nome, ativo = false })).EnsureSuccessStatusCode();
        var resolved = (await owner.GetFromJsonAsync<PlanEntitlementDto>(rightsPath))!;
        Assert.Equal("Paid", resolved.State);
        Assert.True(resolved.CanCreateBookings);
        Assert.DoesNotContain("SPACE_SELECTION_REQUIRED", resolved.PendingReasons);
        Assert.Equal(HttpStatusCode.Created, (await owner.PostAsJsonAsync(
            $"/api/v2/convites-empresa/empresa/{company.Id}", invitation)).StatusCode);
    }

    [Fact]
    public async Task MigrationIsIdempotentAndRefusesRemovingFinancialHistory()
    {
        await using var db = Fixture.CreateContext();
        await db.Database.MigrateAsync();
        var applied = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        await db.Database.MigrateAsync();
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Equal(3, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM information_schema.tables
            WHERE table_schema = 'public' AND table_name IN
              ('SubscriptionPaidCycles', 'FinancialTermsVersions', 'FinancialTermsNotices')
            """).SingleAsync());
        Assert.Equal(2, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM pg_constraint
            WHERE conname IN ('excl_paid_cycle_personal', 'excl_paid_cycle_company')
            """).SingleAsync());
        var baselineConnection = await Fixture.CreateEmptyDatabaseAsync();
        await using var baseline = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(baselineConnection).Options);
        await baseline.GetService<IMigrator>().MigrateAsync("20261005181534_AddPlanRightsAndFinancialTermConditions");
        var baselineApplied = (await baseline.Database.GetAppliedMigrationsAsync()).ToArray();
        var error = await Assert.ThrowsAsync<NotSupportedException>(() =>
            baseline.GetService<IMigrator>().MigrateAsync("20261002143730_AddCustomerDuplicateReviews"));
        Assert.Contains("ciclos pagos e condições aceitas", error.Message);
        Assert.Equal(baselineApplied, (await baseline.Database.GetAppliedMigrationsAsync()).ToArray());
        Assert.Equal(applied, (await db.Database.GetAppliedMigrationsAsync()).ToArray());
    }

    [Fact]
    public async Task OwnerBenefitFollowsCurrentOwnershipWithoutMovingPaidCycleOrLiftingQuota()
    {
        var clock = new MutableClock(DateTimeOffset.UtcNow);
        await using var api = Api(clock);
        var (first, _, _) = await User(api);
        var (second, secondId, _) = await User(api);
        using var firstClient = first;
        using var secondClient = second;
        var company = await Company(first);
        var cycle = await Cycle(null, company.Id, clock.Now.UtcDateTime, clock.Now.UtcDateTime.AddDays(7), 5);
        const string personalPath = "/api/v2/particular/direitos";
        Assert.True((await first.GetFromJsonAsync<PlanEntitlementDto>(personalPath))!.CanCreateFinancialEntries);
        Assert.False((await second.GetFromJsonAsync<PlanEntitlementDto>(personalPath))!.CanCreateFinancialEntries);
        await using (var db = Fixture.CreateContext())
        {
            (await db.Empresas.SingleAsync(x => x.Id == company.Id)).ProprietarioId = secondId;
            await db.SaveChangesAsync();
        }
        var former = (await first.GetFromJsonAsync<PlanEntitlementDto>(personalPath))!;
        var current = (await second.GetFromJsonAsync<PlanEntitlementDto>(personalPath))!;
        Assert.False(former.CanCreateFinancialEntries);
        Assert.Null(former.BenefitFromCompanyId);
        Assert.True(current.CanCreateFinancialEntries);
        Assert.Equal(company.Id, current.BenefitFromCompanyId);
        Assert.Equal(30, former.MonthlyBookingLimit);
        Assert.Equal(30, current.MonthlyBookingLimit);
        Assert.Equal(HttpStatusCode.NotFound, (await first.GetAsync($"/api/v2/empresas/{company.Id}/direitos")).StatusCode);
        Assert.Equal(cycle.Id, (await second.GetFromJsonAsync<PlanEntitlementDto>($"/api/v2/empresas/{company.Id}/direitos"))!
            .PaidCycle!.Id);
    }
}

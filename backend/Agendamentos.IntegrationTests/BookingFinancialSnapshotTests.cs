using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Configuration;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class BookingFinancialSnapshotTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private sealed class MutableTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed record Actor(HttpClient Client, Guid Id, string Email) : IDisposable
    {
        public void Dispose() => Client.Dispose();
    }

    private sealed record CompanyActors(Actor Owner, Actor Professional, Guid CompanyId,
        Guid MembershipId, Guid AgreementId, Guid SpaceId, Guid CustomerId, Guid ServiceId) : IDisposable
    {
        public string BookingsPath => $"/api/v2/empresas/{CompanyId}/agendamentos";
        public string TermsPath => $"/api/v2/empresas/{CompanyId}/vinculos/{MembershipId}/termos-financeiros";
        public void Dispose()
        {
            Owner.Dispose();
            Professional.Dispose();
        }
    }

    private static string SnapshotPath(Guid bookingId) => $"/api/v2/financeiro/atendimentos/{bookingId}/snapshot";

    private static void ConfigureAgendaClock(IServiceCollection services, MutableTimeProvider clock)
    {
        services.AddScoped(provider => new AgendaClock(clock, provider.GetRequiredService<IOptions<AgendaOptions>>()));
        services.AddScoped(provider => new ContextBookingService(provider.GetRequiredService<AppDbContext>(),
            provider.GetRequiredService<AgendaClock>(), provider.GetRequiredService<Agendamentos.Api.Communications.NotificationPlanner>(),
            provider.GetRequiredService<BookingProposalHoldPolicy>(), clock,
            provider.GetRequiredService<BookingFinancialSnapshotService>()));
        services.AddScoped(provider => new CompanyBookingService(provider.GetRequiredService<AppDbContext>(),
            provider.GetRequiredService<CompanyService>(), provider.GetRequiredService<AgendaClock>(),
            provider.GetRequiredService<Agendamentos.Api.Communications.NotificationPlanner>(),
            provider.GetRequiredService<BookingProposalHoldPolicy>(), provider.GetRequiredService<MembershipExitPolicy>(),
            clock, provider.GetRequiredService<BookingFinancialSnapshotService>()));
    }

    private static async Task<Actor> User(TestApi api, bool browser = false)
    {
        var (user, email, password) = await api.AccountAsync();
        var client = api.CreateClient();
        if (browser) client.DefaultRequestHeaders.Add("X-Agenda-Request", "1");
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        return new(client, user.Id, email);
    }

    private async Task<CompanyActors> Setup(TestApi api, DateOnly date)
    {
        var owner = await User(api);
        var professional = await User(api);
        var created = await owner.Client.PostAsJsonAsync("/api/v2/empresas", new { nome = "Captura financeira QA" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var company = (await created.Content.ReadFromJsonAsync<EmpresaDto>())!;
        var space = (await (await owner.Client.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos",
            new { nome = "Sala captura" })).Content.ReadFromJsonAsync<EspacoDto>())!;
        await using (var db = Fixture.CreateContext())
        {
            await db.Empresas.Where(x => x.Id == company.Id).ExecuteUpdateAsync(set => set.SetProperty(x => x.PilotoAtivo, true));
        }
        var agreement = await Join(owner, professional, company.Id, space.Id, date);
        var customer = (await (await owner.Client.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/clientes",
            new { name = "Cliente captura", email = "captura@example.test", mobile = "11977777777" }))
            .Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await owner.Client.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/servicos",
            new { name = "Serviço captura", durationMinutes = 30, price = 70.01m }))
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        await using var evidence = Fixture.CreateContext();
        var membershipId = await evidence.VinculosEmpresa.Where(x => x.EmpresaId == company.Id &&
            x.UsuarioId == professional.Id).Select(x => x.Id).SingleAsync();
        return new(owner, professional, company.Id, membershipId, agreement.Id, space.Id, customer.Id, service.Id);
    }

    private static async Task<CompanyInvitationDto> Join(Actor owner, Actor professional, Guid companyId,
        Guid spaceId, DateOnly date)
    {
        var response = await owner.Client.PostAsJsonAsync($"/api/v2/convites-empresa/empresa/{companyId}", new
        {
            email = professional.Email,
            role = "Profissional",
            periods = new[] { new { spaceId, dayOfWeek = (int)date.DayOfWeek, startsAt = "08:00", endsAt = "16:00" } }
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var invitation = (await response.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        Assert.Equal(HttpStatusCode.OK,
            (await professional.Client.PostAsync($"/api/v2/convites-empresa/{invitation.Id}/aceitar", null)).StatusCode);
        return invitation;
    }

    private static async Task<FinancialTermsDto> Terms(CompanyActors actors, DateOnly date, long rentCents,
        bool accept = true)
    {
        var response = await actors.Owner.Client.PostAsJsonAsync(actors.TermsPath, new
        {
            effectiveFrom = date,
            requiresAbsenceApproval = true,
            monetaryTerms = new
            {
                rentCents,
                rentPeriod = "Monthly",
                commissionPercent = 12.3456m,
                commissionBasis = "Received",
                settlementPeriod = "Fortnightly"
            }
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var terms = (await response.Content.ReadFromJsonAsync<FinancialTermsDto>())!;
        if (accept)
            Assert.Equal(HttpStatusCode.OK,
                (await actors.Professional.Client.PostAsync($"{actors.TermsPath}/{terms.Id}/aceitar", null)).StatusCode);
        return terms;
    }

    private static async Task<CompanyBookingDto> Book(CompanyActors actors, DateOnly date, string startTime)
    {
        var response = await actors.Owner.Client.PostAsJsonAsync(actors.BookingsPath, new
        {
            customerId = actors.CustomerId,
            serviceId = actors.ServiceId,
            professionalId = actors.Professional.Id,
            spaceId = actors.SpaceId,
            date,
            startTime
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CompanyBookingDto>())!;
    }

    private static async Task<BookingFinancialSnapshotDto> Snapshot(HttpClient client, Guid bookingId)
    {
        var response = await client.GetAsync(SnapshotPath(bookingId));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        return (await response.Content.ReadFromJsonAsync<BookingFinancialSnapshotDto>())!;
    }

    [Fact]
    public async Task PersonalSingleAndSeriesCaptureExactCentsAtomicallyAndKeepOutcomesImmutable()
    {
        var clock = new MutableTimeProvider(DateTimeOffset.UtcNow);
        await using var api = new TestApi(Fixture.ConnectionString, services => ConfigureAgendaClock(services, clock));
        using var actor = await User(api);
        using var outsider = await User(api);
        var customer = (await (await actor.Client.PostAsJsonAsync("/api/v2/particular/clientes",
            new { name = "Cliente particular captura", email = "particular-captura@example.test", mobile = "11999999999" }))
            .Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await actor.Client.PostAsJsonAsync("/api/v2/particular/servicos",
            new { name = "Serviço precisão", durationMinutes = 30, price = 9999999999.99m }))
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var date = DateOnly.FromDateTime(clock.Now.UtcDateTime).AddDays(10);
        const string path = "/api/v2/particular/agendamentos";
        var created = await actor.Client.PostAsJsonAsync(path,
            new { customerId = customer.Id, serviceId = service.Id, date, startTime = "10:00" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var single = (await created.Content.ReadFromJsonAsync<ContextBookingDto>())!;
        var captured = await Snapshot(actor.Client, single.Id);
        Assert.Equal("Personal", captured.State);
        Assert.Equal(FinancialMonetaryTerms.MaximumCents, captured.PriceCents);
        Assert.Equal(date, captured.OriginalServiceDate);
        Assert.Null(captured.MonetaryTerms);
        Assert.Null(captured.FinancialTermsVersionId);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.Client.GetAsync(SnapshotPath(single.Id))).StatusCode);
        var conflictedSeries = await actor.Client.PostAsJsonAsync($"{path}/serie", new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            occurrences = new[] { new { date, startTime = "10:00" }, new { date = date.AddDays(7), startTime = "10:00" } }
        });
        Assert.Equal(HttpStatusCode.Conflict, conflictedSeries.StatusCode);
        await using (var unchanged = Fixture.CreateContext())
            Assert.Single(await unchanged.Set<BookingFinancialSnapshot>().ToListAsync());
        var occurrences = new[] { new { date = date.AddDays(7), startTime = "10:00" }, new { date = date.AddDays(14), startTime = "10:00" } };
        var seriesResponse = await actor.Client.PostAsJsonAsync($"{path}/serie",
            new { customerId = customer.Id, serviceId = service.Id, occurrences });
        Assert.Equal(HttpStatusCode.Created, seriesResponse.StatusCode);
        var series = (await seriesResponse.Content.ReadFromJsonAsync<PersonalSeriesCreatedDto>())!;
        foreach (var booking in series.Bookings)
        {
            var snapshot = await Snapshot(actor.Client, booking.Id);
            Assert.Equal("Personal", snapshot.State);
            Assert.Equal(booking.Date, snapshot.OriginalServiceDate);
            Assert.Equal(FinancialMonetaryTerms.MaximumCents, snapshot.PriceCents);
        }
        clock.Now = new DateTimeOffset(date.ToDateTime(new(12, 0), DateTimeKind.Utc));
        Assert.Equal(HttpStatusCode.OK, (await actor.Client.PutAsync($"{path}/{single.Id}/concluir", null)).StatusCode);
        Assert.Equal(captured, await Snapshot(actor.Client, single.Id));
        await using var db = Fixture.CreateContext();
        Assert.Equal(3, await db.Set<BookingFinancialSnapshot>().CountAsync());
        var stored = await db.Set<BookingFinancialSnapshot>().SingleAsync(x => x.BookingId == single.Id);
        stored.PriceCents = 0;
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task CompanyVersionsAreChosenPerServiceDateAndAcceptanceNeverRewritesCaptures()
    {
        var clock = new MutableTimeProvider(DateTimeOffset.UtcNow);
        await using var api = new TestApi(Fixture.ConnectionString, services => ConfigureAgendaClock(services, clock));
        var firstDate = DateOnly.FromDateTime(clock.Now.UtcDateTime).AddDays(35);
        using var actors = await Setup(api, firstDate);
        var unknown = await Book(actors, firstDate.AddDays(-7), "10:00");
        var unknownCapture = await Snapshot(actors.Owner.Client, unknown.Id);
        Assert.Equal("Unknown", unknownCapture.State);
        Assert.Null(unknownCapture.MonetaryTerms);
        Assert.Null(unknownCapture.FinancialTermsVersionId);
        var first = await Terms(actors, firstDate, 150001);
        var known = await Book(actors, firstDate.AddDays(7), "10:00");
        var before = await Snapshot(actors.Owner.Client, known.Id);
        Assert.Equal(first.Id, before.FinancialTermsVersionId);
        Assert.Equal(7001, before.PriceCents);
        var second = await Terms(actors, firstDate.AddDays(7), 0, false);
        var pendingBooking = await Book(actors, firstDate.AddDays(7), "11:00");
        Assert.Equal(first.Id, (await Snapshot(actors.Owner.Client, pendingBooking.Id)).FinancialTermsVersionId);
        Assert.Equal(HttpStatusCode.OK,
            (await actors.Professional.Client.PostAsync($"{actors.TermsPath}/{second.Id}/aceitar", null)).StatusCode);
        var after = await Book(actors, firstDate.AddDays(7), "12:00");
        Assert.Equal(second.Id, (await Snapshot(actors.Owner.Client, after.Id)).FinancialTermsVersionId);
        var seriesResponse = await actors.Owner.Client.PostAsJsonAsync($"{actors.BookingsPath}/serie", new
        {
            customerId = actors.CustomerId,
            serviceId = actors.ServiceId,
            professionalId = actors.Professional.Id,
            spaceId = actors.SpaceId,
            occurrences = new[] { new { date = firstDate, startTime = "13:00" }, new { date = firstDate.AddDays(7), startTime = "13:00" } }
        });
        Assert.Equal(HttpStatusCode.Created, seriesResponse.StatusCode);
        var series = (await seriesResponse.Content.ReadFromJsonAsync<CompanySeriesCreatedDto>())!;
        Assert.Equal(first.Id, (await Snapshot(actors.Owner.Client, series.Bookings[0].Id)).FinancialTermsVersionId);
        var secondCapture = await Snapshot(actors.Owner.Client, series.Bookings[1].Id);
        Assert.Equal(second.Id, secondCapture.FinancialTermsVersionId);
        Assert.Equal(0, secondCapture.MonetaryTerms!.RentCents);
        Assert.Equal("Known", secondCapture.State);
        Assert.Equal(before, await Snapshot(actors.Owner.Client, known.Id));
        Assert.Equal(unknownCapture, await Snapshot(actors.Owner.Client, unknown.Id));
        Assert.Equal(HttpStatusCode.OK,
            (await actors.Owner.Client.PutAsync($"{actors.BookingsPath}/{unknown.Id}/cancelar", null)).StatusCode);
        Assert.Equal(unknownCapture, await Snapshot(actors.Owner.Client, unknown.Id));
        clock.Now = new DateTimeOffset(firstDate.AddDays(7).ToDateTime(new(15, 0), DateTimeKind.Utc));
        Assert.Equal(HttpStatusCode.OK,
            (await actors.Owner.Client.PutAsync($"{actors.BookingsPath}/{known.Id}/concluir", null)).StatusCode);
        Assert.Equal(before, await Snapshot(actors.Professional.Client, known.Id));
        await using var evidence = Fixture.CreateContext();
        Assert.Equal(6, await evidence.Set<BookingFinancialSnapshot>().CountAsync());
        Assert.Equal(2, await evidence.Set<FinancialTermsVersion>().CountAsync(x => x.Status == FinancialTermsStatus.Accepted));
    }

    [Fact]
    public async Task AcceptedTransfersKeepOriginalTermsAndReviewFlagAfterReturningToOriginalProfessionalOnNewRoot()
    {
        var clock = new MutableTimeProvider(DateTimeOffset.UtcNow);
        await using var api = new TestApi(Fixture.ConnectionString, services => services.AddSingleton<TimeProvider>(clock));
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(35);
        using var actors = await Setup(api, date);
        using var destination = await User(api);
        var secondSpace = (await (await actors.Owner.Client.PostAsJsonAsync($"/api/v2/empresas/{actors.CompanyId}/espacos",
            new { nome = "Sala destino" })).Content.ReadFromJsonAsync<EspacoDto>())!;
        await Join(actors.Owner, destination, actors.CompanyId, secondSpace.Id, date);
        var terms = await Terms(actors, date, 9900);
        var booking = await Book(actors, date, "10:00");
        var before = await Snapshot(actors.Owner.Client, booking.Id);
        using var customer = api.CreateClient();
        var link = (await (await actors.Owner.Client.PostAsync($"{actors.BookingsPath}/{booking.Id}/link-cliente", null))
            .Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        var path = $"{actors.BookingsPath}/{booking.Id}/propostas";
        var proposal = await actors.Owner.Client.PostAsJsonAsync(path,
            new { date, startTime = "11:00", professionalId = destination.Id, spaceId = secondSpace.Id });
        Assert.Equal(HttpStatusCode.Created, proposal.StatusCode);
        Assert.Equal(before, await Snapshot(actors.Owner.Client, booking.Id));
        Assert.Equal(HttpStatusCode.OK, (await customer.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/proposta/aceitar", new { link.Token })).StatusCode);
        var transferred = await Snapshot(actors.Professional.Client, booking.Id);
        Assert.True(transferred.AttributionNeedsReview);
        Assert.Equal(terms.Id, transferred.FinancialTermsVersionId);
        Assert.Equal(actors.Professional.Id, transferred.OriginalProfessionalId);
        Assert.Equal(HttpStatusCode.NotFound, (await destination.Client.GetAsync(SnapshotPath(booking.Id))).StatusCode);
        var ownCalendar = (await destination.Client.GetFromJsonAsync<MyContextCalendarDto>(
            $"/api/v2/minha-agenda?from={date:yyyy-MM-dd}&to={date:yyyy-MM-dd}"))!;
        Assert.False(Assert.Single(ownCalendar.Bookings).CanReadFinancialSnapshot);
        await using (var ended = Fixture.CreateContext())
            await ended.VinculosEmpresa.Where(x => x.Id == actors.MembershipId)
                .ExecuteUpdateAsync(set => set.SetProperty(x => x.Estado, EstadoVinculo.Encerrado));
        var rejoined = await Join(actors.Owner, actors.Professional, actors.CompanyId, actors.SpaceId, date);
        Assert.NotEqual(actors.AgreementId, rejoined.Id);
        var returned = await actors.Owner.Client.PostAsJsonAsync(path,
            new { date = date.AddDays(7), startTime = "12:00", professionalId = actors.Professional.Id, spaceId = actors.SpaceId });
        Assert.Equal(HttpStatusCode.Created, returned.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await customer.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/proposta/aceitar", new { link.Token })).StatusCode);
        var returnLink = (await (await actors.Owner.Client.PostAsync($"{actors.BookingsPath}/{booking.Id}/link-cliente", null))
            .Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        Assert.Equal(HttpStatusCode.OK, (await customer.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/proposta/aceitar", new { returnLink.Token })).StatusCode);
        var final = await Snapshot(actors.Owner.Client, booking.Id);
        Assert.True(final.AttributionNeedsReview);
        Assert.Equal(before.OriginalServiceDate, final.OriginalServiceDate);
        Assert.Equal(before.PriceCents, final.PriceCents);
        Assert.Equal(before.MonetaryTerms, final.MonetaryTerms);
        Assert.Equal(terms.Id, final.FinancialTermsVersionId);
        var fresh = await Book(actors, date.AddDays(7), "13:00");
        var freshCapture = await Snapshot(actors.Owner.Client, fresh.Id);
        Assert.Equal("Unknown", freshCapture.State);
        Assert.Equal(rejoined.Id, freshCapture.AgreementInvitationId);
        Assert.Null(freshCapture.MonetaryTerms);
        await using var db = Fixture.CreateContext();
        Assert.Equal(2, await db.BookingChangeProposals.CountAsync(x => x.BookingId == booking.Id && x.Status == BookingProposalStatus.Accepted));
        Assert.Single(await db.BookingChangeProposals.Where(x => x.BookingId == booking.Id && x.Status == BookingProposalStatus.Accepted)
            .Select(x => x.DecidedAtUtc).Distinct().ToListAsync());
        Assert.Equal(2, await db.Set<BookingFinancialSnapshot>().CountAsync());
    }

    [Fact]
    public async Task FinancialGrantIsSpecificAndHistoricalOwnSnapshotSurvivesMembershipAndCycleEnd()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(35);
        using var actors = await Setup(api, date);
        using var attendant = await Attendant(api, actors);
        await Terms(actors, date, 17000);
        var booking = await Book(actors, date, "10:00");
        var broad = (await attendant.Client.GetFromJsonAsync<JsonElement>($"{actors.BookingsPath}/{booking.Id}"));
        Assert.False(broad.GetProperty("canReadFinancialSnapshot").GetBoolean());
        Assert.False(broad.TryGetProperty("monetaryTerms", out _));
        Assert.False(broad.TryGetProperty("rentCents", out _));
        Assert.Equal(HttpStatusCode.NotFound, (await attendant.Client.GetAsync(SnapshotPath(booking.Id))).StatusCode);
        await Grant(actors, attendant, FuncoesEmpresa.FinanceiroRelatoriosExportar, true);
        Assert.Equal(HttpStatusCode.NotFound, (await attendant.Client.GetAsync(SnapshotPath(booking.Id))).StatusCode);
        await Grant(actors, attendant, FuncoesEmpresa.FinanceiroDashboardLer, true);
        Assert.Equal("Known", (await Snapshot(attendant.Client, booking.Id)).State);
        await using (var db = Fixture.CreateContext())
        {
            await db.Empresas.Where(x => x.Id == actors.CompanyId).ExecuteUpdateAsync(set => set.SetProperty(x => x.PilotoAtivo, false));
            await db.VinculosEmpresa.Where(x => x.Id == actors.MembershipId)
                .ExecuteUpdateAsync(set => set.SetProperty(x => x.Estado, EstadoVinculo.Encerrado));
        }
        Assert.Equal("Known", (await Snapshot(actors.Professional.Client, booking.Id)).State);
        Assert.Equal("Known", (await Snapshot(actors.Owner.Client, booking.Id)).State);
        Assert.Equal(HttpStatusCode.NotFound,
            (await actors.Professional.Client.GetAsync($"/api/v2/empresas/{actors.CompanyId}")).StatusCode);
        await Grant(actors, attendant, FuncoesEmpresa.FinanceiroDashboardLer, false);
        Assert.Equal(HttpStatusCode.NotFound, (await attendant.Client.GetAsync(SnapshotPath(booking.Id))).StatusCode);
    }

    private static async Task<Actor> Attendant(TestApi api, CompanyActors actors, bool browser = false)
    {
        var attendant = await User(api, browser);
        var response = await actors.Owner.Client.PostAsJsonAsync($"/api/v2/convites-empresa/empresa/{actors.CompanyId}",
            new { email = attendant.Email, role = "Atendente", periods = Array.Empty<object>() });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var invitation = (await response.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        Assert.Equal(HttpStatusCode.OK,
            (await attendant.Client.PostAsync($"/api/v2/convites-empresa/{invitation.Id}/aceitar", null)).StatusCode);
        return attendant;
    }

    private async Task Grant(CompanyActors actors, Actor member, string permission, bool allow)
    {
        await using var db = Fixture.CreateContext();
        var membershipId = await db.VinculosEmpresa.Where(x => x.EmpresaId == actors.CompanyId && x.UsuarioId == member.Id)
            .Select(x => x.Id).SingleAsync();
        var response = await actors.Owner.Client.PutAsJsonAsync(
            $"/api/v2/empresas/{actors.CompanyId}/vinculos/{membershipId}/funcoes/{permission}", new { conceder = allow });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("grant")]
    [InlineData("credential")]
    [InlineData("membership")]
    [InlineData("stamp")]
    [InlineData("session")]
    public async Task ReadOnlySnapshotRevalidatesCurrentAuthorizationAfterMaterialization(string change)
    {
        var observer = new SnapshotObserver();
        await using var api = new TestApi(Fixture.ConnectionString, services =>
        {
            services.RemoveAll<AppDbContext>();
            services.AddScoped(_ => new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseNpgsql(Fixture.ConnectionString).AddInterceptors(observer).Options));
        });
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(35);
        using var actors = await Setup(api, date);
        using var reader = await Attendant(api, actors, change == "session");
        await Grant(actors, reader, FuncoesEmpresa.FinanceiroDashboardLer, true);
        using var successor = await User(api);
        await Terms(actors, date, 39000);
        var booking = await Book(actors, date, "10:00");
        var client = change == "owner" ? actors.Owner.Client : change == "credential" ? actors.Professional.Client : reader.Client;
        observer.DuringSnapshot = async () =>
        {
            await using var db = Fixture.CreateContext();
            if (change == "owner")
                await db.Empresas.Where(x => x.Id == actors.CompanyId).ExecuteUpdateAsync(set => set.SetProperty(x => x.ProprietarioId, successor.Id));
            else if (change == "credential")
                await db.Users.Where(x => x.Id == actors.Professional.Id).ExecuteUpdateAsync(set => set.SetProperty(x => x.AccessEnabled, false));
            else if (change == "membership")
                await db.VinculosEmpresa.Where(x => x.EmpresaId == actors.CompanyId && x.UsuarioId == reader.Id)
                    .ExecuteUpdateAsync(set => set.SetProperty(x => x.Estado, EstadoVinculo.Encerrado));
            else if (change == "stamp")
                await db.Users.Where(x => x.Id == reader.Id)
                    .ExecuteUpdateAsync(set => set.SetProperty(x => x.SecurityStamp, Guid.NewGuid().ToString("N")));
            else if (change == "session")
                await db.BrowserSessions.Where(x => x.UserId == reader.Id)
                    .ExecuteUpdateAsync(set => set.SetProperty(x => x.RevokedAt, DateTime.UtcNow));
            else
                await db.PermissoesVinculo.Where(x => x.Vinculo.EmpresaId == actors.CompanyId && x.Vinculo.UsuarioId == reader.Id &&
                    x.Funcao == FuncoesEmpresa.FinanceiroDashboardLer).ExecuteUpdateAsync(set => set.SetProperty(x => x.Permitida, false));
        };
        observer.Enabled = true;
        var response = await client.GetAsync(SnapshotPath(booking.Id));
        observer.Enabled = false;
        Assert.True(observer.Invoked);
        Assert.Equal("repeatable read|on", observer.Settings);
        Assert.Equal(change is "credential" or "stamp" or "session" ? HttpStatusCode.Unauthorized : HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain("39000", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task LegacyBookingsHaveNoFabricatedCaptureAndPoisonedValidForeignKeysFailClosed()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(35);
        using var actors = await Setup(api, date);
        await Terms(actors, date, 11000);
        var booking = await Book(actors, date, "10:00");
        await using (var db = Fixture.CreateContext())
            await db.Set<BookingFinancialSnapshot>().Where(x => x.BookingId == booking.Id).ExecuteDeleteAsync();
        var legacy = await Snapshot(actors.Owner.Client, booking.Id);
        Assert.Equal("LegacyUnknown", legacy.State);
        Assert.Null(legacy.PriceCents);
        Assert.Null(legacy.OriginalServiceDate);
        Assert.Null(legacy.MonetaryTerms);
        Assert.Null(legacy.OriginalProfessionalId);
        var newBooking = await Book(actors, date, "11:00");
        await using (var db = Fixture.CreateContext())
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "BookingFinancialSnapshots" SET "FinancialTermsVersionNumber" = NULL WHERE "BookingId" = {newBooking.Id}
                """));
            Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
            Assert.Equal("CK_BookingFinancialSnapshot_Version", error.ConstraintName);
        }
        using var otherProfessional = await User(api);
        var otherSpace = (await (await actors.Owner.Client.PostAsJsonAsync($"/api/v2/empresas/{actors.CompanyId}/espacos",
            new { nome = "Outra origem" })).Content.ReadFromJsonAsync<EspacoDto>())!;
        var otherAgreement = await Join(actors.Owner, otherProfessional, actors.CompanyId, otherSpace.Id, date);
        Guid otherMembership;
        await using (var db = Fixture.CreateContext())
            otherMembership = await db.VinculosEmpresa.Where(x => x.EmpresaId == actors.CompanyId && x.UsuarioId == otherProfessional.Id)
                .Select(x => x.Id).SingleAsync();
        var otherActors = new CompanyActors(actors.Owner, otherProfessional, actors.CompanyId, otherMembership,
            otherAgreement.Id, otherSpace.Id, actors.CustomerId, actors.ServiceId);
        var otherTerms = await Terms(otherActors, date, 22000);
        await using (var db = Fixture.CreateContext())
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "BookingFinancialSnapshots" SET "OriginalProfessionalId" = {otherProfessional.Id},
                    "MembershipId" = {otherMembership}, "AgreementInvitationId" = {otherAgreement.Id},
                    "FinancialTermsVersionId" = {otherTerms.Id}, "RentCents" = 22000 WHERE "BookingId" = {newBooking.Id}
                """);
        }
        Assert.Equal(HttpStatusCode.Conflict, (await otherProfessional.Client.GetAsync(SnapshotPath(newBooking.Id))).StatusCode);
        await using (var db = Fixture.CreateContext())
        {
            var originalTermsId = await db.Set<FinancialTermsVersion>().Where(x => x.MembershipId == actors.MembershipId)
                .Select(x => x.Id).SingleAsync();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "BookingFinancialSnapshots" SET "OriginalProfessionalId" = {actors.Professional.Id},
                    "MembershipId" = {actors.MembershipId}, "AgreementInvitationId" = {actors.AgreementId},
                    "FinancialTermsVersionId" = {originalTermsId}, "RentCents" = 11000, "PriceCents" = 7002 WHERE "BookingId" = {newBooking.Id}
                """);
        }
        Assert.Equal(HttpStatusCode.Conflict, (await actors.Owner.Client.GetAsync(SnapshotPath(newBooking.Id))).StatusCode);
        var otherCompany = (await (await actors.Owner.Client.PostAsJsonAsync("/api/v2/empresas", new { nome = "Contexto distinto" }))
            .Content.ReadFromJsonAsync<EmpresaDto>())!;
        await using (var db = Fixture.CreateContext())
            await db.Set<BookingFinancialSnapshot>().Where(x => x.BookingId == newBooking.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(x => x.PriceCents, 7001).SetProperty(x => x.CompanyId, otherCompany.Id));
        var invalid = await actors.Owner.Client.GetAsync(SnapshotPath(newBooking.Id));
        Assert.Equal(HttpStatusCode.Conflict, invalid.StatusCode);
        Assert.Equal("FINANCIAL_SNAPSHOT_INCONSISTENT", (await invalid.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());
        await using var evidence = Fixture.CreateContext();
        Assert.Equal(1, await evidence.Set<BookingFinancialSnapshot>().CountAsync());
    }

    [Fact]
    public async Task LegacyTransferDuringMaterializationRevokesFormerProfessionalBeforeReturningAnyDto()
    {
        var observer = new SnapshotObserver();
        await using var api = new TestApi(Fixture.ConnectionString, services =>
        {
            services.RemoveAll<AppDbContext>();
            services.AddScoped(_ => new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseNpgsql(Fixture.ConnectionString).AddInterceptors(observer).Options));
        });
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(35);
        using var actors = await Setup(api, date);
        using var destination = await User(api);
        var destinationSpace = (await (await actors.Owner.Client.PostAsJsonAsync($"/api/v2/empresas/{actors.CompanyId}/espacos",
            new { nome = "Sala destino legado" })).Content.ReadFromJsonAsync<EspacoDto>())!;
        await Join(actors.Owner, destination, actors.CompanyId, destinationSpace.Id, date);
        var booking = await Book(actors, date, "10:00");
        await using (var db = Fixture.CreateContext())
            await db.Set<BookingFinancialSnapshot>().Where(x => x.BookingId == booking.Id).ExecuteDeleteAsync();
        var proposalResponse = await actors.Owner.Client.PostAsJsonAsync($"{actors.BookingsPath}/{booking.Id}/propostas",
            new { date, startTime = "11:00", professionalId = destination.Id, spaceId = destinationSpace.Id });
        Assert.Equal(HttpStatusCode.Created, proposalResponse.StatusCode);
        var proposal = (await proposalResponse.Content.ReadFromJsonAsync<BookingChangeProposalDto>())!;
        var link = (await (await actors.Owner.Client.PostAsync($"{actors.BookingsPath}/{booking.Id}/link-cliente", null))
            .Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        using var customer = api.CreateClient();
        observer.DuringSnapshot = async () =>
        {
            var accepted = await customer.PostAsJsonAsync("/api/v2/cliente/atendimento/proposta/aceitar", new { link.Token });
            Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
            Assert.Equal(proposal.Id, (await accepted.Content.ReadFromJsonAsync<BookingChangeProposalDto>())!.Id);
        };
        observer.Enabled = true;
        var response = await actors.Professional.Client.GetAsync(SnapshotPath(booking.Id));
        observer.Enabled = false;
        Assert.True(observer.Invoked);
        Assert.Equal("repeatable read|on", observer.Settings);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<JsonElement>());
        Assert.False(body.TryGetProperty("bookingId", out _));
        Assert.False(body.TryGetProperty("state", out _));
        Assert.Equal("LegacyUnknown", (await Snapshot(destination.Client, booking.Id)).State);
        Assert.Equal("LegacyUnknown", (await Snapshot(actors.Owner.Client, booking.Id)).State);
        await using var evidence = Fixture.CreateContext();
        Assert.Equal(destination.Id, await evidence.ContextBookings.Where(x => x.Id == booking.Id)
            .Select(x => x.ProfessionalId).SingleAsync());
        Assert.True(await evidence.BookingChangeProposals.AnyAsync(x => x.Id == proposal.Id && x.Status == BookingProposalStatus.Accepted));
        Assert.Empty(await evidence.Set<BookingFinancialSnapshot>().ToListAsync());
    }

    [Fact]
    public async Task SnapshotMigrationIsAdditiveAndCannotDropFinancialHistory()
    {
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("20261005220758_AddMonetaryTermsAndBookingFinancialSnapshots");
        Assert.False(db.Database.HasPendingModelChanges());
        var error = await Assert.ThrowsAsync<NotSupportedException>(() => db.GetService<IMigrator>()
            .MigrateAsync("20261005181534_AddPlanRightsAndFinancialTermConditions"));
        Assert.Contains("capturas financeiras", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("""
            SELECT count(*)::int AS "Value" FROM information_schema.tables
            WHERE table_schema = 'public' AND table_name = 'BookingFinancialSnapshots'
            """).SingleAsync());
    }

    private sealed class SnapshotObserver : DbCommandInterceptor
    {
        private int _invoked;
        public bool Enabled { get; set; }
        public bool Invoked => _invoked == 1;
        public string? Settings { get; private set; }
        public Func<Task>? DuringSnapshot { get; set; }

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            if (!Enabled || !command.CommandText.Contains("\"BookingFinancialSnapshots\"", StringComparison.Ordinal)) return result;
            await using var check = command.Connection!.CreateCommand();
            check.Transaction = command.Transaction;
            check.CommandText = "SELECT current_setting('transaction_isolation') || '|' || current_setting('transaction_read_only')";
            Settings = (string)(await check.ExecuteScalarAsync(ct))!;
            return result;
        }

        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command,
            CommandExecutedEventData eventData, DbDataReader result, CancellationToken ct = default)
        {
            if (Enabled && DuringSnapshot is not null && command.CommandText.Contains("\"BookingFinancialSnapshots\"", StringComparison.Ordinal) &&
                Interlocked.Exchange(ref _invoked, 1) == 0) await DuringSnapshot();
            return result;
        }
    }
}

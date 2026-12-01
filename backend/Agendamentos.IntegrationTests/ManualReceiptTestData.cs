using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Configuration;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Agendamentos.IntegrationTests;

internal sealed class ManualReceiptTestData(PostgresFixture fixture)
{
    internal sealed class MutableClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    internal sealed record Actor(HttpClient Client, Guid Id, string Email, Guid? SessionId, DateTime TokenExpiresAtUtc) : IDisposable
    {
        public void Dispose() => Client.Dispose();
    }

    internal sealed record Scope(Actor Owner, Actor Professional, Guid? CompanyId, Guid? MembershipId,
        Guid? AgreementId, Guid? SpaceId, Guid CustomerId, Guid ServiceId, DateOnly Date) : IDisposable
    {
        public string BookingsPath => CompanyId is Guid company
            ? $"/api/v2/empresas/{company}/agendamentos" : "/api/v2/particular/agendamentos";
        public string TermsPath => $"/api/v2/empresas/{CompanyId}/vinculos/{MembershipId}/termos-financeiros";
        public void Dispose()
        {
            Owner.Dispose();
            if (Owner.Id != Professional.Id) Professional.Dispose();
        }
    }

    public MutableClock Clock { get; } = new(DateTimeOffset.UtcNow);
    public MutableClock AgendaTime { get; } = new(DateTimeOffset.UtcNow);
    public DateOnly Date => DateOnly.FromDateTime(Clock.Now.UtcDateTime).AddDays(7);
    public DateTime SoonStart()
    {
        var target = Clock.Now.UtcDateTime.AddMinutes(20);
        var start = new DateTime(target.Year, target.Month, target.Day, target.Hour, target.Minute, 0, DateTimeKind.Utc);
        return start.AddMinutes(30).Date == start.Date ? start : start.Date.AddDays(1);
    }
    public static string ReceiptPath(Guid booking) => $"/api/v2/financeiro/atendimentos/{booking}/recebimento";
    public static string CommandPath(Guid command) => $"/api/v2/financeiro/recebimentos/comandos/{command}";
    public static string ListPath(Guid? company = null) => company is Guid id
        ? $"/api/v2/financeiro/recebimentos/atendimentos?context=Company&companyId={id}"
        : "/api/v2/financeiro/recebimentos/atendimentos?context=Personal";

    public TestApi Api(params IInterceptor[] observers) => Api(null, observers);

    public TestApi Api(Action<IServiceCollection>? configure, params IInterceptor[] observers) =>
        new(fixture.ConnectionString, services =>
    {
        services.RemoveAll<TimeProvider>();
        services.AddSingleton<TimeProvider>(Clock);
        services.AddScoped(provider => new AgendaClock(AgendaTime, provider.GetRequiredService<IOptions<AgendaOptions>>()));
        services.AddScoped(provider => new ContextBookingService(provider.GetRequiredService<AppDbContext>(),
            provider.GetRequiredService<AgendaClock>(), provider.GetRequiredService<Agendamentos.Api.Communications.NotificationPlanner>(),
            provider.GetRequiredService<BookingProposalHoldPolicy>(), AgendaTime,
            provider.GetRequiredService<BookingFinancialSnapshotService>()));
        services.AddScoped(provider => new CompanyBookingService(provider.GetRequiredService<AppDbContext>(),
            provider.GetRequiredService<CompanyService>(), provider.GetRequiredService<AgendaClock>(),
            provider.GetRequiredService<Agendamentos.Api.Communications.NotificationPlanner>(),
            provider.GetRequiredService<BookingProposalHoldPolicy>(), provider.GetRequiredService<MembershipExitPolicy>(),
            AgendaTime, provider.GetRequiredService<BookingFinancialSnapshotService>()));
        if (observers.Length > 0)
        {
            services.RemoveAll<IDbContextFactory<AppDbContext>>();
            services.AddSingleton<IDbContextFactory<AppDbContext>>(new ObservedFactory(fixture.ConnectionString, observers));
            services.RemoveAll<AppDbContext>();
            services.AddScoped(provider => provider.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext());
        }
        configure?.Invoke(services);
    });

    public static async Task<Actor> User(TestApi api, bool browser = false)
    {
        var (user, email, password) = await api.AccountAsync();
        var client = api.CreateClient();
        if (browser) client.DefaultRequestHeaders.Add("X-Agenda-Request", "1");
        var token = await api.LoginAsync(client, email, password);
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        var session = jwt.Claims.SingleOrDefault(x => x.Type == "sid")?.Value;
        return new(client, user.Id, email, session is null ? null : Guid.Parse(session), jwt.ValidTo);
    }

    public async Task<Scope> Personal(TestApi api, decimal price = 70.01m, bool browser = false)
    {
        var actor = await User(api, browser);
        var customer = await Customer(actor, null);
        var service = await Service(actor, null, price);
        return new(actor, actor, null, null, null, null, customer, service, Date);
    }

    public async Task<Scope> Company(TestApi api, bool known = false, decimal price = 70.01m, bool browser = false)
    {
        var owner = await User(api, browser);
        var professional = await User(api, browser);
        var response = await owner.Client.PostAsJsonAsync("/api/v2/empresas", new { nome = "Recebimentos QA" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var company = (await response.Content.ReadFromJsonAsync<EmpresaDto>())!.Id;
        await using (var db = fixture.CreateContext())
            await db.Empresas.Where(x => x.Id == company).ExecuteUpdateAsync(s => s.SetProperty(x => x.PilotoAtivo, true));
        var spaceResponse = await owner.Client.PostAsJsonAsync($"/api/v2/empresas/{company}/espacos", new { nome = "Sala recebimentos" });
        Assert.Equal(HttpStatusCode.Created, spaceResponse.StatusCode);
        var space = (await spaceResponse.Content.ReadFromJsonAsync<EspacoDto>())!.Id;
        var agreement = await Join(owner, professional, company, space, Date);
        Guid membership;
        await using (var db = fixture.CreateContext())
            membership = await db.VinculosEmpresa.Where(x => x.EmpresaId == company && x.UsuarioId == professional.Id)
                .Select(x => x.Id).SingleAsync();
        var result = new Scope(owner, professional, company, membership, agreement, space,
            await Customer(owner, company), await Service(owner, company, price), Date);
        if (known) await Terms(result);
        return result;
    }

    public static async Task<Guid> Join(Actor owner, Actor professional, Guid company, Guid space, DateOnly date)
    {
        var response = await owner.Client.PostAsJsonAsync($"/api/v2/convites-empresa/empresa/{company}", new
        {
            email = professional.Email,
            role = "Profissional",
            periods = new[] { new { spaceId = space, dayOfWeek = (int)date.DayOfWeek, startsAt = "08:00", endsAt = "18:00" } }
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var agreement = (await response.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        Assert.Equal(HttpStatusCode.OK, (await professional.Client.PostAsync($"/api/v2/convites-empresa/{agreement.Id}/aceitar", null)).StatusCode);
        return agreement.Id;
    }

    public async Task<Actor> Attendant(TestApi api, Scope scope, bool browser = false)
    {
        var actor = await User(api, browser);
        var response = await scope.Owner.Client.PostAsJsonAsync($"/api/v2/convites-empresa/empresa/{scope.CompanyId}",
            new { email = actor.Email, role = "Atendente", periods = Array.Empty<object>() });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var invitation = (await response.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        Assert.Equal(HttpStatusCode.OK, (await actor.Client.PostAsync($"/api/v2/convites-empresa/{invitation.Id}/aceitar", null)).StatusCode);
        foreach (var permission in new[] { FuncoesEmpresa.AgendaGerir, FuncoesEmpresa.AgendaCompletaLer, FuncoesEmpresa.FinanceiroDashboardLer,
            FuncoesEmpresa.FinanceiroDespesasGerir, FuncoesEmpresa.FinanceiroRelatoriosExportar })
            await Grant(scope, actor, permission, false);
        return actor;
    }

    public async Task Grant(Scope scope, Actor actor, string permission, bool allow)
    {
        await using var db = fixture.CreateContext();
        var membership = await db.VinculosEmpresa.Where(x => x.EmpresaId == scope.CompanyId && x.UsuarioId == actor.Id)
            .Select(x => x.Id).SingleAsync();
        Assert.Equal(HttpStatusCode.OK, (await scope.Owner.Client.PutAsJsonAsync(
            $"/api/v2/empresas/{scope.CompanyId}/vinculos/{membership}/funcoes/{permission}", new { conceder = allow })).StatusCode);
    }

    public async Task<SubscriptionPaidCycle> Paid(Guid? user, Guid? company, DateTime? end = null,
        PaidCycleOrigin origin = PaidCycleOrigin.SyntheticTest, DateTime? start = null)
    {
        var cycle = new SubscriptionPaidCycle
        {
            PersonalOwnerId = user,
            CompanyId = company,
            StartsAtUtc = start ?? Clock.Now.UtcDateTime.AddHours(-1),
            EndsAtUtc = end ?? Clock.Now.UtcDateTime.AddDays(1),
            SpaceLimit = company is null ? null : 10,
            Origin = origin,
            RecordedAtUtc = Clock.Now.UtcDateTime,
            EvidenceReference = Guid.NewGuid().ToString("N")
        };
        await using var db = fixture.CreateContext();
        db.Set<SubscriptionPaidCycle>().Add(cycle);
        await db.SaveChangesAsync();
        return cycle;
    }

    public async Task<Guid> Book(Scope scope, string time = "10:00", bool conclude = true)
    {
        AgendaTime.Now = Clock.Now;
        object input = scope.CompanyId is null
            ? new { customerId = scope.CustomerId, serviceId = scope.ServiceId, date = scope.Date, startTime = time }
            : new
            {
                customerId = scope.CustomerId,
                serviceId = scope.ServiceId,
                professionalId = scope.Professional.Id,
                spaceId = scope.SpaceId,
                date = scope.Date,
                startTime = time
            };
        var response = await scope.Owner.Client.PostAsJsonAsync(scope.BookingsPath, input);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var booking = (await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("id").GetGuid();
        if (conclude) await Outcome(scope, booking, "concluir");
        return booking;
    }

    public async Task Outcome(Scope scope, Guid booking, string outcome)
    {
        AgendaTime.Now = new DateTimeOffset(scope.Date.ToDateTime(new TimeOnly(19, 0), DateTimeKind.Utc));
        Assert.Equal(HttpStatusCode.OK, (await scope.Owner.Client.PutAsync($"{scope.BookingsPath}/{booking}/{outcome}", null)).StatusCode);
        AgendaTime.Now = Clock.Now;
    }

    public static async Task<ManualBookingReceiptPreviewDto> Preview(Actor actor, Guid booking)
    {
        var response = await actor.Client.GetAsync(ReceiptPath(booking));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        return (await response.Content.ReadFromJsonAsync<ManualBookingReceiptPreviewDto>())!;
    }

    public static ConfirmManualBookingReceiptInput Input(ManualBookingReceiptPreviewDto preview, Actor actor,
        string kind, Guid? command = null) => new(command ?? Guid.NewGuid(), kind, actor.Id, preview.PriceCents,
            preview.CustomerId, preview.CustomerName, preview.ServiceId, preview.ServiceName);

    public static async Task<ManualBookingReceiptDto> Confirm(Actor actor, Guid booking, ConfirmManualBookingReceiptInput input)
    {
        var response = await actor.Client.PostAsJsonAsync(ReceiptPath(booking), input);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        return (await response.Content.ReadFromJsonAsync<ManualBookingReceiptDto>())!;
    }

    private static async Task<Guid> Customer(Actor actor, Guid? company)
    {
        var path = company is Guid id ? $"/api/v2/empresas/{id}/clientes" : "/api/v2/particular/clientes";
        var response = await actor.Client.PostAsJsonAsync(path,
            new { name = "Cliente recebido", email = "receipt-private@example.test", mobile = "11912345678" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ContextCustomerDto>())!.Id;
    }

    private static async Task<Guid> Service(Actor actor, Guid? company, decimal price)
    {
        var path = company is Guid id ? $"/api/v2/empresas/{id}/servicos" : "/api/v2/particular/servicos";
        var response = await actor.Client.PostAsJsonAsync(path, new { name = "Serviço recebido", durationMinutes = 30, price });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ContextServiceDto>())!.Id;
    }

    private static async Task Terms(Scope scope)
    {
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
        var terms = (await response.Content.ReadFromJsonAsync<FinancialTermsDto>())!;
        Assert.Equal(HttpStatusCode.OK, (await scope.Professional.Client.PostAsync($"{scope.TermsPath}/{terms.Id}/aceitar", null)).StatusCode);
    }

    private sealed class ObservedFactory(string connection, IInterceptor[] observers) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connection).AddInterceptors(observers).Options);
        public Task<AppDbContext> CreateDbContextAsync(CancellationToken ct = default) => Task.FromResult(CreateDbContext());
    }
}

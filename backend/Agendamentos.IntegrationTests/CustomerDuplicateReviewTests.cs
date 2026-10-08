using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Agendamentos.IntegrationTests;

public sealed class CustomerDuplicateReviewTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private const string Customers = "/api/v2/particular/clientes";
    private const string Reviews = Customers + "/revisoes";
    private TestApi Api(IInterceptor? interceptor = null) => new(Fixture.ConnectionString, services =>
    {
        if (interceptor is null) return;
        services.RemoveAll<IDbContextFactory<AppDbContext>>();
        services.AddSingleton<IDbContextFactory<AppDbContext>>(new PooledDbContextFactory<AppDbContext>(
            new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Fixture.ConnectionString)
                .AddInterceptors(interceptor).Options));
    });

    private static async Task<(HttpClient Client, Guid Id)> Account(TestApi api)
    {
        var (user, email, password) = await api.AccountAsync();
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        return (client, user.Id);
    }

    private static async Task<ContextCustomerDto> Create(HttpClient client, string name, string endpoint = Customers,
        string email = "semelhante@example.test", string mobile = "11900000000") =>
        (await (await client.PostAsJsonAsync(endpoint, new { name, email, mobile })).EnsureSuccessStatusCode()
            .Content.ReadFromJsonAsync<ContextCustomerDto>())!;

    private static async Task<CustomerDuplicateReviewPage> List(HttpClient client, string endpoint = Reviews,
        string status = "Pending") => (await client.GetFromJsonAsync<CustomerDuplicateReviewPage>($"{endpoint}?status={status}"))!;

    private static Task<HttpResponseMessage> Different(HttpClient client, CustomerDuplicateReviewItem item,
        string endpoint = Reviews) => client.PostAsJsonAsync($"{endpoint}/{item.Id}/pessoas-diferentes",
            new ConfirmDifferentCustomersInput(item.ReviewFingerprint));

    private async Task<EmpresaDto> Company(HttpClient owner)
    {
        var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Empresa revisão sintética" }))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<EmpresaDto>())!;
        await using var db = Fixture.CreateContext();
        await db.Empresas.Where(x => x.Id == company.Id).ExecuteUpdateAsync(x => x.SetProperty(c => c.PilotoAtivo, true));
        return company;
    }

    [Fact]
    public async Task DetectionIsCanonicalDurableAndDoesNotBlockUrgentCustomerCreation()
    {
        await using var api = Api();
        var (owner, actor) = await Account(api);
        using var account = owner;
        var first = await Create(owner, "Primeiro cadastro", email: "SEMELHANTE@example.test");
        var second = await Create(owner, "Segundo cadastro");
        var item = Assert.Single((await List(owner)).Items);
        Assert.Equal("Pending", item.Status);
        Assert.True(item.EmailMatches);
        Assert.True(item.MobileMatches);
        Assert.True(new HashSet<Guid> { first.Id, second.Id }.SetEquals(new[] { item.FirstCustomer.Id, item.SecondCustomer.Id }));
        Assert.True(string.CompareOrdinal(item.FirstCustomer.Id.ToString("N"), item.SecondCustomer.Id.ToString("N")) < 0);
        (await owner.PutAsJsonAsync($"{Customers}/{second.Id}", new
        {
            second.Name,
            second.Email,
            second.Mobile,
            active = true
        })).EnsureSuccessStatusCode();
        await using var db = Fixture.CreateContext();
        var persisted = Assert.Single(await db.Set<CustomerDuplicateReview>().ToListAsync());
        Assert.Equal(actor, persisted.InitialDetectedById);
        Assert.Equal(actor, persisted.PersonalOwnerId);
        Assert.Null(persisted.CompanyId);
        Assert.Equal(2, await db.ContextCustomers.CountAsync());
        Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.Action == "ClienteSemelhante.Detectado"));
        Assert.Equal(item.ReviewFingerprint, Assert.Single((await List(owner)).Items).ReviewFingerprint);
    }

    [Theory]
    [InlineData("ALVO@example.test", "22000000000", true, false)]
    [InlineData("outro@example.test", " 11900000000 ", false, true)]
    [InlineData("outro@example.test", "(11) 90000-0000", false, false)]
    public async Task DetectionUsesEmailNormalizationAndExactTrimmedPhoneOnly(string email, string mobile,
        bool emailMatches, bool mobileMatches)
    {
        await using var api = Api();
        var (owner, _) = await Account(api);
        using var account = owner;
        await Create(owner, "Nome idêntico", email: "alvo@example.test");
        await Create(owner, "Nome idêntico", email: email, mobile: mobile);
        var page = await List(owner);
        if (!emailMatches && !mobileMatches) Assert.Empty(page.Items);
        else
        {
            var item = Assert.Single(page.Items);
            Assert.Equal(emailMatches, item.EmailMatches);
            Assert.Equal(mobileMatches, item.MobileMatches);
        }
    }

    [Fact]
    public async Task InactiveCustomerMatchesAndContactCorrectionKeepsPendingReviewButInvalidatesOldFingerprint()
    {
        await using var api = Api();
        var (owner, _) = await Account(api);
        using var account = owner;
        var first = await Create(owner, "Cadastro inativo");
        (await owner.PutAsJsonAsync($"{Customers}/{first.Id}", new
        {
            first.Name,
            first.Email,
            first.Mobile,
            active = false
        })).EnsureSuccessStatusCode();
        var second = await Create(owner, "Cadastro urgente");
        var old = Assert.Single((await List(owner)).Items);
        Assert.Contains(new[] { old.FirstCustomer, old.SecondCustomer }, x => !x.Active);
        (await owner.PutAsJsonAsync($"{Customers}/{second.Id}", new
        {
            name = "Contato corrigido",
            email = "corrigido@example.test",
            mobile = "33000000000",
            active = true
        })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await Different(owner, old)).StatusCode);
        var current = Assert.Single((await List(owner)).Items);
        Assert.Equal(old.Id, current.Id);
        Assert.Equal("Pending", current.Status);
        Assert.NotEqual(old.ReviewFingerprint, current.ReviewFingerprint);
        (await Different(owner, current)).EnsureSuccessStatusCode();
        await using var db = Fixture.CreateContext();
        Assert.Equal(2, await db.ContextCustomers.CountAsync());
        Assert.Equal(CustomerDuplicateReviewStatus.Different, await db.Set<CustomerDuplicateReview>()
            .Select(x => x.Status).SingleAsync());
    }

    [Fact]
    public async Task ExplicitDifferentDecisionIsHistoricalAndNewMatchingContactDoesNotReopenIt()
    {
        await using var api = Api();
        var (owner, actor) = await Account(api);
        using var account = owner;
        await Create(owner, "Primeiro");
        var second = await Create(owner, "Segundo");
        var item = Assert.Single((await List(owner)).Items);
        var response = await Different(owner, item);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var decided = (await response.Content.ReadFromJsonAsync<CustomerDuplicateReviewItem>())!;
        Assert.Equal("Different", decided.Status);
        Assert.NotNull(decided.DecidedAtUtc);
        Assert.Equal(HttpStatusCode.Conflict, (await Different(owner, item)).StatusCode);
        (await owner.PutAsJsonAsync($"{Customers}/{second.Id}", new
        {
            second.Name,
            second.Email,
            second.Mobile,
            active = true
        })).EnsureSuccessStatusCode();
        Assert.Empty((await List(owner)).Items);
        var history = Assert.Single((await List(owner, status: "Different")).Items);
        Assert.Equal(item.Id, history.Id);
        Assert.Equal(decided.ReviewFingerprint, history.ReviewFingerprint);
        await using var db = Fixture.CreateContext();
        Assert.Equal(actor, await db.Set<CustomerDuplicateReview>().Select(x => x.DecidedById).SingleAsync());
        Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.Action == "ClienteSemelhante.PessoasDiferentes"));
        Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.Action == "ClienteSemelhante.Detectado"));
    }

    [Fact]
    public async Task ReviewsDoNotCrossPersonalOwnersOrCompanies()
    {
        await using var api = Api();
        var (owner, _) = await Account(api);
        var (other, _) = await Account(api);
        using var account = owner;
        using var outsider = other;
        await Create(owner, "Particular A");
        await Create(other, "Particular B");
        Assert.Empty((await List(owner)).Items);
        Assert.Empty((await List(other)).Items);
        await Create(owner, "Particular A semelhante");
        var own = Assert.Single((await List(owner)).Items);
        Assert.Equal(HttpStatusCode.NotFound, (await Different(other, own)).StatusCode);
        var firstCompany = await Company(owner);
        var secondCompany = await Company(owner);
        var firstBase = $"/api/v2/empresas/{firstCompany.Id}/clientes";
        var secondBase = $"/api/v2/empresas/{secondCompany.Id}/clientes";
        await Create(owner, "Empresa A", firstBase);
        await Create(owner, "Empresa B", secondBase);
        Assert.Empty((await List(owner, firstBase + "/revisoes")).Items);
        Assert.Empty((await List(owner, secondBase + "/revisoes")).Items);
        await Create(owner, "Empresa A semelhante", firstBase);
        var business = Assert.Single((await List(owner, firstBase + "/revisoes")).Items);
        Assert.Equal(HttpStatusCode.NotFound, (await Different(owner, business, secondBase + "/revisoes")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Different(owner, own, firstBase + "/revisoes")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(firstBase + "/revisoes")).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.Equal(2, await db.Set<CustomerDuplicateReview>().CountAsync());
    }

    [Fact]
    public async Task ProfessionalCanGenerateInternalReviewWithoutSeeingHiddenCustomerAndPermissionIsRechecked()
    {
        await using var api = Api();
        var (owner, _) = await Account(api);
        var (professional, professionalId) = await Account(api);
        using var account = owner;
        using var professionalAccount = professional;
        var company = await Company(owner);
        Assert.True(company.PodeGerirClientes);
        var membership = new VinculoEmpresa
        {
            EmpresaId = company.Id,
            UsuarioId = professionalId,
            Papel = PapelVinculo.Profissional,
            Estado = EstadoVinculo.Ativo
        };
        await using (var setup = Fixture.CreateContext())
        {
            setup.VinculosEmpresa.Add(membership);
            await setup.SaveChangesAsync();
        }
        Assert.False((await professional.GetFromJsonAsync<EmpresaDto>($"/api/v2/empresas/{company.Id}"))!.PodeGerirClientes);
        var customers = $"/api/v2/empresas/{company.Id}/clientes";
        var reviews = customers + "/revisoes";
        var hidden = await Create(owner, "Cadastro oculto do proprietário", customers);
        var response = await professional.PostAsJsonAsync(customers,
            new { name = "Cliente próprio novo", email = "semelhante@example.test", mobile = "11900000000" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var payload = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(hidden.Name, payload);
        Assert.DoesNotContain(hidden.Id.ToString(), payload);
        using (var json = JsonDocument.Parse(payload))
            Assert.Equal(new[] { "active", "email", "id", "mobile", "name" },
                json.RootElement.EnumerateObject().Select(x => x.Name).Order().ToArray());
        Assert.Equal(HttpStatusCode.NotFound, (await professional.GetAsync(reviews)).StatusCode);
        var item = Assert.Single((await List(owner, reviews)).Items);
        Assert.Equal(HttpStatusCode.NotFound, (await Different(professional, item, reviews)).StatusCode);
        var permission = $"/api/v2/empresas/{company.Id}/vinculos/{membership.Id}/funcoes/{FuncoesEmpresa.ClientesGerir}";
        (await owner.PutAsJsonAsync(permission, new { conceder = true })).EnsureSuccessStatusCode();
        Assert.True((await professional.GetFromJsonAsync<EmpresaDto>($"/api/v2/empresas/{company.Id}"))!.PodeGerirClientes);
        var delegated = Assert.Single((await List(professional, reviews)).Items);
        (await owner.PutAsJsonAsync(permission, new { conceder = false })).EnsureSuccessStatusCode();
        Assert.False((await professional.GetFromJsonAsync<EmpresaDto>($"/api/v2/empresas/{company.Id}"))!.PodeGerirClientes);
        Assert.Equal(HttpStatusCode.NotFound, (await professional.GetAsync(reviews)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Different(professional, delegated, reviews)).StatusCode);
        Assert.Equal("Pending", Assert.Single((await List(owner, reviews)).Items).Status);
    }

    [Fact]
    public async Task ChoosingDifferentPreservesBookingsProposalsLinksAndCustomerAssociations()
    {
        await using var api = Api();
        var (owner, _) = await Account(api);
        using var account = owner;
        var first = await Create(owner, "Cadastro com atendimento");
        await Create(owner, "Cadastro a revisar");
        var item = Assert.Single((await List(owner)).Items);
        var service = (await (await owner.PostAsJsonAsync("/api/v2/particular/servicos",
            new { name = "Consulta sintética", durationMinutes = 30, price = 55m })).EnsureSuccessStatusCode()
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10));
        var booking = (await (await owner.PostAsJsonAsync("/api/v2/particular/agendamentos",
            new { customerId = first.Id, serviceId = service.Id, date, startTime = "10:00" }))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<ContextBookingDto>())!;
        (await owner.PostAsJsonAsync($"/api/v2/particular/agendamentos/{booking.Id}/propostas",
            new { date, startTime = "12:00" })).EnsureSuccessStatusCode();
        (await owner.PostAsync($"/api/v2/particular/agendamentos/{booking.Id}/link-cliente", null)).EnsureSuccessStatusCode();
        var before = await Associations();
        (await Different(owner, item)).EnsureSuccessStatusCode();
        var after = await Associations();
        Assert.True(before.AsSpan().SequenceEqual(after));
        await using var db = Fixture.CreateContext();
        Assert.Equal(2, await db.ContextCustomers.CountAsync());
        Assert.Equal(1, await db.Set<CustomerDuplicateReview>().CountAsync());
    }

    private async Task<byte[]> Associations()
    {
        await using var db = Fixture.CreateContext();
        var bookings = await db.ContextBookings.OrderBy(x => x.Id).Select(x => new
        {
            x.Id,
            x.CustomerId,
            x.ServiceId,
            x.Price,
            x.DurationMinutes,
            x.StartsAtUtc,
            x.EndsAtUtc,
            x.Status,
            x.SeriesId,
            x.SeriesIndex,
            x.CustomerLinkHash
        }).ToListAsync();
        var proposals = await db.BookingChangeProposals.OrderBy(x => x.Id).Select(x => new
        {
            x.Id,
            x.BookingId,
            x.CustomerId,
            x.ProfessionalId,
            x.SpaceId,
            x.StartsAtUtc,
            x.EndsAtUtc,
            x.Status
        }).ToListAsync();
        return JsonSerializer.SerializeToUtf8Bytes(new { bookings, proposals });
    }

    [Fact]
    public async Task PaginationUsesStableKeysetAndRejectsOtherActorContextOrStatusCursor()
    {
        await using var api = Api();
        var (owner, actor) = await Account(api);
        var (other, _) = await Account(api);
        using var account = owner;
        using var outsider = other;
        await using (var setup = Fixture.CreateContext())
        {
            var shared = new ContextCustomer
            {
                PersonalOwnerId = actor,
                RegisteredById = actor,
                Name = "Base paginação",
                Email = "paginacao@example.test",
                Mobile = "11900000000"
            };
            setup.ContextCustomers.Add(shared);
            var createdAt = DateTime.UtcNow.AddHours(-1);
            for (var index = 0; index < 52; index++)
            {
                var customer = new ContextCustomer
                {
                    PersonalOwnerId = actor,
                    RegisteredById = actor,
                    Name = "Página " + index,
                    Email = "paginacao@example.test",
                    Mobile = "11900000000"
                };
                setup.ContextCustomers.Add(customer);
                var first = string.CompareOrdinal(shared.Id.ToString("N"), customer.Id.ToString("N")) < 0;
                setup.Set<CustomerDuplicateReview>().Add(new CustomerDuplicateReview
                {
                    PersonalOwnerId = actor,
                    FirstCustomerId = first ? shared.Id : customer.Id,
                    SecondCustomerId = first ? customer.Id : shared.Id,
                    EmailMatches = true,
                    MobileMatches = true,
                    InitialDetectedById = actor,
                    CreatedAtUtc = createdAt
                });
            }
            await setup.SaveChangesAsync();
        }
        var firstPage = await List(owner);
        Assert.Equal(50, firstPage.Items.Count);
        Assert.NotNull(firstPage.NextCursor);
        var secondPage = (await owner.GetFromJsonAsync<CustomerDuplicateReviewPage>(
            $"{Reviews}?status=Pending&cursor={firstPage.NextCursor}"))!;
        Assert.Equal(2, secondPage.Items.Count);
        Assert.Null(secondPage.NextCursor);
        Assert.Equal(52, firstPage.Items.Concat(secondPage.Items).Select(x => x.Id).Distinct().Count());
        Assert.Equal(HttpStatusCode.BadRequest,
            (await other.GetAsync($"{Reviews}?status=Pending&cursor={firstPage.NextCursor}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await owner.GetAsync($"{Reviews}?status=Different&cursor={firstPage.NextCursor}")).StatusCode);
        var company = await Company(owner);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await owner.GetAsync($"/api/v2/empresas/{company.Id}/clientes/revisoes?status=Pending&cursor={firstPage.NextCursor}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync(Reviews + "?status=Unknown")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync(Reviews + "?cursor=" + new string('a', 513))).StatusCode);
    }

    [Fact]
    public async Task ContaminatedReferenceFailsClosedWithoutExposingOtherOwnersCustomer()
    {
        await using var api = Api();
        var (owner, _) = await Account(api);
        var (other, otherId) = await Account(api);
        using var account = owner;
        using var outsider = other;
        await Create(owner, "Primeiro próprio");
        await Create(owner, "Segundo próprio");
        var item = Assert.Single((await List(owner)).Items);
        var foreignId = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff");
        await using (var setup = Fixture.CreateContext())
        await using (var transaction = await setup.Database.BeginTransactionAsync())
        {
            await CustomerIdentityTestGuards.SetReviewGuardsAsync(setup, false);
            setup.ContextCustomers.Add(new ContextCustomer
            {
                Id = foreignId,
                PersonalOwnerId = otherId,
                RegisteredById = otherId,
                Name = "Contato oculto de outra pessoa",
                Email = "oculto@example.test",
                Mobile = "33900000000"
            });
            await setup.SaveChangesAsync();
            await setup.Set<CustomerDuplicateReview>().Where(x => x.Id == item.Id)
                .ExecuteUpdateAsync(x => x.SetProperty(r => r.SecondCustomerId, foreignId));
            await CustomerIdentityTestGuards.SetReviewGuardsAsync(setup, true);
            await transaction.CommitAsync();
        }
        var response = await owner.GetAsync(Reviews);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Contato oculto", body);
        Assert.DoesNotContain("oculto@example.test", body);
        Assert.DoesNotContain(foreignId.ToString(), body);
        Assert.Equal(HttpStatusCode.Conflict, (await Different(owner, item)).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.Equal(CustomerDuplicateReviewStatus.Pending,
            await db.Set<CustomerDuplicateReview>().Select(x => x.Status).SingleAsync());
    }

    [Fact]
    public async Task ConcurrentDecisionsCommitOnceAndAuditOnce()
    {
        var gate = new DecisionGate();
        await using var api = Api(gate);
        var (owner, _) = await Account(api);
        using var account = owner;
        await Create(owner, "Primeiro");
        await Create(owner, "Segundo");
        var item = Assert.Single((await List(owner)).Items);
        gate.Enabled = true;
        var responses = await Task.WhenAll(Different(owner, item), Different(owner, item));
        Assert.Equal(1, responses.Count(x => x.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, responses.Count(x => x.StatusCode == HttpStatusCode.Conflict));
        await using var db = Fixture.CreateContext();
        Assert.Equal(CustomerDuplicateReviewStatus.Different, await db.Set<CustomerDuplicateReview>().Select(x => x.Status).SingleAsync());
        Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.Action == "ClienteSemelhante.PessoasDiferentes"));
    }

    [Fact]
    public async Task ConcurrentCustomerCreationsRequireRetryOrDetectTheirPairWithoutDuplicates()
    {
        var gate = new DetectionGate();
        await using var api = Api(gate);
        var (owner, _) = await Account(api);
        using var account = owner;
        gate.Enabled = true;
        var names = new[] { "Concorrente primeiro", "Concorrente segundo" };
        var responses = await Task.WhenAll(names.Select(name => owner.PostAsJsonAsync(Customers,
            new { name, email = "concorrente@example.test", mobile = "11900000000" })));
        Assert.Contains(responses, x => x.StatusCode == HttpStatusCode.Created);
        Assert.All(responses, x => Assert.Contains(x.StatusCode, new[] { HttpStatusCode.Created, HttpStatusCode.Conflict }));
        gate.Enabled = false;
        for (var index = 0; index < responses.Length; index++)
            if (responses[index].StatusCode == HttpStatusCode.Conflict)
                await Create(owner, names[index], email: "concorrente@example.test");
        Assert.Single((await List(owner)).Items);
        await using var db = Fixture.CreateContext();
        Assert.Equal(2, await db.ContextCustomers.CountAsync());
        Assert.Equal(1, await db.Set<CustomerDuplicateReview>().CountAsync());
        Assert.Equal(2, await db.AuditEvents.CountAsync(x => x.Action == "ClienteContextual.Criado"));
        Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.Action == "ClienteSemelhante.Detectado"));
    }

    [Fact]
    public async Task ContactCorrectionCommittedAfterDecisionReadPreventsConfirmingTheStaleFingerprint()
    {
        var gate = new ContactCorrectionGate();
        await using var api = Api(gate);
        var (owner, _) = await Account(api);
        using var account = owner;
        await Create(owner, "Primeiro");
        var second = await Create(owner, "Segundo");
        var item = Assert.Single((await List(owner)).Items);
        gate.Enabled = true;
        var deciding = Different(owner, item);
        await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(20));
        try
        {
            (await owner.PutAsJsonAsync($"{Customers}/{second.Id}", new
            {
                second.Name,
                email = "contato-concorrente-corrigido@example.test",
                second.Mobile,
                active = true
            })).EnsureSuccessStatusCode();
        }
        finally { gate.Release.TrySetResult(); }
        Assert.Equal(HttpStatusCode.Conflict, (await deciding).StatusCode);
        var current = Assert.Single((await List(owner)).Items);
        Assert.Equal(item.Id, current.Id);
        Assert.Equal("Pending", current.Status);
        Assert.NotEqual(item.ReviewFingerprint, current.ReviewFingerprint);
        Assert.Contains(new[] { current.FirstCustomer, current.SecondCustomer },
            x => x.Id == second.Id && x.Email == "contato-concorrente-corrigido@example.test");
        await using var db = Fixture.CreateContext();
        Assert.Equal(0, await db.AuditEvents.CountAsync(x => x.Action == "ClienteSemelhante.PessoasDiferentes"));
        Assert.Null(await db.Set<CustomerDuplicateReview>().Select(x => x.DecidedById).SingleAsync());
    }

    [Fact]
    public async Task InvalidFingerprintAndAnonymousRequestsCannotDecide()
    {
        await using var api = Api();
        var (owner, _) = await Account(api);
        using var account = owner;
        using var anonymous = api.CreateClient();
        await Create(owner, "Primeiro");
        await Create(owner, "Segundo");
        var item = Assert.Single((await List(owner)).Items);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Reviews)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Different(anonymous, item)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync($"{Reviews}/{item.Id}/pessoas-diferentes",
            new ConfirmDifferentCustomersInput("invalid"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync($"{Reviews}/{item.Id}/pessoas-diferentes",
            new ConfirmDifferentCustomersInput(new string('0', 64)))).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.Equal(CustomerDuplicateReviewStatus.Pending, await db.Set<CustomerDuplicateReview>().Select(x => x.Status).SingleAsync());
    }

    private sealed class DecisionGate : SaveChangesInterceptor
    {
        public bool Enabled { get; set; }
        private int _arrivals;
        private readonly TaskCompletionSource _both = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Enabled && eventData.Context!.ChangeTracker.Entries<CustomerDuplicateReview>().Any(x =>
                x.State == EntityState.Modified && x.Entity.Status == CustomerDuplicateReviewStatus.Different))
            {
                if (Interlocked.Increment(ref _arrivals) == 2) _both.TrySetResult();
                await _both.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            }
            return result;
        }
    }

    private sealed class ContactCorrectionGate : SaveChangesInterceptor
    {
        public bool Enabled { get; set; }
        public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Enabled && eventData.Context!.ChangeTracker.Entries<CustomerDuplicateReview>().Any(x =>
                x.State == EntityState.Modified && x.Entity.Status == CustomerDuplicateReviewStatus.Different))
            {
                Reached.TrySetResult();
                await Release.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            }
            return result;
        }
    }

    private sealed class DetectionGate : DbCommandInterceptor
    {
        public bool Enabled { get; set; }
        private int _arrivals;
        private readonly TaskCompletionSource _both = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (Enabled && command.CommandText.Contains("FROM \"ClientesContextuais\"", StringComparison.Ordinal) &&
                command.CommandText.Contains("lower(", StringComparison.Ordinal))
            {
                if (Interlocked.Increment(ref _arrivals) == 2) _both.TrySetResult();
                await _both.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            }
            return result;
        }
    }
}

using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Communications;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Agendamentos.IntegrationTests;

public sealed class CustomerMergePreviewTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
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
    private static async Task<ContextCustomerDto> Create(HttpClient client, string name, string endpoint = Customers) =>
        (await (await client.PostAsJsonAsync(endpoint, new { name, email = "merge@example.test", mobile = "11900000000" }))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<ContextCustomerDto>())!;
    private static async Task<CustomerDuplicateReviewItem> Review(HttpClient client, string endpoint = Reviews) =>
        Assert.Single((await client.GetFromJsonAsync<CustomerDuplicateReviewPage>(endpoint))!.Items);
    private static CustomerMergePreviewInput Input(CustomerDuplicateReviewItem item, bool second = false) =>
        new(item.Fingerprint, second ? item.SecondCustomer.Id : item.FirstCustomer.Id,
            new("Second", "First", "Second", "First"));
    private static Task<HttpResponseMessage> Preview(HttpClient client, CustomerDuplicateReviewItem item,
        CustomerMergePreviewInput? input = null, string endpoint = Reviews) =>
        client.PostAsJsonAsync($"{endpoint}/{item.Id}/previa-unificacao", input ?? Input(item));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExplicitChoicesPreviewEitherSurvivorAndPreserveEveryAssociation(bool second)
    {
        await using var api = Api();
        var (owner, actor) = await Account(api);
        using var account = owner;
        var first = await Create(owner, "Cadastro original");
        await Create(owner, "Cadastro alternativo");
        var item = await Review(owner);
        (await owner.PutAsJsonAsync($"{Customers}/{item.FirstCustomer.Id}", new
        {
            name = "Primeira fonte",
            email = "primeira@example.test",
            mobile = "11900000001",
            active = false
        })).EnsureSuccessStatusCode();
        item = await Review(owner);
        var service = (await (await owner.PostAsJsonAsync("/api/v2/particular/servicos",
            new { name = "Serviço sintético", durationMinutes = 30, price = 65m })).EnsureSuccessStatusCode()
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var activeCustomer = item.SecondCustomer;
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10));
        var booking = (await (await owner.PostAsJsonAsync("/api/v2/particular/agendamentos",
            new { customerId = activeCustomer.Id, serviceId = service.Id, date, startTime = "10:00" }))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<ContextBookingDto>())!;
        (await owner.PostAsJsonAsync($"/api/v2/particular/agendamentos/{booking.Id}/propostas",
            new { date, startTime = "12:00" })).EnsureSuccessStatusCode();
        (await owner.PostAsync($"/api/v2/particular/agendamentos/{booking.Id}/link-cliente", null)).EnsureSuccessStatusCode();
        await using (var setup = Fixture.CreateContext())
        {
            var job = await setup.NotificationJobs.FirstAsync(x => x.CustomerId == activeCustomer.Id);
            job.Status = NotificationStatus.Failed;
            job.FailureCode = "SYNTHETIC_FAILURE";
            var captured = await setup.NotificationJobs.FirstAsync(x => x.Id != job.Id);
            captured.Status = NotificationStatus.Captured;
            captured.CapturedAtUtc = DateTime.UtcNow;
            setup.LocalInboxEntries.Add(new LocalInboxEntry { JobId = captured.Id, CapturedAtUtc = DateTime.UtcNow });
            var third = new ContextCustomer
            {
                PersonalOwnerId = actor,
                RegisteredById = actor,
                Name = "Terceira pessoa",
                Email = "third@example.test",
                Mobile = "11900000003"
            };
            setup.ContextCustomers.Add(third);
            var canonical = string.CompareOrdinal(third.Id.ToString("N"), first.Id.ToString("N")) < 0;
            setup.CustomerDuplicateReviews.Add(new CustomerDuplicateReview
            {
                PersonalOwnerId = actor,
                FirstCustomerId = canonical ? third.Id : first.Id,
                SecondCustomerId = canonical ? first.Id : third.Id,
                EmailMatches = true,
                InitialDetectedById = actor,
                CreatedAtUtc = DateTime.UtcNow.AddMinutes(-1),
                Status = CustomerDuplicateReviewStatus.Different,
                DecidedById = actor,
                DecidedAtUtc = DateTime.UtcNow
            });
            await setup.SaveChangesAsync();
        }
        var before = await Snapshot();
        var response = await Preview(owner, item, Input(item, second));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
        var payload = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<CustomerMergePreview>(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.Equal("0.1", result.ContractVersion);
        Assert.Equal(second ? item.SecondCustomer.Id : item.FirstCustomer.Id, result.SurvivorCustomerId);
        Assert.Equal(result.SurvivorCustomerId, result.Result.Id);
        Assert.Equal(item.SecondCustomer.Name, result.Result.Name);
        Assert.Equal(item.FirstCustomer.Email, result.Result.Email);
        Assert.Equal(item.SecondCustomer.Mobile, result.Result.Mobile);
        Assert.False(result.Result.Active);
        Assert.Equal(new[] { "name", "email", "mobile", "active" }, result.DifferingFields);
        var linked = Assert.Single(result.Associations, x => x.CustomerId == activeCustomer.Id);
        Assert.Equal(1, linked.Bookings);
        Assert.Equal(1, linked.Proposals);
        Assert.Equal(1, linked.Links);
        Assert.True(linked.Notifications >= 3);
        Assert.Equal(1, linked.FailedNotifications);
        Assert.Equal(1, linked.InboxEntries);
        Assert.Equal(3, result.Associations.Sum(x => x.Reviews));
        Assert.Empty(result.Conflicts);
        Assert.DoesNotContain("customerLinkHash", payload);
        Assert.DoesNotContain("recipientEmail", payload);
        Assert.DoesNotContain("startsAtUtc", payload);
        Assert.Equal(before, await Snapshot());
    }

    [Fact]
    public async Task InvalidChoicesChangedContactsAndDifferentHistoryCannotProducePreview()
    {
        await using var api = Api();
        var (owner, _) = await Account(api);
        using var account = owner;
        await Create(owner, "Primeiro");
        await Create(owner, "Segundo");
        var item = await Review(owner);
        var valid = Input(item);
        var invalid = new[]
        {
            valid with { Fingerprint = null }, valid with { Fingerprint = "invalid" },
            valid with { SurvivorCustomerId = Guid.NewGuid() }, valid with { Fields = null },
            valid with { Fields = new(null, "First", "Second", "First") },
            valid with { Fields = new("first", "First", "Second", "First") },
            valid with { Fields = new("First", "Other", "Second", "First") },
            valid with { Fields = new("First", "First", null, "First") },
            valid with { Fields = new("First", "First", "Second", null) }
        };
        var before = await Snapshot();
        foreach (var input in invalid)
            Assert.Equal(HttpStatusCode.BadRequest, (await Preview(owner, item, input)).StatusCode);
        Assert.Equal(before, await Snapshot());
        (await owner.PutAsJsonAsync($"{Customers}/{item.SecondCustomer.Id}", new
        {
            name = "Nome corrigido",
            item.SecondCustomer.Email,
            item.SecondCustomer.Mobile,
            active = true
        })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await Preview(owner, item)).StatusCode);
        item = await Review(owner);
        (await owner.PostAsJsonAsync($"{Reviews}/{item.Id}/pessoas-diferentes", new ConfirmDifferentCustomersInput(item.Fingerprint)))
            .EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await Preview(owner, item)).StatusCode);
        Assert.Empty((await owner.GetFromJsonAsync<CustomerDuplicateReviewPage>(Reviews))!.Items);
        Assert.Single((await owner.GetFromJsonAsync<CustomerDuplicateReviewPage>(Reviews + "?status=Different"))!.Items);
    }

    [Fact]
    public async Task ContextIsolationAndCurrentCustomerPermissionProtectBothIdentities()
    {
        await using var api = Api();
        var (owner, _) = await Account(api);
        var (other, otherId) = await Account(api);
        using var account = owner;
        using var outsider = other;
        using var anonymous = api.CreateClient();
        await Create(owner, "Nome privado");
        await Create(owner, "Segundo privado");
        var personal = await Review(owner);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Preview(anonymous, personal)).StatusCode);
        var denied = await Preview(other, personal);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        Assert.DoesNotContain("Nome privado", await denied.Content.ReadAsStringAsync());
        var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Empresa sintética" }))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<EmpresaDto>())!;
        var companyCustomers = $"/api/v2/empresas/{company.Id}/clientes";
        var companyReviews = companyCustomers + "/revisoes";
        var membership = new VinculoEmpresa { EmpresaId = company.Id, UsuarioId = otherId, Papel = PapelVinculo.Profissional, Estado = EstadoVinculo.Ativo };
        await using (var setup = Fixture.CreateContext())
        {
            await setup.Empresas.Where(x => x.Id == company.Id).ExecuteUpdateAsync(x => x.SetProperty(c => c.PilotoAtivo, true));
            setup.VinculosEmpresa.Add(membership);
            await setup.SaveChangesAsync();
        }
        await Create(owner, "Empresa primeiro", companyCustomers);
        await Create(owner, "Empresa segundo", companyCustomers);
        var business = await Review(owner, companyReviews);
        Assert.Equal(HttpStatusCode.NotFound, (await Preview(owner, personal, endpoint: companyReviews)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Preview(owner, business)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Preview(other, business, endpoint: companyReviews)).StatusCode);
        var permission = $"/api/v2/empresas/{company.Id}/vinculos/{membership.Id}/funcoes/{FuncoesEmpresa.ClientesGerir}";
        (await owner.PutAsJsonAsync(permission, new { conceder = true })).EnsureSuccessStatusCode();
        var delegated = await Review(other, companyReviews);
        (await Preview(other, delegated, endpoint: companyReviews)).EnsureSuccessStatusCode();
        (await owner.PutAsJsonAsync(permission, new { conceder = false })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await Preview(other, delegated, endpoint: companyReviews)).StatusCode);
        Assert.Equal("Pending", (await Review(owner, companyReviews)).Status);
    }

    [Theory]
    [InlineData("booking")]
    [InlineData("proposal")]
    [InlineData("notification")]
    [InlineData("review")]
    public async Task ContaminatedAssociationsFailWithoutLeakingOrWriting(string kind)
    {
        await using var api = Api();
        var (owner, actor) = await Account(api);
        var (other, otherId) = await Account(api);
        using var account = owner;
        using var outsider = other;
        var own = await Create(owner, "Cliente próprio");
        await Create(owner, "Outro próprio");
        var foreign = await Create(other, "Cliente oculto externo");
        var item = await Review(owner);
        var service = (await (await owner.PostAsJsonAsync("/api/v2/particular/servicos",
            new { name = "Serviço próprio", durationMinutes = 30, price = 40m })).EnsureSuccessStatusCode()
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10));
        var booking = (await (await owner.PostAsJsonAsync("/api/v2/particular/agendamentos",
            new { customerId = own.Id, serviceId = service.Id, date, startTime = "10:00" }))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<ContextBookingDto>())!;
        (await owner.PostAsJsonAsync($"/api/v2/particular/agendamentos/{booking.Id}/propostas",
            new { date, startTime = "12:00" })).EnsureSuccessStatusCode();
        await using (var setup = Fixture.CreateContext())
        {
            switch (kind)
            {
                case "booking":
                    await setup.ContextBookings.Where(x => x.Id == booking.Id).ExecuteUpdateAsync(x =>
                        x.SetProperty(b => b.PersonalOwnerId, otherId).SetProperty(b => b.ProfessionalId, otherId));
                    break;
                case "proposal":
                    await setup.BookingChangeProposals.ExecuteUpdateAsync(x => x.SetProperty(p => p.CustomerId, foreign.Id));
                    break;
                case "notification":
                    await setup.NotificationJobs.ExecuteUpdateAsync(x => x.SetProperty(n => n.CustomerId, foreign.Id));
                    break;
                case "review":
                    var canonical = string.CompareOrdinal(own.Id.ToString("N"), foreign.Id.ToString("N")) < 0;
                    setup.CustomerDuplicateReviews.Add(new CustomerDuplicateReview
                    {
                        PersonalOwnerId = actor,
                        FirstCustomerId = canonical ? own.Id : foreign.Id,
                        SecondCustomerId = canonical ? foreign.Id : own.Id,
                        EmailMatches = true,
                        InitialDetectedById = actor,
                        CreatedAtUtc = DateTime.UtcNow
                    });
                    await setup.SaveChangesAsync();
                    break;
            }
        }
        var before = await Snapshot();
        var response = await Preview(owner, item);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("UNIFICACAO_DADOS_INCONSISTENTES", body);
        Assert.DoesNotContain(foreign.Name, body);
        Assert.DoesNotContain(foreign.Email, body);
        Assert.Equal(before, await Snapshot());
    }

    [Fact]
    public async Task PastScheduledOverlapAndPendingAlternativeAreReportedWithoutResolvingBookings()
    {
        await using var api = Api();
        var (owner, actor) = await Account(api);
        using var account = owner;
        var (professional, _, _) = await api.AccountAsync();
        var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Empresa conflitos" }))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<EmpresaDto>())!;
        var customers = $"/api/v2/empresas/{company.Id}/clientes";
        var reviews = customers + "/revisoes";
        await using (var setup = Fixture.CreateContext())
            await setup.Empresas.Where(x => x.Id == company.Id).ExecuteUpdateAsync(x => x.SetProperty(c => c.PilotoAtivo, true));
        await Create(owner, "Primeiro", customers);
        await Create(owner, "Segundo", customers);
        var item = await Review(owner, reviews);
        await using (var setup = Fixture.CreateContext())
        {
            var service = new ContextService { CompanyId = company.Id, Name = "Snapshot preservado", DurationMinutes = 30, Price = 50m };
            var firstSpace = new EspacoEmpresa { EmpresaId = company.Id, Nome = "Espaço A" };
            var secondSpace = new EspacoEmpresa { EmpresaId = company.Id, Nome = "Espaço B" };
            setup.ContextServices.Add(service);
            setup.EspacosEmpresa.AddRange(firstSpace, secondSpace);
            var past = DateTime.UtcNow.Date.AddDays(-1).AddHours(10);
            var future = DateTime.UtcNow.Date.AddDays(10).AddHours(10);
            ContextBooking Booking(Guid customer, Guid provider, Guid space, DateTime start) => new()
            {
                CompanyId = company.Id,
                ProfessionalId = provider,
                SpaceId = space,
                CustomerId = customer,
                ServiceId = service.Id,
                ServiceName = service.Name,
                DurationMinutes = 30,
                Price = 50m,
                Date = DateOnly.FromDateTime(start),
                StartTime = TimeOnly.FromDateTime(start),
                EndTime = TimeOnly.FromDateTime(start.AddMinutes(30)),
                StartsAtUtc = start,
                EndsAtUtc = start.AddMinutes(30),
                CreatedAtUtc = start.AddDays(-1),
                Status = ContextBookingStatus.Agendado
            };
            var firstPast = Booking(item.FirstCustomer.Id, actor, firstSpace.Id, past);
            var secondPast = Booking(item.SecondCustomer.Id, professional.Id, secondSpace.Id, past);
            var firstFuture = Booking(item.FirstCustomer.Id, actor, firstSpace.Id, future);
            var secondFuture = Booking(item.SecondCustomer.Id, professional.Id, secondSpace.Id, future.AddHours(2));
            setup.ContextBookings.AddRange(firstPast, secondPast, firstFuture, secondFuture);
            setup.BookingChangeProposals.Add(new BookingChangeProposal
            {
                CompanyId = company.Id,
                BookingId = firstFuture.Id,
                CustomerId = item.FirstCustomer.Id,
                ProfessionalId = actor,
                OriginalProfessionalId = actor,
                SpaceId = firstSpace.Id,
                OriginalSpaceId = firstSpace.Id,
                Date = secondFuture.Date,
                StartTime = secondFuture.StartTime,
                EndTime = secondFuture.EndTime,
                StartsAtUtc = secondFuture.StartsAtUtc,
                EndsAtUtc = secondFuture.EndsAtUtc,
                OriginalDate = firstFuture.Date,
                OriginalStartTime = firstFuture.StartTime,
                OriginalEndTime = firstFuture.EndTime,
                OriginalStartsAtUtc = firstFuture.StartsAtUtc,
                OriginalEndsAtUtc = firstFuture.EndsAtUtc,
                CreatedAtUtc = DateTime.UtcNow,
                ExpiresAtUtc = DateTime.UtcNow.AddHours(20)
            });
            await setup.SaveChangesAsync();
        }
        var before = await Snapshot();
        var response = await Preview(owner, item, endpoint: reviews);
        response.EnsureSuccessStatusCode();
        var preview = (await response.Content.ReadFromJsonAsync<CustomerMergePreview>())!;
        Assert.Equal(1, Assert.Single(preview.Conflicts, x => x.Code == "ATENDIMENTOS_SOBREPOSTOS").Count);
        Assert.Equal(1, Assert.Single(preview.Conflicts, x => x.Code == "PROPOSTAS_SOBREPOSTAS").Count);
        Assert.Equal(4, preview.Associations.Sum(x => x.Bookings));
        Assert.Equal(before, await Snapshot());
    }

    [Fact]
    public async Task AccountRevokedDuringAssociationReadIsRecheckedBeforeReturningPreview()
    {
        var gate = new AssociationReadGate();
        await using var api = Api(gate);
        var (owner, actor) = await Account(api);
        using var account = owner;
        await Create(owner, "Primeiro");
        await Create(owner, "Segundo");
        var item = await Review(owner);
        var before = await Snapshot();
        gate.Enabled = true;
        var preview = Preview(owner, item);
        await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(20));
        try
        {
            await using var revoke = Fixture.CreateContext();
            await revoke.Users.Where(x => x.Id == actor).ExecuteUpdateAsync(x => x.SetProperty(u => u.AccessEnabled, false));
        }
        finally { gate.Release.TrySetResult(); }
        Assert.Equal(HttpStatusCode.NotFound, (await preview).StatusCode);
        Assert.Equal(before, await Snapshot());
    }

    private sealed class AssociationReadGate : DbCommandInterceptor
    {
        public bool Enabled { get; set; }
        public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int entered;
        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
            DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (Enabled && command.CommandText.Contains("FROM \"NotificationJobs\"", StringComparison.Ordinal) &&
                Interlocked.Exchange(ref entered, 1) == 0)
            {
                Reached.TrySetResult();
                await Release.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            }
            return result;
        }
    }

    private async Task<byte[]> Snapshot()
    {
        await using var db = Fixture.CreateContext();
        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            customers = await db.ContextCustomers.AsNoTracking().OrderBy(x => x.Id).ToListAsync(),
            bookings = await db.ContextBookings.AsNoTracking().OrderBy(x => x.Id).ToListAsync(),
            proposals = await db.BookingChangeProposals.AsNoTracking().OrderBy(x => x.Id).ToListAsync(),
            notifications = await db.NotificationJobs.AsNoTracking().OrderBy(x => x.Id).ToListAsync(),
            inbox = await db.LocalInboxEntries.AsNoTracking().OrderBy(x => x.JobId).ToListAsync(),
            reviews = await db.CustomerDuplicateReviews.AsNoTracking().OrderBy(x => x.Id).ToListAsync(),
            audit = await db.AuditEvents.AsNoTracking().OrderBy(x => x.Id).ToListAsync()
        });
    }
}

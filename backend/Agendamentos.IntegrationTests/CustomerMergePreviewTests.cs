using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Communications;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class CustomerMergePreviewTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private const string Customers = "/api/v2/particular/clientes";
    private const string Reviews = Customers + "/revisoes";
    private TestApi Api(IInterceptor? interceptor = null, TimeProvider? clock = null) => new(Fixture.ConnectionString, services =>
    {
        if (clock is not null)
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton(clock);
        }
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
        new(item.ReviewFingerprint, second ? item.SecondCustomer.Id : item.FirstCustomer.Id,
            new(item.SecondCustomer.Id, item.FirstCustomer.Id, item.SecondCustomer.Id, item.FirstCustomer.Id));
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
        Assert.Equal("0.4", result.ContractVersion);
        Assert.Equal(item.ReviewFingerprint, result.ReviewFingerprint);
        Assert.Matches("^[0-9A-F]{64}$", result.PreviewDigest);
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
            valid with { ReviewFingerprint = null }, valid with { ReviewFingerprint = "invalid" },
            valid with { SurvivorCustomerId = Guid.NewGuid() }, valid with { Fields = null },
            valid with { Fields = new(null, item.FirstCustomer.Id, item.SecondCustomer.Id, item.FirstCustomer.Id) },
            valid with { Fields = new(Guid.NewGuid(), item.FirstCustomer.Id, item.SecondCustomer.Id, item.FirstCustomer.Id) },
            valid with { Fields = new(item.FirstCustomer.Id, Guid.NewGuid(), item.SecondCustomer.Id, item.FirstCustomer.Id) },
            valid with { Fields = new(item.FirstCustomer.Id, item.FirstCustomer.Id, null, item.FirstCustomer.Id) },
            valid with { Fields = new(item.FirstCustomer.Id, item.FirstCustomer.Id, item.SecondCustomer.Id, null) }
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
        (await owner.PostAsJsonAsync($"{Reviews}/{item.Id}/pessoas-diferentes", new ConfirmDifferentCustomersInput(item.ReviewFingerprint)))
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

    [Fact]
    public async Task ContaminatedNotificationsFailWithoutLeakingOrWriting()
    {
        await using var api = Api();
        var (owner, _) = await Account(api);
        var (other, _) = await Account(api);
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
            await setup.NotificationJobs.ExecuteUpdateAsync(x => x.SetProperty(n => n.CustomerId, foreign.Id));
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
    public async Task PendingReviewCannotReferenceCustomerFromAnotherContext()
    {
        await using var api = Api();
        var (owner, actor) = await Account(api);
        var (other, otherId) = await Account(api);
        using var account = owner;
        using var outsider = other;
        var own = await Create(owner, "Cliente deste contexto");
        var foreign = await Create(other, "Cliente de outro contexto");
        await using (var setup = Fixture.CreateContext())
        {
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
            await AssertPostgresConstraintFailureAsync(async () => { await setup.SaveChangesAsync(); });
        }

        await Create(owner, "Outro cadastro deste contexto");
        var validReview = await Review(owner);
        await using var update = Fixture.CreateContext();
        await AssertPostgresConstraintFailureAsync(async () =>
        {
            await update.ContextCustomers.Where(x => x.Id == validReview.FirstCustomer.Id)
                .ExecuteUpdateAsync(change => change.SetProperty(x => x.PersonalOwnerId, otherId));
        });
    }

    [Fact]
    public async Task HistoricalCustomerReferencesCannotBeRewritten()
    {
        await using var api = Api();
        var (owner, _) = await Account(api);
        var (other, _) = await Account(api);
        using var account = owner;
        using var outsider = other;
        var own = await Create(owner, "Cliente da reserva");
        var service = (await (await owner.PostAsJsonAsync("/api/v2/particular/servicos",
            new { name = "Serviço histórico", durationMinutes = 30, price = 40m })).EnsureSuccessStatusCode()
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var foreign = await Create(other, "Cliente de outro contexto");
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10));
        var booking = (await (await owner.PostAsJsonAsync("/api/v2/particular/agendamentos",
            new { customerId = own.Id, serviceId = service.Id, date, startTime = "10:00" }))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<ContextBookingDto>())!;
        (await owner.PostAsJsonAsync($"/api/v2/particular/agendamentos/{booking.Id}/propostas",
            new { date, startTime = "12:00" })).EnsureSuccessStatusCode();

        await using (var setup = Fixture.CreateContext())
            await AssertPostgresConstraintFailureAsync(async () =>
            {
                await setup.ContextBookings.Where(x => x.Id == booking.Id)
                    .ExecuteUpdateAsync(update => update.SetProperty(x => x.CustomerId, foreign.Id));
            });
        await using (var setup = Fixture.CreateContext())
            await AssertPostgresConstraintFailureAsync(async () =>
            {
                await setup.BookingChangeProposals.Where(x => x.BookingId == booking.Id)
                    .ExecuteUpdateAsync(update => update.SetProperty(x => x.CustomerId, foreign.Id));
            });
        await using (var setup = Fixture.CreateContext())
            await AssertPostgresConstraintFailureAsync(async () =>
            {
                await setup.ContextBookings.Where(x => x.Id == booking.Id)
                    .ExecuteUpdateAsync(update => update.SetProperty(x => x.IdentityCustomerId, foreign.Id));
            });
        await using (var setup = Fixture.CreateContext())
            await AssertPostgresConstraintFailureAsync(async () =>
            {
                await setup.BookingChangeProposals.Where(x => x.BookingId == booking.Id)
                    .ExecuteUpdateAsync(update => update.SetProperty(x => x.IdentityCustomerId, foreign.Id));
            });

        await using var verify = Fixture.CreateContext();
        Assert.Equal(own.Id, (await verify.ContextBookings.SingleAsync(x => x.Id == booking.Id)).CustomerId);
        Assert.Equal(own.Id, (await verify.BookingChangeProposals.SingleAsync(x =>
            x.BookingId == booking.Id)).CustomerId);
    }

    [Fact]
    public async Task G2AndCompanyGiSTConflictsBlockMergeWithoutChangingHistoricalRows()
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
            firstPast.AllowCustomerOverlap = true;
            secondPast.AllowCustomerOverlap = true;
            var firstTerminal = Booking(item.FirstCustomer.Id, actor, firstSpace.Id, past.AddHours(-2));
            firstTerminal.Status = ContextBookingStatus.Concluido;
            var secondTerminal = Booking(item.SecondCustomer.Id, professional.Id, secondSpace.Id, past.AddHours(-2));
            secondTerminal.Status = ContextBookingStatus.NaoCompareceu;
            var firstFuture = Booking(item.FirstCustomer.Id, actor, firstSpace.Id, future);
            var secondFuture = Booking(item.SecondCustomer.Id, professional.Id, secondSpace.Id, future.AddHours(2));
            setup.ContextBookings.AddRange(firstPast, secondPast, firstTerminal, secondTerminal, firstFuture, secondFuture);
            var createdAt = DateTime.UtcNow.AddDays(-2);
            var expiredAt = DateTime.UtcNow.AddHours(-1);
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
                CreatedAtUtc = createdAt,
                ExpiresAtUtc = expiredAt
            });
            setup.BookingChangeProposals.Add(new BookingChangeProposal
            {
                CompanyId = company.Id,
                BookingId = secondFuture.Id,
                CustomerId = item.SecondCustomer.Id,
                ProfessionalId = professional.Id,
                OriginalProfessionalId = professional.Id,
                SpaceId = secondSpace.Id,
                OriginalSpaceId = secondSpace.Id,
                Date = secondFuture.Date,
                StartTime = secondFuture.StartTime,
                EndTime = secondFuture.EndTime,
                StartsAtUtc = secondFuture.StartsAtUtc,
                EndsAtUtc = secondFuture.EndsAtUtc,
                OriginalDate = secondFuture.Date,
                OriginalStartTime = secondFuture.StartTime,
                OriginalEndTime = secondFuture.EndTime,
                OriginalStartsAtUtc = secondFuture.StartsAtUtc,
                OriginalEndsAtUtc = secondFuture.EndsAtUtc,
                CreatedAtUtc = createdAt,
                ExpiresAtUtc = expiredAt
            });
            await setup.SaveChangesAsync();
        }
        var before = await Snapshot();
        var response = await Preview(owner, item, endpoint: reviews);
        response.EnsureSuccessStatusCode();
        var preview = (await response.Content.ReadFromJsonAsync<CustomerMergePreview>())!;
        Assert.Equal(1, Assert.Single(preview.Conflicts, x => x.Code == "ATENDIMENTOS_SOBREPOSTOS").Count);
        Assert.DoesNotContain(preview.Conflicts, x => x.Code == "PROPOSTAS_SOBREPOSTAS");
        Assert.Equal(1, Assert.Single(preview.Conflicts, x => x.Code == "EXCLUSAO_ATENDIMENTO_EMPRESA").Count);
        Assert.Equal(1, Assert.Single(preview.Conflicts, x => x.Code == "EXCLUSAO_PROPOSTA_EMPRESA").Count);
        Assert.Equal(6, preview.Associations.Sum(x => x.Bookings));
        var confirm = await owner.PostAsJsonAsync($"{reviews}/{item.Id}/confirmar-unificacao",
            new CustomerMergeConfirmationInput(preview.ReviewFingerprint, preview.PreviewDigest,
                preview.SurvivorCustomerId, Input(item).Fields));
        Assert.Equal(HttpStatusCode.Conflict, confirm.StatusCode);
        Assert.Equal(before, await Snapshot());
    }

    [Fact]
    public async Task ConfirmationPersistsIdentityAndPreservesHistoricalReferencesAndF1Receipt()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Personal(api);
        await data.Paid(scope.Owner.Id, null);
        var duplicateResponse = await scope.Owner.Client.PostAsJsonAsync(Customers, new
        {
            name = "Cadastro escolhido",
            email = "receipt-private@example.test",
            mobile = "11912345678"
        });
        duplicateResponse.EnsureSuccessStatusCode();
        var survivor = (await duplicateResponse.Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var sourceId = scope.CustomerId;
        var source = (await scope.Owner.Client.GetFromJsonAsync<ContextCustomerDto>($"{Customers}/{sourceId}"))!;
        (await scope.Owner.Client.PutAsJsonAsync($"{Customers}/{sourceId}", new
        {
            source.Name,
            email = "identity-source@example.test",
            mobile = "11987654321",
            active = source.Active
        })).EnsureSuccessStatusCode();
        (await scope.Owner.Client.PutAsJsonAsync($"{Customers}/{survivor.Id}", new
        {
            survivor.Name,
            survivor.Email,
            survivor.Mobile,
            active = false
        })).EnsureSuccessStatusCode();
        var bookingId = await data.Book(scope, "10:00", conclude: false);
        var proposalResponse = await scope.Owner.Client.PostAsJsonAsync(
            $"{scope.BookingsPath}/{bookingId}/propostas", new { date = scope.Date, startTime = "12:00" });
        proposalResponse.EnsureSuccessStatusCode();
        (await scope.Owner.Client.PostAsync($"{scope.BookingsPath}/{bookingId}/link-cliente", null)).EnsureSuccessStatusCode();
        var receiptBookingId = await data.Book(scope, "14:00");
        var receiptPreview = await ManualReceiptTestData.Preview(scope.Owner, receiptBookingId);
        var receipt = await ManualReceiptTestData.Confirm(scope.Owner, receiptBookingId,
            ManualReceiptTestData.Input(receiptPreview, scope.Owner, "Personal"));

        var review = await Review(scope.Owner.Client);
        var fields = new CustomerMergeFieldSources(survivor.Id, sourceId, survivor.Id, sourceId);
        var mergeInput = new CustomerMergePreviewInput(review.ReviewFingerprint, survivor.Id, fields);
        var previewResponse = await Preview(scope.Owner.Client, review, mergeInput);
        previewResponse.EnsureSuccessStatusCode();
        var preview = (await previewResponse.Content.ReadFromJsonAsync<CustomerMergePreview>())!;
        var trackedBookingIds = new[] { bookingId, receiptBookingId };
        var before = await ProtectedSnapshot(trackedBookingIds, [sourceId, survivor.Id], receiptBookingId);

        var confirmInput = new CustomerMergeConfirmationInput(preview.ReviewFingerprint,
            preview.PreviewDigest, survivor.Id, fields);
        var confirmResponse = await scope.Owner.Client.PostAsJsonAsync(
            $"{Reviews}/{review.Id}/confirmar-unificacao", confirmInput);
        Assert.Equal(HttpStatusCode.OK, confirmResponse.StatusCode);
        var confirmed = (await confirmResponse.Content.ReadFromJsonAsync<CustomerDuplicateReviewItem>())!;
        Assert.Equal("Merged", confirmed.Status);
        Assert.Equal(survivor.Id, confirmed.SurvivorCustomerId);
        Assert.Equal(fields.NameSourceCustomerId, confirmed.NameSourceCustomerId);
        Assert.Equal(fields.EmailSourceCustomerId, confirmed.EmailSourceCustomerId);
        Assert.Equal(fields.MobileSourceCustomerId, confirmed.MobileSourceCustomerId);
        Assert.Equal(fields.ActiveSourceCustomerId, confirmed.ActiveSourceCustomerId);
        Assert.Equal(before, await ProtectedSnapshot(trackedBookingIds, [sourceId, survivor.Id], receiptBookingId));

        await using (var db = Fixture.CreateContext())
        {
            var bookings = await db.ContextBookings.Where(x => trackedBookingIds.Contains(x.Id)).ToArrayAsync();
            Assert.All(bookings, row =>
            {
                Assert.Equal(sourceId, row.CustomerId);
                Assert.Equal(survivor.Id, row.IdentityCustomerId);
            });
            var original = await db.ContextCustomers.AsNoTracking().SingleAsync(x => x.Id == sourceId);
            var survivorAfterMerge = await db.ContextCustomers.AsNoTracking().SingleAsync(x => x.Id == survivor.Id);
            Assert.Equal(survivor.Name, survivorAfterMerge.Name);
            Assert.Equal("identity-source@example.test", survivorAfterMerge.Email);
            Assert.Equal(survivor.Mobile, survivorAfterMerge.Mobile);
            Assert.Equal(original.Active, survivorAfterMerge.Active);
            var proposal = await db.BookingChangeProposals.SingleAsync(x => x.BookingId == bookingId);
            Assert.Equal(sourceId, proposal.CustomerId);
            Assert.Equal(survivor.Id, proposal.IdentityCustomerId);
            Assert.Equal(sourceId, (await db.Set<ManualBookingReceipt>().SingleAsync(x =>
                x.BookingId == receiptBookingId)).CustomerId);
            Assert.Equal(receipt.Id, (await db.Set<ManualBookingReceipt>().SingleAsync(x =>
                x.BookingId == receiptBookingId)).Id);
            Assert.Equal(2, await db.CustomerIdentityMergeMembers.CountAsync(x => x.ReviewId == review.Id));
            Assert.Single(await db.AuditEvents.Where(x => x.Action == "ClienteSemelhante.Unificado" &&
                x.ResourceId == review.Id && x.ActorId == scope.Owner.Id && x.EmpresaId == null).ToArrayAsync());
        }

        await AssertPersistedMergeGuardsAsync(review.Id, sourceId, survivor.Id, scope.Owner.Id);

        var retry = await scope.Owner.Client.PostAsJsonAsync($"{Reviews}/{review.Id}/confirmar-unificacao", confirmInput);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await scope.Owner.Client.PostAsJsonAsync(
            $"{Reviews}/{review.Id}/confirmar-unificacao", confirmInput with
            {
                Fields = fields with { ActiveSourceCustomerId = survivor.Id }
            })).StatusCode);
        var current = await scope.Owner.Client.GetFromJsonAsync<CustomerDuplicateReviewItem>($"{Reviews}/{review.Id}");
        Assert.Equal(fields.ActiveSourceCustomerId, current!.ActiveSourceCustomerId);

        var nextDate = scope.Date.AddDays(1);
        var createdAfterMerge = await scope.Owner.Client.PostAsJsonAsync(scope.BookingsPath, new
        {
            customerId = sourceId,
            serviceId = scope.ServiceId,
            date = nextDate,
            startTime = "10:00"
        });
        createdAfterMerge.EnsureSuccessStatusCode();
        var createdDto = (await createdAfterMerge.Content.ReadFromJsonAsync<ContextBookingDto>())!;
        Assert.Equal(survivor.Id, createdDto.CustomerId);
        await using var verify = Fixture.CreateContext();
        var created = await verify.ContextBookings.SingleAsync(x => x.Id == createdDto.Id);
        Assert.Equal(survivor.Id, created.CustomerId);
        Assert.Equal(survivor.Id, created.IdentityCustomerId);
    }

    [Fact]
    public async Task MergeResponseUsesPersistedTimestampForFingerprintAcrossReadsAndReplay()
    {
        var instant = DateTimeOffset.UtcNow.AddMinutes(-1);
        instant = instant.AddTicks((7 - instant.Ticks % 10 + 10) % 10);
        Assert.Equal(7, instant.UtcDateTime.Ticks % 10);
        await using var api = Api(clock: new FixedClock(instant));
        var (owner, _) = await Account(api);
        using var account = owner;
        await Create(owner, "Cadastro com precisão");
        await Create(owner, "Segundo cadastro com precisão");
        var review = await Review(owner);
        var input = Input(review);
        var previewResponse = await Preview(owner, review, input);
        previewResponse.EnsureSuccessStatusCode();
        var preview = (await previewResponse.Content.ReadFromJsonAsync<CustomerMergePreview>())!;
        var confirmation = new CustomerMergeConfirmationInput(preview.ReviewFingerprint, preview.PreviewDigest,
            preview.SurvivorCustomerId, input.Fields);
        var path = $"{Reviews}/{review.Id}/confirmar-unificacao";
        var postResponse = await owner.PostAsJsonAsync(path, confirmation);
        Assert.Equal(HttpStatusCode.OK, postResponse.StatusCode);
        var posted = (await postResponse.Content.ReadFromJsonAsync<CustomerDuplicateReviewItem>())!;

        var fetched = (await owner.GetFromJsonAsync<CustomerDuplicateReviewItem>($"{Reviews}/{review.Id}"))!;
        var listed = Assert.Single((await owner.GetFromJsonAsync<CustomerDuplicateReviewPage>(Reviews + "?status=Merged"))!.Items);
        var replayResponse = await owner.PostAsJsonAsync(path, confirmation);
        Assert.Equal(HttpStatusCode.OK, replayResponse.StatusCode);
        var replayed = (await replayResponse.Content.ReadFromJsonAsync<CustomerDuplicateReviewItem>())!;

        Assert.Equal("Merged", posted.Status);
        Assert.NotNull(posted.DecidedAtUtc);
        Assert.Equal(0, posted.DecidedAtUtc!.Value.Ticks % 10);
        Assert.Equal(posted.DecidedAtUtc, fetched.DecidedAtUtc);
        Assert.Equal(posted.DecidedAtUtc, listed.DecidedAtUtc);
        Assert.Equal(posted.DecidedAtUtc, replayed.DecidedAtUtc);
        Assert.Equal(posted.ReviewFingerprint, fetched.ReviewFingerprint);
        Assert.Equal(posted.ReviewFingerprint, listed.ReviewFingerprint);
        Assert.Equal(posted.ReviewFingerprint, replayed.ReviewFingerprint);
        await using var db = Fixture.CreateContext();
        Assert.Equal(posted.DecidedAtUtc,
            await db.CustomerDuplicateReviews.Where(x => x.Id == review.Id).Select(x => x.DecidedAtUtc).SingleAsync());
    }

    [Fact]
    public async Task PostgreSqlRefusesIdentityRollbackAfterPersistedMergeAndKeepsSchemaAndHistory()
    {
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
        await db.Database.MigrateAsync();
        await using var api = new TestApi(connection);
        var (owner, _) = await Account(api);
        using var account = owner;
        await Create(owner, "Cadastro para reversão");
        await Create(owner, "Cadastro sobrevivente para reversão");
        var review = await Review(owner);
        var input = Input(review);
        var previewResponse = await Preview(owner, review, input);
        previewResponse.EnsureSuccessStatusCode();
        var preview = (await previewResponse.Content.ReadFromJsonAsync<CustomerMergePreview>())!;
        var confirmation = new CustomerMergeConfirmationInput(preview.ReviewFingerprint, preview.PreviewDigest,
            preview.SurvivorCustomerId, input.Fields);
        var response = await owner.PostAsJsonAsync($"{Reviews}/{review.Id}/confirmar-unificacao", confirmation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var migrations = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        var persistedReview = await db.CustomerDuplicateReviews.AsNoTracking()
            .Where(x => x.Id == review.Id)
            .Select(x => new
            {
                x.Id,
                x.Status,
                x.FirstCustomerId,
                x.SecondCustomerId,
                x.SurvivorCustomerId,
                x.NameSourceCustomerId,
                x.EmailSourceCustomerId,
                x.MobileSourceCustomerId,
                x.ActiveSourceCustomerId,
                x.DecidedById,
                x.DecidedAtUtc
            }).SingleAsync();
        var members = await db.CustomerIdentityMergeMembers.AsNoTracking().OrderBy(x => x.Role)
            .Select(x => new { x.CustomerId, x.ReviewId, x.Role }).ToArrayAsync();
        Assert.Equal(2, members.Length);
        Assert.Empty(await db.ContextBookings.AsNoTracking().Select(x => x.IdentityCustomerId).ToArrayAsync());
        Assert.Empty(await db.BookingChangeProposals.AsNoTracking().Select(x => x.IdentityCustomerId).ToArrayAsync());

        var script = db.GetService<IMigrator>().GenerateScript("20261008221200_AddCustomerIdentityMerges",
            "20261007133522_AddManualBookingReceipts", MigrationsSqlGenerationOptions.NoTransactions);
        Exception? error;
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            error = await Record.ExceptionAsync(() => db.Database.ExecuteSqlRawAsync(script));
            await transaction.RollbackAsync();
        }
        Assert.NotNull(error);
        var postgres = Assert.IsType<PostgresException>(ExceptionChain(error).FirstOrDefault(x => x is PostgresException));
        Assert.Contains("Cannot roll back persisted customer identity merges", postgres.MessageText);

        Assert.Equal(migrations, (await db.Database.GetAppliedMigrationsAsync()).ToArray());
        Assert.Equal(persistedReview, await db.CustomerDuplicateReviews.AsNoTracking()
            .Where(x => x.Id == review.Id)
            .Select(x => new
            {
                x.Id,
                x.Status,
                x.FirstCustomerId,
                x.SecondCustomerId,
                x.SurvivorCustomerId,
                x.NameSourceCustomerId,
                x.EmailSourceCustomerId,
                x.MobileSourceCustomerId,
                x.ActiveSourceCustomerId,
                x.DecidedById,
                x.DecidedAtUtc
            }).SingleAsync());
        Assert.Equal(members, await db.CustomerIdentityMergeMembers.AsNoTracking().OrderBy(x => x.Role)
            .Select(x => new { x.CustomerId, x.ReviewId, x.Role }).ToArrayAsync());
        Assert.Empty(await db.ContextBookings.AsNoTracking().Select(x => x.IdentityCustomerId).ToArrayAsync());
        Assert.Empty(await db.BookingChangeProposals.AsNoTracking().Select(x => x.IdentityCustomerId).ToArrayAsync());
    }

    private async Task AssertPersistedMergeGuardsAsync(Guid reviewId, Guid sourceId, Guid survivorId, Guid ownerId)
    {
        var unrelated = new ContextCustomer
        {
            PersonalOwnerId = ownerId,
            RegisteredById = ownerId,
            Name = "Cadastro válido sem vínculo de unificação",
            Email = "unrelated-identity@example.test",
            Mobile = "11999998888"
        };
        await using (var setup = Fixture.CreateContext())
        {
            setup.ContextCustomers.Add(unrelated);
            await setup.SaveChangesAsync();
        }

        await AssertPostgresGuardFailureAsync(async () =>
        {
            await using var db = Fixture.CreateContext();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "RevisoesClientesSemelhantes"
                   SET "NameSourceCustomerId" = {sourceId}
                 WHERE "Id" = {reviewId}
                """);
        }, "TR_CustomerDuplicateReview_Immutable");
        await AssertPostgresGuardFailureAsync(async () =>
        {
            await using var db = Fixture.CreateContext();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "CustomerIdentityMergeMember"
                   SET "CustomerId" = {unrelated.Id}
                 WHERE "CustomerId" = {sourceId}
                """);
        }, "TR_CustomerIdentityMergeMember_Immutable");
        await AssertPostgresGuardFailureAsync(async () =>
        {
            await using var db = Fixture.CreateContext();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                DELETE FROM "CustomerIdentityMergeMember"
                 WHERE "CustomerId" = {sourceId}
                """);
        }, "TR_CustomerIdentityMergeMember_Immutable");
        await AssertPostgresGuardFailureAsync(async () =>
        {
            await using var db = Fixture.CreateContext();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                DELETE FROM "RevisoesClientesSemelhantes"
                 WHERE "Id" = {reviewId}
                """);
        }, "TR_CustomerDuplicateReview_Immutable");

        await using var verify = Fixture.CreateContext();
        var persisted = await verify.CustomerDuplicateReviews.AsNoTracking().SingleAsync(x => x.Id == reviewId);
        Assert.Equal(CustomerDuplicateReviewStatus.Merged, persisted.Status);
        Assert.Equal(survivorId, persisted.SurvivorCustomerId);
        Assert.Equal(survivorId, persisted.NameSourceCustomerId);
        Assert.Equal(2, await verify.CustomerIdentityMergeMembers.CountAsync(x => x.ReviewId == reviewId));
        Assert.Equal(1, await verify.CustomerIdentityMergeMembers.CountAsync(x =>
            x.ReviewId == reviewId && x.CustomerId == sourceId && x.Role == CustomerIdentityMergeRole.Source));
        Assert.Equal(1, await verify.CustomerIdentityMergeMembers.CountAsync(x =>
            x.ReviewId == reviewId && x.CustomerId == survivorId && x.Role == CustomerIdentityMergeRole.Survivor));
    }

    private static async Task AssertPostgresGuardFailureAsync(Func<Task> operation, string constraint)
    {
        var error = await Assert.ThrowsAnyAsync<Exception>(operation);
        var postgres = Assert.IsType<PostgresException>(ExceptionChain(error).FirstOrDefault(x => x is PostgresException));
        Assert.Equal(PostgresErrorCodes.CheckViolation, postgres.SqlState);
        Assert.Equal(constraint, postgres.ConstraintName);
    }

    [Fact]
    public async Task CompanyBookingCreatedThroughSourceUsesSurvivorReference()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var customers = $"/api/v2/empresas/{scope.CompanyId}/clientes";
        var reviews = customers + "/revisoes";
        var source = await scope.Owner.Client.GetFromJsonAsync<ContextCustomerDto>($"{customers}/{scope.CustomerId}");
        var survivor = (await (await scope.Owner.Client.PostAsJsonAsync(customers, new
        {
            name = "Cadastro empresarial sobrevivente",
            email = source!.Email,
            mobile = source.Mobile
        })).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var review = await Review(scope.Owner.Client, reviews);
        var fields = new CustomerMergeFieldSources(survivor.Id, survivor.Id, source.Id, survivor.Id);
        var input = new CustomerMergePreviewInput(review.ReviewFingerprint, survivor.Id, fields);
        var previewResponse = await Preview(scope.Owner.Client, review, input, reviews);
        previewResponse.EnsureSuccessStatusCode();
        var preview = (await previewResponse.Content.ReadFromJsonAsync<CustomerMergePreview>())!;
        var confirmResponse = await scope.Owner.Client.PostAsJsonAsync(
            $"{reviews}/{review.Id}/confirmar-unificacao",
            new CustomerMergeConfirmationInput(preview.ReviewFingerprint, preview.PreviewDigest,
                survivor.Id, fields));
        confirmResponse.EnsureSuccessStatusCode();

        var response = await scope.Owner.Client.PostAsJsonAsync(scope.BookingsPath, new
        {
            customerId = source.Id,
            serviceId = scope.ServiceId,
            professionalId = scope.Professional.Id,
            spaceId = scope.SpaceId,
            date = scope.Date,
            startTime = "10:00"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<CompanyBookingDto>())!;
        Assert.Equal(survivor.Id, created.CustomerId);
        await using var verify = Fixture.CreateContext();
        var booking = await verify.ContextBookings.SingleAsync(x => x.Id == created.Id);
        Assert.Equal(survivor.Id, booking.CustomerId);
        Assert.Equal(survivor.Id, booking.IdentityCustomerId);
    }

    [Fact]
    public async Task ConcurrentMergeAndF1ReceiptKeepFinancialSnapshotAndAbortReceipt()
    {
        var data = new ManualReceiptTestData(Fixture);
        var gate = new MergeWriteGate();
        var receiptLock = new BookingShareLockObserver();
        await using var api = data.Api(gate, receiptLock);
        using var scope = await data.Personal(api);
        await data.Paid(scope.Owner.Id, null);
        var source = (await scope.Owner.Client.GetFromJsonAsync<ContextCustomerDto>(
            $"{Customers}/{scope.CustomerId}"))!;
        var survivor = (await (await scope.Owner.Client.PostAsJsonAsync(Customers, new
        {
            name = "Sobrevivente F1",
            email = source.Email,
            mobile = source.Mobile
        })).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var bookingId = await data.Book(scope, "14:00");
        var receiptPreview = await ManualReceiptTestData.Preview(scope.Owner, bookingId);
        var receiptInput = ManualReceiptTestData.Input(receiptPreview, scope.Owner, "Personal");
        var review = await Review(scope.Owner.Client);
        var fields = new CustomerMergeFieldSources(survivor.Id, survivor.Id, survivor.Id, survivor.Id);
        var mergeInput = new CustomerMergePreviewInput(review.ReviewFingerprint, survivor.Id, fields);
        var preview = (await (await Preview(scope.Owner.Client, review, mergeInput))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<CustomerMergePreview>())!;
        var snapshotPath = $"/api/v2/financeiro/atendimentos/{bookingId}/snapshot";
        var financialSnapshot = await scope.Owner.Client.GetFromJsonAsync<BookingFinancialSnapshotDto>(snapshotPath);

        gate.Enabled = true;
        receiptLock.Enabled = true;
        var mergeTask = scope.Owner.Client.PostAsJsonAsync($"{Reviews}/{review.Id}/confirmar-unificacao",
            new CustomerMergeConfirmationInput(preview.ReviewFingerprint, preview.PreviewDigest,
                survivor.Id, fields));
        await gate.MergeReached.Task.WaitAsync(TimeSpan.FromSeconds(20));
        var receiptTask = scope.Owner.Client.PostAsJsonAsync(
            ManualReceiptTestData.ReceiptPath(bookingId), receiptInput);
        try
        {
            await receiptLock.Reached.Task.WaitAsync(TimeSpan.FromSeconds(20));
        }
        finally
        {
            gate.MergeRelease.TrySetResult();
        }

        var mergeResponse = await mergeTask.WaitAsync(TimeSpan.FromSeconds(30));
        var receiptResponse = await receiptTask.WaitAsync(TimeSpan.FromSeconds(30));
        gate.Enabled = false;
        receiptLock.Enabled = false;
        Assert.Equal(HttpStatusCode.OK, mergeResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, receiptResponse.StatusCode);
        Assert.Equal(financialSnapshot,
            await scope.Owner.Client.GetFromJsonAsync<BookingFinancialSnapshotDto>(snapshotPath));
        await using var verify = Fixture.CreateContext();
        var booking = await verify.ContextBookings.SingleAsync(x => x.Id == bookingId);
        Assert.Equal(source.Id, booking.CustomerId);
        Assert.Equal(survivor.Id, booking.IdentityCustomerId);
        Assert.Empty(await verify.Set<ManualBookingReceipt>().Where(x => x.BookingId == bookingId).ToArrayAsync());
        Assert.Empty(await verify.AuditEvents.Where(x => x.Action == "RecebimentoManual.Confirmado").ToArrayAsync());
    }

    [Fact]
    public async Task ConcurrentMergeAndProposalCreationLeaveOneSerializableOutcome()
    {
        var data = new ManualReceiptTestData(Fixture);
        var gate = new MergeAndProposalWriteGate();
        await using var api = data.Api(gate);
        using var scope = await data.Personal(api);
        var source = (await scope.Owner.Client.GetFromJsonAsync<ContextCustomerDto>(
            $"{Customers}/{scope.CustomerId}"))!;
        var survivor = (await (await scope.Owner.Client.PostAsJsonAsync(Customers, new
        {
            name = "Sobrevivente proposta",
            email = source.Email,
            mobile = source.Mobile
        })).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var bookingId = await data.Book(scope, "10:00", conclude: false);
        var review = await Review(scope.Owner.Client);
        var fields = new CustomerMergeFieldSources(survivor.Id, survivor.Id, survivor.Id, survivor.Id);
        var mergePreviewInput = new CustomerMergePreviewInput(review.ReviewFingerprint, survivor.Id, fields);
        var preview = (await (await Preview(scope.Owner.Client, review, mergePreviewInput))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<CustomerMergePreview>())!;

        gate.Enabled = true;
        var mergeTask = scope.Owner.Client.PostAsJsonAsync($"{Reviews}/{review.Id}/confirmar-unificacao",
            new CustomerMergeConfirmationInput(preview.ReviewFingerprint, preview.PreviewDigest,
                survivor.Id, fields));
        await gate.MergeReached.Task.WaitAsync(TimeSpan.FromSeconds(20));
        var proposalTask = scope.Owner.Client.PostAsJsonAsync(
            $"{scope.BookingsPath}/{bookingId}/propostas",
            new { date = scope.Date.AddDays(1), startTime = "11:00" });
        HttpResponseMessage mergeResponse;
        try
        {
            await gate.ProposalReached.Task.WaitAsync(TimeSpan.FromSeconds(20));
            gate.MergeRelease.TrySetResult();
            mergeResponse = await mergeTask.WaitAsync(TimeSpan.FromSeconds(30));
        }
        finally
        {
            gate.MergeRelease.TrySetResult();
            gate.ProposalRelease.TrySetResult();
        }
        var proposalResponse = await proposalTask.WaitAsync(TimeSpan.FromSeconds(30));
        gate.Enabled = false;
        Assert.Contains(mergeResponse.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict });
        Assert.Contains(proposalResponse.StatusCode, new[] { HttpStatusCode.Created, HttpStatusCode.Conflict });
        Assert.True(mergeResponse.StatusCode == HttpStatusCode.Conflict ||
            proposalResponse.StatusCode == HttpStatusCode.Conflict);

        await using var verify = Fixture.CreateContext();
        var persistedReview = await verify.CustomerDuplicateReviews.SingleAsync(x => x.Id == review.Id);
        var booking = await verify.ContextBookings.SingleAsync(x => x.Id == bookingId);
        var proposals = await verify.BookingChangeProposals.Where(x => x.BookingId == bookingId).ToArrayAsync();
        if (persistedReview.Status == CustomerDuplicateReviewStatus.Merged)
        {
            Assert.Equal(HttpStatusCode.OK, mergeResponse.StatusCode);
            Assert.Equal(survivor.Id, booking.IdentityCustomerId);
            Assert.Empty(proposals);
        }
        else
        {
            Assert.Equal(CustomerDuplicateReviewStatus.Pending, persistedReview.Status);
            Assert.Equal(HttpStatusCode.Conflict, mergeResponse.StatusCode);
            Assert.Equal(source.Id, booking.IdentityCustomerId);
            if (proposalResponse.StatusCode == HttpStatusCode.Created)
            {
                var proposal = Assert.Single(proposals);
                Assert.Equal(source.Id, proposal.CustomerId);
                Assert.Equal(source.Id, proposal.IdentityCustomerId);
                Assert.Equal(BookingProposalStatus.Pending, proposal.Status);
            }
            else Assert.Empty(proposals);
        }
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

    private sealed class FixedClock(DateTimeOffset instant) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => instant;
    }

    private sealed class MergeWriteGate : SaveChangesInterceptor
    {
        private int _entered;
        public bool Enabled { get; set; }
        public TaskCompletionSource MergeReached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource MergeRelease { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Enabled && eventData.Context!.ChangeTracker.Entries<CustomerDuplicateReview>().Any(x =>
                    x.State == EntityState.Modified && x.Entity.Status == CustomerDuplicateReviewStatus.Merged) &&
                Interlocked.Exchange(ref _entered, 1) == 0)
            {
                MergeReached.TrySetResult();
                await MergeRelease.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            }
            return result;
        }
    }

    private sealed class MergeAndProposalWriteGate : SaveChangesInterceptor
    {
        private int _mergeEntered;
        private int _proposalEntered;
        public bool Enabled { get; set; }
        public TaskCompletionSource MergeReached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource MergeRelease { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ProposalReached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ProposalRelease { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!Enabled) return result;
            var context = eventData.Context!;
            if (context.ChangeTracker.Entries<CustomerDuplicateReview>().Any(x =>
                    x.State == EntityState.Modified && x.Entity.Status == CustomerDuplicateReviewStatus.Merged) &&
                Interlocked.Exchange(ref _mergeEntered, 1) == 0)
            {
                MergeReached.TrySetResult();
                await MergeRelease.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            }
            if (context.ChangeTracker.Entries<BookingChangeProposal>().Any(x => x.State == EntityState.Added) &&
                Interlocked.Exchange(ref _proposalEntered, 1) == 0)
            {
                ProposalReached.TrySetResult();
                await ProposalRelease.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            }
            return result;
        }
    }

    private sealed class BookingShareLockObserver : DbCommandInterceptor
    {
        public bool Enabled { get; set; }
        public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Enabled && command.CommandText.Contains("FROM \"AgendamentosContextuais\"", StringComparison.Ordinal) &&
                command.CommandText.Contains("FOR SHARE", StringComparison.Ordinal))
                Reached.TrySetResult();
            return ValueTask.FromResult(result);
        }
    }

    private static async Task AssertPostgresConstraintFailureAsync(Func<Task> operation)
    {
        var error = await Assert.ThrowsAnyAsync<Exception>(operation);
        var postgres = ExceptionChain(error).FirstOrDefault(x => x is PostgresException);
        Assert.Equal(PostgresErrorCodes.CheckViolation, Assert.IsType<PostgresException>(postgres).SqlState);
    }

    private static IEnumerable<Exception> ExceptionChain(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
            yield return current;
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

    private async Task<byte[]> ProtectedSnapshot(Guid[] bookingIds, Guid[] customerIds, Guid receiptBookingId)
    {
        await using var db = Fixture.CreateContext();
        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            bookings = await db.ContextBookings.AsNoTracking().Where(x => bookingIds.Contains(x.Id)).OrderBy(x => x.Id)
                .Select(x => new
                {
                    x.Id,
                    x.CustomerId,
                    x.Status,
                    x.StartsAtUtc,
                    x.EndsAtUtc,
                    x.CustomerLinkHash,
                    x.ServiceId,
                    x.ServiceName,
                    x.DurationMinutes,
                    x.Price,
                    x.Date,
                    x.StartTime,
                    x.EndTime,
                    x.SeriesId,
                    x.SeriesIndex,
                    x.AllowCustomerOverlap,
                    x.CancelledAtUtc,
                    x.LateCancellation
                })
                .ToArrayAsync(),
            proposals = await db.BookingChangeProposals.AsNoTracking().Where(x => bookingIds.Contains(x.BookingId))
                .OrderBy(x => x.Id).Select(x => new
                {
                    x.Id,
                    x.BookingId,
                    x.CustomerId,
                    x.Status,
                    x.StartsAtUtc,
                    x.EndsAtUtc,
                    x.OriginalStartsAtUtc,
                    x.OriginalEndsAtUtc,
                    x.CreatedAtUtc,
                    x.ExpiresAtUtc,
                    x.DecidedAtUtc,
                    x.ProfessionalId,
                    x.SpaceId
                }).ToArrayAsync(),
            notifications = await db.NotificationJobs.AsNoTracking().Where(x => customerIds.Contains(x.CustomerId))
                .OrderBy(x => x.Id).Select(x => new
                {
                    x.Id,
                    x.CustomerId,
                    x.BookingId,
                    x.ProposalId,
                    x.SeriesId,
                    x.Status,
                    x.Kind,
                    x.RecipientEmail,
                    x.Subject,
                    x.Body,
                    x.DueAtUtc,
                    x.NextAttemptAtUtc,
                    x.BookingStartsAtUtc,
                    x.AttemptCount,
                    x.ManualRetryCount,
                    x.FailureCode,
                    x.CapturedAtUtc
                })
                .ToArrayAsync(),
            inbox = await db.LocalInboxEntries.AsNoTracking().Where(x => db.NotificationJobs.Any(n =>
                    n.Id == x.JobId && customerIds.Contains(n.CustomerId))).OrderBy(x => x.JobId)
                .Select(x => new
                {
                    x.JobId,
                    x.CapturedAtUtc
                }).ToArrayAsync(),
            receipt = await db.Set<ManualBookingReceipt>().AsNoTracking().Where(x => x.BookingId == receiptBookingId)
                .Select(x => new
                {
                    x.Id,
                    x.CommandId,
                    x.ActorId,
                    x.BookingId,
                    x.PersonalOwnerId,
                    x.CompanyId,
                    x.ReceiverKind,
                    x.ReceiverUserId,
                    x.ReceiverName,
                    x.FinancialOwnerUserId,
                    x.OriginalProfessionalId,
                    x.CustomerId,
                    x.CustomerName,
                    x.ServiceId,
                    x.ServiceName,
                    x.PriceCents,
                    x.Currency,
                    x.SnapshotState,
                    x.FinancialTermsVersionId,
                    x.ConfirmedAtUtc
                })
                .SingleAsync(),
            financialSnapshot = await db.Set<BookingFinancialSnapshot>().AsNoTracking()
                .Where(x => x.BookingId == receiptBookingId).Select(x => new
                {
                    x.BookingId,
                    x.State,
                    x.OriginalServiceDate,
                    x.PriceCents,
                    x.PersonalOwnerId,
                    x.CompanyId,
                    x.OriginalProfessionalId,
                    x.MembershipId,
                    x.AgreementInvitationId,
                    x.FinancialTermsVersionId,
                    x.FinancialTermsVersionNumber,
                    x.FinancialTermsEffectiveFrom,
                    x.RequiresAbsenceApproval,
                    x.Currency,
                    x.RentCents,
                    x.RentPeriod,
                    x.CommissionPercent,
                    x.CommissionBasis,
                    x.SettlementPeriod,
                    x.CapturedById,
                    x.CapturedAtUtc
                })
                .SingleAsync()
        });
    }
}

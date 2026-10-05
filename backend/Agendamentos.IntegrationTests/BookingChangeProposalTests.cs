using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Communications;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Agendamentos.IntegrationTests;

public sealed class BookingChangeProposalTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static async Task<HttpClient> User(TestApi api)
    {
        var (_, email, password) = await api.AccountAsync();
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        return client;
    }

    private static async Task<(ContextCustomerDto Customer, ContextServiceDto Service)> Catalog(
        HttpClient client, string suffix)
    {
        var customer = (await (await client.PostAsJsonAsync("/api/v2/particular/clientes", new
        {
            name = "Cliente " + suffix,
            email = suffix + "@example.test",
            mobile = "11999999999"
        })).Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await client.PostAsJsonAsync("/api/v2/particular/servicos", new
        {
            name = "Consulta " + suffix,
            durationMinutes = 30,
            price = 50m
        })).Content.ReadFromJsonAsync<ContextServiceDto>())!;
        return (customer, service);
    }

    [Fact]
    public async Task CustomerAcceptsAlternativeWhileOriginalRemainsUntilDecision()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await User(api);
        using var outsider = await User(api);
        using var customerBrowser = api.CreateClient();
        var (customer, service) = await Catalog(owner, "proposta-a");
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        var alternative = date.AddDays(1);
        var booking = (await (await owner.PostAsJsonAsync("/api/v2/particular/agendamentos", new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            date,
            startTime = "10:00"
        })).Content.ReadFromJsonAsync<ContextBookingDto>())!;
        var path = $"/api/v2/particular/agendamentos/{booking.Id}/propostas";
        Assert.Null((await owner.GetFromJsonAsync<BookingProposalLookupDto>(path))!.Proposal);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync(path)).StatusCode);
        var created = await owner.PostAsJsonAsync(path, new { date = alternative, startTime = "11:00" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var proposal = (await created.Content.ReadFromJsonAsync<BookingChangeProposalDto>())!;
        Assert.Equal(BookingProposalStatus.Pending.ToString(), proposal.Status);
        Assert.Equal(date, proposal.OriginalDate);
        Assert.Equal(alternative, proposal.ProposedDate);
        await using (var scope = api.Services.CreateAsyncScope())
            Assert.Equal(2, await scope.ServiceProvider.GetRequiredService<LocalNotificationDispatcher>()
                .ProcessDueAsync(10, default));
        await using (var captured = Fixture.CreateContext())
            Assert.Single(await captured.LocalInboxEntries.Where(x =>
                x.Job.Kind == NotificationKind.ChangeProposed &&
                x.Job.ProposalId == proposal.Id).ToArrayAsync());
        Assert.Equal(HttpStatusCode.Conflict,
            (await owner.PostAsJsonAsync(path, new { date = alternative, startTime = "12:00" })).StatusCode);
        await using (var before = Fixture.CreateContext())
        {
            Assert.Equal(date, await before.ContextBookings.Where(x => x.Id == booking.Id)
                .Select(x => x.Date).SingleAsync());
            Assert.Equal(1, await before.ContextBookings.CountAsync(x => x.Id == booking.Id));
        }
        var link = (await (await owner.PostAsync(
            $"/api/v2/particular/agendamentos/{booking.Id}/link-cliente", null))
            .Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        await using (var content = Fixture.CreateContext())
            Assert.DoesNotContain(link.Token, await content.NotificationJobs
                .Where(x => x.ProposalId == proposal.Id).Select(x => x.Body).SingleAsync());
        var details = (await (await customerBrowser.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/consultar", new { link.Token }))
            .Content.ReadFromJsonAsync<CustomerBookingViewDto>())!;
        Assert.Equal(alternative, details.Proposal!.Date);
        Assert.Equal(date, details.Date);
        Assert.Equal(HttpStatusCode.OK, (await customerBrowser.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/proposta/aceitar", new { link.Token })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await customerBrowser.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/consultar", new { link.Token })).StatusCode);
        await using var after = Fixture.CreateContext();
        Assert.Equal(alternative, await after.ContextBookings.Where(x => x.Id == booking.Id)
            .Select(x => x.Date).SingleAsync());
        Assert.Equal(BookingProposalStatus.Accepted, await after.BookingChangeProposals
            .Where(x => x.Id == proposal.Id).Select(x => x.Status).SingleAsync());
        Assert.Equal(NotificationStatus.Captured, await after.NotificationJobs
            .Where(x => x.ProposalId == proposal.Id).Select(x => x.Status).SingleAsync());
        Assert.Equal(1, await after.ContextBookings.CountAsync(x => x.Id == booking.Id));
    }

    [Fact]
    public async Task AlternativeBlocksOrdinaryBookingUntilCustomerRejects()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await User(api);
        using var customerBrowser = api.CreateClient();
        var (customer, service) = await Catalog(owner, "proposta-b");
        var otherCustomer = (await (await owner.PostAsJsonAsync("/api/v2/particular/clientes", new
        {
            name = "Outro cliente",
            email = "outro-proposta@example.test",
            mobile = "11999999999"
        })).Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        var bookingPath = "/api/v2/particular/agendamentos";
        var booking = (await (await owner.PostAsJsonAsync(bookingPath, new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            date,
            startTime = "10:00"
        })).Content.ReadFromJsonAsync<ContextBookingDto>())!;
        var path = $"{bookingPath}/{booking.Id}/propostas";
        (await owner.PostAsJsonAsync(path, new { date, startTime = "11:00" }))
            .EnsureSuccessStatusCode();
        var attempt = new
        {
            customerId = otherCustomer.Id,
            serviceId = service.Id,
            date,
            startTime = "11:00"
        };
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(bookingPath, attempt)).StatusCode);
        var link = (await (await owner.PostAsync($"{bookingPath}/{booking.Id}/link-cliente", null))
            .Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        Assert.Equal(HttpStatusCode.OK, (await customerBrowser.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/proposta/recusar", new { link.Token })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await owner.PostAsJsonAsync(bookingPath, attempt)).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.Equal(date, await db.ContextBookings.Where(x => x.Id == booking.Id)
            .Select(x => x.Date).SingleAsync());
        Assert.Equal(BookingProposalStatus.Rejected, await db.BookingChangeProposals
            .Where(x => x.BookingId == booking.Id).Select(x => x.Status).SingleAsync());
    }

    [Fact]
    public async Task ExpiredProposalReleasesHoldAndKeepsOriginal()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await User(api);
        using var customerBrowser = api.CreateClient();
        var (customer, service) = await Catalog(owner, "proposta-expira");
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        var bookingPath = "/api/v2/particular/agendamentos";
        var booking = (await (await owner.PostAsJsonAsync(bookingPath, new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            date,
            startTime = "10:00"
        })).Content.ReadFromJsonAsync<ContextBookingDto>())!;
        var path = $"{bookingPath}/{booking.Id}/propostas";
        var proposal = (await (await owner.PostAsJsonAsync(path,
            new { date, startTime = "11:00" })).Content
            .ReadFromJsonAsync<BookingChangeProposalDto>())!;
        var link = (await (await owner.PostAsync($"{bookingPath}/{booking.Id}/link-cliente", null))
            .Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        await using (var db = Fixture.CreateContext())
        {
            var row = await db.BookingChangeProposals.SingleAsync(x => x.Id == proposal.Id);
            row.CreatedAtUtc = DateTime.UtcNow.AddDays(-2);
            row.ExpiresAtUtc = DateTime.UtcNow.AddSeconds(-1);
            await db.SaveChangesAsync();
        }
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var worker = ActivatorUtilities.CreateInstance<BookingProposalExpiryWorker>(scope.ServiceProvider);
            Assert.Equal(1, await worker.ExpireDueAsync(default));
        }
        Assert.Equal(HttpStatusCode.Conflict, (await customerBrowser.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/proposta/aceitar", new { link.Token })).StatusCode);
        var second = await owner.PostAsJsonAsync(path, new { date, startTime = "11:00" });
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        await using var evidence = Fixture.CreateContext();
        Assert.Equal(date, await evidence.ContextBookings.Where(x => x.Id == booking.Id)
            .Select(x => x.Date).SingleAsync());
        Assert.Equal(BookingProposalStatus.Expired, await evidence.BookingChangeProposals
            .Where(x => x.Id == proposal.Id).Select(x => x.Status).SingleAsync());
        Assert.Equal(NotificationStatus.Cancelled, await evidence.NotificationJobs
            .Where(x => x.ProposalId == proposal.Id).Select(x => x.Status).SingleAsync());
    }

    [Fact]
    public async Task CompanyProposalRequiresAccessAndCustomerAcceptance()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await User(api);
        var (professionalUser, email, password) = await api.AccountAsync();
        using var professional = api.CreateClient();
        professional.DefaultRequestHeaders.Authorization = new("Bearer",
            await api.LoginAsync(professional, email, password));
        using var outsider = await User(api);
        using var customerBrowser = api.CreateClient();
        var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas",
            new { nome = "Propostas QA" })).Content.ReadFromJsonAsync<EmpresaDto>())!;
        var space = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos",
            new { nome = "Sala" })).Content.ReadFromJsonAsync<EspacoDto>())!;
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        await using (var db = Fixture.CreateContext())
        {
            var row = await db.Empresas.SingleAsync(x => x.Id == company.Id);
            row.PilotoAtivo = true;
            await db.SaveChangesAsync();
        }
        var invitation = (await (await owner.PostAsJsonAsync(
            $"/api/v2/convites-empresa/empresa/{company.Id}", new
            {
                email,
                role = "Profissional",
                periods = new[] { new { spaceId = space.Id,
                    dayOfWeek = (int)date.DayOfWeek, startsAt = "08:00", endsAt = "16:00" } }
            })).Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        (await professional.PostAsync($"/api/v2/convites-empresa/{invitation.Id}/aceitar", null))
            .EnsureSuccessStatusCode();
        var customer = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/clientes",
            new
            {
                name = "Cliente proposta empresa",
                email = "proposta-empresa@example.test",
                mobile = "11999999999"
            })).Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/servicos",
            new { name = "Consulta empresa", durationMinutes = 30, price = 50m }))
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var basePath = $"/api/v2/empresas/{company.Id}/agendamentos";
        var booking = (await (await owner.PostAsJsonAsync(basePath, new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            professionalId = professionalUser.Id,
            spaceId = space.Id,
            date,
            startTime = "10:00"
        })).Content.ReadFromJsonAsync<CompanyBookingDto>())!;
        var path = $"{basePath}/{booking.Id}/propostas";
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Created,
            (await professional.PostAsJsonAsync(path, new { date, startTime = "11:00" })).StatusCode);
        var otherCustomer = (await (await owner.PostAsJsonAsync(
            $"/api/v2/empresas/{company.Id}/clientes", new
            {
                name = "Outro cliente da empresa",
                email = "outro-proposta-empresa@example.test",
                mobile = "11999999999"
            })).Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(basePath, new
        {
            customerId = otherCustomer.Id,
            serviceId = service.Id,
            professionalId = professionalUser.Id,
            spaceId = space.Id,
            date,
            startTime = "11:00"
        })).StatusCode);
        var link = (await (await owner.PostAsync($"{basePath}/{booking.Id}/link-cliente", null))
            .Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        await using (var db = Fixture.CreateContext())
        {
            var row = await db.Empresas.SingleAsync(x => x.Id == company.Id);
            row.PilotoAtivo = false;
            var membership = await db.VinculosEmpresa.SingleAsync(x => x.EmpresaId == company.Id &&
                x.UsuarioId == professionalUser.Id);
            membership.Estado = EstadoVinculo.Encerrado;
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Conflict, (await customerBrowser.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/proposta/aceitar", new { link.Token })).StatusCode);
        await using (var db = Fixture.CreateContext())
        {
            var membership = await db.VinculosEmpresa.SingleAsync(x => x.EmpresaId == company.Id &&
                x.UsuarioId == professionalUser.Id);
            membership.Estado = EstadoVinculo.Ativo;
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.OK, (await customerBrowser.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/proposta/aceitar", new { link.Token })).StatusCode);
        await using var evidence = Fixture.CreateContext();
        Assert.Equal(new TimeOnly(11, 0), await evidence.ContextBookings.Where(x => x.Id == booking.Id)
            .Select(x => x.StartTime).SingleAsync());
        Assert.Equal(company.Id, await evidence.ContextBookings.Where(x => x.Id == booking.Id)
            .Select(x => x.CompanyId).SingleAsync());
    }

    [Fact]
    public async Task ConcurrentProposalAndOrdinaryBookingNeverClaimSameSlot()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await User(api);
        var (customer, service) = await Catalog(owner, "proposta-corrida");
        var other = (await (await owner.PostAsJsonAsync("/api/v2/particular/clientes", new
        {
            name = "Outro cliente da corrida",
            email = "outro-corrida@example.test",
            mobile = "11999999999"
        })).Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(4));
        var basePath = "/api/v2/particular/agendamentos";
        var original = (await (await owner.PostAsJsonAsync(basePath, new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            date,
            startTime = "10:00"
        })).Content.ReadFromJsonAsync<ContextBookingDto>())!;
        var responses = await Task.WhenAll(
            owner.PostAsJsonAsync($"{basePath}/{original.Id}/propostas",
                new { date, startTime = "11:00" }),
            owner.PostAsJsonAsync(basePath, new
            {
                customerId = other.Id,
                serviceId = service.Id,
                date,
                startTime = "11:00"
            }));
        Assert.Equal(1, responses.Count(x => x.StatusCode == HttpStatusCode.Created));
        Assert.Equal(1, responses.Count(x => x.StatusCode == HttpStatusCode.Conflict));
        await using var db = Fixture.CreateContext();
        var booked = await db.ContextBookings.CountAsync(x => x.Id != original.Id &&
            x.Date == date && x.StartTime == new TimeOnly(11, 0) &&
            x.Status == ContextBookingStatus.Agendado);
        var held = await db.BookingChangeProposals.CountAsync(x => x.BookingId == original.Id &&
            x.Status == BookingProposalStatus.Pending);
        Assert.Equal(1, booked + held);
    }

    [Fact]
    public async Task OperatorRevokesProposalWithoutCancellingOriginal()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await User(api);
        using var customerBrowser = api.CreateClient();
        var (customer, service) = await Catalog(owner, "proposta-revoga");
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        var basePath = "/api/v2/particular/agendamentos";
        var booking = (await (await owner.PostAsJsonAsync(basePath, new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            date,
            startTime = "10:00"
        })).Content.ReadFromJsonAsync<ContextBookingDto>())!;
        var path = $"{basePath}/{booking.Id}/propostas";
        (await owner.PostAsJsonAsync(path, new { date, startTime = "11:00" }))
            .EnsureSuccessStatusCode();
        var link = (await (await owner.PostAsync($"{basePath}/{booking.Id}/link-cliente", null))
            .Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        Assert.Equal(HttpStatusCode.OK, (await owner.PostAsync(path + "/revogar", null)).StatusCode);
        var view = (await (await customerBrowser.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/consultar", new { link.Token }))
            .Content.ReadFromJsonAsync<CustomerBookingViewDto>())!;
        Assert.Null(view.Proposal);
        Assert.Equal(HttpStatusCode.Conflict, (await customerBrowser.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/proposta/aceitar", new { link.Token })).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.Equal(ContextBookingStatus.Agendado, await db.ContextBookings
            .Where(x => x.Id == booking.Id).Select(x => x.Status).SingleAsync());
        Assert.Equal(BookingProposalStatus.Invalidated, await db.BookingChangeProposals
            .Where(x => x.BookingId == booking.Id).Select(x => x.Status).SingleAsync());
        Assert.Equal(NotificationStatus.Cancelled, await db.NotificationJobs
            .Where(x => x.ProposalId != null).Select(x => x.Status).SingleAsync());
    }

    [Fact]
    public async Task CustomerCancellationInvalidatesProposalAndReleasesAlternative()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await User(api);
        using var customerBrowser = api.CreateClient();
        var (customer, service) = await Catalog(owner, "proposta-cancela");
        var other = (await (await owner.PostAsJsonAsync("/api/v2/particular/clientes", new
        {
            name = "Outro após cancelamento",
            email = "outro-cancela@example.test",
            mobile = "11999999999"
        })).Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        var basePath = "/api/v2/particular/agendamentos";
        var booking = (await (await owner.PostAsJsonAsync(basePath, new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            date,
            startTime = "10:00"
        })).Content.ReadFromJsonAsync<ContextBookingDto>())!;
        (await owner.PostAsJsonAsync($"{basePath}/{booking.Id}/propostas",
            new { date, startTime = "11:00" })).EnsureSuccessStatusCode();
        var link = (await (await owner.PostAsync($"{basePath}/{booking.Id}/link-cliente", null))
            .Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        Assert.Equal(HttpStatusCode.OK, (await customerBrowser.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/cancelar", new { link.Token })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await owner.PostAsJsonAsync(basePath, new
        {
            customerId = other.Id,
            serviceId = service.Id,
            date,
            startTime = "11:00"
        })).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.Equal(BookingProposalStatus.Invalidated, await db.BookingChangeProposals
            .Where(x => x.BookingId == booking.Id).Select(x => x.Status).SingleAsync());
        Assert.Equal(ContextBookingStatus.Cancelado, await db.ContextBookings
            .Where(x => x.Id == booking.Id).Select(x => x.Status).SingleAsync());
    }

    [Fact]
    public async Task AcceptanceAndRevocationCannotBothDecideTheSameProposal()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await User(api);
        using var customerBrowser = api.CreateClient();
        var (customer, service) = await Catalog(owner, "proposta-decisao");
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        var alternative = date.AddDays(1);
        var basePath = "/api/v2/particular/agendamentos";
        var booking = (await (await owner.PostAsJsonAsync(basePath, new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            date,
            startTime = "10:00"
        })).Content.ReadFromJsonAsync<ContextBookingDto>())!;
        var proposalPath = $"{basePath}/{booking.Id}/propostas";
        (await owner.PostAsJsonAsync(proposalPath, new
        {
            date = alternative,
            startTime = "11:00"
        })).EnsureSuccessStatusCode();
        var link = (await (await owner.PostAsync($"{basePath}/{booking.Id}/link-cliente", null))
            .Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        var outcomes = await Task.WhenAll(
            owner.PostAsync(proposalPath + "/revogar", null),
            customerBrowser.PostAsJsonAsync("/api/v2/cliente/atendimento/proposta/aceitar",
                new { link.Token }));
        Assert.Equal(1, outcomes.Count(x => x.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, outcomes.Count(x => x.StatusCode is HttpStatusCode.Conflict or
            HttpStatusCode.NotFound));
        await using var db = Fixture.CreateContext();
        var decision = await db.BookingChangeProposals.Where(x => x.BookingId == booking.Id)
            .Select(x => x.Status).SingleAsync();
        var finalDate = await db.ContextBookings.Where(x => x.Id == booking.Id)
            .Select(x => x.Date).SingleAsync();
        Assert.Equal(decision == BookingProposalStatus.Accepted ? alternative : date, finalDate);
        Assert.Contains(decision, new[] { BookingProposalStatus.Accepted,
            BookingProposalStatus.Invalidated });
    }

    [Fact]
    public async Task CompanyTransferKeepsOriginalUntilCustomerAcceptsNewProfessionalAndSpace()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await User(api);
        var (firstUser, firstEmail, firstPassword) = await api.AccountAsync();
        var (secondUser, secondEmail, secondPassword) = await api.AccountAsync();
        using var first = api.CreateClient();
        using var second = api.CreateClient();
        using var customerBrowser = api.CreateClient();
        first.DefaultRequestHeaders.Authorization = new("Bearer",
            await api.LoginAsync(first, firstEmail, firstPassword));
        second.DefaultRequestHeaders.Authorization = new("Bearer",
            await api.LoginAsync(second, secondEmail, secondPassword));
        var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas",
            new { nome = "Transferência QA" })).Content.ReadFromJsonAsync<EmpresaDto>())!;
        var firstSpace = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos",
            new { nome = "Sala original" })).Content.ReadFromJsonAsync<EspacoDto>())!;
        var secondSpace = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos",
            new { nome = "Sala alternativa" })).Content.ReadFromJsonAsync<EspacoDto>())!;
        await using (var db = Fixture.CreateContext())
        {
            var row = await db.Empresas.SingleAsync(x => x.Id == company.Id);
            row.PilotoAtivo = true;
            await db.SaveChangesAsync();
        }
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(4));
        foreach (var (member, email, space) in new[]
        {
            (first, firstEmail, firstSpace.Id),
            (second, secondEmail, secondSpace.Id)
        })
        {
            var invite = (await (await owner.PostAsJsonAsync(
                $"/api/v2/convites-empresa/empresa/{company.Id}", new
                {
                    email,
                    role = "Profissional",
                    periods = new[] { new { spaceId = space,
                        dayOfWeek = (int)date.DayOfWeek, startsAt = "08:00", endsAt = "16:00" } }
                })).Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
            (await member.PostAsync($"/api/v2/convites-empresa/{invite.Id}/aceitar", null))
                .EnsureSuccessStatusCode();
        }
        var customer = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/clientes",
            new
            {
                name = "Cliente transferência",
                email = "transferencia@example.test",
                mobile = "11999999999"
            })).Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/servicos",
            new { name = "Consulta central", durationMinutes = 30, price = 85m }))
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var basePath = $"/api/v2/empresas/{company.Id}/agendamentos";
        var booking = (await (await owner.PostAsJsonAsync(basePath, new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            professionalId = firstUser.Id,
            spaceId = firstSpace.Id,
            date,
            startTime = "10:00"
        })).Content.ReadFromJsonAsync<CompanyBookingDto>())!;
        var proposalPath = $"{basePath}/{booking.Id}/propostas";
        var change = new
        {
            date,
            startTime = "10:00",
            professionalId = secondUser.Id,
            spaceId = secondSpace.Id
        };
        Assert.Equal(HttpStatusCode.NotFound,
            (await first.PostAsJsonAsync(proposalPath, change)).StatusCode);
        var response = await owner.PostAsJsonAsync(proposalPath, change);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var proposal = (await response.Content.ReadFromJsonAsync<BookingChangeProposalDto>())!;
        Assert.Equal(firstUser.Id, proposal.OriginalProfessionalId);
        Assert.Equal(firstSpace.Id, proposal.OriginalSpaceId);
        Assert.Equal(secondUser.Id, proposal.ProfessionalId);
        Assert.Equal(secondSpace.Id, proposal.SpaceId);
        var otherCustomer = (await (await owner.PostAsJsonAsync(
            $"/api/v2/empresas/{company.Id}/clientes", new
            {
                name = "Outro cliente transferência",
                email = "outro-transferencia@example.test",
                mobile = "11999999999"
            })).Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(basePath, new
        {
            customerId = otherCustomer.Id,
            serviceId = service.Id,
            professionalId = secondUser.Id,
            spaceId = secondSpace.Id,
            date,
            startTime = "10:00"
        })).StatusCode);
        await using (var before = Fixture.CreateContext())
        {
            var original = await before.ContextBookings.SingleAsync(x => x.Id == booking.Id);
            Assert.Equal(firstUser.Id, original.ProfessionalId);
            Assert.Equal(firstSpace.Id, original.SpaceId);
        }
        var link = (await (await owner.PostAsync($"{basePath}/{booking.Id}/link-cliente", null))
            .Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        var details = (await (await customerBrowser.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/consultar", new { link.Token }))
            .Content.ReadFromJsonAsync<CustomerBookingViewDto>())!;
        Assert.Equal(firstUser.Nome, details.ProfessionalName);
        Assert.Equal(firstSpace.Nome, details.SpaceName);
        Assert.Equal(secondUser.Nome, details.Proposal!.ProfessionalName);
        Assert.Equal(secondSpace.Nome, details.Proposal.SpaceName);
        await using (var changedPolicy = Fixture.CreateContext())
        {
            var row = await changedPolicy.Empresas.SingleAsync(x => x.Id == company.Id);
            row.ModoCatalogo = ModoCatalogo.PorProfissional;
            await changedPolicy.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Conflict, (await customerBrowser.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/proposta/aceitar", new { link.Token })).StatusCode);
        await using (var restoredPolicy = Fixture.CreateContext())
        {
            var row = await restoredPolicy.Empresas.SingleAsync(x => x.Id == company.Id);
            row.ModoCatalogo = ModoCatalogo.Centralizado;
            await restoredPolicy.SaveChangesAsync();
        }
        await using (var unavailableTarget = Fixture.CreateContext())
        {
            var row = await unavailableTarget.Users.SingleAsync(x => x.Id == secondUser.Id);
            row.AccessEnabled = false;
            await unavailableTarget.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Conflict, (await customerBrowser.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/proposta/aceitar", new { link.Token })).StatusCode);
        await using (var restoredTarget = Fixture.CreateContext())
        {
            var row = await restoredTarget.Users.SingleAsync(x => x.Id == secondUser.Id);
            row.AccessEnabled = true;
            await restoredTarget.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.OK, (await customerBrowser.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/proposta/aceitar", new { link.Token })).StatusCode);
        await using var after = Fixture.CreateContext();
        var transferred = await after.ContextBookings.SingleAsync(x => x.Id == booking.Id);
        Assert.Equal(secondUser.Id, transferred.ProfessionalId);
        Assert.Equal(secondSpace.Id, transferred.SpaceId);
        Assert.Equal(HttpStatusCode.NotFound, (await first.GetAsync($"{basePath}/{booking.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await second.GetAsync($"{basePath}/{booking.Id}")).StatusCode);
        Assert.Equal(booking.Price, transferred.Price);
        Assert.Equal(booking.DurationMinutes, transferred.DurationMinutes);
        Assert.True(await after.AuditEvents.AnyAsync(x => x.ResourceId == booking.Id &&
            x.Action == "AgendamentoEmpresa.Transferido"));
        Assert.True(await after.NotificationJobs.AnyAsync(x => x.BookingId == booking.Id &&
            x.Subject == "Atendimento alterado" && x.Body.Contains(secondUser.Nome) &&
            x.Body.Contains(secondSpace.Nome)));
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(proposalPath, new
        {
            date,
            startTime = "11:00",
            professionalId = firstUser.Id,
            spaceId = secondSpace.Id
        })).StatusCode);
        var companyRow = await after.Empresas.SingleAsync(x => x.Id == company.Id);
        companyRow.ModoCatalogo = ModoCatalogo.PorProfissional;
        await after.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(proposalPath, new
        {
            date,
            startTime = "11:00",
            professionalId = firstUser.Id,
            spaceId = firstSpace.Id
        })).StatusCode);
    }
}

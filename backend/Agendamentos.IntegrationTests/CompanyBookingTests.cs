using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.IntegrationTests;

public sealed class CompanyBookingTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static async Task<(HttpClient Client, Guid Id, string Email)> User(TestApi api)
    {
        var (user, email, password) = await api.AccountAsync();
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        return (client, user.Id, email);
    }

    private async Task<(EmpresaDto Company, EspacoDto First, EspacoDto Second)> Company(HttpClient owner)
    {
        var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Salão" }))
            .Content.ReadFromJsonAsync<EmpresaDto>())!;
        var first = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos",
            new { nome = "Cadeira 1" })).Content.ReadFromJsonAsync<EspacoDto>())!;
        var second = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos",
            new { nome = "Cadeira 2" })).Content.ReadFromJsonAsync<EspacoDto>())!;
        await using var db = Fixture.CreateContext();
        var row = await db.Empresas.SingleAsync(x => x.Id == company.Id);
        row.AssinaturaAtiva = true;
        await db.SaveChangesAsync();
        return (company, first, second);
    }

    private static async Task Join(HttpClient owner, HttpClient professional, Guid companyId,
        string email, Guid spaceId, int day)
    {
        var response = await owner.PostAsJsonAsync($"/api/v2/convites-empresa/empresa/{companyId}", new
        {
            email,
            role = "Profissional",
            periods = new[] { new { spaceId, dayOfWeek = day, startsAt = "08:00", endsAt = "15:00" } }
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var invitation = (await response.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        (await professional.PostAsync($"/api/v2/convites-empresa/{invitation.Id}/aceitar", null))
            .EnsureSuccessStatusCode();
    }

    private static object Booking(Guid customerId, Guid serviceId, Guid professionalId, Guid spaceId,
        DateOnly date, string startTime, bool confirmSimultaneous = false) => new
        {
            customerId,
            serviceId,
            professionalId,
            spaceId,
            date,
            startTime,
            confirmSimultaneous
        };

    private static object Series(Guid customerId, Guid serviceId, Guid professionalId, Guid spaceId,
        params DateOnly[] dates) => new
        {
            customerId,
            serviceId,
            professionalId,
            spaceId,
            occurrences = dates.Select(date => new { date, startTime = "10:00" }).ToArray()
        };

    [Fact]
    public async Task SpaceCannotBeDisabledWithAcceptedPeriodOrFutureBooking()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _, _) = await User(api);
        var (professional, professionalId, email) = await User(api);
        using var ownerClient = owner;
        using var professionalClient = professional;
        var (company, chair, _) = await Company(owner);
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(35));
        await Join(owner, professional, company.Id, email, chair.Id, (int)date.DayOfWeek);
        var spacePath = $"/api/v2/empresas/{company.Id}/espacos/{chair.Id}";
        var disable = new { nome = chair.Nome, ativo = false };
        Assert.Equal(HttpStatusCode.Conflict,
            (await owner.PutAsJsonAsync(spacePath, disable)).StatusCode);

        var customer = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/clientes",
            new { name = "Cliente", email = "booking-space@example.test", mobile = "11977777777" }))
            .Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/servicos",
            new { name = "Corte", durationMinutes = 30, price = 55m }))
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var bookingPath = $"/api/v2/empresas/{company.Id}/agendamentos";
        var booked = (await (await owner.PostAsJsonAsync(bookingPath,
            Booking(customer.Id, service.Id, professionalId, chair.Id, date, "10:00")))
            .Content.ReadFromJsonAsync<CompanyBookingDto>())!;

        // Simula o encerramento futuro do vínculo; o atendimento já assumido continua protegido.
        await using (var db = Fixture.CreateContext())
        {
            var member = await db.VinculosEmpresa.SingleAsync(x => x.EmpresaId == company.Id &&
                x.UsuarioId == professionalId);
            member.Estado = EstadoVinculo.Encerrado;
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Conflict,
            (await owner.PutAsJsonAsync(spacePath, disable)).StatusCode);
        (await owner.PutAsync($"{bookingPath}/{booked.Id}/cancelar", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK,
            (await owner.PutAsJsonAsync(spacePath, disable)).StatusCode);
        await using var evidence = Fixture.CreateContext();
        Assert.True(await evidence.ContextBookings.AnyAsync(x => x.Id == booked.Id &&
            x.Status == ContextBookingStatus.Cancelado));
        Assert.True(await evidence.EspacosEmpresa.AnyAsync(x => x.Id == chair.Id && !x.Ativo));
    }

    [Fact]
    public async Task CompanySeriesShowsEachConflictAndCreatesAllDatesTogether()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _, _) = await User(api);
        var (professional, professionalId, email) = await User(api);
        var (outsider, _, _) = await User(api);
        using var ownerClient = owner;
        using var professionalClient = professional;
        using var outsiderClient = outsider;
        var (company, chair, _) = await Company(owner);
        var first = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(35));
        var second = first.AddDays(7);
        await Join(owner, professional, company.Id, email, chair.Id, (int)first.DayOfWeek);
        var customer = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/clientes",
            new { name = "Cliente", email = "serie@empresa.test", mobile = "11977777777" }))
            .Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/servicos",
            new { name = "Corte", durationMinutes = 30, price = 55m }))
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var path = $"/api/v2/empresas/{company.Id}/agendamentos";
        var existingResponse = await owner.PostAsJsonAsync(path,
            Booking(customer.Id, service.Id, professionalId, chair.Id, second, "10:00"));
        Assert.Equal(HttpStatusCode.Created, existingResponse.StatusCode);
        var existing = (await existingResponse.Content.ReadFromJsonAsync<CompanyBookingDto>())!;
        var proposal = Series(customer.Id, service.Id, professionalId, chair.Id, first, second);

        Assert.Equal(HttpStatusCode.NotFound,
            (await outsider.PostAsJsonAsync($"{path}/serie/previa", proposal)).StatusCode);
        var preview = (await owner.PostAsJsonAsync($"{path}/serie/previa", proposal))
            .EnsureSuccessStatusCode();
        var details = (await preview.Content.ReadFromJsonAsync<CompanySeriesPreviewDto>())!;
        Assert.False(details.CanCreate);
        Assert.True(details.Occurrences[0].CanCreate);
        Assert.Equal("HORARIO_INDISPONIVEL", details.Occurrences[1].IssueCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await owner.PostAsJsonAsync($"{path}/serie", proposal)).StatusCode);
        Assert.Single((await owner.GetFromJsonAsync<CompanyBookingDto[]>(
            $"{path}?from={first:yyyy-MM-dd}&to={second:yyyy-MM-dd}"))!);

        (await owner.PutAsync($"{path}/{existing.Id}/cancelar", null)).EnsureSuccessStatusCode();
        var createdResponse = await professional.PostAsJsonAsync($"{path}/serie", proposal);
        Assert.Equal(HttpStatusCode.Created, createdResponse.StatusCode);
        var created = (await createdResponse.Content.ReadFromJsonAsync<CompanySeriesCreatedDto>())!;
        Assert.Equal(2, created.Bookings.Count);
        Assert.All(created.Bookings, booking =>
        {
            Assert.Equal(created.SeriesId, booking.SeriesId);
            Assert.Equal(professionalId, booking.ProfessionalId);
            Assert.Equal(chair.Id, booking.SpaceId);
            Assert.True(booking.CanManage);
        });
        Assert.Equal(new int?[] { 1, 2 }, created.Bookings.Select(x => x.SeriesIndex));
        Assert.Equal(HttpStatusCode.Conflict,
            (await owner.PostAsJsonAsync($"{path}/serie", proposal)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await owner.PostAsJsonAsync($"{path}/serie", Series(customer.Id, service.Id,
                professionalId, chair.Id, first.AddDays(1)))).StatusCode);
    }

    [Fact]
    public async Task CompanySeriesRequiresCustomerConfirmationForOnlyTheOverlappingDate()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _, _) = await User(api);
        var (firstProfessional, firstId, firstEmail) = await User(api);
        var (secondProfessional, secondId, secondEmail) = await User(api);
        using var ownerClient = owner;
        using var firstClient = firstProfessional;
        using var secondClient = secondProfessional;
        var (company, firstChair, secondChair) = await Company(owner);
        var first = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(42));
        var second = first.AddDays(7);
        await Join(owner, firstProfessional, company.Id, firstEmail, firstChair.Id,
            (int)first.DayOfWeek);
        await Join(owner, secondProfessional, company.Id, secondEmail, secondChair.Id,
            (int)first.DayOfWeek);
        var customer = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/clientes",
            new { name = "Cliente", email = "simultaneo@empresa.test", mobile = "11966666666" }))
            .Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/servicos",
            new { name = "Serviço", durationMinutes = 30, price = 60m }))
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var path = $"/api/v2/empresas/{company.Id}/agendamentos";
        (await owner.PostAsJsonAsync(path,
            Booking(customer.Id, service.Id, secondId, secondChair.Id, first, "10:00")))
            .EnsureSuccessStatusCode();
        (await owner.PutAsJsonAsync($"/api/v2/empresas/{company.Id}/agenda/configuracao",
            new { allowCustomerOverlap = true, cancellationNoticeHours = 24 }))
            .EnsureSuccessStatusCode();

        var proposal = Series(customer.Id, service.Id, firstId, firstChair.Id, first, second);
        var preview = (await owner.PostAsJsonAsync($"{path}/serie/previa", proposal))
            .EnsureSuccessStatusCode();
        var details = (await preview.Content.ReadFromJsonAsync<CompanySeriesPreviewDto>())!;
        Assert.Equal("CLIENTE_OCUPADO", details.Occurrences[0].IssueCode);
        Assert.True(details.Occurrences[1].CanCreate);
        Assert.Equal(HttpStatusCode.Conflict,
            (await owner.PostAsJsonAsync($"{path}/serie", proposal)).StatusCode);
        var confirmed = new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            professionalId = firstId,
            spaceId = firstChair.Id,
            occurrences = new[]
            {
                new { date = first, startTime = "10:00", confirmSimultaneous = true },
                new { date = second, startTime = "10:00", confirmSimultaneous = false }
            }
        };
        var approvedPreview = (await (await owner.PostAsJsonAsync($"{path}/serie/previa", confirmed))
            .Content.ReadFromJsonAsync<CompanySeriesPreviewDto>())!;
        Assert.True(approvedPreview.CanCreate);
        Assert.True(approvedPreview.Occurrences[0].CustomerOverlapApproved);
        Assert.False(approvedPreview.Occurrences[1].CustomerOverlapApproved);
        var created = (await (await owner.PostAsJsonAsync($"{path}/serie", confirmed))
            .Content.ReadFromJsonAsync<CompanySeriesCreatedDto>())!;
        Assert.True(created.Bookings[0].CustomerOverlapApproved);
        Assert.False(created.Bookings[1].CustomerOverlapApproved);
    }

    [Fact]
    public async Task DraftCompanyOffersNoBookingChoice()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _, _) = await User(api);
        using var ownerClient = owner;
        var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas",
            new { nome = "Rascunho" })).Content.ReadFromJsonAsync<EmpresaDto>())!;
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(20));
        var options = (await owner.GetFromJsonAsync<CompanyBookingOptionsDto>(
            $"/api/v2/empresas/{company.Id}/agendamentos/opcoes?date={date:yyyy-MM-dd}"))!;
        Assert.False(options.SubscriptionActive);
        Assert.False(options.CanCreate);
        Assert.Empty(options.Professionals);
    }

    [Fact]
    public async Task CompanyCalendarRespectsAgreementPrivacyAndExplicitCustomerException()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _, _) = await User(api);
        var (firstProfessional, firstId, firstEmail) = await User(api);
        var (secondProfessional, secondId, secondEmail) = await User(api);
        var (attendant, _, attendantEmail) = await User(api);
        var (outsider, _, _) = await User(api);
        using var ownerClient = owner;
        using var firstClient = firstProfessional;
        using var secondClient = secondProfessional;
        using var attendantClient = attendant;
        using var outsiderClient = outsider;
        var (company, firstSpace, secondSpace) = await Company(owner);
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30));
        await Join(owner, firstProfessional, company.Id, firstEmail, firstSpace.Id, (int)date.DayOfWeek);
        await Join(owner, secondProfessional, company.Id, secondEmail, secondSpace.Id, (int)date.DayOfWeek);
        var attendantResponse = await owner.PostAsJsonAsync($"/api/v2/convites-empresa/empresa/{company.Id}",
            new { email = attendantEmail, role = "Atendente", periods = Array.Empty<object>() });
        Assert.Equal(HttpStatusCode.Created, attendantResponse.StatusCode);
        var attendantInvitation = (await attendantResponse.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        (await attendant.PostAsync($"/api/v2/convites-empresa/{attendantInvitation.Id}/aceitar", null))
            .EnsureSuccessStatusCode();
        var optionsPath = $"/api/v2/empresas/{company.Id}/agendamentos/opcoes?date={date:yyyy-MM-dd}";
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync(optionsPath)).StatusCode);
        var ownerOptions = (await owner.GetFromJsonAsync<CompanyBookingOptionsDto>(optionsPath))!;
        Assert.True(ownerOptions.CanCreate);
        Assert.Equal(2, ownerOptions.Professionals.Count);
        Assert.Equal(firstSpace.Id, ownerOptions.Professionals.Single(x => x.Id == firstId)
            .Periods.Single().SpaceId);
        Assert.Equal(secondSpace.Id, ownerOptions.Professionals.Single(x => x.Id == secondId)
            .Periods.Single().SpaceId);
        var firstOptions = (await firstProfessional.GetFromJsonAsync<CompanyBookingOptionsDto>(optionsPath))!;
        Assert.Single(firstOptions.Professionals);
        Assert.Equal(firstId, firstOptions.Professionals[0].Id);
        Assert.Equal(2, (await attendant.GetFromJsonAsync<CompanyBookingOptionsDto>(optionsPath))!
            .Professionals.Count);
        var otherDay = (await owner.GetFromJsonAsync<CompanyBookingOptionsDto>(
            $"/api/v2/empresas/{company.Id}/agendamentos/opcoes?date={date.AddDays(1):yyyy-MM-dd}"))!;
        Assert.False(otherDay.CanCreate);
        Assert.Empty(otherDay.Professionals);
        var customer = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/clientes",
            new { name = "Maria", email = "maria@example.test", mobile = "11999999999" }))
            .Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/servicos",
            new { name = "Corte", durationMinutes = 30, price = 50m }))
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var path = $"/api/v2/empresas/{company.Id}/agendamentos";
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync(path + $"?from={date:yyyy-MM-dd}&to={date:yyyy-MM-dd}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await owner.PostAsJsonAsync(path, Booking(customer.Id, service.Id, firstId, firstSpace.Id,
                date, "16:00"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await owner.PostAsJsonAsync(path, Booking(customer.Id, service.Id, firstId, secondSpace.Id,
                date, "10:00"))).StatusCode);
        var createdResponse = await owner.PostAsJsonAsync(path,
            Booking(customer.Id, service.Id, firstId, firstSpace.Id, date, "10:00"));
        Assert.Equal(HttpStatusCode.Created, createdResponse.StatusCode);
        var created = (await createdResponse.Content.ReadFromJsonAsync<CompanyBookingDto>())!;
        Assert.Equal(firstId, created.ProfessionalId);
        Assert.True(created.CanManage);
        Assert.Equal("Cadeira 1", created.SpaceName);
        Assert.Equal(50m, created.Price);
        var ownPath = $"/api/v2/minha-agenda?from={date:yyyy-MM-dd}&to={date:yyyy-MM-dd}";
        var ownCalendar = (await firstProfessional.GetFromJsonAsync<MyContextCalendarDto>(ownPath))!;
        Assert.Single(ownCalendar.Bookings);
        Assert.Equal(created.Id, ownCalendar.Bookings[0].Id);
        Assert.Single(ownCalendar.ContractedBlocks);
        Assert.Equal(firstSpace.Nome, ownCalendar.ContractedBlocks[0].SpaceName);
        Assert.Empty((await owner.GetFromJsonAsync<MyContextCalendarDto>(ownPath))!.Bookings);
        Assert.Empty((await outsider.GetFromJsonAsync<MyContextCalendarDto>(ownPath))!.Bookings);
        Assert.Empty((await secondProfessional.GetFromJsonAsync<CompanyBookingDto[]>(
            path + $"?from={date:yyyy-MM-dd}&to={date:yyyy-MM-dd}"))!);
        Assert.True(Assert.Single((await firstProfessional.GetFromJsonAsync<CompanyBookingDto[]>(
            path + $"?from={date:yyyy-MM-dd}&to={date:yyyy-MM-dd}"))!).CanManage);
        Assert.True(Assert.Single((await attendant.GetFromJsonAsync<CompanyBookingDto[]>(
            path + $"?from={date:yyyy-MM-dd}&to={date:yyyy-MM-dd}"))!).CanManage);
        Assert.Equal(HttpStatusCode.NotFound,
            (await secondProfessional.GetAsync($"{path}/{created.Id}")).StatusCode);
        await using (var db = Fixture.CreateContext())
        {
            var membership = await db.VinculosEmpresa.SingleAsync(x => x.EmpresaId == company.Id &&
                x.UsuarioId == secondId);
            (await owner.PutAsJsonAsync($"/api/v2/empresas/{company.Id}/vinculos/{membership.Id}/funcoes/{FuncoesEmpresa.AgendaCompletaLer}",
                new { conceder = true })).EnsureSuccessStatusCode();
        }
        Assert.False((await secondProfessional.GetFromJsonAsync<CompanyBookingDto>(
            $"{path}/{created.Id}"))!.CanManage);
        Assert.Equal(HttpStatusCode.NotFound,
            (await secondProfessional.PostAsJsonAsync($"{path}/{created.Id}/propostas",
                new { date, startTime = "11:00" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await owner.PostAsJsonAsync(path, Booking(customer.Id, service.Id, secondId, secondSpace.Id,
                date, "10:00"))).StatusCode);
        var settingsPath = $"/api/v2/empresas/{company.Id}/agenda/configuracao";
        Assert.Equal(HttpStatusCode.NotFound,
            (await outsider.PutAsJsonAsync(settingsPath,
                new { allowCustomerOverlap = true, cancellationNoticeHours = 24 })).StatusCode);
        (await owner.PutAsJsonAsync(settingsPath,
            new { allowCustomerOverlap = true, cancellationNoticeHours = 24 })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict,
            (await owner.PostAsJsonAsync(path, Booking(customer.Id, service.Id, secondId, secondSpace.Id,
                date, "10:00"))).StatusCode);
        var parallel = await attendant.PostAsJsonAsync(path, Booking(customer.Id, service.Id,
            secondId, secondSpace.Id, date, "10:00", true));
        Assert.Equal(HttpStatusCode.Created, parallel.StatusCode);
        Assert.True((await parallel.Content.ReadFromJsonAsync<CompanyBookingDto>())!.CustomerOverlapApproved);
        Assert.Equal(2, (await owner.GetFromJsonAsync<CompanyBookingDto[]>(
            path + $"?from={date:yyyy-MM-dd}&to={date:yyyy-MM-dd}"))!.Length);
        var secondView = (await secondProfessional.GetFromJsonAsync<CompanyBookingDto[]>(
            path + $"?from={date:yyyy-MM-dd}&to={date:yyyy-MM-dd}"))!;
        Assert.True(secondView.Single(x => x.ProfessionalId == secondId).CanManage);
        Assert.False(secondView.Single(x => x.ProfessionalId == firstId).CanManage);

        (await owner.PutAsJsonAsync($"/api/v2/empresas/{company.Id}/servicos/{service.Id}",
            new { name = "Novo corte", durationMinutes = 45, price = 70m, active = true }))
            .EnsureSuccessStatusCode();
        var snapshot = (await owner.GetFromJsonAsync<CompanyBookingDto>($"{path}/{created.Id}"))!;
        Assert.Equal("Corte", snapshot.ServiceName);
        Assert.Equal(30, snapshot.DurationMinutes);
        Assert.Equal(50m, snapshot.Price);

        await using (var db = Fixture.CreateContext())
        {
            var membership = await db.VinculosEmpresa.SingleAsync(x => x.EmpresaId == company.Id &&
                x.UsuarioId == firstId);
            membership.Estado = EstadoVinculo.Encerrado;
            await db.SaveChangesAsync();
        }
        var afterExit = (await firstProfessional.GetFromJsonAsync<MyContextCalendarDto>(ownPath))!;
        Assert.Empty(afterExit.Bookings);
        Assert.Empty(afterExit.ContractedBlocks);
        Assert.Equal(HttpStatusCode.NotFound, (await firstProfessional.GetAsync(optionsPath)).StatusCode);
    }

    [Fact]
    public async Task ProfessionalCanBookOwnCustomerAndCancellationReleasesSlot()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _, _) = await User(api);
        var (professional, professionalId, email) = await User(api);
        using var ownerClient = owner;
        using var professionalClient = professional;
        var (company, chair, _) = await Company(owner);
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(31));
        await Join(owner, professional, company.Id, email, chair.Id, (int)date.DayOfWeek);
        var customer = (await (await professional.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/clientes",
            new { name = "Cliente próprio", email = "proprio@example.test", mobile = "11988888888" }))
            .Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/servicos",
            new { name = "Consulta", durationMinutes = 30, price = 80m }))
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var path = $"/api/v2/empresas/{company.Id}/agendamentos";
        var response = await professional.PostAsJsonAsync(path,
            Booking(customer.Id, service.Id, professionalId, chair.Id, date, "10:00"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var booking = (await response.Content.ReadFromJsonAsync<CompanyBookingDto>())!;
        Assert.Equal(HttpStatusCode.Conflict,
            (await professional.PutAsync($"{path}/{booking.Id}/concluir", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await professional.PutAsync($"{path}/{booking.Id}/cancelar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Created,
            (await professional.PostAsJsonAsync(path,
                Booking(customer.Id, service.Id, professionalId, chair.Id, date, "10:00"))).StatusCode);
    }
}

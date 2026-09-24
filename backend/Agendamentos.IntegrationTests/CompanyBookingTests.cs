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
            (await secondProfessional.PutAsJsonAsync($"{path}/{created.Id}/reagendar",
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

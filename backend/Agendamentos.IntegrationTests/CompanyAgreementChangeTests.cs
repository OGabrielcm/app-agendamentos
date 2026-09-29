using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.IntegrationTests;

public sealed class CompanyAgreementChangeTests(PostgresFixture fixture) : DatabaseTest(fixture),
    IClassFixture<PostgresFixture>
{
    private static async Task<(HttpClient Client, Guid Id, string Email)> User(TestApi api)
    {
        var (user, email, password) = await api.AccountAsync();
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer",
            await api.LoginAsync(client, email, password));
        return (client, user.Id, email);
    }

    private static async Task<EmpresaDto> Company(HttpClient owner) =>
        (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Empresa acordo QA" }))
            .Content.ReadFromJsonAsync<EmpresaDto>())!;

    private static async Task<EspacoDto> Space(HttpClient owner, Guid companyId, string name) =>
        (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{companyId}/espacos",
            new { nome = name })).Content.ReadFromJsonAsync<EspacoDto>())!;

    private static async Task<CompanyInvitationDto> Join(HttpClient owner, HttpClient member,
        Guid companyId, string email, Guid spaceId, int day, string start = "08:00",
        string end = "16:00")
    {
        var response = await owner.PostAsJsonAsync($"/api/v2/convites-empresa/empresa/{companyId}", new
        {
            email,
            role = "Profissional",
            periods = new[] { new { spaceId, dayOfWeek = day, startsAt = start, endsAt = end } }
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var invitation = (await response.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        (await member.PostAsync($"/api/v2/convites-empresa/{invitation.Id}/aceitar", null))
            .EnsureSuccessStatusCode();
        return invitation;
    }

    [Fact]
    public async Task AmendmentKeepsOldPeriodsUntilAffectedBookingTransfersAndProfessionalAccepts()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _, _) = await User(api);
        var (professional, professionalId, email) = await User(api);
        var (colleague, colleagueId, colleagueEmail) = await User(api);
        var (outsider, _, outsiderEmail) = await User(api);
        using var ownerClient = owner;
        using var professionalClient = professional;
        using var colleagueClient = colleague;
        using var outsiderClient = outsider;
        using var customerBrowser = api.CreateClient();
        var company = await Company(owner);
        var firstSpace = await Space(owner, company.Id, "Sala original");
        var secondSpace = await Space(owner, company.Id, "Sala destino");
        await using (var db = Fixture.CreateContext())
        {
            var row = await db.Empresas.SingleAsync(x => x.Id == company.Id);
            row.PilotoAtivo = true;
            await db.SaveChangesAsync();
        }
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(4));
        var firstAgreement = await Join(owner, professional, company.Id, email, firstSpace.Id,
            (int)date.DayOfWeek);
        await Join(owner, colleague, company.Id, colleagueEmail, secondSpace.Id,
            (int)date.DayOfWeek);
        Guid membershipId;
        await using (var db = Fixture.CreateContext())
            membershipId = await db.VinculosEmpresa.Where(x => x.EmpresaId == company.Id &&
                x.UsuarioId == professionalId).Select(x => x.Id).SingleAsync();
        (await owner.PutAsJsonAsync($"/api/v2/empresas/{company.Id}/vinculos/{membershipId}/funcoes/ClientesGerir",
            new { conceder = true })).EnsureSuccessStatusCode();
        var customer = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/clientes",
            new { name = "Cliente acordo", email = "acordo@example.test", mobile = "11999999999" }))
            .Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/servicos",
            new { name = "Consulta", durationMinutes = 30, price = 80m }))
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var bookingBase = $"/api/v2/empresas/{company.Id}/agendamentos";
        var booking = (await (await owner.PostAsJsonAsync(bookingBase, new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            professionalId,
            spaceId = firstSpace.Id,
            date,
            startTime = "10:00"
        })).Content.ReadFromJsonAsync<CompanyBookingDto>())!;
        var amendmentPath = $"/api/v2/convites-empresa/empresa/{company.Id}/profissionais/{professionalId}/alteracao-horarios";
        var reduced = new
        {
            periods = new[] { new { spaceId = firstSpace.Id,
            dayOfWeek = (int)date.DayOfWeek, startsAt = "08:00", endsAt = "09:00" } }
        };
        Assert.Equal(HttpStatusCode.NotFound,
            (await outsider.PostAsJsonAsync(amendmentPath, reduced)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await professional.PostAsJsonAsync(amendmentPath, reduced)).StatusCode);
        var created = await owner.PostAsJsonAsync(amendmentPath, reduced);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var amendment = (await created.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        Assert.Equal(firstAgreement.Id, amendment.ReplacesInvitationId);
        Assert.Equal("08:00", Assert.Single(amendment.PreviousPeriods!).StartsAt.ToString("HH:mm"));
        Assert.Equal("09:00", Assert.Single(amendment.Periods).EndsAt.ToString("HH:mm"));
        Assert.Equal(HttpStatusCode.Conflict,
            (await owner.PostAsJsonAsync(amendmentPath, reduced)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await owner.PostAsJsonAsync($"/api/v2/convites-empresa/empresa/{company.Id}", new
            {
                email = outsiderEmail,
                role = "Profissional",
                periods = new[] { new { spaceId = firstSpace.Id,
                    dayOfWeek = (int)date.DayOfWeek, startsAt = "10:00", endsAt = "12:00" } }
            })).StatusCode);
        var impactPath = $"/api/v2/convites-empresa/{amendment.Id}/atendimentos-afetados";
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync(impactPath)).StatusCode);
        Assert.Equal(booking.Id, Assert.Single((await professional.GetFromJsonAsync<
            AffectedAgreementBookingDto[]>(impactPath))!).Id);
        var blocked = await professional.PostAsync($"/api/v2/convites-empresa/{amendment.Id}/aceitar", null);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Equal("ATENDIMENTOS_PENDENTES", (await blocked.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("codigo").GetString());
        await using (var before = Fixture.CreateContext())
        {
            Assert.Equal(firstAgreement.Id, (await before.VinculosEmpresa.SingleAsync(x =>
                x.Id == membershipId)).AcceptedInvitationId);
            Assert.Equal(InvitationStatus.Accepted, (await before.CompanyInvitations.SingleAsync(x =>
                x.Id == firstAgreement.Id)).Status);
            Assert.Equal(professionalId, (await before.ContextBookings.SingleAsync(x =>
                x.Id == booking.Id)).ProfessionalId);
        }
        var transfer = await owner.PostAsJsonAsync($"{bookingBase}/{booking.Id}/propostas", new
        {
            date,
            startTime = "10:00",
            professionalId = colleagueId,
            spaceId = secondSpace.Id
        });
        Assert.Equal(HttpStatusCode.Created, transfer.StatusCode);
        var link = (await (await owner.PostAsync($"{bookingBase}/{booking.Id}/link-cliente", null))
            .Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        (await customerBrowser.PostAsJsonAsync("/api/v2/cliente/atendimento/proposta/aceitar",
            new { link.Token })).EnsureSuccessStatusCode();
        Assert.Empty((await owner.GetFromJsonAsync<AffectedAgreementBookingDto[]>(impactPath))!);
        Assert.Equal(HttpStatusCode.OK,
            (await professional.PostAsync($"/api/v2/convites-empresa/{amendment.Id}/aceitar", null)).StatusCode);
        await using var after = Fixture.CreateContext();
        Assert.Equal(amendment.Id, (await after.VinculosEmpresa.SingleAsync(x =>
            x.Id == membershipId)).AcceptedInvitationId);
        Assert.Equal(InvitationStatus.Superseded, (await after.CompanyInvitations.SingleAsync(x =>
            x.Id == firstAgreement.Id)).Status);
        Assert.True(await after.PermissoesVinculo.AnyAsync(x => x.VinculoId == membershipId &&
            x.Funcao == FuncoesEmpresa.ClientesGerir && x.Permitida));
        var moved = await after.ContextBookings.SingleAsync(x => x.Id == booking.Id);
        Assert.Equal(colleagueId, moved.ProfessionalId);
        Assert.Equal(booking.Price, moved.Price);
        Assert.Equal(booking.DurationMinutes, moved.DurationMinutes);
        Assert.True(await after.AuditEvents.AnyAsync(x => x.ResourceId == amendment.Id &&
            x.Action == "AcordoEmpresa.AlteracaoAceita"));
        var privateCustomer = (await (await professional.PostAsJsonAsync("/api/v2/particular/clientes",
            new
            {
                name = "Cliente particular",
                email = "particular-acordo@example.test",
                mobile = "11988888888"
            })).Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var privateService = (await (await professional.PostAsJsonAsync("/api/v2/particular/servicos",
            new { name = "Corte", durationMinutes = 30, price = 50m }))
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        Assert.Equal(HttpStatusCode.Created,
            (await professional.PostAsJsonAsync("/api/v2/particular/agendamentos", new
            {
                customerId = privateCustomer.Id,
                serviceId = privateService.Id,
                date,
                startTime = "10:00"
            })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await professional.PostAsJsonAsync("/api/v2/particular/agendamentos", new
            {
                customerId = privateCustomer.Id,
                serviceId = privateService.Id,
                date,
                startTime = "08:00"
            })).StatusCode);
    }

    [Fact]
    public async Task DeclineRevokeAndPersonalConflictLeaveCurrentAgreementIntact()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _, _) = await User(api);
        var (professional, professionalId, email) = await User(api);
        using var ownerClient = owner;
        using var professionalClient = professional;
        var company = await Company(owner);
        var space = await Space(owner, company.Id, "Sala");
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5));
        var initial = await Join(owner, professional, company.Id, email, space.Id,
            (int)date.DayOfWeek, "08:00", "12:00");
        var path = $"/api/v2/convites-empresa/empresa/{company.Id}/profissionais/{professionalId}/alteracao-horarios";
        var changed = new
        {
            periods = new[] { new { spaceId = space.Id,
            dayOfWeek = (int)date.DayOfWeek, startsAt = "13:00", endsAt = "14:00" } }
        };
        var first = (await (await owner.PostAsJsonAsync(path, changed))
            .Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        Assert.Equal(HttpStatusCode.OK,
            (await professional.PostAsync($"/api/v2/convites-empresa/{first.Id}/recusar", null)).StatusCode);
        var second = (await (await owner.PostAsJsonAsync(path, changed))
            .Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        Assert.Equal(HttpStatusCode.OK,
            (await owner.PostAsync($"/api/v2/convites-empresa/{second.Id}/revogar", null)).StatusCode);
        var expired = (await (await owner.PostAsJsonAsync(path, changed))
            .Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        await using (var db = Fixture.CreateContext())
        {
            var row = await db.CompanyInvitations.SingleAsync(x => x.Id == expired.Id);
            row.CreatedAtUtc = DateTime.UtcNow.AddDays(-8);
            row.ExpiresAtUtc = DateTime.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Conflict,
            (await professional.PostAsync($"/api/v2/convites-empresa/{expired.Id}/aceitar", null)).StatusCode);
        Assert.Contains((await professional.GetFromJsonAsync<CompanyInvitationDto[]>(
            "/api/v2/convites-empresa/meus"))!, x => x.Id == expired.Id && x.Status == "Expired");
        await using (var unchanged = Fixture.CreateContext())
            Assert.Equal(initial.Id, (await unchanged.VinculosEmpresa.SingleAsync(x =>
                x.EmpresaId == company.Id && x.UsuarioId == professionalId)).AcceptedInvitationId);
        var customer = (await (await professional.PostAsJsonAsync("/api/v2/particular/clientes",
            new
            {
                name = "Cliente fora do acordo",
                email = "fora-acordo@example.test",
                mobile = "11977777777"
            })).Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await professional.PostAsJsonAsync("/api/v2/particular/servicos",
            new { name = "Consulta particular", durationMinutes = 30, price = 40m }))
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var proposal = (await (await owner.PostAsJsonAsync(path, changed))
            .Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        await using (var left = Fixture.CreateContext())
        {
            var member = await left.VinculosEmpresa.SingleAsync(x => x.EmpresaId == company.Id &&
                x.UsuarioId == professionalId);
            member.Estado = EstadoVinculo.Encerrado;
            await left.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.NotFound,
            (await professional.GetAsync($"/api/v2/convites-empresa/{proposal.Id}/atendimentos-afetados"))
                .StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await professional.PostAsync($"/api/v2/convites-empresa/{proposal.Id}/aceitar", null))
                .StatusCode);
        await using (var restored = Fixture.CreateContext())
        {
            var member = await restored.VinculosEmpresa.SingleAsync(x => x.EmpresaId == company.Id &&
                x.UsuarioId == professionalId);
            member.Estado = EstadoVinculo.Ativo;
            await restored.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Conflict,
            (await professional.PostAsJsonAsync("/api/v2/particular/agendamentos", new
            {
                customerId = customer.Id,
                serviceId = service.Id,
                date,
                startTime = "10:00"
            })).StatusCode);
        var personalBooking = (await (await professional.PostAsJsonAsync("/api/v2/particular/agendamentos",
            new { customerId = customer.Id, serviceId = service.Id, date, startTime = "13:00" }))
            .Content.ReadFromJsonAsync<ContextBookingDto>())!;
        var blocked = await professional.PostAsync($"/api/v2/convites-empresa/{proposal.Id}/aceitar", null);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Equal("AGENDA_OCUPADA", (await blocked.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("codigo").GetString());
        await using (var pending = Fixture.CreateContext())
            Assert.Equal(initial.Id, (await pending.VinculosEmpresa.SingleAsync(x =>
                x.EmpresaId == company.Id && x.UsuarioId == professionalId)).AcceptedInvitationId);
        (await professional.PutAsync($"/api/v2/particular/agendamentos/{personalBooking.Id}/cancelar", null))
            .EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK,
            (await professional.PostAsync($"/api/v2/convites-empresa/{proposal.Id}/aceitar", null)).StatusCode);
        await using var after = Fixture.CreateContext();
        Assert.Equal(proposal.Id, (await after.VinculosEmpresa.SingleAsync(x =>
            x.EmpresaId == company.Id && x.UsuarioId == professionalId)).AcceptedInvitationId);
        Assert.Equal(InvitationStatus.Superseded, (await after.CompanyInvitations.SingleAsync(x =>
            x.Id == initial.Id)).Status);
    }

    [Fact]
    public async Task ConcurrentAmendmentsCannotBothReserveTheCurrentAgreement()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _, _) = await User(api);
        var (professional, professionalId, email) = await User(api);
        using var ownerClient = owner;
        using var professionalClient = professional;
        var company = await Company(owner);
        var space = await Space(owner, company.Id, "Sala concorrência");
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(4));
        var current = await Join(owner, professional, company.Id, email, space.Id,
            (int)date.DayOfWeek, "08:00", "16:00");
        var path = $"/api/v2/convites-empresa/empresa/{company.Id}/profissionais/{professionalId}/alteracao-horarios";
        var first = new
        {
            periods = new[] { new { spaceId = space.Id,
            dayOfWeek = (int)date.DayOfWeek, startsAt = "08:00", endsAt = "12:00" } }
        };
        var second = new
        {
            periods = new[] { new { spaceId = space.Id,
            dayOfWeek = (int)date.DayOfWeek, startsAt = "09:00", endsAt = "13:00" } }
        };
        var results = await Task.WhenAll(owner.PostAsJsonAsync(path, first),
            owner.PostAsJsonAsync(path, second));
        Assert.Single(results, x => x.StatusCode == HttpStatusCode.Created);
        Assert.Single(results, x => x.StatusCode == HttpStatusCode.Conflict);
        await using var db = Fixture.CreateContext();
        Assert.Equal(1, await db.CompanyInvitations.CountAsync(x =>
            x.ReplacesInvitationId == current.Id && x.Status == InvitationStatus.Pending));
        Assert.Equal(current.Id, (await db.VinculosEmpresa.SingleAsync(x =>
            x.EmpresaId == company.Id && x.UsuarioId == professionalId)).AcceptedInvitationId);
        Assert.Equal(InvitationStatus.Accepted, (await db.CompanyInvitations.SingleAsync(x =>
            x.Id == current.Id)).Status);
    }

    [Fact]
    public async Task AgreementAcceptanceCannotRaceAnOldHoursBookingIntoTheNewSchedule()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _, _) = await User(api);
        var (professional, professionalId, email) = await User(api);
        using var ownerClient = owner;
        using var professionalClient = professional;
        var company = await Company(owner);
        var space = await Space(owner, company.Id, "Sala corrida");
        await using (var db = Fixture.CreateContext())
        {
            var row = await db.Empresas.SingleAsync(x => x.Id == company.Id);
            row.PilotoAtivo = true;
            await db.SaveChangesAsync();
        }
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5));
        var current = await Join(owner, professional, company.Id, email, space.Id,
            (int)date.DayOfWeek, "08:00", "16:00");
        var customer = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/clientes",
            new
            {
                name = "Cliente corrida",
                email = "corrida-acordo@example.test",
                mobile = "11966666666"
            })).Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/servicos",
            new { name = "Consulta corrida", durationMinutes = 30, price = 60m }))
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var path = $"/api/v2/convites-empresa/empresa/{company.Id}/profissionais/{professionalId}/alteracao-horarios";
        var amendment = (await (await owner.PostAsJsonAsync(path, new
        {
            periods = new[] { new { spaceId = space.Id,
                dayOfWeek = (int)date.DayOfWeek, startsAt = "08:00", endsAt = "10:00" } }
        })).Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        var decisions = await Task.WhenAll(
            professional.PostAsync($"/api/v2/convites-empresa/{amendment.Id}/aceitar", null),
            owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/agendamentos", new
            {
                customerId = customer.Id,
                serviceId = service.Id,
                professionalId,
                spaceId = space.Id,
                date,
                startTime = "11:00"
            }));
        var accepted = decisions[0].StatusCode == HttpStatusCode.OK;
        var booked = decisions[1].StatusCode == HttpStatusCode.Created;
        Assert.False(accepted && booked, "A nova escala não pode entrar junto com reserva nas horas retiradas.");
        Assert.True(accepted || booked, "Ao menos uma operação deve concluir; a outra pode pedir repetição.");
        Assert.Equal(HttpStatusCode.Conflict, decisions[accepted ? 1 : 0].StatusCode);
        await using var evidence = Fixture.CreateContext();
        var membership = await evidence.VinculosEmpresa.SingleAsync(x => x.EmpresaId == company.Id &&
            x.UsuarioId == professionalId);
        var activeAtEleven = await evidence.ContextBookings.AnyAsync(x => x.CompanyId == company.Id &&
            x.ProfessionalId == professionalId && x.Date == date && x.Status == ContextBookingStatus.Agendado &&
            x.StartTime == new TimeOnly(11, 0));
        Assert.Equal(booked, activeAtEleven);
        Assert.Equal(accepted ? amendment.Id : current.Id, membership.AcceptedInvitationId);
    }
}

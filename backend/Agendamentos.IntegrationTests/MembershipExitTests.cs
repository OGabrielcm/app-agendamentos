using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Configuration;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Agendamentos.IntegrationTests;

public sealed class MembershipExitTests(PostgresFixture fixture) : DatabaseTest(fixture),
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

    private static async Task<CompanyInvitationDto> Join(HttpClient owner, HttpClient professional,
        Guid companyId, string email, Guid spaceId, int day)
    {
        var invited = await owner.PostAsJsonAsync($"/api/v2/convites-empresa/empresa/{companyId}", new
        {
            email,
            role = "Profissional",
            periods = new[] { new { spaceId, dayOfWeek = day, startsAt = "08:00", endsAt = "16:00" } }
        });
        Assert.Equal(HttpStatusCode.Created, invited.StatusCode);
        var invitation = (await invited.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        (await professional.PostAsync($"/api/v2/convites-empresa/{invitation.Id}/aceitar", null))
            .EnsureSuccessStatusCode();
        return invitation;
    }

    private static MembershipExitWorker Worker(TestApi api, DateOnly today) =>
        new(api.Services.GetRequiredService<IDbContextFactory<AppDbContext>>(),
            new FixedTimeProvider(new DateTimeOffset(today.ToDateTime(TimeOnly.MinValue,
                DateTimeKind.Utc))),
            api.Services.GetRequiredService<IOptions<AgendaOptions>>(),
            api.Services.GetRequiredService<ILogger<MembershipExitWorker>>());

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public async Task ApprovedExitBlocksNewBookingsAndFinishesOnlyAfterAffectedBookingIsResolved()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _, _) = await User(api);
        var (professional, professionalId, email) = await User(api);
        var (outsider, _, _) = await User(api);
        using var ownerClient = owner;
        using var professionalClient = professional;
        using var outsiderClient = outsider;
        var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas",
            new { nome = "Saída QA" })).Content.ReadFromJsonAsync<EmpresaDto>())!;
        var space = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos",
            new { nome = "Sala QA" })).Content.ReadFromJsonAsync<EspacoDto>())!;
        await using (var db = Fixture.CreateContext())
        {
            var row = await db.Empresas.SingleAsync(x => x.Id == company.Id);
            row.PilotoAtivo = true;
            await db.SaveChangesAsync();
        }
        var desiredDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(4));
        var bookedDate = desiredDate.AddDays(7);
        var currentAgreement = await Join(owner, professional, company.Id, email,
            space.Id, (int)desiredDate.DayOfWeek);
        var customer = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/clientes",
            new { name = "Cliente saída", email = "saida@example.test", mobile = "11999999999" }))
            .Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/servicos",
            new { name = "Consulta saída", durationMinutes = 30, price = 70m }))
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var bookingPath = $"/api/v2/empresas/{company.Id}/agendamentos";
        var booking = (await (await owner.PostAsJsonAsync(bookingPath, new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            professionalId,
            spaceId = space.Id,
            date = bookedDate,
            startTime = "10:00"
        })).Content.ReadFromJsonAsync<CompanyBookingDto>())!;
        var exitPath = $"/api/v2/empresas/{company.Id}/saidas-vinculo";
        Assert.Equal(HttpStatusCode.NotFound,
            (await outsider.PostAsJsonAsync($"{exitPath}/minha",
                new { desiredExitDate = desiredDate })).StatusCode);
        var requested = await professional.PostAsJsonAsync($"{exitPath}/minha",
            new { desiredExitDate = desiredDate });
        Assert.Equal(HttpStatusCode.Created, requested.StatusCode);
        var exit = (await requested.Content.ReadFromJsonAsync<MembershipExitRequestDto>())!;
        Assert.Equal("Pending", exit.Status);
        Assert.Equal(HttpStatusCode.Conflict,
            (await professional.PostAsJsonAsync($"{exitPath}/minha",
                new { desiredExitDate = desiredDate })).StatusCode);
        Assert.Equal(professionalId, Assert.Single((await owner.GetFromJsonAsync<CompanyBookingOptionsDto>(
            $"{bookingPath}/opcoes?date={bookedDate:yyyy-MM-dd}"))!.Professionals).Id);
        var amendment = await owner.PostAsJsonAsync(
            $"/api/v2/convites-empresa/empresa/{company.Id}/profissionais/{professionalId}/alteracao-horarios",
            new
            {
                periods = new[] { new { spaceId = space.Id,
                dayOfWeek = (int)desiredDate.DayOfWeek, startsAt = "08:00", endsAt = "09:00" } }
            });
        Assert.Equal(HttpStatusCode.Created, amendment.StatusCode);
        var amendmentId = (await amendment.Content.ReadFromJsonAsync<CompanyInvitationDto>())!.Id;
        var pendingProposal = await owner.PostAsJsonAsync($"{bookingPath}/{booking.Id}/propostas", new
        { date = bookedDate.AddDays(7), startTime = "11:00" });
        Assert.Equal(HttpStatusCode.Created, pendingProposal.StatusCode);
        var pendingProposalId = (await pendingProposal.Content.ReadFromJsonAsync<BookingChangeProposalDto>())!.Id;
        Assert.Equal(HttpStatusCode.NotFound,
            (await professional.PostAsync($"{exitPath}/{exit.Id}/aprovar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync(exitPath)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await owner.PostAsync($"{exitPath}/{exit.Id}/aprovar", null)).StatusCode);
        await using (var invalidated = Fixture.CreateContext())
        {
            Assert.Equal(InvitationStatus.Revoked,
                (await invalidated.CompanyInvitations.SingleAsync(x => x.Id == amendmentId)).Status);
            Assert.Equal(BookingProposalStatus.Invalidated,
                (await invalidated.BookingChangeProposals.SingleAsync(x => x.Id == pendingProposalId)).Status);
            Assert.Equal(currentAgreement.Id,
                (await invalidated.VinculosEmpresa.SingleAsync(x => x.EmpresaId == company.Id &&
                    x.UsuarioId == professionalId)).AcceptedInvitationId);
        }
        var affectedPath = $"{exitPath}/{exit.Id}/atendimentos-afetados";
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync(affectedPath)).StatusCode);
        Assert.Equal(booking.Id, Assert.Single((await professional.GetFromJsonAsync<
            AffectedExitBookingDto[]>(affectedPath))!).Id);
        Assert.Empty((await owner.GetFromJsonAsync<CompanyBookingOptionsDto>(
            $"{bookingPath}/opcoes?date={bookedDate:yyyy-MM-dd}"))!.Professionals);
        var afterExit = bookedDate.AddDays(7);
        var blocked = await owner.PostAsJsonAsync(bookingPath, new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            professionalId,
            spaceId = space.Id,
            date = afterExit,
            startTime = "11:00"
        });
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Equal("SAIDA_APROVADA", (await blocked.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("codigo").GetString());
        var series = new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            professionalId,
            spaceId = space.Id,
            occurrences = new[] { new { date = afterExit, startTime = "11:00" } }
        };
        var preview = (await (await owner.PostAsJsonAsync($"{bookingPath}/serie/previa", series))
            .Content.ReadFromJsonAsync<CompanySeriesPreviewDto>())!;
        Assert.Equal("SAIDA_APROVADA", Assert.Single(preview.Occurrences).IssueCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await owner.PostAsJsonAsync($"{bookingPath}/serie", series)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await owner.PostAsJsonAsync($"{bookingPath}/{booking.Id}/propostas", new
            { date = afterExit, startTime = "11:00" })).StatusCode);
        var worker = Worker(api, desiredDate);
        Assert.Equal(0, await worker.FinalizeDueAsync(default));
        await using (var before = Fixture.CreateContext())
            Assert.Equal(EstadoVinculo.Ativo, (await before.VinculosEmpresa.SingleAsync(x =>
                x.EmpresaId == company.Id && x.UsuarioId == professionalId)).Estado);
        (await owner.PutAsync($"{bookingPath}/{booking.Id}/cancelar", null)).EnsureSuccessStatusCode();
        Assert.Empty((await owner.GetFromJsonAsync<AffectedExitBookingDto[]>(affectedPath))!);
        Assert.Equal(1, await worker.FinalizeDueAsync(default));
        await using (var after = Fixture.CreateContext())
        {
            Assert.Equal(EstadoVinculo.Encerrado, (await after.VinculosEmpresa.SingleAsync(x =>
                x.EmpresaId == company.Id && x.UsuarioId == professionalId)).Estado);
            Assert.Equal(MembershipExitStatus.Completed, (await after.MembershipExitRequests.SingleAsync(x =>
                x.Id == exit.Id)).Status);
            Assert.True(await after.AuditEvents.AnyAsync(x => x.ResourceId == exit.Id &&
                x.Action == "VinculoEmpresa.SaidaConcluidaAutomaticamente" && x.ActorId == null));
        }
        Assert.Equal(HttpStatusCode.NotFound,
            (await professional.GetAsync($"/api/v2/empresas/{company.Id}")).StatusCode);
        var privateCustomer = (await (await professional.PostAsJsonAsync("/api/v2/particular/clientes",
            new
            {
                name = "Cliente particular",
                email = "saida-particular@example.test",
                mobile = "11988888888"
            })).Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var privateService = (await (await professional.PostAsJsonAsync("/api/v2/particular/servicos",
            new { name = "Corte particular", durationMinutes = 30, price = 45m }))
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        Assert.Equal(HttpStatusCode.Created,
            (await professional.PostAsJsonAsync("/api/v2/particular/agendamentos", new
            {
                customerId = privateCustomer.Id,
                serviceId = privateService.Id,
                date = afterExit,
                startTime = "10:00"
            })).StatusCode);
        Assert.Equal("Cancelado", (await owner.GetFromJsonAsync<CompanyBookingDto>(
            $"{bookingPath}/{booking.Id}"))!.Status);
    }

    [Fact]
    public async Task UnansweredRequestNeverEndsMembershipAndDeclineAllowsAnotherRequest()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _, _) = await User(api);
        var (professional, professionalId, email) = await User(api);
        using var ownerClient = owner;
        using var professionalClient = professional;
        var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas",
            new { nome = "Saída sem resposta" })).Content.ReadFromJsonAsync<EmpresaDto>())!;
        var space = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos",
            new { nome = "Sala" })).Content.ReadFromJsonAsync<EspacoDto>())!;
        var desiredDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(4));
        await Join(owner, professional, company.Id, email, space.Id, (int)desiredDate.DayOfWeek);
        var path = $"/api/v2/empresas/{company.Id}/saidas-vinculo";
        var requested = (await (await professional.PostAsJsonAsync($"{path}/minha",
            new { desiredExitDate = desiredDate })).Content.ReadFromJsonAsync<MembershipExitRequestDto>())!;
        await using (var db = Fixture.CreateContext())
        {
            var row = await db.MembershipExitRequests.SingleAsync(x => x.Id == requested.Id);
            row.RequestedAtUtc = DateTime.UtcNow.AddDays(-8);
            await db.SaveChangesAsync();
        }
        var mine = (await professional.GetFromJsonAsync<MembershipExitRequestDto[]>(
            $"{path}/minhas"))!;
        Assert.True(Assert.Single(mine).ManualSupportAvailable);
        Assert.Equal(0, await Worker(api, desiredDate.AddDays(1)).FinalizeDueAsync(default));
        await using (var db = Fixture.CreateContext())
            Assert.Equal(EstadoVinculo.Ativo, (await db.VinculosEmpresa.SingleAsync(x =>
                x.EmpresaId == company.Id && x.UsuarioId == professionalId)).Estado);
        Assert.Equal(HttpStatusCode.OK,
            (await owner.PostAsync($"{path}/{requested.Id}/recusar", null)).StatusCode);
        var second = await professional.PostAsJsonAsync($"{path}/minha",
            new { desiredExitDate = desiredDate });
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        await using var after = Fixture.CreateContext();
        Assert.Equal(2, await after.MembershipExitRequests.CountAsync(x =>
            x.Membership.EmpresaId == company.Id && x.Membership.UsuarioId == professionalId));
        Assert.Equal(EstadoVinculo.Ativo, (await after.VinculosEmpresa.SingleAsync(x =>
            x.EmpresaId == company.Id && x.UsuarioId == professionalId)).Estado);
    }

    [Fact]
    public async Task ApprovalRaceTracksAnyBookingCreatedBeforeItTakesEffect()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _, _) = await User(api);
        var (professional, professionalId, email) = await User(api);
        using var ownerClient = owner;
        using var professionalClient = professional;
        var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas",
            new { nome = "Saída concorrente" })).Content.ReadFromJsonAsync<EmpresaDto>())!;
        var space = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos",
            new { nome = "Sala concorrente" })).Content.ReadFromJsonAsync<EspacoDto>())!;
        await using (var db = Fixture.CreateContext())
        {
            var row = await db.Empresas.SingleAsync(x => x.Id == company.Id);
            row.PilotoAtivo = true;
            await db.SaveChangesAsync();
        }
        var desiredDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(4));
        var bookedDate = desiredDate.AddDays(7);
        await Join(owner, professional, company.Id, email, space.Id, (int)desiredDate.DayOfWeek);
        var customer = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/clientes",
            new
            {
                name = "Cliente concorrente",
                email = "saida-concorrente@example.test",
                mobile = "11977777777"
            })).Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/servicos",
            new { name = "Serviço concorrente", durationMinutes = 30, price = 60m }))
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var path = $"/api/v2/empresas/{company.Id}/saidas-vinculo";
        var exit = (await (await professional.PostAsJsonAsync($"{path}/minha",
            new { desiredExitDate = desiredDate })).Content.ReadFromJsonAsync<MembershipExitRequestDto>())!;
        var bookingPath = $"/api/v2/empresas/{company.Id}/agendamentos";
        var responses = await Task.WhenAll(
            owner.PostAsync($"{path}/{exit.Id}/aprovar", null),
            owner.PostAsJsonAsync(bookingPath, new
            {
                customerId = customer.Id,
                serviceId = service.Id,
                professionalId,
                spaceId = space.Id,
                date = bookedDate,
                startTime = "10:00"
            }));
        Assert.Contains(responses[0].StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict });
        Assert.Contains(responses[1].StatusCode, new[] { HttpStatusCode.Created, HttpStatusCode.Conflict });
        if (responses[0].StatusCode == HttpStatusCode.Conflict)
            Assert.Equal(HttpStatusCode.OK,
                (await owner.PostAsync($"{path}/{exit.Id}/aprovar", null)).StatusCode);
        await using var dbAfter = Fixture.CreateContext();
        var persisted = await dbAfter.ContextBookings.Where(x => x.CompanyId == company.Id &&
            x.ProfessionalId == professionalId && x.Date == bookedDate &&
            x.Status == ContextBookingStatus.Agendado).Select(x => x.Id).ToArrayAsync();
        Assert.Equal(responses[1].StatusCode == HttpStatusCode.Created ? 1 : 0, persisted.Length);
        Assert.Equal(MembershipExitStatus.Approved, (await dbAfter.MembershipExitRequests.SingleAsync(x =>
            x.Id == exit.Id)).Status);
        var affected = (await owner.GetFromJsonAsync<AffectedExitBookingDto[]>(
            $"{path}/{exit.Id}/atendimentos-afetados"))!;
        Assert.Equal(persisted, affected.Select(x => x.Id));
        Assert.Equal(HttpStatusCode.Conflict,
            (await owner.PostAsJsonAsync(bookingPath, new
            {
                customerId = customer.Id,
                serviceId = service.Id,
                professionalId,
                spaceId = space.Id,
                date = bookedDate.AddDays(7),
                startTime = "10:00"
            })).StatusCode);
    }
}

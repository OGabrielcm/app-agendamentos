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
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class CompanyInvitationTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static async Task<(HttpClient Client, Guid Id, string Email)> User(TestApi api)
    {
        var (user, email, password) = await api.AccountAsync();
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        return (client, user.Id, email);
    }

    private static async Task<EmpresaDto> Company(HttpClient owner, string name) =>
        (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = name }))
            .Content.ReadFromJsonAsync<EmpresaDto>())!;

    private static async Task<EspacoDto> Space(HttpClient owner, Guid companyId, string name) =>
        (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{companyId}/espacos", new { nome = name }))
            .Content.ReadFromJsonAsync<EspacoDto>())!;

    private static object Proposal(string email, Guid spaceId, int day) => new
    {
        email,
        role = "Profissional",
        periods = new[] { new { spaceId, dayOfWeek = day, startsAt = "10:00", endsAt = "15:00" } }
    };

    [Fact]
    public async Task OwnerMustExplicitlyAcceptOwnProfessionalPeriodsAndCannotForgeRole()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, ownerId, email) = await User(api);
        var (outsider, _, _) = await User(api);
        using var ownerClient = owner;
        using var outsiderClient = outsider;
        var company = await Company(owner, "Atuação do dono");
        var chair = await Space(owner, company.Id, "Cadeira do dono");
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(35));
        var ownPath = $"/api/v2/convites-empresa/empresa/{company.Id}/proprio-profissional";
        var periods = new[] { new { spaceId = chair.Id, dayOfWeek = (int)date.DayOfWeek,
            startsAt = "08:00", endsAt = "15:00" } };
        Assert.Equal(HttpStatusCode.NotFound,
            (await outsider.PostAsJsonAsync(ownPath, new { periods })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await owner.PostAsJsonAsync(ownPath, new { periods, role = "Atendente" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await owner.PostAsJsonAsync($"/api/v2/convites-empresa/empresa/{company.Id}",
                Proposal(email, chair.Id, (int)date.DayOfWeek))).StatusCode);

        var proposal = await owner.PostAsJsonAsync(ownPath, new { periods });
        Assert.Equal(HttpStatusCode.Created, proposal.StatusCode);
        var invitation = (await proposal.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        Assert.Equal(ownerId, invitation.InviteeId);
        Assert.Equal("Profissional", invitation.Role);
        Assert.Equal("Pending", invitation.Status);

        var customer = (await (await owner.PostAsJsonAsync("/api/v2/particular/clientes",
            new { name = "Cliente particular", email = "proprio@example.test", mobile = "11999999999" }))
            .Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await owner.PostAsJsonAsync("/api/v2/particular/servicos",
            new { name = "Corte", durationMinutes = 30, price = 50m }))
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var personalPath = "/api/v2/particular/agendamentos";
        var personal = (await (await owner.PostAsJsonAsync(personalPath,
            new { customerId = customer.Id, serviceId = service.Id, date, startTime = "10:00" }))
            .Content.ReadFromJsonAsync<ContextBookingDto>())!;
        Assert.Equal(HttpStatusCode.Conflict,
            (await owner.PostAsync($"/api/v2/convites-empresa/{invitation.Id}/aceitar", null)).StatusCode);
        (await owner.PutAsync($"{personalPath}/{personal.Id}/cancelar", null)).EnsureSuccessStatusCode();
        (await owner.PostAsync($"/api/v2/convites-empresa/{invitation.Id}/aceitar", null)).EnsureSuccessStatusCode();

        await using (var db = Fixture.CreateContext())
        {
            var row = await db.Empresas.SingleAsync(x => x.Id == company.Id);
            row.AssinaturaAtiva = true;
            await db.SaveChangesAsync();
        }
        var options = (await owner.GetFromJsonAsync<CompanyBookingOptionsDto>(
            $"/api/v2/empresas/{company.Id}/agendamentos/opcoes?date={date:yyyy-MM-dd}"))!;
        Assert.Equal(ownerId, Assert.Single(options.Professionals).Id);
        var companyCustomer = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/clientes",
            new { name = "Cliente empresa", email = "proprio-empresa@example.test", mobile = "11988888888" }))
            .Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var companyService = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/servicos",
            new { name = "Corte empresa", durationMinutes = 30, price = 55m }))
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        Assert.Equal(HttpStatusCode.Created,
            (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/agendamentos", new
            {
                customerId = companyCustomer.Id,
                serviceId = companyService.Id,
                professionalId = ownerId,
                spaceId = chair.Id,
                date,
                startTime = "10:00"
            })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await owner.PostAsJsonAsync(personalPath,
                new { customerId = customer.Id, serviceId = service.Id, date, startTime = "11:00" })).StatusCode);
        Assert.Single((await owner.GetFromJsonAsync<EmpresaDto[]>("/api/v2/empresas"))!,
            x => x.Id == company.Id);
    }

    [Fact]
    public async Task NullPeriodReturnsBadRequestWithoutCreatingInvitation()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await api.AttendantAsync();
        var company = await Company(owner, "Convite inválido");
        var response = await owner.PostAsJsonAsync($"/api/v2/convites-empresa/empresa/{company.Id}",
            new { email = "profissional@invalid.test", role = "Profissional", periods = new object?[] { null } });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.False(await db.CompanyInvitations.AnyAsync(x => x.CompanyId == company.Id));
    }

    [Fact]
    public async Task PendingInvitationReservesChairButOnlyAcceptanceBlocksPersonalAgenda()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _, _) = await User(api);
        var (professional, professionalId, email) = await User(api);
        var (another, _, anotherEmail) = await User(api);
        using var ownerClient = owner;
        using var professionalClient = professional;
        using var anotherClient = another;
        var company = await Company(owner, "Barbearia");
        var chair = await Space(owner, company.Id, "Cadeira 1");
        var otherChair = await Space(owner, company.Id, "Cadeira 2");
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30));
        var path = $"/api/v2/convites-empresa/empresa/{company.Id}";
        Assert.Equal(HttpStatusCode.NotFound, (await another.GetAsync(path)).StatusCode);
        var first = await owner.PostAsJsonAsync(path, Proposal(email, chair.Id, (int)date.DayOfWeek));
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var invitation = (await first.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        Assert.Equal("Pending", invitation.Status);
        Assert.Equal(HttpStatusCode.Conflict,
            (await owner.PostAsJsonAsync(path, Proposal(anotherEmail, chair.Id, (int)date.DayOfWeek))).StatusCode);
        Assert.Equal(HttpStatusCode.Created,
            (await owner.PostAsJsonAsync(path, Proposal(anotherEmail, otherChair.Id, (int)date.DayOfWeek))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await another.PostAsync($"/api/v2/convites-empresa/{invitation.Id}/aceitar", null)).StatusCode);

        var customer = (await (await professional.PostAsJsonAsync("/api/v2/particular/clientes",
            new { name = "Cliente", email = "cliente@example.test", mobile = "11999999999" }))
            .Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await professional.PostAsJsonAsync("/api/v2/particular/servicos",
            new { name = "Corte", durationMinutes = 30, price = 50m }))
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var bookingPath = "/api/v2/particular/agendamentos";
        var booking = await professional.PostAsJsonAsync(bookingPath,
            new { customerId = customer.Id, serviceId = service.Id, date, startTime = "11:00" });
        Assert.Equal(HttpStatusCode.Created, booking.StatusCode);
        var booked = (await booking.Content.ReadFromJsonAsync<ContextBookingDto>())!;
        Assert.Equal(HttpStatusCode.Conflict,
            (await professional.PostAsync($"/api/v2/convites-empresa/{invitation.Id}/aceitar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await professional.PutAsync($"{bookingPath}/{booked.Id}/cancelar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await professional.PostAsync($"/api/v2/convites-empresa/{invitation.Id}/aceitar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await professional.PostAsJsonAsync(bookingPath,
                new { customerId = customer.Id, serviceId = service.Id, date, startTime = "11:00" })).StatusCode);
        var series = new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            occurrences = new[] { new { date, startTime = "11:00" },
                new { date = date.AddDays(7), startTime = "16:00" } }
        };
        var preview = (await (await professional.PostAsJsonAsync($"{bookingPath}/serie/previa", series))
            .Content.ReadFromJsonAsync<PersonalSeriesPreviewDto>())!;
        Assert.Equal("HORARIO_CONTRATADO", preview.Occurrences[0].IssueCode);
        Assert.True(preview.Occurrences[1].CanCreate);
        Assert.Equal(HttpStatusCode.Conflict,
            (await professional.PostAsJsonAsync($"{bookingPath}/serie", series)).StatusCode);
        var outside = await professional.PostAsJsonAsync(bookingPath,
            new { customerId = customer.Id, serviceId = service.Id, date, startTime = "16:00" });
        Assert.Equal(HttpStatusCode.Created, outside.StatusCode);
        var outsideBooking = (await outside.Content.ReadFromJsonAsync<ContextBookingDto>())!;
        Assert.Equal(HttpStatusCode.Conflict,
            (await professional.PostAsJsonAsync($"{bookingPath}/{outsideBooking.Id}/propostas",
                new { date, startTime = "11:00" })).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.True(await db.VinculosEmpresa.AnyAsync(x => x.EmpresaId == company.Id &&
            x.UsuarioId == professionalId && x.Estado == EstadoVinculo.Ativo));
    }

    [Fact]
    public async Task RevokedAndExpiredInvitationsReleaseTheChair()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _, _) = await User(api);
        var (first, _, firstEmail) = await User(api);
        var (second, _, secondEmail) = await User(api);
        using var ownerClient = owner;
        using var firstClient = first;
        using var secondClient = second;
        var company = await Company(owner, "Salão");
        var chair = await Space(owner, company.Id, "Estação");
        var path = $"/api/v2/convites-empresa/empresa/{company.Id}";
        var firstResponse = await owner.PostAsJsonAsync(path, Proposal(firstEmail, chair.Id, 1));
        var firstInvitation = (await firstResponse.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        Assert.Equal(HttpStatusCode.NotFound,
            (await second.PostAsync($"/api/v2/convites-empresa/{firstInvitation.Id}/revogar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await owner.PostAsync($"/api/v2/convites-empresa/{firstInvitation.Id}/revogar", null)).StatusCode);
        var secondResponse = await owner.PostAsJsonAsync(path, Proposal(secondEmail, chair.Id, 1));
        Assert.Equal(HttpStatusCode.Created, secondResponse.StatusCode);
        var secondInvitation = (await secondResponse.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        await using (var db = Fixture.CreateContext())
        {
            var row = await db.CompanyInvitations.SingleAsync(x => x.Id == secondInvitation.Id);
            row.CreatedAtUtc = DateTime.UtcNow.AddDays(-8);
            row.ExpiresAtUtc = DateTime.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Conflict,
            (await second.PostAsync($"/api/v2/convites-empresa/{secondInvitation.Id}/aceitar", null)).StatusCode);
        var mine = (await second.GetFromJsonAsync<CompanyInvitationDto[]>("/api/v2/convites-empresa/meus"))!;
        Assert.Equal("Expired", Assert.Single(mine).Status);
        Assert.Equal(HttpStatusCode.Created,
            (await owner.PostAsJsonAsync(path, Proposal(firstEmail, chair.Id, 1))).StatusCode);
    }

    [Fact]
    public async Task ConcurrentInvitationsCannotReserveTheSameChair()
    {
        var diagnostics = new SafeApiErrorDiagnostics();
        await using var api = new TestApi(Fixture.ConnectionString, diagnostics.Register);
        var (owner, _, _) = await User(api);
        var (first, _, firstEmail) = await User(api);
        var (second, _, secondEmail) = await User(api);
        using var ownerClient = owner;
        using var firstClient = first;
        using var secondClient = second;
        var company = await Company(owner, "Clínica");
        var room = await Space(owner, company.Id, "Sala 1");
        var path = $"/api/v2/convites-empresa/empresa/{company.Id}";
        var responses = await Task.WhenAll(
            owner.PostAsJsonAsync(path, Proposal(firstEmail, room.Id, 2)),
            owner.PostAsJsonAsync(path, Proposal(secondEmail, room.Id, 2)));
        var details = string.Join(" | ", await Task.WhenAll(responses.Select(async response =>
            $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}"))) +
            " | diagnostics: " + diagnostics.Codes;
        Assert.True(responses.Count(x => x.StatusCode == HttpStatusCode.Created) == 1, details);
        Assert.True(responses.Count(x => x.StatusCode == HttpStatusCode.Conflict) == 1, details);
        await using var db = Fixture.CreateContext();
        Assert.Equal(1, await db.CompanyInvitations.CountAsync(x => x.CompanyId == company.Id));
    }

    [Fact]
    public async Task DeadlockAtInvitationCommitReturnsConflictWithoutReservingPeriod()
    {
        await using var api = new TestApi(Fixture.ConnectionString, services =>
        {
            services.RemoveAll<IDbContextFactory<AppDbContext>>();
            services.AddSingleton<IDbContextFactory<AppDbContext>>(new PooledDbContextFactory<AppDbContext>(
                new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Fixture.ConnectionString)
                    .AddInterceptors(new RejectInvitationCommit()).Options));
        });
        var (owner, _, _) = await User(api);
        var (professional, _, email) = await User(api);
        using var ownerClient = owner;
        using var professionalClient = professional;
        var company = await Company(owner, "Convite com deadlock");
        var room = await Space(owner, company.Id, "Sala");
        var response = await owner.PostAsJsonAsync($"/api/v2/convites-empresa/empresa/{company.Id}",
            Proposal(email, room.Id, 2));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("CONCORRENCIA_REPETIR", (await response.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("codigo").GetString());
        await using var db = Fixture.CreateContext();
        Assert.False(await db.CompanyInvitations.AnyAsync(x => x.CompanyId == company.Id));
        Assert.False(await db.ContractedPeriods.AnyAsync(x => x.SpaceId == room.Id));
    }

    private sealed class RejectInvitationCommit : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction,
            TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context?.ChangeTracker.Entries<CompanyInvitation>().Any() == true)
                throw new PostgresException("Deadlock controlado", "ERROR", "ERROR", PostgresErrorCodes.DeadlockDetected);
            return base.TransactionCommittingAsync(transaction, eventData, result, cancellationToken);
        }
    }

    [Fact]
    public async Task RejoiningDoesNotRestoreOldDelegatedPermissions()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _, _) = await User(api);
        var (professional, professionalId, email) = await User(api);
        using var ownerClient = owner;
        using var professionalClient = professional;
        var company = await Company(owner, "Estúdio");
        var chair = await Space(owner, company.Id, "Cadeira");
        var path = $"/api/v2/convites-empresa/empresa/{company.Id}";
        var first = (await (await owner.PostAsJsonAsync(path, Proposal(email, chair.Id, 1)))
            .Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        (await professional.PostAsync($"/api/v2/convites-empresa/{first.Id}/aceitar", null))
            .EnsureSuccessStatusCode();
        Guid membershipId;
        await using (var db = Fixture.CreateContext())
            membershipId = await db.VinculosEmpresa.Where(x => x.EmpresaId == company.Id &&
                x.UsuarioId == professionalId).Select(x => x.Id).SingleAsync();
        var permissionPath = $"/api/v2/empresas/{company.Id}/vinculos/{membershipId}/funcoes/{FuncoesEmpresa.FinanceiroDashboardLer}";
        (await owner.PutAsJsonAsync(permissionPath, new { conceder = true })).EnsureSuccessStatusCode();
        await using (var db = Fixture.CreateContext())
        {
            var membership = await db.VinculosEmpresa.SingleAsync(x => x.Id == membershipId);
            membership.Estado = EstadoVinculo.Encerrado;
            await db.SaveChangesAsync();
        }
        var secondResponse = await owner.PostAsJsonAsync(path, Proposal(email, chair.Id, 1));
        Assert.Equal(HttpStatusCode.Created, secondResponse.StatusCode);
        var second = (await secondResponse.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        (await professional.PostAsync($"/api/v2/convites-empresa/{second.Id}/aceitar", null))
            .EnsureSuccessStatusCode();
        await using (var db = Fixture.CreateContext())
        {
            Assert.False(await db.PermissoesVinculo.AnyAsync(x => x.VinculoId == membershipId));
            Assert.True(await db.VinculosEmpresa.AnyAsync(x => x.Id == membershipId &&
                x.AcceptedInvitationId == second.Id && x.Estado == EstadoVinculo.Ativo));
        }
    }
}

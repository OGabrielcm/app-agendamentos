using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.IntegrationTests;

public sealed class CompanyPilotTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private async Task Set(Guid company, bool enabled, string reason)
    {
        await using var db = Fixture.CreateContext();
        await new CompanyPilotAdministration(db, TimeProvider.System).SetAsync(company, enabled, reason, default);
    }

    [Fact]
    public async Task PilotIsAdministrativeIdempotentAndDoesNotSimulateSubscription()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await api.AttendantAsync();
        var response = await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Piloto QA", pilotoAtivo = true });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Piloto QA" })).Content.ReadFromJsonAsync<EmpresaDto>())!;
        Assert.False(company.PilotoAtivo);
        Assert.False(company.OperacaoHabilitada);
        await Set(company.Id, true, "  Validação interna  ");
        await Set(company.Id, true, "Repetição");
        var current = (await owner.GetFromJsonAsync<EmpresaDto>($"/api/v2/empresas/{company.Id}"))!;
        Assert.True(current.PilotoAtivo);
        Assert.True(current.PodeGerirEspacos);
        Assert.True(current.OperacaoHabilitada);
        Assert.False(current.AssinaturaAtiva);
        Assert.Equal(5, current.LimiteEspacos);
        await using var db = Fixture.CreateContext();
        var audit = await db.AuditEvents.SingleAsync(x => x.Action == "Empresa.PilotoAtivado");
        Assert.Equal(company.Id, audit.EmpresaId);
        Assert.Equal(company.Id, audit.ResourceId);
        Assert.Null(audit.ActorId);
        Assert.Equal("Validação interna", audit.Reason);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/piloto", new { enabled = true })).StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task InvalidReasonLeavesCompanyAndAuditUntouched(string reason)
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await api.AttendantAsync();
        var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Sem alteração" })).Content.ReadFromJsonAsync<EmpresaDto>())!;
        await Assert.ThrowsAsync<BusinessException>(() => Set(company.Id, true, reason));
        await using var db = Fixture.CreateContext();
        Assert.False((await db.Empresas.SingleAsync()).PilotoAtivo);
        Assert.False(await db.AuditEvents.AnyAsync(x => x.Action == "Empresa.PilotoAtivado"));
    }

    [Fact]
    public async Task CliRejectsUnknownOptionsWithoutChangingState()
    {
        await using var db = Fixture.CreateContext();
        var command = new[] { "set-company-pilot", "--company-id", Guid.NewGuid().ToString(), "--enabled", "true", "--unexpected", "reason" };
        Assert.Equal(1, await CompanyPilotCommand.RunAsync(command, new CompanyPilotAdministration(db, TimeProvider.System)));
        Assert.Empty(await db.AuditEvents.ToListAsync());
    }

    [Fact]
    public async Task PilotAllowsRealBusinessFlowAndDeactivationPreservesBookings()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await api.AttendantAsync();
        var (user, email, password) = await api.AccountAsync();
        using var professional = api.CreateClient();
        professional.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(professional, email, password));
        var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Piloto funcional" })).Content.ReadFromJsonAsync<EmpresaDto>())!;
        await Set(company.Id, true, "Demonstrar fluxo completo");
        var space = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos", new { nome = "Sala QA" })).Content.ReadFromJsonAsync<EspacoDto>())!;
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
        var invitation = (await (await owner.PostAsJsonAsync($"/api/v2/convites-empresa/empresa/{company.Id}", new { email, role = "Profissional", periods = new[] { new { spaceId = space.Id, dayOfWeek = (int)date.DayOfWeek, startsAt = "08:00", endsAt = "17:00" } } })).Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        Assert.Equal("Sala QA", invitation.Periods.Single().SpaceName);
        (await professional.PostAsync($"/api/v2/convites-empresa/{invitation.Id}/aceitar", null)).EnsureSuccessStatusCode();
        var customer = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/clientes", new { name = "Cliente QA", email = "qa@example.test", mobile = "00000000000" })).Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/servicos", new { name = "Consulta", durationMinutes = 30, price = 50 })).Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var path = $"/api/v2/empresas/{company.Id}/agendamentos";
        var options = (await owner.GetFromJsonAsync<CompanyBookingOptionsDto>($"{path}/opcoes?date={date:yyyy-MM-dd}"))!;
        Assert.True(options.CanCreate);
        Assert.True(options.PilotActive);
        Assert.False(options.SubscriptionActive);
        var payload = new { customerId = customer.Id, serviceId = service.Id, professionalId = user.Id, spaceId = space.Id, date, startTime = "10:00" };
        var created = await owner.PostAsJsonAsync(path, payload);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var booking = (await created.Content.ReadFromJsonAsync<CompanyBookingDto>())!;
        await Set(company.Id, false, "Encerrar teste interno");
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(path, payload)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await owner.PostAsJsonAsync($"{path}/{booking.Id}/propostas", new { date, startTime = "11:00" })).StatusCode);
        await using (var resolution = Fixture.CreateContext())
        {
            Assert.Equal(booking.Id, (await resolution.ContextBookings.SingleAsync()).Id);
            var proposal = await resolution.BookingChangeProposals.SingleAsync();
            Assert.Equal(booking.Id, proposal.BookingId);
            Assert.Equal(BookingProposalStatus.Pending, proposal.Status);
        }
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"{path}/{booking.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.PutAsync($"{path}/{booking.Id}/cancelar", null)).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.Equal(ContextBookingStatus.Cancelado, (await db.ContextBookings.SingleAsync()).Status);
        Assert.Equal(BookingProposalStatus.Invalidated, (await db.BookingChangeProposals.SingleAsync()).Status);
        Assert.Equal(EstadoVinculo.Ativo, (await db.VinculosEmpresa.SingleAsync()).Estado);
        Assert.Equal(2, await db.AuditEvents.CountAsync(x => x.Action.StartsWith("Empresa.Piloto")));
    }
}

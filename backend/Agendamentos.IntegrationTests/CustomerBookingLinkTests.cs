using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.IntegrationTests;

public sealed class CustomerBookingLinkTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static async Task<(HttpClient Client, Guid Id, string Email)> User(TestApi api)
    {
        var (user, email, password) = await api.AccountAsync();
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        return (client, user.Id, email);
    }

    [Fact]
    public async Task PersonalLinkIsScopedRotatedAndClientCancellationIsRecorded()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, actor, _) = await User(api);
        var (outsider, _, _) = await User(api);
        using var ownerClient = owner;
        using var outsiderClient = outsider;
        using var publicClient = api.CreateClient();
        var customer = (await (await owner.PostAsJsonAsync("/api/v2/particular/clientes",
            new { name = "Cliente", email = "cliente@link.test", mobile = "11999999999" }))
            .Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await owner.PostAsJsonAsync("/api/v2/particular/servicos",
            new { name = "Consulta", durationMinutes = 30, price = 70m }))
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(4));
        var booking = (await (await owner.PostAsJsonAsync("/api/v2/particular/agendamentos",
            new { customerId = customer.Id, serviceId = service.Id, date, startTime = "10:00" }))
            .Content.ReadFromJsonAsync<ContextBookingDto>())!;
        var issue = $"/api/v2/particular/agendamentos/{booking.Id}/link-cliente";
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.PostAsync(issue, null)).StatusCode);
        var first = (await (await owner.PostAsync(issue, null)).Content
            .ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        Assert.Equal(64, first.Token.Length);
        await using (var db = Fixture.CreateContext())
        {
            var stored = await db.ContextBookings.SingleAsync(x => x.Id == booking.Id);
            Assert.NotEqual(first.Token, stored.CustomerLinkHash);
            Assert.Equal(actor, stored.PersonalOwnerId);
        }
        var read = "/api/v2/cliente/atendimento/consultar";
        Assert.Equal(HttpStatusCode.NotFound,
            (await publicClient.PostAsJsonAsync(read, new { token = new string('F', 64) })).StatusCode);
        var details = (await (await publicClient.PostAsJsonAsync(read, new { first.Token }))
            .Content.ReadFromJsonAsync<CustomerBookingViewDto>())!;
        Assert.Equal("Cliente", details.CustomerName);
        Assert.True(details.CanCancel);
        var second = (await (await owner.PostAsync(issue, null)).Content
            .ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        Assert.Equal(HttpStatusCode.NotFound,
            (await publicClient.PostAsJsonAsync(read, new { first.Token })).StatusCode);
        var cancel = "/api/v2/cliente/atendimento/cancelar";
        var response = await publicClient.PostAsJsonAsync(cancel,
            new { second.Token, note = " Preciso remarcar. " });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await publicClient.PostAsJsonAsync(cancel, new { second.Token })).StatusCode);
        await using var check = Fixture.CreateContext();
        var saved = await check.ContextBookings.SingleAsync(x => x.Id == booking.Id);
        Assert.Equal(ContextBookingStatus.Cancelado, saved.Status);
        Assert.True(saved.CancelledByCustomer);
        Assert.Equal("Preciso remarcar.", saved.CancellationNote);
        Assert.False(saved.LateCancellation);
        Assert.True(await check.AuditEvents.AnyAsync(x => x.ResourceId == booking.Id &&
            x.Action == "AgendamentoCliente.Cancelado" && x.ActorId == null));
        var calendar = await owner.GetFromJsonAsync<MyContextCalendarDto>(
            $"/api/v2/minha-agenda?from={date:yyyy-MM-dd}&to={date:yyyy-MM-dd}");
        Assert.Equal("Preciso remarcar.", Assert.Single(calendar!.Bookings).CancellationNote);
        saved.StartsAtUtc = DateTime.UtcNow.AddHours(-1);
        saved.EndsAtUtc = DateTime.UtcNow.AddMinutes(-30);
        await check.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound,
            (await publicClient.PostAsJsonAsync(read, new { second.Token })).StatusCode);
    }

    [Fact]
    public async Task CompanyLinkRespectsProfessionalScopeAndCompanyDeadline()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _, _) = await User(api);
        var (professional, professionalId, email) = await User(api);
        var (outsider, _, _) = await User(api);
        using var ownerClient = owner;
        using var professionalClient = professional;
        using var outsiderClient = outsider;
        using var publicClient = api.CreateClient();
        var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas",
            new { nome = "Barbearia" })).Content.ReadFromJsonAsync<EmpresaDto>())!;
        var chair = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos",
            new { nome = "Cadeira 1" })).Content.ReadFromJsonAsync<EspacoDto>())!;
        await using (var db = Fixture.CreateContext())
        {
            var row = await db.Empresas.SingleAsync(x => x.Id == company.Id);
            row.AssinaturaAtiva = true;
            row.CancellationNoticeHours = 168;
            await db.SaveChangesAsync();
        }
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        var invitation = (await (await owner.PostAsJsonAsync(
            $"/api/v2/convites-empresa/empresa/{company.Id}", new
            {
                email,
                role = "Profissional",
                periods = new[] { new { spaceId = chair.Id, dayOfWeek = (int)date.DayOfWeek,
                    startsAt = "08:00", endsAt = "15:00" } }
            })).Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        (await professional.PostAsync($"/api/v2/convites-empresa/{invitation.Id}/aceitar", null))
            .EnsureSuccessStatusCode();
        var customer = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/clientes",
            new { name = "Cliente empresa", email = "cliente@empresa.test", mobile = "11988888888" }))
            .Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/servicos",
            new { name = "Corte", durationMinutes = 30, price = 55m }))
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var path = $"/api/v2/empresas/{company.Id}/agendamentos";
        var booking = (await (await owner.PostAsJsonAsync(path, new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            professionalId,
            spaceId = chair.Id,
            date,
            startTime = "10:00"
        })).Content.ReadFromJsonAsync<CompanyBookingDto>())!;
        var issue = $"{path}/{booking.Id}/link-cliente";
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.PostAsync(issue, null)).StatusCode);
        var link = (await (await professional.PostAsync(issue, null)).Content
            .ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        (await owner.PostAsJsonAsync($"{path}/{booking.Id}/propostas", new { date, startTime = "11:00" }))
            .EnsureSuccessStatusCode();
        (await publicClient.PostAsJsonAsync("/api/v2/cliente/atendimento/proposta/aceitar",
            new { link.Token }))
            .EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await publicClient.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/cancelar", new { link.Token })).StatusCode);
        link = (await (await professional.PostAsync(issue, null)).Content
            .ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        var details = (await (await publicClient.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/consultar", new { link.Token }))
            .Content.ReadFromJsonAsync<CustomerBookingViewDto>())!;
        Assert.Equal("Barbearia", details.CompanyName);
        Assert.Equal(new TimeOnly(11, 0), details.StartTime);
        Assert.True(details.LateIfCancelledNow);
        (await publicClient.PostAsJsonAsync("/api/v2/cliente/atendimento/cancelar",
            new { link.Token, note = (string?)null })).EnsureSuccessStatusCode();
        var visible = await owner.GetFromJsonAsync<CompanyBookingDto>($"{path}/{booking.Id}");
        Assert.True(visible!.CancelledByCustomer);
        Assert.True(visible.LateCancellation);
        Assert.Null(visible.CancellationNote);
    }
}

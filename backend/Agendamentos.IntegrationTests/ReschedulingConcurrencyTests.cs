using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Agendamentos.IntegrationTests;

public sealed class ReschedulingConcurrencyTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private TestApi Api(PauseTransition gate) => new(Fixture.ConnectionString, services =>
    {
        services.RemoveAll<IDbContextFactory<AppDbContext>>();
        services.AddSingleton<IDbContextFactory<AppDbContext>>(new PooledDbContextFactory<AppDbContext>(
            new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Fixture.ConnectionString)
                .AddInterceptors(gate).Options));
    });

    private static async Task<ContextBookingDto> CreateBooking(HttpClient owner)
    {
        var customer = (await (await owner.PostAsJsonAsync("/api/v2/particular/clientes",
            new { name = "Cliente", email = "cliente@race.test", mobile = "00000000000" }))
            .Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await owner.PostAsJsonAsync("/api/v2/particular/servicos",
            new { name = "Consulta", durationMinutes = 30, price = 50m }))
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3);
        var response = await owner.PostAsJsonAsync("/api/v2/particular/agendamentos",
            new { customerId = customer.Id, serviceId = service.Id, date, startTime = "10:00" });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ContextBookingDto>())!;
    }

    [Fact]
    public async Task DirectRescheduleIsBlockedAndOnlyAcceptedProposalInvalidatesTheLink()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await api.AttendantAsync();
        using var customer = api.CreateClient();
        var booking = await CreateBooking(owner);
        var path = $"/api/v2/particular/agendamentos/{booking.Id}";
        var oldLink = (await (await owner.PostAsync(path + "/link-cliente", null))
            .Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PutAsJsonAsync(path + "/reagendar",
            new { booking.Date, startTime = "10:00" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(path + "/propostas",
            new { booking.Date, startTime = "10:00" })).StatusCode);
        (await customer.PostAsJsonAsync("/api/v2/cliente/atendimento/consultar", new { oldLink.Token }))
            .EnsureSuccessStatusCode();
        (await owner.PostAsJsonAsync(path + "/propostas", new { booking.Date, startTime = "11:00" }))
            .EnsureSuccessStatusCode();
        (await customer.PostAsJsonAsync("/api/v2/cliente/atendimento/proposta/aceitar",
            new { oldLink.Token }))
            .EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await customer.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/consultar", new { oldLink.Token })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await customer.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/cancelar", new { oldLink.Token })).StatusCode);
        var newLink = (await (await owner.PostAsync(path + "/link-cliente", null))
            .Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        var details = (await (await customer.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/consultar", new { newLink.Token }))
            .Content.ReadFromJsonAsync<CustomerBookingViewDto>())!;
        Assert.Equal(new TimeOnly(11, 0), details.StartTime);
        Assert.True(details.CanCancel);
    }

    [Fact]
    public async Task CustomerCancellationCannotOverrideAcceptedProposalDuringTheRequest()
    {
        var gate = new PauseTransition(ContextBookingStatus.Cancelado);
        await using var api = Api(gate);
        using var owner = await api.AttendantAsync();
        using var customer = api.CreateClient();
        var booking = await CreateBooking(owner);
        var path = $"/api/v2/particular/agendamentos/{booking.Id}";
        var nextDate = booking.Date.AddDays(2);
        (await owner.PostAsJsonAsync(path + "/propostas",
            new { date = nextDate, startTime = "11:00" })).EnsureSuccessStatusCode();
        var link = (await (await owner.PostAsync(path + "/link-cliente", null))
            .Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        var cancellation = customer.PostAsJsonAsync("/api/v2/cliente/atendimento/cancelar", new { link.Token });
        try
        {
            await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(20));
            (await customer.PostAsJsonAsync("/api/v2/cliente/atendimento/proposta/aceitar",
                new { link.Token }))
                .EnsureSuccessStatusCode();
        }
        finally { gate.Release.TrySetResult(); }
        Assert.Equal(HttpStatusCode.Conflict, (await cancellation).StatusCode);
        await using var db = Fixture.CreateContext();
        var saved = await db.ContextBookings.SingleAsync(x => x.Id == booking.Id);
        Assert.Equal(nextDate, saved.Date);
        Assert.Equal(ContextBookingStatus.Agendado, saved.Status);
        Assert.False(saved.CancelledByCustomer);
        Assert.False(await db.AuditEvents.AnyAsync(x => x.ResourceId == booking.Id && x.Action == "AgendamentoCliente.Cancelado"));
    }

    [Fact]
    public async Task StartedAppointmentCannotReceiveProposalAndCanBeCompleted()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await api.AttendantAsync();
        var booking = await CreateBooking(owner);
        await using (var setup = Fixture.CreateContext())
        {
            var row = await setup.ContextBookings.SingleAsync(x => x.Id == booking.Id);
            row.Date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
            row.StartsAtUtc = row.Date.ToDateTime(row.StartTime, DateTimeKind.Utc);
            row.EndsAtUtc = row.Date.ToDateTime(row.EndTime, DateTimeKind.Utc);
            await setup.SaveChangesAsync();
        }
        var path = $"/api/v2/particular/agendamentos/{booking.Id}";
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(path + "/propostas",
            new { booking.Date, startTime = "11:00" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.PutAsync(path + "/concluir", null)).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.Equal(ContextBookingStatus.Concluido, await db.ContextBookings
            .Where(x => x.Id == booking.Id).Select(x => x.Status).SingleAsync());
    }

    private sealed class PauseTransition(ContextBookingStatus status) : SaveChangesInterceptor
    {
        private int _paused;
        public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<ContextBooking>()
                .Any(x => x.State == EntityState.Modified && x.Entity.Status == status) &&
                Interlocked.CompareExchange(ref _paused, 1, 0) == 0)
            {
                Reached.TrySetResult();
                await Release.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            }
            return result;
        }
    }
}

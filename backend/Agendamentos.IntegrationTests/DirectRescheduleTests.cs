using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Communications;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Agendamentos.IntegrationTests;

public sealed class DirectRescheduleTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static readonly DateOnly MonthA = FirstOfMonth(1);
    private static readonly DateOnly MonthB = FirstOfMonth(2);

    private static DateOnly FirstOfMonth(int offset)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return new DateOnly(today.Year, today.Month, 1).AddMonths(offset);
    }

    private TestApi Api(PauseReschedule gate) => new(Fixture.ConnectionString, services =>
    {
        services.RemoveAll<IDbContextFactory<AppDbContext>>();
        services.AddSingleton<IDbContextFactory<AppDbContext>>(new PooledDbContextFactory<AppDbContext>(
            new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Fixture.ConnectionString)
                .AddInterceptors(gate).Options));
    });

    private sealed record Catalog(Guid CustomerId, Guid ServiceId);

    private static async Task<Catalog> CatalogAsync(HttpClient owner)
    {
        var customer = (await (await owner.PostAsJsonAsync("/api/v2/particular/clientes",
            new { name = "Cliente Remarcação", email = $"{Guid.NewGuid():N}@reschedule.test", mobile = "00000000000" }))
            .Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await owner.PostAsJsonAsync("/api/v2/particular/servicos",
            new { name = "Consulta", durationMinutes = 30, price = 50m }))
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        return new(customer.Id, service.Id);
    }

    private static async Task<ContextBookingDto> BookAsync(HttpClient owner, Catalog catalog, DateOnly date, string start)
    {
        var response = await owner.PostAsJsonAsync("/api/v2/particular/agendamentos",
            new { customerId = catalog.CustomerId, serviceId = catalog.ServiceId, date, startTime = start });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ContextBookingDto>())!;
    }

    private static Task<HttpResponseMessage> MoveAsync(HttpClient owner, Guid id, DateOnly date, string start) =>
        owner.PostAsJsonAsync($"/api/v2/particular/agendamentos/{id}/remarcar", new { date, startTime = start });

    private static async Task<string> CodeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString()!;

    private static async Task FillAsync(HttpClient owner, Catalog catalog, DateOnly month, int count)
    {
        for (var index = 0; index < count; index++)
            await BookAsync(owner, catalog, month.AddDays(index / 8 + 1), new TimeOnly(9, 0).AddMinutes(30 * (index % 8)).ToString("HH:mm"));
    }

    [Fact]
    public async Task Direct_reschedule_moves_the_same_booking_and_clears_presence_link_and_proposal()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await api.AttendantAsync();
        using var customer = api.CreateClient();
        var catalog = await CatalogAsync(owner);
        var booking = await BookAsync(owner, catalog, MonthA.AddDays(2), "10:00");
        var path = $"/api/v2/particular/agendamentos/{booking.Id}";
        (await owner.PutAsync(path + "/confirmar", null)).EnsureSuccessStatusCode();
        var link = (await (await owner.PostAsync(path + "/link-cliente", null))
            .Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        (await owner.PostAsJsonAsync(path + "/propostas", new { date = MonthA.AddDays(3), startTime = "15:00" }))
            .EnsureSuccessStatusCode();

        var response = await MoveAsync(owner, booking.Id, MonthA.AddDays(4), "11:30");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var moved = (await response.Content.ReadFromJsonAsync<ContextBookingDto>())!;
        Assert.Equal(booking.Id, moved.Id);
        Assert.Equal(MonthA.AddDays(4), moved.Date);
        Assert.Equal(new TimeOnly(11, 30), moved.StartTime);
        Assert.Equal(new TimeOnly(12, 0), moved.EndTime);
        Assert.Equal("Agendado", moved.Status);
        Assert.Null(moved.ConfirmedAtUtc);
        Assert.Null(moved.ArrivedAtUtc);
        Assert.Equal(HttpStatusCode.NotFound, (await customer.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/consultar", new { link.Token })).StatusCode);

        await using var db = Fixture.CreateContext();
        Assert.Equal(1, await db.ContextBookings.CountAsync());
        var proposal = await db.BookingChangeProposals.SingleAsync(x => x.BookingId == booking.Id);
        Assert.Equal(BookingProposalStatus.Invalidated, proposal.Status);
        var audit = await db.AuditEvents.SingleAsync(x => x.ResourceId == booking.Id &&
            x.Action == "AgendamentoContextual.Remarcado");
        Assert.NotNull(audit.ActorId);
        Assert.True(await db.NotificationJobs.AnyAsync(x => x.BookingId == booking.Id &&
            x.Kind == NotificationKind.Rescheduled));
    }

    [Fact]
    public async Task Direct_reschedule_applies_the_same_validations_as_creation()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await api.AttendantAsync();
        using var stranger = await api.AttendantAsync();
        var catalog = await CatalogAsync(owner);
        var booking = await BookAsync(owner, catalog, MonthA.AddDays(2), "10:00");
        var other = await BookAsync(owner, catalog, MonthA.AddDays(2), "14:00");
        (await owner.PostAsJsonAsync("/api/v2/particular/bloqueios",
            new { date = MonthA.AddDays(5), startTime = "08:00", endTime = "12:00", reason = "Curso" }))
            .EnsureSuccessStatusCode();

        var same = await MoveAsync(owner, booking.Id, booking.Date, "10:00");
        Assert.Equal(HttpStatusCode.Conflict, same.StatusCode);
        Assert.Equal("SEM_ALTERACAO", await CodeAsync(same));
        var overlap = await MoveAsync(owner, booking.Id, other.Date, "14:15");
        Assert.Equal(HttpStatusCode.Conflict, overlap.StatusCode);
        Assert.Equal("HORARIO_INDISPONIVEL", await CodeAsync(overlap));
        var blocked = await MoveAsync(owner, booking.Id, MonthA.AddDays(5), "09:00");
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Equal("HORARIO_BLOQUEADO", await CodeAsync(blocked));
        var past = await MoveAsync(owner, booking.Id, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1), "10:00");
        Assert.Equal(HttpStatusCode.BadRequest, past.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await MoveAsync(stranger, booking.Id, MonthA.AddDays(6), "10:00")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(
            $"/api/v2/particular/agendamentos/{booking.Id}/remarcar", new { date = MonthA.AddDays(6) })).StatusCode);
        (await owner.PutAsync($"/api/v2/particular/agendamentos/{other.Id}/cancelar", null)).EnsureSuccessStatusCode();
        var cancelled = await MoveAsync(owner, other.Id, MonthA.AddDays(6), "10:00");
        Assert.Equal(HttpStatusCode.Conflict, cancelled.StatusCode);
        Assert.Equal("REMARCACAO_INDISPONIVEL", await CodeAsync(cancelled));
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PutAsJsonAsync(
            $"/api/v2/particular/agendamentos/{booking.Id}/reagendar", new { date = MonthA.AddDays(6), startTime = "10:00" })).StatusCode);

        await using var db = Fixture.CreateContext();
        var saved = await db.ContextBookings.SingleAsync(x => x.Id == booking.Id);
        Assert.Equal(booking.Date, saved.Date);
        Assert.Equal(booking.StartTime, saved.StartTime);
        Assert.False(await db.AuditEvents.AnyAsync(x => x.Action == "AgendamentoContextual.Remarcado"));
    }

    [Fact]
    public async Task Same_month_does_not_consume_quota_and_full_month_returns_limit()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await api.AttendantAsync();
        var catalog = await CatalogAsync(owner);
        await FillAsync(owner, catalog, MonthB, 30);
        var insideFull = await owner.GetFromJsonAsync<ContextBookingDto[]>(
            $"/api/v2/particular/agendamentos?from={MonthB.AddDays(1):yyyy-MM-dd}&to={MonthB.AddDays(1):yyyy-MM-dd}");
        var booking = await BookAsync(owner, catalog, MonthA.AddDays(2), "10:00");

        var withinFullMonth = await MoveAsync(owner, insideFull![0].Id, MonthB.AddDays(20), "16:00");
        Assert.Equal(HttpStatusCode.OK, withinFullMonth.StatusCode);
        var withinMonthA = await MoveAsync(owner, booking.Id, MonthA.AddDays(9), "16:00");
        Assert.Equal(HttpStatusCode.OK, withinMonthA.StatusCode);
        var intoFull = await MoveAsync(owner, booking.Id, MonthB.AddDays(21), "16:00");
        Assert.Equal(HttpStatusCode.Conflict, intoFull.StatusCode);
        Assert.Equal("LIMITE_AGENDAMENTOS", await CodeAsync(intoFull));

        await using var db = Fixture.CreateContext();
        Assert.Equal(30, await db.ContextBookings.CountAsync(x => x.Date >= MonthB && x.Date < MonthB.AddMonths(1)));
        Assert.Equal(MonthA.AddDays(9), (await db.ContextBookings.SingleAsync(x => x.Id == booking.Id)).Date);
    }

    [Fact]
    public async Task Concurrent_moves_into_the_same_slot_keep_only_one()
    {
        var gate = new PauseReschedule();
        await using var api = Api(gate);
        using var owner = await api.AttendantAsync();
        var catalog = await CatalogAsync(owner);
        var first = await BookAsync(owner, catalog, MonthA.AddDays(2), "09:00");
        var second = await BookAsync(owner, catalog, MonthA.AddDays(2), "10:00");
        var target = MonthA.AddDays(3);

        gate.Arm();
        var paused = MoveAsync(owner, first.Id, target, "15:00");
        HttpResponseMessage winner;
        try
        {
            await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(20));
            winner = await MoveAsync(owner, second.Id, target, "15:15");
        }
        finally { gate.Release.TrySetResult(); }
        var loser = await paused;

        Assert.Equal(HttpStatusCode.OK, winner.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, loser.StatusCode);
        Assert.Contains(await CodeAsync(loser), new[] { "HORARIO_INDISPONIVEL", "CONCORRENCIA_REPETIR" });
        await using var db = Fixture.CreateContext();
        Assert.Equal(1, await db.ContextBookings.CountAsync(x => x.Date == target));
        Assert.Equal(new TimeOnly(9, 0), (await db.ContextBookings.SingleAsync(x => x.Id == first.Id)).StartTime);
        Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.Action == "AgendamentoContextual.Remarcado"));
    }

    [Fact]
    public async Task Concurrent_moves_into_a_month_with_29_cannot_exceed_the_free_limit()
    {
        var gate = new PauseReschedule();
        await using var api = Api(gate);
        using var owner = await api.AttendantAsync();
        var catalog = await CatalogAsync(owner);
        await FillAsync(owner, catalog, MonthB, 29);
        var first = await BookAsync(owner, catalog, MonthA.AddDays(2), "09:00");
        var second = await BookAsync(owner, catalog, MonthA.AddDays(2), "10:00");

        gate.Arm();
        var paused = MoveAsync(owner, first.Id, MonthB.AddDays(20), "15:00");
        HttpResponseMessage winner;
        try
        {
            await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(20));
            winner = await MoveAsync(owner, second.Id, MonthB.AddDays(21), "15:00");
        }
        finally { gate.Release.TrySetResult(); }
        var loser = await paused;

        Assert.Equal(HttpStatusCode.OK, winner.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, loser.StatusCode);
        Assert.Equal("CONCORRENCIA_REPETIR", await CodeAsync(loser));
        await using var db = Fixture.CreateContext();
        Assert.Equal(30, await db.ContextBookings.CountAsync(x => x.Date >= MonthB && x.Date < MonthB.AddMonths(1) &&
            x.Status != ContextBookingStatus.Cancelado));
        Assert.Equal(MonthA.AddDays(2), (await db.ContextBookings.SingleAsync(x => x.Id == first.Id)).Date);
    }

    private sealed class PauseReschedule : SaveChangesInterceptor
    {
        private int _armed;
        public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Arm() => Interlocked.Exchange(ref _armed, 1);

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<ContextBooking>()
                .Any(x => x.State == EntityState.Modified && x.Property(b => b.StartsAtUtc).IsModified) &&
                Interlocked.CompareExchange(ref _armed, 0, 1) == 1)
            {
                Reached.TrySetResult();
                await Release.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            }
            return result;
        }
    }
}

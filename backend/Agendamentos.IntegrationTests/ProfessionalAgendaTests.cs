using System.Data;
using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class ProfessionalAgendaTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private const string HoursPath = "/api/v2/particular/horario-atendimento";
    private const string BlocksPath = "/api/v2/particular/bloqueios";

    [Fact]
    public async Task WorkingHoursStartWithDefaultAndReplaceAllDaysOnSave()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var owner = await ManualReceiptTestData.User(api);
        using var other = await ManualReceiptTestData.User(api);
        var initial = (await owner.Client.GetFromJsonAsync<WorkingHoursDto>(HoursPath))!;
        Assert.False(initial.Configured);
        Assert.Empty(initial.Days[0].Intervals);
        Assert.All(initial.Days.Skip(1), day =>
            Assert.Equal([new WorkingIntervalDto(new(9, 0), new(19, 0))], day.Intervals));

        var invalid = new object[]
        {
            new { days = new[] { Day(1, ("09:00", "12:00"), ("13:00", "15:00"), ("16:00", "18:00")) } },
            new { days = new[] { Day(1, ("09:00", "12:00"), ("11:45", "18:00")) } },
            new { days = new[] { Day(1, ("09:10", "12:00")) } },
            new { days = new[] { Day(1, ("12:00", "09:00")) } },
            new { days = new[] { Day(7, ("09:00", "12:00")) } },
            new { days = new[] { Day(2, ("09:00", "12:00")), Day(2, ("13:00", "14:00")) } }
        };
        foreach (var body in invalid)
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.Client.PutAsJsonAsync(HoursPath, body)).StatusCode);

        var saved = await owner.Client.PutAsJsonAsync(HoursPath,
            new { days = new[] { Day(1, ("08:00", "12:00"), ("14:00", "20:00")), Day(6, ("09:00", "13:00")) } });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.True(saved.Headers.CacheControl?.NoStore);
        var hours = (await saved.Content.ReadFromJsonAsync<WorkingHoursDto>())!;
        Assert.True(hours.Configured);
        Assert.Equal([new WorkingIntervalDto(new(8, 0), new(12, 0)), new WorkingIntervalDto(new(14, 0), new(20, 0))],
            hours.Days[1].Intervals);
        Assert.Empty(hours.Days[2].Intervals);
        Assert.Single(hours.Days[6].Intervals);

        Assert.Equal(HttpStatusCode.OK,
            (await owner.Client.PutAsJsonAsync(HoursPath, new { days = Array.Empty<object>() })).StatusCode);
        var closed = (await owner.Client.GetFromJsonAsync<WorkingHoursDto>(HoursPath))!;
        Assert.True(closed.Configured);
        Assert.All(closed.Days, day => Assert.Empty(day.Intervals));
        Assert.False((await other.Client.GetFromJsonAsync<WorkingHoursDto>(HoursPath))!.Configured);
    }

    [Fact]
    public async Task BlocksAreOwnedAndNeverOverlapBookingsProposalsOrOtherBlocks()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Personal(api);
        using var other = await ManualReceiptTestData.User(api);
        var booking = await data.Book(scope, "10:00", conclude: false);

        var created = await CreateBlock(scope, "14:00", "15:00", "  Almoço  ");
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var block = (await created.Content.ReadFromJsonAsync<TimeBlockDto>())!;
        Assert.Equal("Almoço", block.Reason);
        var range = $"?from={scope.Date:yyyy-MM-dd}&to={scope.Date:yyyy-MM-dd}";
        Assert.Equal([block], (await scope.Owner.Client.GetFromJsonAsync<TimeBlockDto[]>(BlocksPath + range))!);
        Assert.Empty((await other.Client.GetFromJsonAsync<TimeBlockDto[]>(BlocksPath + range))!);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.DeleteAsync($"{BlocksPath}/{block.Id}")).StatusCode);

        await AssertConflict(await CreateBlock(scope, "10:15", "11:00"), "HORARIO_OCUPADO");
        await AssertConflict(await CreateBlock(scope, "14:30", "16:00"), "HORARIO_BLOQUEADO");
        Assert.Equal(HttpStatusCode.Created, (await scope.Owner.Client.PostAsJsonAsync(
            $"{scope.BookingsPath}/{booking}/propostas", new { date = scope.Date, startTime = "16:00" })).StatusCode);
        await AssertConflict(await CreateBlock(scope, "16:00", "17:00"), "HORARIO_EM_PROPOSTA");

        var past = DateOnly.FromDateTime(data.Clock.Now.UtcDateTime).AddDays(-1);
        Assert.Equal(HttpStatusCode.BadRequest, (await scope.Owner.Client.PostAsJsonAsync(BlocksPath,
            new { date = past, startTime = "10:00", endTime = "11:00", reason = "Curso" })).StatusCode);
        foreach (var reason in new[] { "", "   ", new string('a', 61) })
            Assert.Equal(HttpStatusCode.BadRequest, (await CreateBlock(scope, "18:00", "19:00", reason)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await CreateBlock(scope, "19:00", "18:00")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await scope.Owner.Client.DeleteAsync($"{BlocksPath}/{block.Id}")).StatusCode);
        Assert.Empty((await scope.Owner.Client.GetFromJsonAsync<TimeBlockDto[]>(BlocksPath + range))!);
        await using var db = Fixture.CreateContext();
        Assert.Equal(2, await db.AuditEvents.CountAsync(x => x.ResourceId == block.Id &&
            (x.Action == "BloqueioHorario.Criado" || x.Action == "BloqueioHorario.Removido")));
    }

    [Fact]
    public async Task EveryPersonalBookingPathRejectsABlockedSlot()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Personal(api);
        using var customerBrowser = api.CreateClient();
        Assert.Equal(HttpStatusCode.Created, (await CreateBlock(scope, "14:00", "15:00")).StatusCode);

        await AssertConflict(await scope.Owner.Client.PostAsJsonAsync(scope.BookingsPath,
            new { customerId = scope.CustomerId, serviceId = scope.ServiceId, date = scope.Date, startTime = "14:30" }),
            "HORARIO_BLOQUEADO");
        var series = new
        {
            customerId = scope.CustomerId,
            serviceId = scope.ServiceId,
            occurrences = new[] { new { date = scope.Date, startTime = "13:00" }, new { date = scope.Date, startTime = "14:00" } }
        };
        var preview = (await (await scope.Owner.Client.PostAsJsonAsync($"{scope.BookingsPath}/serie/previa", series))
            .Content.ReadFromJsonAsync<PersonalSeriesPreviewDto>())!;
        Assert.False(preview.CanCreate);
        Assert.Equal([null, "HORARIO_BLOQUEADO"], preview.Occurrences.Select(x => x.IssueCode));
        await AssertConflict(await scope.Owner.Client.PostAsJsonAsync($"{scope.BookingsPath}/serie", series), "SERIE_REVISAR");

        var booking = await data.Book(scope, "10:00", conclude: false);
        var proposals = $"{scope.BookingsPath}/{booking}/propostas";
        await AssertConflict(await scope.Owner.Client.PostAsJsonAsync(proposals,
            new { date = scope.Date, startTime = "14:45" }), "HORARIO_BLOQUEADO");
        Assert.Equal(HttpStatusCode.Created, (await scope.Owner.Client.PostAsJsonAsync(proposals,
            new { date = scope.Date, startTime = "16:00" })).StatusCode);
        await using (var db = Fixture.CreateContext())
        {
            var start = scope.Date.ToDateTime(new TimeOnly(16, 0), DateTimeKind.Utc);
            db.Set<PersonalTimeBlock>().Add(new PersonalTimeBlock
            {
                OwnerId = scope.Owner.Id,
                Date = scope.Date,
                StartTime = new(16, 0),
                EndTime = new(16, 30),
                StartsAtUtc = start,
                EndsAtUtc = start.AddMinutes(30),
                Reason = "Inserido no teste",
                CreatedAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }
        var link = (await (await scope.Owner.Client.PostAsync($"{scope.BookingsPath}/{booking}/link-cliente", null))
            .Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        await AssertConflict(await customerBrowser.PostAsJsonAsync("/api/v2/cliente/atendimento/proposta/aceitar",
            new { link.Token }), "HORARIO_BLOQUEADO");
        await using var after = Fixture.CreateContext();
        Assert.Equal(new TimeOnly(10, 0), await after.ContextBookings.Where(x => x.Id == booking)
            .Select(x => x.StartTime).SingleAsync());
    }

    [Fact]
    public async Task ConcurrentBookingAndBlockForTheSameSlotKeepOnlyOne()
    {
        var data = new ManualReceiptTestData(Fixture);
        var gate = new AgendaSlotRaceGate();
        await using var api = data.Api(gate);
        using var scope = await data.Personal(api);
        await data.Paid(scope.Owner.Id, null);
        data.AgendaTime.Now = data.Clock.Now;
        gate.Enabled = true;
        var bookingTask = scope.Owner.Client.PostAsJsonAsync(scope.BookingsPath,
            new { customerId = scope.CustomerId, serviceId = scope.ServiceId, date = scope.Date, startTime = "10:00" });
        var blockTask = CreateBlock(scope, "10:00", "10:30");
        try
        {
            await gate.BothReached.Task.WaitAsync(TimeSpan.FromSeconds(30));
            var arrivals = gate.Arrivals;
            Assert.Equal(["block", "booking"], arrivals.Select(x => x.Kind).Order());
            Assert.Equal(2, arrivals.Select(x => x.Context).Distinct().Count());
            Assert.Equal(2, arrivals.Select(x => x.Pid).Distinct().Count());
            Assert.All(arrivals, x => Assert.Equal(IsolationLevel.Serializable, x.Isolation));
        }
        finally
        {
            gate.Release.TrySetResult();
            await Task.WhenAny(Task.WhenAll(bookingTask, blockTask), Task.Delay(TimeSpan.FromSeconds(30)));
        }
        var responses = await Task.WhenAll(bookingTask, blockTask);
        Assert.Single(responses, x => x.StatusCode == HttpStatusCode.Created);
        await AssertConflict(Assert.Single(responses, x => x.StatusCode == HttpStatusCode.Conflict), "CONCORRENCIA_REPETIR");

        await using var db = Fixture.CreateContext();
        var bookings = await db.ContextBookings.Where(x => x.PersonalOwnerId == scope.Owner.Id)
            .Select(x => x.Id).ToListAsync();
        var blocks = await db.Set<PersonalTimeBlock>().Where(x => x.OwnerId == scope.Owner.Id)
            .Select(x => x.Id).ToListAsync();
        Assert.Single(bookings.Concat(blocks));
        Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.ActorId == scope.Owner.Id &&
            (x.Action == "AgendamentoContextual.Criado" || x.Action == "BloqueioHorario.Criado")));
    }

    [Fact]
    public async Task ConfirmArriveAndOutcomeFollowTheAgendaRules()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Personal(api);
        using var other = await ManualReceiptTestData.User(api);
        data.AgendaTime.Now = data.Clock.Now;
        var created = await scope.Owner.Client.PostAsJsonAsync(scope.BookingsPath, new
        {
            customerId = scope.CustomerId,
            serviceId = scope.ServiceId,
            date = scope.Date,
            startTime = "10:00",
            note = "  Quer tom mais claro  "
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var booking = (await created.Content.ReadFromJsonAsync<ContextBookingDto>())!;
        Assert.Equal("Quer tom mais claro", booking.Note);
        Assert.Equal(HttpStatusCode.BadRequest, (await scope.Owner.Client.PostAsJsonAsync(scope.BookingsPath, new
        {
            customerId = scope.CustomerId,
            serviceId = scope.ServiceId,
            date = scope.Date,
            startTime = "12:00",
            note = new string('a', 501)
        })).StatusCode);
        var path = $"{scope.BookingsPath}/{booking.Id}";

        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.PutAsync($"{path}/confirmar", null)).StatusCode);
        var confirmed = await Transition(scope, path, "confirmar");
        Assert.NotNull(confirmed.ConfirmedAtUtc);
        Assert.Equal(confirmed.ConfirmedAtUtc, (await Transition(scope, path, "confirmar")).ConfirmedAtUtc);
        await AssertConflict(await scope.Owner.Client.PutAsync($"{path}/chegou", null), "CHEGADA_FORA_DO_DIA");
        await AssertConflict(await scope.Owner.Client.PutAsync($"{path}/concluir", null), "ATENDIMENTO_FUTURO");

        data.AgendaTime.Now = new DateTimeOffset(scope.Date.ToDateTime(new TimeOnly(9, 40), DateTimeKind.Utc));
        var arrived = await Transition(scope, path, "chegou");
        Assert.NotNull(arrived.ArrivedAtUtc);
        Assert.Equal(arrived.ArrivedAtUtc, (await Transition(scope, path, "chegou")).ArrivedAtUtc);
        data.AgendaTime.Now = new DateTimeOffset(scope.Date.AddDays(1).ToDateTime(new TimeOnly(9, 0), DateTimeKind.Utc));
        Assert.Equal(arrived.ArrivedAtUtc, (await Transition(scope, path, "chegou")).ArrivedAtUtc);
        data.AgendaTime.Now = new DateTimeOffset(scope.Date.ToDateTime(new TimeOnly(9, 40), DateTimeKind.Utc));
        await AssertConflict(await scope.Owner.Client.PutAsync($"{path}/confirmar", null), "TRANSICAO_INVALIDA");
        await AssertConflict(await scope.Owner.Client.PutAsync($"{path}/nao-compareceu", null), "TRANSICAO_INVALIDA");
        var finished = await Transition(scope, path, "concluir");
        Assert.Equal("Concluido", finished.Status);
        await AssertConflict(await scope.Owner.Client.PutAsync($"{path}/chegou", null), "TRANSICAO_INVALIDA");

        await using var db = Fixture.CreateContext();
        Assert.Equal(["AgendamentoContextual.ClienteChegou", "AgendamentoContextual.Concluido",
                "AgendamentoContextual.Confirmado", "AgendamentoContextual.Criado"],
            (await db.AuditEvents.Where(x => x.ResourceId == booking.Id && x.Action.StartsWith("AgendamentoContextual."))
                .Select(x => x.Action).ToListAsync()).Order());
    }

    [Fact]
    public async Task AcceptedRescheduleClearsConfirmationAndArrival()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Personal(api);
        using var customerBrowser = api.CreateClient();
        var booking = await data.Book(scope, "10:00", conclude: false);
        var path = $"{scope.BookingsPath}/{booking}";
        Assert.NotNull((await Transition(scope, path, "confirmar")).ConfirmedAtUtc);
        Assert.Equal(HttpStatusCode.Created, (await scope.Owner.Client.PostAsJsonAsync($"{path}/propostas",
            new { date = scope.Date, startTime = "15:00" })).StatusCode);
        var link = (await (await scope.Owner.Client.PostAsync($"{path}/link-cliente", null))
            .Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        Assert.Equal(HttpStatusCode.OK, (await customerBrowser.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/proposta/aceitar", new { link.Token })).StatusCode);
        var moved = (await scope.Owner.Client.GetFromJsonAsync<ContextBookingDto>(path))!;
        Assert.Equal(new TimeOnly(15, 0), moved.StartTime);
        Assert.Null(moved.ConfirmedAtUtc);
        Assert.Null(moved.ArrivedAtUtc);
    }

    [Fact]
    public async Task MigrationRollbackIsRefusedWhileAgendaDataExists()
    {
        const string previous = "20261021142353_AddReceiptPaymentDetailsAndPixKey";
        const string migration = "20261021154519_AddWorkingHoursTimeBlocksAndBookingStatusDates";
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(migration);
        Assert.False(db.Database.HasPendingModelChanges());
        var user = new Usuario { Id = Guid.NewGuid(), Nome = "Agenda QA", UserName = "agenda@example.test", Email = "agenda@example.test" };
        await using (var historical = HistoricalMigrationModel.CreateContext(connection,
            HistoricalMigrationModel.Target(db, migration)))
        {
            HistoricalMigrationModel.AddRow(historical, typeof(Usuario).FullName!, user);
            HistoricalMigrationModel.AddRow(historical, typeof(ProfessionalWorkingHours).FullName!,
                new ProfessionalWorkingHours
                {
                    UserId = user.Id,
                    DayOfWeek = 1,
                    Position = 1,
                    StartTime = new(9, 0),
                    EndTime = new(18, 0)
                });
            await historical.SaveChangesAsync();
        }
        var error = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync(previous));
        Assert.Contains("expediente", error.MessageText);
        Assert.Contains(migration, await db.Database.GetAppliedMigrationsAsync());
        await db.Set<ProfessionalWorkingHours>().ExecuteDeleteAsync();
        await migrator.MigrateAsync(previous);
        Assert.DoesNotContain(migration, await db.Database.GetAppliedMigrationsAsync());
        await migrator.MigrateAsync();
        Assert.False(db.Database.HasPendingModelChanges());
    }

    private static object Day(int dayOfWeek, params (string Start, string End)[] intervals) =>
        new { dayOfWeek, intervals = intervals.Select(x => new { startTime = x.Start, endTime = x.End }).ToArray() };

    private static Task<HttpResponseMessage> CreateBlock(ManualReceiptTestData.Scope scope, string start, string end,
        string reason = "Curso") =>
        scope.Owner.Client.PostAsJsonAsync(BlocksPath, new { date = scope.Date, startTime = start, endTime = end, reason });

    private static async Task<ContextBookingDto> Transition(ManualReceiptTestData.Scope scope, string path, string action)
    {
        var response = await scope.Owner.Client.PutAsync($"{path}/{action}", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ContextBookingDto>())!;
    }

    private static async Task AssertConflict(HttpResponseMessage response, string code)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains(code, await response.Content.ReadAsStringAsync());
    }

    private sealed class AgendaSlotRaceGate : SaveChangesInterceptor
    {
        private readonly List<(Guid Context, int Pid, IsolationLevel? Isolation, string Kind)> arrivals = [];
        public bool Enabled { get; set; }
        public TaskCompletionSource BothReached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public IReadOnlyList<(Guid Context, int Pid, IsolationLevel? Isolation, string Kind)> Arrivals
        {
            get { lock (arrivals) return arrivals.ToArray(); }
        }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!Enabled) return result;
            var context = eventData.Context!;
            var kind = context.ChangeTracker.Entries<ContextBooking>().Any(x => x.State == EntityState.Added) ? "booking"
                : context.ChangeTracker.Entries<PersonalTimeBlock>().Any(x => x.State == EntityState.Added) ? "block"
                : null;
            if (kind is null) return result;
            int count;
            lock (arrivals)
            {
                if (arrivals.Any(x => x.Context == context.ContextId.InstanceId)) return result;
                arrivals.Add((context.ContextId.InstanceId, ((NpgsqlConnection)context.Database.GetDbConnection()).ProcessID,
                    context.Database.CurrentTransaction?.GetDbTransaction().IsolationLevel, kind));
                count = arrivals.Count;
            }
            if (count == 2) BothReached.TrySetResult();
            await Release.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            return result;
        }
    }
}

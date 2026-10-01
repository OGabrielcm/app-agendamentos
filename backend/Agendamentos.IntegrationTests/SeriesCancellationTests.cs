using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Communications;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Agendamentos.IntegrationTests;

public sealed class SeriesCancellationTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private const string Base = "/api/v2/particular/agendamentos";
    private static string Path(Guid id) => $"{Base}/{id}/serie/cancelamento";
    private TestApi Api(PauseCancellation? gate = null, TimeProvider? clock = null) =>
        new(Fixture.ConnectionString, services =>
        {
            if (gate is not null)
            {
                services.RemoveAll<IDbContextFactory<AppDbContext>>();
                services.AddSingleton<IDbContextFactory<AppDbContext>>(new PooledDbContextFactory<AppDbContext>(
                    new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Fixture.ConnectionString)
                        .AddInterceptors(gate).Options));
            }
            if (clock is not null)
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton(clock);
            }
        });

    private static async Task<(HttpClient Client, Guid Id)> Account(TestApi api)
    {
        var (user, email, password) = await api.AccountAsync();
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        return (client, user.Id);
    }

    private static async Task<PersonalSeriesCreatedDto> Create(HttpClient client, int count = 3)
    {
        var customer = (await (await client.PostAsJsonAsync("/api/v2/particular/clientes",
            new { name = "Cliente da série", email = "serie@example.test", mobile = "11988888888" }))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await client.PostAsJsonAsync("/api/v2/particular/servicos",
            new { name = "Consulta combinada", durationMinutes = 30, price = 55m }))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(20);
        return (await (await client.PostAsJsonAsync(Base + "/serie", new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            occurrences = Enumerable.Range(0, count).Select(i => new { date = day.AddDays(i * 7), startTime = "10:00" })
        })).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<PersonalSeriesCreatedDto>())!;
    }

    private static async Task<SeriesCancellationPreview> Preview(HttpClient client, Guid anchor) =>
        (await client.GetFromJsonAsync<SeriesCancellationPreview>(Path(anchor) + "/previa"))!;
    private static Task<HttpResponseMessage> Confirm(HttpClient client, Guid anchor, SeriesCancellationPreview preview) =>
        client.PostAsJsonAsync(Path(anchor), new { preview.Fingerprint });

    [Fact]
    public async Task PreviewAndCancellationPreservePastTerminalAndEarlierOccurrences()
    {
        await using var api = Api();
        var (client, _) = await Account(api);
        using var account = client;
        var series = await Create(client, 6);
        var ids = series.Bookings.Select(x => x.Id).ToArray();
        await using (var setup = Fixture.CreateContext())
        {
            var past = await setup.ContextBookings.SingleAsync(x => x.Id == ids[0]);
            past.Date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-7);
            past.StartsAtUtc = past.Date.ToDateTime(past.StartTime, DateTimeKind.Utc);
            past.EndsAtUtc = past.Date.ToDateTime(past.EndTime, DateTimeKind.Utc);
            (await setup.ContextBookings.SingleAsync(x => x.Id == ids[3])).Status = ContextBookingStatus.Concluido;
            (await setup.ContextBookings.SingleAsync(x => x.Id == ids[4])).Status = ContextBookingStatus.NaoCompareceu;
            await setup.SaveChangesAsync();
        }
        var preview = await Preview(client, ids[2]);
        Assert.Equal(new[] { ids[2], ids[5] }, preview.Occurrences.Select(x => x.Id));
        Assert.All(preview.Occurrences, x => { Assert.Equal(55m, x.Price); Assert.Equal(30, x.DurationMinutes); });
        await using (var read = Fixture.CreateContext())
            Assert.False(await read.AuditEvents.AnyAsync(x => x.Action == "AgendamentoContextual.Cancelado"));
        (await Confirm(client, ids[2], preview)).EnsureSuccessStatusCode();
        await using var db = Fixture.CreateContext();
        var saved = await db.ContextBookings.OrderBy(x => x.SeriesIndex).ToListAsync();
        Assert.Equal(new[] { ContextBookingStatus.Agendado, ContextBookingStatus.Agendado,
            ContextBookingStatus.Cancelado, ContextBookingStatus.Concluido, ContextBookingStatus.NaoCompareceu,
            ContextBookingStatus.Cancelado }, saved.Select(x => x.Status));
        Assert.Equal(2, await db.AuditEvents.CountAsync(x => x.Action == "AgendamentoContextual.Cancelado"));
        Assert.Equal(2, await db.NotificationJobs.CountAsync(x => x.Kind == NotificationKind.Cancelled &&
            x.Status == NotificationStatus.Queued));
        Assert.False(await db.NotificationJobs.AnyAsync(x => ids.Where(id => id == ids[2] || id == ids[5])
            .Contains(x.BookingId ?? Guid.Empty) && x.Kind != NotificationKind.Cancelled &&
            x.Status == NotificationStatus.Queued));
        Assert.Equal(HttpStatusCode.Conflict, (await Confirm(client, ids[2], preview)).StatusCode);
        Assert.False(await db.LocalInboxEntries.AnyAsync());
    }

    [Fact]
    public async Task CompleteBatchInvalidatesProposalReleasesQuotaAndCancelsSeriesSummary()
    {
        await using var api = Api();
        var (client, _) = await Account(api);
        using var account = client;
        var series = await Create(client);
        var anchor = series.Bookings[0];
        (await client.PostAsJsonAsync($"{Base}/{anchor.Id}/propostas",
            new { anchor.Date, startTime = "12:00" })).EnsureSuccessStatusCode();
        var preview = await Preview(client, anchor.Id);
        Assert.Equal(1, preview.Occurrences[0].PendingProposalCount);
        // Preenche o mês até a cota real, sem sobrepor os horários existentes.
        await using (var setup = Fixture.CreateContext())
        {
            var source = await setup.ContextBookings.SingleAsync(x => x.Id == anchor.Id);
            var monthStart = new DateOnly(anchor.Date.Year, anchor.Date.Month, 1);
            var monthEnd = monthStart.AddMonths(1);
            var used = await setup.ContextBookings.CountAsync(x => x.Date >= monthStart && x.Date < monthEnd);
            foreach (var slot in Enumerable.Range(0, 48).Where(x => x != 20).Take(30 - used))
            {
                var start = new TimeOnly(slot / 2, slot % 2 * 30);
                var end = start.AddMinutes(30);
                setup.ContextBookings.Add(new ContextBooking
                {
                    PersonalOwnerId = source.PersonalOwnerId,
                    ProfessionalId = source.ProfessionalId,
                    CustomerId = source.CustomerId,
                    ServiceId = source.ServiceId,
                    ServiceName = source.ServiceName,
                    DurationMinutes = 30,
                    Price = source.Price,
                    Date = source.Date,
                    StartTime = start,
                    EndTime = end,
                    StartsAtUtc = source.Date.ToDateTime(start, DateTimeKind.Utc),
                    EndsAtUtc = source.Date.ToDateTime(end, DateTimeKind.Utc),
                    CreatedAtUtc = DateTime.UtcNow
                });
            }
            await setup.SaveChangesAsync();
        }
        var retryBooking = new { anchor.CustomerId, anchor.ServiceId, anchor.Date, startTime = "22:30" };
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(Base, retryBooking)).StatusCode);
        (await Confirm(client, anchor.Id, preview)).EnsureSuccessStatusCode();
        await using var db = Fixture.CreateContext();
        Assert.All(await db.ContextBookings.Where(x => x.SeriesId == series.SeriesId).ToListAsync(),
            x => Assert.Equal(ContextBookingStatus.Cancelado, x.Status));
        Assert.Equal(BookingProposalStatus.Invalidated, (await db.BookingChangeProposals.SingleAsync()).Status);
        Assert.Equal(NotificationStatus.Cancelled,
            (await db.NotificationJobs.SingleAsync(x => x.Kind == NotificationKind.SeriesConfirmation)).Status);
        (await client.PostAsJsonAsync(Base, retryBooking)).EnsureSuccessStatusCode();
    }

    [Theory]
    [InlineData("price")]
    [InlineData("time")]
    [InlineData("status")]
    [InlineData("proposal")]
    public async Task AnyChangedAffectedFactRejectsStalePreviewWithoutWriting(string change)
    {
        await using var api = Api();
        var (client, _) = await Account(api);
        using var account = client;
        var series = await Create(client);
        var anchor = series.Bookings[0];
        var target = series.Bookings[2];
        var preview = await Preview(client, anchor.Id);
        if (change == "proposal")
            (await client.PostAsJsonAsync($"{Base}/{target.Id}/propostas",
                new { target.Date, startTime = "12:00" })).EnsureSuccessStatusCode();
        else
        {
            await using var setup = Fixture.CreateContext();
            var row = await setup.ContextBookings.SingleAsync(x => x.Id == target.Id);
            if (change == "price") row.Price = 99;
            if (change == "status") row.Status = ContextBookingStatus.Cancelado;
            if (change == "time")
            {
                row.StartTime = new(11, 0); row.EndTime = new(11, 30);
                row.StartsAtUtc = row.Date.ToDateTime(row.StartTime, DateTimeKind.Utc);
                row.EndsAtUtc = row.Date.ToDateTime(row.EndTime, DateTimeKind.Utc);
            }
            await setup.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Conflict, (await Confirm(client, anchor.Id, preview)).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.False(await db.AuditEvents.AnyAsync(x => x.Action == "AgendamentoContextual.Cancelado"));
        Assert.Equal(ContextBookingStatus.Agendado, (await db.ContextBookings.SingleAsync(x => x.Id == anchor.Id)).Status);
    }

    [Fact]
    public async Task ScopeAndValidationDoNotExposeAnotherOwnersSeries()
    {
        await using var api = Api();
        var (client, _) = await Account(api);
        var (outsider, _) = await Account(api);
        using var account = client;
        using var other = outsider;
        var series = await Create(client);
        var anchor = series.Bookings[0].Id;
        var preview = await Preview(client, anchor);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync(Path(anchor) + "/previa")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Confirm(outsider, anchor, preview)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Path(anchor), new { fingerprint = "invalid" })).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.All(await db.ContextBookings.ToListAsync(), x => Assert.Equal(ContextBookingStatus.Agendado, x.Status));
    }

    [Fact]
    public async Task CurrentChronologyWinsOverHistoricalSeriesIndex()
    {
        await using var api = Api();
        var (client, _) = await Account(api);
        using var account = client;
        var series = await Create(client);
        var anchor = series.Bookings[1];
        await using (var setup = Fixture.CreateContext())
        {
            var row = await setup.ContextBookings.SingleAsync(x => x.Id == series.Bookings[0].Id);
            row.Date = series.Bookings[2].Date.AddDays(7);
            row.StartsAtUtc = row.Date.ToDateTime(row.StartTime, DateTimeKind.Utc);
            row.EndsAtUtc = row.Date.ToDateTime(row.EndTime, DateTimeKind.Utc);
            await setup.SaveChangesAsync();
        }
        var preview = await Preview(client, anchor.Id);
        Assert.Equal(new int?[] { 2, 3, 1 }, preview.Occurrences.Select(x => x.SeriesIndex));
        (await Confirm(client, anchor.Id, preview)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task TransferredCompanyOccurrenceRequiresPermissionForWholeBatchAndRechecksRevocation()
    {
        await using var api = Api();
        var (owner, ownerId) = await Account(api);
        var (professional, professionalId) = await Account(api);
        var (peer, peerId) = await Account(api);
        using var ownerClient = owner; using var professionalClient = professional; using var peerClient = peer;
        await using var setup = Fixture.CreateContext();
        var company = new Empresa { Nome = "Empresa sintética", ProprietarioId = ownerId };
        var space = new EspacoEmpresa { Empresa = company, Nome = "Cadeira sintética" };
        var membership = new VinculoEmpresa
        {
            Empresa = company,
            UsuarioId = professionalId,
            Papel = PapelVinculo.Profissional,
            Estado = EstadoVinculo.Ativo
        };
        var customer = new ContextCustomer
        {
            Company = company,
            RegisteredById = ownerId,
            Name = "Cliente empresarial",
            Email = "empresa@example.test",
            Mobile = "11977777777"
        };
        var service = new ContextService { Company = company, Name = "Catálogo empresarial", DurationMinutes = 30, Price = 55 };
        setup.VinculosEmpresa.Add(membership);
        setup.VinculosEmpresa.Add(new VinculoEmpresa
        {
            Empresa = company,
            UsuarioId = peerId,
            Papel = PapelVinculo.Profissional,
            Estado = EstadoVinculo.Ativo
        });
        var seriesId = Guid.NewGuid();
        var rows = Enumerable.Range(0, 2).Select(i =>
        {
            var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30 + i * 7);
            return new ContextBooking
            {
                Company = company,
                Space = space,
                ProfessionalId = i == 0 ? professionalId : peerId,
                Customer = customer,
                Service = service,
                ServiceName = "Consulta empresarial",
                DurationMinutes = 30,
                Price = 55,
                Date = date,
                StartTime = new(10, 0),
                EndTime = new(10, 30),
                StartsAtUtc = date.ToDateTime(new(10, 0), DateTimeKind.Utc),
                EndsAtUtc = date.ToDateTime(new(10, 30), DateTimeKind.Utc),
                CreatedAtUtc = DateTime.UtcNow,
                SeriesId = seriesId,
                SeriesIndex = i + 1
            };
        }).ToArray();
        setup.ContextBookings.AddRange(rows);
        await setup.SaveChangesAsync();
        var endpoint = $"/api/v2/empresas/{company.Id}/agendamentos/{rows[0].Id}/serie/cancelamento";
        var refused = await professional.GetAsync(endpoint + "/previa");
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.DoesNotContain("Cliente empresarial", await refused.Content.ReadAsStringAsync());
        setup.PermissoesVinculo.Add(new PermissaoVinculo
        {
            Vinculo = membership,
            Funcao = FuncoesEmpresa.AgendaGerir,
            ConcedidaPorId = ownerId,
            ConcedidaEm = DateTime.UtcNow
        });
        await setup.SaveChangesAsync();
        var preview = (await professional.GetFromJsonAsync<SeriesCancellationPreview>(endpoint + "/previa"))!;
        Assert.Equal(2, preview.Occurrences.Count);
        await setup.PermissoesVinculo.ExecuteDeleteAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await professional.PostAsJsonAsync(endpoint, new { preview.Fingerprint })).StatusCode);
        Assert.All(await setup.ContextBookings.AsNoTracking().ToListAsync(), x => Assert.Equal(ContextBookingStatus.Agendado, x.Status));
        var ownerPreview = (await owner.GetFromJsonAsync<SeriesCancellationPreview>(endpoint + "/previa"))!;
        (await owner.PostAsJsonAsync(endpoint, new { ownerPreview.Fingerprint })).EnsureSuccessStatusCode();
        Assert.Equal(2, await setup.AuditEvents.CountAsync(x => x.Action == "AgendamentoEmpresa.Cancelado"));
    }

    [Fact]
    public async Task StartedAnchorCannotBeConfirmedEvenWithUnchangedIds()
    {
        var clock = new AdjustableClock();
        await using var api = Api(clock: clock);
        var (client, _) = await Account(api);
        using var account = client;
        var series = await Create(client);
        var anchor = series.Bookings[0];
        var preview = await Preview(client, anchor.Id);
        clock.Now = anchor.Date.ToDateTime(anchor.StartTime, DateTimeKind.Utc);
        Assert.Equal(HttpStatusCode.Conflict, (await Confirm(client, anchor.Id, preview)).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.False(await db.AuditEvents.AnyAsync(x => x.Action == "AgendamentoContextual.Cancelado"));
    }

    [Fact]
    public async Task CompetingBatchHasOneWinnerAndNoDuplicateSideEffects()
    {
        var gate = new PauseCancellation(1);
        await using var api = Api(gate);
        var (client, _) = await Account(api);
        using var account = client;
        var series = await Create(client);
        var anchor = series.Bookings[0].Id;
        var preview = await Preview(client, anchor);
        var first = Confirm(client, anchor, preview);
        try
        {
            await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(20));
            (await Confirm(client, anchor, preview)).EnsureSuccessStatusCode();
        }
        finally { gate.Release.TrySetResult(); }
        Assert.Equal(HttpStatusCode.Conflict, (await first).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.Equal(3, await db.AuditEvents.CountAsync(x => x.Action == "AgendamentoContextual.Cancelado"));
        Assert.Equal(3, await db.NotificationJobs.CountAsync(x => x.Kind == NotificationKind.Cancelled));
    }

    [Fact]
    public async Task ConcurrentChangeAfterFirstWriteRollsBackAllEarlierWrites()
    {
        var gate = new PauseCancellation(2);
        await using var api = Api(gate);
        var (client, _) = await Account(api);
        using var account = client;
        var series = await Create(client);
        var anchor = series.Bookings[0].Id;
        var preview = await Preview(client, anchor);
        var jobCount = 0;
        await using (var before = Fixture.CreateContext()) jobCount = await before.NotificationJobs.CountAsync();
        var cancellation = Confirm(client, anchor, preview);
        try
        {
            await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(20));
            await using var concurrent = Fixture.CreateContext();
            await concurrent.ContextBookings.Where(x => x.Id == series.Bookings[1].Id)
                .ExecuteUpdateAsync(x => x.SetProperty(b => b.Price, 99m));
        }
        finally { gate.Release.TrySetResult(); }
        Assert.Equal(HttpStatusCode.Conflict, (await cancellation).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.All(await db.ContextBookings.ToListAsync(), x => Assert.Equal(ContextBookingStatus.Agendado, x.Status));
        Assert.False(await db.AuditEvents.AnyAsync(x => x.Action == "AgendamentoContextual.Cancelado"));
        Assert.Equal(jobCount, await db.NotificationJobs.CountAsync());
        Assert.Equal(NotificationStatus.Queued,
            (await db.NotificationJobs.SingleAsync(x => x.Kind == NotificationKind.SeriesConfirmation)).Status);
    }

    [Fact]
    public async Task ClientAcceptanceDuringBatchPreventsCancellingMovedAppointment()
    {
        var gate = new PauseCancellation(1);
        await using var api = Api(gate);
        var (client, _) = await Account(api);
        using var account = client;
        using var customer = api.CreateClient();
        var series = await Create(client);
        var anchor = series.Bookings[0];
        var target = series.Bookings[1];
        (await client.PostAsJsonAsync($"{Base}/{target.Id}/propostas",
            new { target.Date, startTime = "12:00" })).EnsureSuccessStatusCode();
        var link = (await (await client.PostAsync($"{Base}/{target.Id}/link-cliente", null))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        var preview = await Preview(client, anchor.Id);
        var cancellation = Confirm(client, anchor.Id, preview);
        try
        {
            await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(20));
            (await customer.PostAsJsonAsync("/api/v2/cliente/atendimento/proposta/aceitar", new { link.Token }))
                .EnsureSuccessStatusCode();
        }
        finally { gate.Release.TrySetResult(); }
        Assert.Equal(HttpStatusCode.Conflict, (await cancellation).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.All(await db.ContextBookings.ToListAsync(), x => Assert.Equal(ContextBookingStatus.Agendado, x.Status));
        Assert.Equal(new TimeOnly(12, 0), (await db.ContextBookings.SingleAsync(x => x.Id == target.Id)).StartTime);
        Assert.False(await db.AuditEvents.AnyAsync(x => x.Action == "AgendamentoContextual.Cancelado"));
    }

    private sealed class AdjustableClock : TimeProvider
    {
        public DateTime? Now { get; set; }
        public override DateTimeOffset GetUtcNow() => Now is DateTime now ? new(now) : DateTimeOffset.UtcNow;
    }

    private sealed class PauseCancellation(int atWrite) : SaveChangesInterceptor
    {
        private int _writes;
        public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<ContextBooking>().Any(x =>
                x.State == EntityState.Modified && x.Entity.Status == ContextBookingStatus.Cancelado) &&
                Interlocked.Increment(ref _writes) == atWrite)
            {
                Reached.TrySetResult();
                await Release.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            }
            return result;
        }
    }
}

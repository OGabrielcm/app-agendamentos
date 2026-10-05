using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Communications;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class NotificationTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static async Task<(HttpClient Client, Guid Id)> User(TestApi api)
    {
        var (user, email, password) = await api.AccountAsync();
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        return (client, user.Id);
    }

    private static async Task<(ContextCustomerDto Customer, ContextServiceDto Service)> Catalog(HttpClient client)
    {
        var customer = (await (await client.PostAsJsonAsync("/api/v2/particular/clientes", new
        {
            name = "Cliente QA",
            email = "cliente-comunicacao@example.test",
            mobile = "11999999999"
        })).Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await client.PostAsJsonAsync("/api/v2/particular/servicos", new
        {
            name = "Consulta QA",
            durationMinutes = 30,
            price = 40m
        })).Content.ReadFromJsonAsync<ContextServiceDto>())!;
        return (customer, service);
    }

    [Fact]
    public async Task BookingQueuesConfirmationAndRemindersThenCapturesOnlyDueMessage()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, ownerId) = await User(api);
        using var ownerClient = owner;
        var (customer, service) = await Catalog(owner);
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        var response = await owner.PostAsJsonAsync("/api/v2/particular/agendamentos", new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            date,
            startTime = "10:00"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var booking = (await response.Content.ReadFromJsonAsync<ContextBookingDto>())!;
        await using (var db = Fixture.CreateContext())
        {
            var jobs = await db.NotificationJobs.Where(x => x.BookingId == booking.Id).ToArrayAsync();
            Assert.Equal(3, jobs.Length);
            Assert.Contains(jobs, x => x.Kind == NotificationKind.Confirmation);
            Assert.Contains(jobs, x => x.Kind == NotificationKind.Reminder24Hours);
            Assert.Contains(jobs, x => x.Kind == NotificationKind.Reminder1Hour);
            Assert.All(jobs, x =>
            {
                Assert.Equal(NotificationStatus.Queued, x.Status);
                Assert.Equal(ownerId, x.PersonalOwnerId);
                Assert.Null(x.CompanyId);
                Assert.DoesNotContain("000000", x.Body);
            });
        }
        await using (var scope = api.Services.CreateAsyncScope())
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<LocalNotificationDispatcher>()
                .ProcessDueAsync(10, default));
        await using var evidence = Fixture.CreateContext();
        Assert.Single(await evidence.LocalInboxEntries.ToArrayAsync());
        Assert.Equal(NotificationStatus.Captured, await evidence.NotificationJobs
            .Where(x => x.BookingId == booking.Id && x.Kind == NotificationKind.Confirmation)
            .Select(x => x.Status).SingleAsync());
    }

    [Fact]
    public async Task FailedCaptureRetriesThenNeedsManualCorrectionWithoutChangingBooking()
    {
        var sink = new SwitchableSink();
        await using var api = new TestApi(Fixture.ConnectionString, services =>
        {
            services.RemoveAll<ILocalNotificationSink>();
            services.AddSingleton<ILocalNotificationSink>(sink);
        });
        var (owner, _) = await User(api);
        using var ownerClient = owner;
        var (customer, service) = await Catalog(owner);
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        var booking = (await (await owner.PostAsJsonAsync("/api/v2/particular/agendamentos", new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            date,
            startTime = "10:00"
        })).Content.ReadFromJsonAsync<ContextBookingDto>())!;
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            await using (var scope = api.Services.CreateAsyncScope())
                Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<LocalNotificationDispatcher>()
                    .ProcessDueAsync(1, default));
            await using var db = Fixture.CreateContext();
            var job = await db.NotificationJobs.SingleAsync(x => x.BookingId == booking.Id &&
                x.Kind == NotificationKind.Confirmation);
            Assert.Equal(attempt, job.AttemptCount);
            Assert.Equal(attempt == 3 ? NotificationStatus.Failed : NotificationStatus.Queued, job.Status);
            Assert.False(await db.LocalInboxEntries.AnyAsync());
            Assert.Equal(ContextBookingStatus.Agendado,
                await db.ContextBookings.Where(x => x.Id == booking.Id).Select(x => x.Status).SingleAsync());
            if (attempt < 3)
            {
                job.NextAttemptAtUtc = DateTime.UtcNow.AddSeconds(-1);
                await db.SaveChangesAsync();
            }
        }
        var failed = (await owner.GetFromJsonAsync<NotificationPage>(
            "/api/v2/particular/comunicacao?status=Failed"))!;
        var selected = Assert.Single(failed.Items);
        Assert.Equal("LOCAL_CAPTURE_FAILED", selected.FailureCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.PutAsJsonAsync(
            $"/api/v2/particular/comunicacao/{selected.Id}/destinatario",
            new { email = "corrigido@example.test" })).StatusCode);
        sink.ShouldFail = false;
        await using (var scope = api.Services.CreateAsyncScope())
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<LocalNotificationDispatcher>()
                .ProcessDueAsync(1, default));
        await using var evidence = Fixture.CreateContext();
        Assert.Equal("corrigido@example.test", await evidence.ContextCustomers
            .Where(x => x.Id == customer.Id).Select(x => x.Email).SingleAsync());
        Assert.Single(await evidence.LocalInboxEntries.ToArrayAsync());
        Assert.True(await evidence.NotificationJobs.AnyAsync(x => x.Id == selected.Id &&
            x.Status == NotificationStatus.Captured && x.ManualRetryCount == 1));
    }

    [Fact]
    public async Task SeriesHasOneSummaryAndChangesRemoveObsoleteReminders()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _) = await User(api);
        using var ownerClient = owner;
        var (customer, service) = await Catalog(owner);
        var firstDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(4));
        var secondDate = firstDate.AddDays(7);
        var response = await owner.PostAsJsonAsync("/api/v2/particular/agendamentos/serie", new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            occurrences = new[] { new { date = firstDate, startTime = "10:00" },
                new { date = secondDate, startTime = "10:00" } }
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var series = (await response.Content.ReadFromJsonAsync<PersonalSeriesCreatedDto>())!;
        await using (var db = Fixture.CreateContext())
        {
            Assert.Equal(5, await db.NotificationJobs.CountAsync());
            Assert.Single(await db.NotificationJobs.Where(x => x.SeriesId == series.SeriesId &&
                x.Kind == NotificationKind.SeriesConfirmation).ToArrayAsync());
        }
        var changedDate = firstDate.AddDays(1);
        var firstPath = $"/api/v2/particular/agendamentos/{series.Bookings[0].Id}";
        Assert.Equal(HttpStatusCode.Created, (await owner.PostAsJsonAsync(firstPath + "/propostas",
            new { date = changedDate, startTime = "10:00" })).StatusCode);
        var link = (await (await owner.PostAsync(firstPath + "/link-cliente", null))
            .Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        using var customerBrowser = api.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await customerBrowser.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/proposta/aceitar", new { link.Token })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.PutAsync(
            $"/api/v2/particular/agendamentos/{series.Bookings[1].Id}/cancelar", null)).StatusCode);
        await using (var db = Fixture.CreateContext())
        {
            var summary = await db.NotificationJobs.SingleAsync(x => x.SeriesId == series.SeriesId &&
                x.Kind == NotificationKind.SeriesConfirmation);
            Assert.Equal(NotificationStatus.Queued, summary.Status);
            Assert.Contains(changedDate.ToString("dd/MM/yyyy"), summary.Body);
            Assert.DoesNotContain(firstDate.ToString("dd/MM/yyyy"), summary.Body);
            Assert.DoesNotContain(secondDate.ToString("dd/MM/yyyy"), summary.Body);
            Assert.Equal(5, await db.NotificationJobs.CountAsync(x => x.Status == NotificationStatus.Cancelled));
            Assert.Single(await db.NotificationJobs.Where(x => x.Kind == NotificationKind.ChangeProposed &&
                x.Status == NotificationStatus.Cancelled).ToArrayAsync());
        }
        await using (var scope = api.Services.CreateAsyncScope())
            Assert.Equal(3, await scope.ServiceProvider.GetRequiredService<LocalNotificationDispatcher>()
                .ProcessDueAsync(10, default));
        await using var evidence = Fixture.CreateContext();
        Assert.Single(await evidence.LocalInboxEntries.Where(x => x.Job.Kind == NotificationKind.SeriesConfirmation)
            .ToArrayAsync());
        Assert.Equal(3, await evidence.LocalInboxEntries.CountAsync());
    }

    [Fact]
    public async Task ConcurrentDispatchersCaptureEachJobOnce()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _) = await User(api);
        using var ownerClient = owner;
        var (customer, service) = await Catalog(owner);
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        (await owner.PostAsJsonAsync("/api/v2/particular/agendamentos", new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            date,
            startTime = "10:00"
        })).EnsureSuccessStatusCode();
        var attempts = await Task.WhenAll(
            DispatchNextWorkerCycleAsync(api), DispatchNextWorkerCycleAsync(api));
        Assert.Equal(1, attempts.Sum());
        Assert.Equal(0, await DispatchNextWorkerCycleAsync(api));
        await using var db = Fixture.CreateContext();
        var inbox = Assert.Single(await db.LocalInboxEntries.ToArrayAsync());
        var jobs = await db.NotificationJobs.ToArrayAsync();
        Assert.Equal(3, jobs.Length);
        var captured = Assert.Single(jobs, x => x.Status == NotificationStatus.Captured);
        Assert.Equal(NotificationKind.Confirmation, captured.Kind);
        Assert.Equal(captured.Id, inbox.JobId);
        Assert.Equal(1, captured.AttemptCount);
        Assert.Null(captured.FailureCode);
        Assert.All(jobs.Where(x => x.Id != captured.Id), job =>
        {
            Assert.Equal(NotificationStatus.Queued, job.Status);
            Assert.Equal(0, job.AttemptCount);
            Assert.Null(job.FailureCode);
        });
        Assert.False(await db.AuditEvents.AnyAsync(x => x.Action == "Comunicacao.FalhaPersistente"));
    }

    [Fact]
    public async Task RejectedClaimRetriesWithFreshContextWithoutRecordingCaptureFailure()
    {
        var gate = new ClaimSnapshotGate();
        await using var api = new TestApi(Fixture.ConnectionString, services =>
            services.AddSingleton(new DbContextOptionsBuilder<AppDbContext>()
                .UseNpgsql(Fixture.ConnectionString).AddInterceptors(gate).Options));
        var (owner, _) = await User(api);
        using var ownerClient = owner;
        var (customer, service) = await Catalog(owner);
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        var response = await owner.PostAsJsonAsync("/api/v2/particular/agendamentos", new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            date,
            startTime = "10:00"
        });
        response.EnsureSuccessStatusCode();
        var booking = (await response.Content.ReadFromJsonAsync<ContextBookingDto>())!;
        Guid confirmationId;
        DateTime nextAttemptAtUtc;
        await using (var db = Fixture.CreateContext())
        {
            var job = await db.NotificationJobs.SingleAsync(x => x.BookingId == booking.Id &&
                x.Kind == NotificationKind.Confirmation);
            confirmationId = job.Id;
            nextAttemptAtUtc = job.NextAttemptAtUtc;
        }
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var rejected = scope.ServiceProvider.GetRequiredService<LocalNotificationDispatcher>()
                .ProcessDueAsync(1, default);
            try
            {
                var jobId = await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(20));
                Assert.Equal(confirmationId, jobId);
                await using var writer = Fixture.CreateContext();
                Assert.Equal(1, await writer.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE "NotificationJobs" SET "RecipientEmail" = "RecipientEmail" WHERE "Id" = {jobId}
                    """));
            }
            finally { gate.Release.TrySetResult(); }
            var error = await Assert.ThrowsAnyAsync<Exception>(async () => await rejected);
            Assert.Equal(PostgresErrorCodes.SerializationFailure, PostgresConcurrencyCode(error));
        }
        await using (var db = Fixture.CreateContext())
        {
            var job = await db.NotificationJobs.SingleAsync(x => x.BookingId == booking.Id &&
                x.Kind == NotificationKind.Confirmation);
            Assert.Equal(NotificationStatus.Queued, job.Status);
            Assert.Equal(0, job.AttemptCount);
            Assert.Null(job.FailureCode);
            Assert.Null(job.CapturedAtUtc);
            Assert.Equal(nextAttemptAtUtc, job.NextAttemptAtUtc);
            Assert.False(await db.LocalInboxEntries.AnyAsync());
            Assert.False(await db.AuditEvents.AnyAsync(x => x.Action == "Comunicacao.FalhaPersistente"));
        }
        Assert.Equal(1, await DispatchNextWorkerCycleAsync(api));
        Assert.Equal(0, await DispatchNextWorkerCycleAsync(api));
        await using var evidence = Fixture.CreateContext();
        var captured = await evidence.NotificationJobs.SingleAsync(x => x.BookingId == booking.Id &&
            x.Kind == NotificationKind.Confirmation);
        Assert.Equal(NotificationStatus.Captured, captured.Status);
        Assert.Equal(1, captured.AttemptCount);
        Assert.Null(captured.FailureCode);
        Assert.NotNull(captured.CapturedAtUtc);
        Assert.Equal(captured.Id, Assert.Single(await evidence.LocalInboxEntries.ToArrayAsync()).JobId);
        Assert.Equal(2, await evidence.NotificationJobs.CountAsync(x => x.Status == NotificationStatus.Queued &&
            x.AttemptCount == 0 && x.FailureCode == null));
        Assert.False(await evidence.AuditEvents.AnyAsync(x => x.Action == "Comunicacao.FalhaPersistente"));
        Assert.Equal(ContextBookingStatus.Agendado,
            await evidence.ContextBookings.Where(x => x.Id == booking.Id).Select(x => x.Status).SingleAsync());
    }

    [Fact]
    public async Task CompanyInboxRespectsAgendaAndCustomerPermissions()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _) = await User(api);
        var (attendant, attendantId) = await User(api);
        var (outsider, _) = await User(api);
        var (professionalUser, professionalEmail, professionalPassword) = await api.AccountAsync();
        using var ownerClient = owner;
        using var attendantClient = attendant;
        using var outsiderClient = outsider;
        using var professional = api.CreateClient();
        professional.DefaultRequestHeaders.Authorization = new("Bearer",
            await api.LoginAsync(professional, professionalEmail, professionalPassword));
        var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Comunicação QA" }))
            .Content.ReadFromJsonAsync<EmpresaDto>())!;
        var room = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos",
            new { nome = "Sala" })).Content.ReadFromJsonAsync<EspacoDto>())!;
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        await using (var db = Fixture.CreateContext())
        {
            var row = await db.Empresas.SingleAsync(x => x.Id == company.Id);
            row.PilotoAtivo = true;
            db.VinculosEmpresa.Add(new VinculoEmpresa
            {
                EmpresaId = company.Id,
                UsuarioId = attendantId,
                Papel = PapelVinculo.Atendente,
                Estado = EstadoVinculo.Ativo
            });
            await db.SaveChangesAsync();
        }
        var proposal = await owner.PostAsJsonAsync($"/api/v2/convites-empresa/empresa/{company.Id}", new
        {
            email = professionalEmail,
            role = "Profissional",
            periods = new[] { new { spaceId = room.Id, dayOfWeek = (int)date.DayOfWeek,
                startsAt = "08:00", endsAt = "13:00" } }
        });
        var invitation = (await proposal.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        (await professional.PostAsync($"/api/v2/convites-empresa/{invitation.Id}/aceitar", null))
            .EnsureSuccessStatusCode();
        var customer = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/clientes", new
        {
            name = "Cliente empresa QA",
            email = "empresa-comunicacao@example.test",
            mobile = "11999999999"
        })).Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/servicos", new
        {
            name = "Serviço QA",
            durationMinutes = 30,
            price = 50m
        })).Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var booked = await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/agendamentos", new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            professionalId = professionalUser.Id,
            spaceId = room.Id,
            date,
            startTime = "10:00"
        });
        Assert.Equal(HttpStatusCode.Created, booked.StatusCode);
        var path = $"/api/v2/empresas/{company.Id}/comunicacao";
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await professional.GetAsync(path)).StatusCode);
        var ownerPage = (await owner.GetFromJsonAsync<NotificationPage>(path))!;
        Assert.Equal(3, ownerPage.Total);
        Assert.Equal(3, (await attendant.GetFromJsonAsync<NotificationPage>(path))!.Total);
        Assert.True((await attendant.GetFromJsonAsync<EmpresaDto[]>("/api/v2/empresas"))!
            .Single(x => x.Id == company.Id).PodeGerirAgenda);
        var failureId = ownerPage.Items.Single(x => x.Kind == nameof(NotificationKind.Confirmation)).Id;
        await using (var db = Fixture.CreateContext())
        {
            var job = await db.NotificationJobs.SingleAsync(x => x.Id == failureId);
            job.Status = NotificationStatus.Failed;
            await db.SaveChangesAsync();
        }
        var permissionPath = $"/api/v2/empresas/{company.Id}/vinculos";
        var membership = (await owner.GetFromJsonAsync<VinculoDto[]>(permissionPath))!
            .Single(x => x.UsuarioId == attendantId);
        (await owner.PutAsJsonAsync(
            $"{permissionPath}/{membership.Id}/funcoes/{FuncoesEmpresa.ClientesGerir}",
            new { conceder = false })).EnsureSuccessStatusCode();
        Assert.False(Assert.Single((await attendant.GetFromJsonAsync<NotificationPage>(path + "?status=Failed"))!
            .Items).CanCorrectRecipient);
        Assert.Equal(HttpStatusCode.NotFound, (await attendant.PutAsJsonAsync(
            $"{path}/{failureId}/destinatario", new { email = "novo@example.test" })).StatusCode);
        (await owner.PutAsJsonAsync($"{path}/{failureId}/destinatario",
            new { email = "novo@example.test" })).EnsureSuccessStatusCode();
        (await owner.PutAsJsonAsync(
            $"{permissionPath}/{membership.Id}/funcoes/{FuncoesEmpresa.AgendaGerir}",
            new { conceder = false })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await attendant.GetAsync(path)).StatusCode);
        Assert.False((await attendant.GetFromJsonAsync<EmpresaDto[]>("/api/v2/empresas"))!
            .Single(x => x.Id == company.Id).PodeGerirAgenda);
        await using var evidence = Fixture.CreateContext();
        Assert.Equal("novo@example.test", await evidence.ContextCustomers
            .Where(x => x.Id == customer.Id).Select(x => x.Email).SingleAsync());
        Assert.Equal(3, await evidence.NotificationJobs.CountAsync(x => x.CompanyId == company.Id &&
            x.RecipientEmail == "novo@example.test"));
    }

    [Fact]
    public async Task CustomerLinkCancellationStopsRemindersAndQueuesCancellation()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _) = await User(api);
        using var ownerClient = owner;
        using var customerBrowser = api.CreateClient();
        var (customer, service) = await Catalog(owner);
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        var booking = (await (await owner.PostAsJsonAsync("/api/v2/particular/agendamentos", new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            date,
            startTime = "10:00"
        })).Content.ReadFromJsonAsync<ContextBookingDto>())!;
        await using (var scope = api.Services.CreateAsyncScope())
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<LocalNotificationDispatcher>()
                .ProcessDueAsync(10, default));
        var link = (await (await owner.PostAsync(
            $"/api/v2/particular/agendamentos/{booking.Id}/link-cliente", null))
            .Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        Assert.Equal(HttpStatusCode.OK, (await customerBrowser.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/cancelar", new { token = link.Token })).StatusCode);
        await using (var db = Fixture.CreateContext())
        {
            Assert.Equal(2, await db.NotificationJobs.CountAsync(x => x.BookingId == booking.Id &&
                x.Status == NotificationStatus.Cancelled));
            Assert.Single(await db.NotificationJobs.Where(x => x.BookingId == booking.Id &&
                x.Kind == NotificationKind.Cancelled && x.Status == NotificationStatus.Queued).ToArrayAsync());
        }
        await using (var scope = api.Services.CreateAsyncScope())
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<LocalNotificationDispatcher>()
                .ProcessDueAsync(10, default));
        await using var evidence = Fixture.CreateContext();
        Assert.Equal(2, await evidence.LocalInboxEntries.CountAsync());
        Assert.Equal(ContextBookingStatus.Cancelado,
            await evidence.ContextBookings.Where(x => x.Id == booking.Id).Select(x => x.Status).SingleAsync());
    }

    [Fact]
    public async Task OperatorCanRetryPersistentFailureWithoutChangingRecipient()
    {
        var sink = new SwitchableSink();
        await using var api = new TestApi(Fixture.ConnectionString, services =>
        {
            services.RemoveAll<ILocalNotificationSink>();
            services.AddSingleton<ILocalNotificationSink>(sink);
        });
        var (owner, _) = await User(api);
        using var ownerClient = owner;
        var (customer, service) = await Catalog(owner);
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        var booking = (await (await owner.PostAsJsonAsync("/api/v2/particular/agendamentos", new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            date,
            startTime = "10:00"
        })).Content.ReadFromJsonAsync<ContextBookingDto>())!;
        await using (var db = Fixture.CreateContext())
        {
            var job = await db.NotificationJobs.SingleAsync(x => x.BookingId == booking.Id &&
                x.Kind == NotificationKind.Confirmation);
            job.Status = NotificationStatus.Failed;
            job.AttemptCount = 3;
            await db.SaveChangesAsync();
        }
        var failed = (await owner.GetFromJsonAsync<NotificationPage>(
            "/api/v2/particular/comunicacao?status=Failed"))!;
        var id = Assert.Single(failed.Items).Id;
        Assert.Equal(HttpStatusCode.OK, (await owner.PostAsync(
            $"/api/v2/particular/comunicacao/{id}/reenviar", null)).StatusCode);
        sink.ShouldFail = false;
        await using (var scope = api.Services.CreateAsyncScope())
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<LocalNotificationDispatcher>()
                .ProcessDueAsync(1, default));
        await using var evidence = Fixture.CreateContext();
        Assert.True(await evidence.NotificationJobs.AnyAsync(x => x.Id == id &&
            x.Status == NotificationStatus.Captured && x.ManualRetryCount == 1 &&
            x.RecipientEmail == customer.Email));
    }

    [Fact]
    public async Task CustomerEmailUpdateChangesOnlyUncapturedMessages()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _) = await User(api);
        using var ownerClient = owner;
        var (customer, service) = await Catalog(owner);
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        var booking = (await (await owner.PostAsJsonAsync("/api/v2/particular/agendamentos", new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            date,
            startTime = "10:00"
        })).Content.ReadFromJsonAsync<ContextBookingDto>())!;
        await using (var scope = api.Services.CreateAsyncScope())
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<LocalNotificationDispatcher>()
                .ProcessDueAsync(1, default));

        var changed = await owner.PutAsJsonAsync($"/api/v2/particular/clientes/{customer.Id}", new
        {
            name = customer.Name,
            email = "novo-cliente@example.test",
            mobile = customer.Mobile,
            active = true
        });
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);

        await using var db = Fixture.CreateContext();
        var jobs = await db.NotificationJobs.Where(x => x.BookingId == booking.Id).ToArrayAsync();
        Assert.Equal(customer.Email, Assert.Single(jobs, x => x.Status == NotificationStatus.Captured).RecipientEmail);
        Assert.All(jobs.Where(x => x.Status == NotificationStatus.Queued),
            x => Assert.Equal("novo-cliente@example.test", x.RecipientEmail));
        Assert.Equal("novo-cliente@example.test", await db.ContextCustomers
            .Where(x => x.Id == customer.Id).Select(x => x.Email).SingleAsync());
    }

    private static async Task<int> DispatchNextWorkerCycleAsync(TestApi api)
    {
        for (var cycle = 0; ; cycle++)
        {
            await using var scope = api.Services.CreateAsyncScope();
            try
            {
                return await scope.ServiceProvider.GetRequiredService<LocalNotificationDispatcher>()
                    .ProcessDueAsync(1, default);
            }
            catch (Exception error) when (cycle < 2 && PostgresConcurrencyCode(error) is not null)
            {
            }
        }
    }

    private static string? PostgresConcurrencyCode(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
            if (current is PostgresException postgres && postgres.SqlState is
                PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected)
                return postgres.SqlState;
        return null;
    }

    private sealed class ClaimSnapshotGate : DbCommandInterceptor
    {
        private int _claims;
        public TaskCompletionSource<Guid> Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            if (command.CommandText.Contains("FOR UPDATE SKIP LOCKED", StringComparison.Ordinal) &&
                Interlocked.Increment(ref _claims) == 1)
            {
                await using var snapshot = command.Connection!.CreateCommand();
                snapshot.Transaction = command.Transaction;
                snapshot.CommandText = """
                    SELECT "Id" FROM "NotificationJobs" WHERE "Kind" = 'Confirmation' AND "Status" = 'Queued'
                    """;
                Reached.TrySetResult((Guid)(await snapshot.ExecuteScalarAsync(ct))!);
                await Release.Task.WaitAsync(TimeSpan.FromSeconds(20), ct);
            }
            return result;
        }
    }

    private sealed class SwitchableSink : ILocalNotificationSink
    {
        public bool ShouldFail { get; set; } = true;
        public Task CaptureAsync(AppDbContext db, NotificationJob job, DateTime now, CancellationToken ct)
        {
            if (ShouldFail) throw new InvalidOperationException("Falha de teste sem dados pessoais.");
            db.LocalInboxEntries.Add(new LocalInboxEntry { JobId = job.Id, CapturedAtUtc = now });
            return Task.CompletedTask;
        }
    }
}

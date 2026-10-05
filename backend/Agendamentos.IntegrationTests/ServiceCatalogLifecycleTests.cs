using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Communications;
using Agendamentos.Api.Contexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Agendamentos.IntegrationTests;

public sealed class ServiceCatalogLifecycleTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    [Theory]
    [InlineData("Particular", true)]
    [InlineData("Particular", false)]
    [InlineData("Centralizado", true)]
    [InlineData("Centralizado", false)]
    [InlineData("PorProfissional", true)]
    [InlineData("PorProfissional", false)]
    public async Task CatalogChangesPreserveSeriesHistoryLinksAndAcceptedTimeProposalSnapshots(string mode, bool changeBeforeProposal)
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var scope = await Catalog(api, mode);
        using var customer = api.CreateClient();
        var series = await Created<JsonElement>(scope.Owner, $"{scope.BookingsPath}/serie", scope.Series());
        var bookingId = series.GetProperty("bookings")[0].GetProperty("id").GetGuid();
        var siblingId = series.GetProperty("bookings")[1].GetProperty("id").GetGuid();
        var bookingPath = $"{scope.BookingsPath}/{bookingId}";
        var terminalIds = await TerminalHistory(scope);
        var link = await IssueLink(scope.Owner, bookingPath);
        await CaptureDue(api);
        Dictionary<Guid, object> history;
        Dictionary<Guid, object> historicalNotifications;
        Guid[] capturedHistoryIds;
        object sibling;
        string? originalLinkHash;
        await using (var before = Fixture.CreateContext())
        {
            history = (await before.ContextBookings.AsNoTracking().Where(x => terminalIds.Contains(x.Id)).ToArrayAsync())
                .ToDictionary(x => x.Id, BookingState);
            historicalNotifications = (await before.NotificationJobs.AsNoTracking()
                .Where(x => x.BookingId != null && terminalIds.Contains(x.BookingId.Value)).ToArrayAsync())
                .ToDictionary(x => x.Id, NotificationState);
            Assert.NotEmpty(historicalNotifications);
            capturedHistoryIds = await before.LocalInboxEntries.Where(x => x.Job.BookingId != null &&
                terminalIds.Contains(x.Job.BookingId.Value)).Select(x => x.JobId).ToArrayAsync();
            Assert.NotEmpty(capturedHistoryIds);
            Assert.Equal(3, history.Count);
            sibling = BookingState(await before.ContextBookings.SingleAsync(x => x.Id == siblingId));
            originalLinkHash = await before.ContextBookings.Where(x => x.Id == bookingId)
                .Select(x => x.CustomerLinkHash).SingleAsync();
            Assert.NotNull(originalLinkHash);
        }
        BookingChangeProposalDto? proposal = null;
        if (!changeBeforeProposal)
            proposal = await Created<BookingChangeProposalDto>(scope.Owner, $"{bookingPath}/propostas",
                new { date = scope.Date, startTime = "11:00" });
        (await scope.ServiceClient.PutAsJsonAsync($"{scope.ServicesPath}/{scope.Service.Id}",
            new { name = "Catálogo atualizado", durationMinutes = 60, price = 90m, active = true }))
            .EnsureSuccessStatusCode();
        var fresh = await Created<JsonElement>(scope.Owner, scope.BookingsPath, scope.Booking("13:00"));
        var freshId = fresh.GetProperty("id").GetGuid();
        await using (var afterEdit = Fixture.CreateContext())
        {
            var updated = await afterEdit.ContextBookings.SingleAsync(x => x.Id == freshId);
            Assert.Equal("Catálogo atualizado", updated.ServiceName);
            Assert.Equal(60, updated.DurationMinutes);
            Assert.Equal(90m, updated.Price);
            Assert.Equal(new TimeOnly(14, 0), updated.EndTime);
        }
        (await scope.ServiceClient.PutAsJsonAsync($"{scope.ServicesPath}/{scope.Service.Id}",
            new { name = "Catálogo atualizado", durationMinutes = 60, price = 90m, active = false }))
            .EnsureSuccessStatusCode();
        if (changeBeforeProposal)
            proposal = await Created<BookingChangeProposalDto>(scope.Owner, $"{bookingPath}/propostas",
                new { date = scope.Date, startTime = "11:00" });
        Assert.Equal(new TimeOnly(11, 30), proposal!.ProposedEndTime);
        await CaptureDue(api);
        await using (var pending = Fixture.CreateContext())
        {
            var original = await pending.ContextBookings.SingleAsync(x => x.Id == bookingId);
            AssertSnapshot(original, scope.Service);
            Assert.Equal(new TimeOnly(10, 0), original.StartTime);
            Assert.Equal(originalLinkHash, original.CustomerLinkHash);
            Assert.Equal(BookingProposalStatus.Pending,
                await pending.BookingChangeProposals.Where(x => x.Id == proposal.Id).Select(x => x.Status).SingleAsync());
        }
        var denied = await scope.Owner.PostAsJsonAsync(scope.BookingsPath, scope.Booking("15:00"));
        Assert.Equal(HttpStatusCode.Conflict, denied.StatusCode);
        var direct = await scope.Owner.PutAsJsonAsync($"{bookingPath}/reagendar",
            new { date = scope.Date, startTime = "11:00" });
        Assert.Equal(HttpStatusCode.Conflict, direct.StatusCode);
        Assert.Equal("PROPOSTA_OBRIGATORIA", (await direct.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());
        var publicView = (await (await customer.PostAsJsonAsync("/api/v2/cliente/atendimento/consultar", new { link.Token }))
            .Content.ReadFromJsonAsync<CustomerBookingViewDto>())!;
        Assert.Equal(scope.Service.Name, publicView.ServiceName);
        Assert.Equal(new TimeOnly(10, 0), publicView.StartTime);
        Assert.Equal(new TimeOnly(11, 30), publicView.Proposal!.EndTime);
        (await customer.PostAsJsonAsync("/api/v2/cliente/atendimento/proposta/aceitar", new { link.Token })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound,
            (await customer.PostAsJsonAsync("/api/v2/cliente/atendimento/consultar", new { link.Token })).StatusCode);
        await using var after = Fixture.CreateContext();
        var accepted = await after.ContextBookings.SingleAsync(x => x.Id == bookingId);
        AssertSnapshot(accepted, scope.Service);
        Assert.Equal(ContextBookingStatus.Agendado, accepted.Status);
        Assert.Equal(series.GetProperty("seriesId").GetGuid(), accepted.SeriesId);
        Assert.Equal(1, accepted.SeriesIndex);
        Assert.Equal(new TimeOnly(11, 0), accepted.StartTime);
        Assert.Equal(new TimeOnly(11, 30), accepted.EndTime);
        Assert.Equal(sibling, BookingState(await after.ContextBookings.SingleAsync(x => x.Id == siblingId)));
        Assert.Equal(BookingProposalStatus.Accepted,
            await after.BookingChangeProposals.Where(x => x.Id == proposal.Id).Select(x => x.Status).SingleAsync());
        var terminalHistory = await after.ContextBookings.Where(x => terminalIds.Contains(x.Id)).ToArrayAsync();
        Assert.Equal(history.Count, terminalHistory.Length);
        foreach (var row in terminalHistory)
            Assert.Equal(history[row.Id], BookingState(row));
        var historicalJobs = await after.NotificationJobs.Where(x => historicalNotifications.Keys.Contains(x.Id)).ToArrayAsync();
        Assert.Equal(historicalNotifications.Count, historicalJobs.Length);
        foreach (var job in historicalJobs)
            Assert.Equal(historicalNotifications[job.Id], NotificationState(job));
        Assert.Equal(capturedHistoryIds.Length,
            await after.LocalInboxEntries.CountAsync(x => capturedHistoryIds.Contains(x.JobId)));
        var notices = await after.NotificationJobs.Where(x => x.ProposalId == proposal.Id ||
            x.BookingId == bookingId && x.Kind == NotificationKind.Rescheduled).ToArrayAsync();
        Assert.Equal(2, notices.Length);
        Assert.All(notices, job =>
        {
            Assert.Contains(scope.Service.Name, job.Body);
            Assert.DoesNotContain("Catálogo atualizado", job.Body);
        });
        Assert.Contains(notices, x => x.ProposalId == proposal.Id && x.Status == NotificationStatus.Captured);
    }

    [Theory]
    [InlineData("Centralizado", true)]
    [InlineData("Centralizado", false)]
    [InlineData("PorProfissional", false)]
    public async Task TransferRequiresActiveCentralCatalogAtCreationAndAcceptance(string mode, bool inactivateBeforeProposal)
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var scope = await Catalog(api, mode);
        var (target, targetId, targetEmail) = await User(api);
        using var targetClient = target;
        using var customer = api.CreateClient();
        var targetSpace = await Created<EspacoDto>(scope.Owner, $"/api/v2/empresas/{scope.CompanyId}/espacos", new { nome = "Sala destino" });
        await Join(scope.Owner, target, scope.CompanyId!.Value, targetEmail, targetSpace.Id, scope.Date);
        var booked = await Created<JsonElement>(scope.Owner, scope.BookingsPath, scope.Booking("10:00"));
        var bookingId = booked.GetProperty("id").GetGuid();
        var path = $"{scope.BookingsPath}/{bookingId}";
        var link = await IssueLink(scope.Owner, path);
        var change = new { date = scope.Date, startTime = "11:00", professionalId = targetId, spaceId = targetSpace.Id };
        if (inactivateBeforeProposal)
            (await scope.ServiceClient.PutAsJsonAsync($"{scope.ServicesPath}/{scope.Service.Id}",
                new { name = scope.Service.Name, durationMinutes = 30, price = 50m, active = false })).EnsureSuccessStatusCode();
        Guid? proposalId = null;
        if (mode == "Centralizado" && !inactivateBeforeProposal)
        {
            var proposal = await Created<BookingChangeProposalDto>(scope.Owner, $"{path}/propostas", change);
            proposalId = proposal.Id;
            (await scope.ServiceClient.PutAsJsonAsync($"{scope.ServicesPath}/{scope.Service.Id}",
                new { name = "Catálogo inativo", durationMinutes = 60, price = 90m, active = false })).EnsureSuccessStatusCode();
        }
        object original;
        Dictionary<Guid, object> notifications;
        int audits;
        await using (var before = Fixture.CreateContext())
        {
            original = BookingState(await before.ContextBookings.SingleAsync(x => x.Id == bookingId));
            notifications = (await before.NotificationJobs.Where(x => x.BookingId == bookingId).ToArrayAsync())
                .ToDictionary(x => x.Id, NotificationState);
            Assert.NotEmpty(notifications);
            audits = await before.AuditEvents.CountAsync();
        }
        var rejected = proposalId is null
            ? await scope.Owner.PostAsJsonAsync($"{path}/propostas", change)
            : await customer.PostAsJsonAsync("/api/v2/cliente/atendimento/proposta/aceitar", new { link.Token });
        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        Assert.Equal("TRANSFERENCIA_SERVICO_INCOMPATIVEL",
            (await rejected.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());
        await using var after = Fixture.CreateContext();
        Assert.Equal(original, BookingState(await after.ContextBookings.SingleAsync(x => x.Id == bookingId)));
        Assert.Equal(audits, await after.AuditEvents.CountAsync());
        var unchangedJobs = await after.NotificationJobs.Where(x => x.BookingId == bookingId).ToArrayAsync();
        Assert.Equal(notifications.Count, unchangedJobs.Length);
        Assert.All(unchangedJobs, job => Assert.Equal(notifications[job.Id], NotificationState(job)));
        Assert.DoesNotContain(unchangedJobs, x => x.Kind == NotificationKind.Rescheduled);
        if (proposalId is Guid id)
            Assert.Equal(BookingProposalStatus.Pending,
                await after.BookingChangeProposals.Where(x => x.Id == id).Select(x => x.Status).SingleAsync());
        else
            Assert.False(await after.BookingChangeProposals.AnyAsync(x => x.BookingId == bookingId));
        (await customer.PostAsJsonAsync("/api/v2/cliente/atendimento/consultar", new { link.Token })).EnsureSuccessStatusCode();
    }

    private async Task<CatalogScope> Catalog(TestApi api, string mode)
    {
        var (owner, ownerId, _) = await User(api);
        HttpClient professional = owner;
        var professionalId = ownerId;
        Guid? companyId = null;
        Guid? spaceId = null;
        var path = "/api/v2/particular";
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        if (mode != "Particular")
        {
            var company = await Created<EmpresaDto>(owner, "/api/v2/empresas", new { nome = "Lifecycle " + mode });
            companyId = company.Id;
            path = $"/api/v2/empresas/{companyId}";
            (await owner.PutAsJsonAsync($"{path}/catalogo/configuracao", new { modoCatalogo = mode })).EnsureSuccessStatusCode();
            await using (var db = Fixture.CreateContext())
                await db.Empresas.Where(x => x.Id == companyId).ExecuteUpdateAsync(set => set.SetProperty(x => x.PilotoAtivo, true));
            var space = await Created<EspacoDto>(owner, $"{path}/espacos", new { nome = "Sala original" });
            spaceId = space.Id;
            var member = await User(api);
            professional = member.Client;
            professionalId = member.Id;
            await Join(owner, professional, companyId.Value, member.Email, space.Id, date);
        }
        var customer = await Created<ContextCustomerDto>(owner, $"{path}/clientes",
            new { name = "Cliente lifecycle", email = "lifecycle@example.test", mobile = "11999999999" });
        var serviceClient = mode == "PorProfissional" ? professional : owner;
        var service = await Created<ContextServiceDto>(serviceClient, $"{path}/servicos",
            new { name = "Snapshot combinado", durationMinutes = 30, price = 50m });
        return new(mode, owner, professional, professionalId, companyId, spaceId, path, customer.Id, service, date);
    }

    private async Task<Guid[]> TerminalHistory(CatalogScope scope)
    {
        var ids = new List<Guid>();
        foreach (var (action, start) in new[] { ("cancelar", "09:00"), ("concluir", "10:00"), ("nao-compareceu", "11:00") })
        {
            var booked = await Created<JsonElement>(scope.Owner, scope.BookingsPath, scope.Booking(start, scope.Date.AddDays(14)));
            var id = booked.GetProperty("id").GetGuid();
            if (action != "cancelar")
            {
                await using var db = Fixture.CreateContext();
                var row = await db.ContextBookings.SingleAsync(x => x.Id == id);
                row.Date = row.Date.AddDays(-21);
                row.StartsAtUtc = row.StartsAtUtc.AddDays(-21);
                row.EndsAtUtc = row.EndsAtUtc.AddDays(-21);
                await db.SaveChangesAsync();
            }
            (await scope.Owner.PutAsync($"{scope.BookingsPath}/{id}/{action}", null)).EnsureSuccessStatusCode();
            ids.Add(id);
        }
        return ids.ToArray();
    }

    private static async Task<(HttpClient Client, Guid Id, string Email)> User(TestApi api)
    {
        var (user, email, password) = await api.AccountAsync();
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        return (client, user.Id, email);
    }

    private static async Task<T> Created<T>(HttpClient client, string path, object? input)
    {
        using var response = input is null ? await client.PostAsync(path, null) : await client.PostAsJsonAsync(path, input);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<CustomerBookingLinkDto> IssueLink(HttpClient client, string bookingPath)
    {
        using var response = await client.PostAsync($"{bookingPath}/link-cliente", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
    }

    private static async Task Join(HttpClient owner, HttpClient member, Guid companyId, string email, Guid spaceId, DateOnly date)
    {
        var invite = await Created<CompanyInvitationDto>(owner, $"/api/v2/convites-empresa/empresa/{companyId}", new
        {
            email,
            role = "Profissional",
            periods = new[] { new { spaceId, dayOfWeek = (int)date.DayOfWeek, startsAt = "08:00", endsAt = "16:00" } }
        });
        (await member.PostAsync($"/api/v2/convites-empresa/{invite.Id}/aceitar", null)).EnsureSuccessStatusCode();
    }

    private static async Task CaptureDue(TestApi api)
    {
        await using var services = api.Services.CreateAsyncScope();
        await services.ServiceProvider.GetRequiredService<LocalNotificationDispatcher>().ProcessDueAsync(30, default);
    }

    private static void AssertSnapshot(ContextBooking booking, ContextServiceDto service)
    {
        Assert.Equal(service.Id, booking.ServiceId);
        Assert.Equal(service.Name, booking.ServiceName);
        Assert.Equal(service.DurationMinutes, booking.DurationMinutes);
        Assert.Equal(service.Price, booking.Price);
    }

    private static object BookingState(ContextBooking booking) => new
    {
        booking.Id,
        booking.PersonalOwnerId,
        booking.CompanyId,
        booking.ProfessionalId,
        booking.SpaceId,
        booking.CustomerId,
        booking.ServiceId,
        booking.ServiceName,
        booking.DurationMinutes,
        booking.Price,
        booking.Date,
        booking.StartTime,
        booking.EndTime,
        booking.StartsAtUtc,
        booking.EndsAtUtc,
        booking.Status,
        booking.SeriesId,
        booking.SeriesIndex,
        booking.CustomerLinkHash,
        booking.CancelledAtUtc,
        booking.CancelledByCustomer,
        booking.CancellationNote,
        booking.LateCancellation
    };

    private static object NotificationState(NotificationJob job) => new
    {
        job.Id,
        job.BookingId,
        job.ProposalId,
        job.SeriesId,
        job.Kind,
        job.Status,
        job.Subject,
        job.Body,
        job.RecipientEmail,
        job.DueAtUtc,
        job.BookingStartsAtUtc,
        job.CapturedAtUtc,
        job.AttemptCount
    };

    private sealed record CatalogScope(string Mode, HttpClient Owner, HttpClient Professional, Guid ProfessionalId,
        Guid? CompanyId, Guid? SpaceId, string Path, Guid CustomerId, ContextServiceDto Service, DateOnly Date) : IDisposable
    {
        public string BookingsPath => Path + "/agendamentos";
        public string ServicesPath => Path + "/servicos";
        public HttpClient ServiceClient => Mode == "PorProfissional" ? Professional : Owner;
        public object Booking(string startTime, DateOnly? date = null) => Mode == "Particular"
            ? new { customerId = CustomerId, serviceId = Service.Id, date = date ?? Date, startTime }
            : new
            {
                customerId = CustomerId,
                serviceId = Service.Id,
                professionalId = ProfessionalId,
                spaceId = SpaceId,
                date = date ?? Date,
                startTime
            };
        public object Series()
        {
            var occurrences = new[]
            {
                new { date = Date, startTime = "10:00" },
                new { date = Date.AddDays(7), startTime = "10:00" }
            };
            return Mode == "Particular"
                ? new { customerId = CustomerId, serviceId = Service.Id, occurrences }
                : new { customerId = CustomerId, serviceId = Service.Id, professionalId = ProfessionalId, spaceId = SpaceId, occurrences };
        }
        public void Dispose()
        {
            if (Professional != Owner) Professional.Dispose();
            Owner.Dispose();
        }
    }
}

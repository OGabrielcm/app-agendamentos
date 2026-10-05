using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using System.Text.Json;
using Agendamentos.Api.Configuration;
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

public sealed class SeriesProposalTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new TimeOnlyJsonConverter() }
    };
    private const string Base = "/api/v2/particular/agendamentos";
    private static string Path(Guid anchor) => $"{Base}/{anchor}/serie/propostas";
    private TestApi Api(IInterceptor? interceptor = null, TimeProvider? clock = null) =>
        new(Fixture.ConnectionString, services =>
        {
            if (interceptor is not null)
            {
                services.RemoveAll<IDbContextFactory<AppDbContext>>();
                services.AddSingleton<IDbContextFactory<AppDbContext>>(new PooledDbContextFactory<AppDbContext>(
                    new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Fixture.ConnectionString)
                        .AddInterceptors(interceptor).Options));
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

    private static async Task<PersonalSeriesCreatedDto> Series(HttpClient client, int count = 3)
    {
        var customer = (await (await client.PostAsJsonAsync("/api/v2/particular/clientes",
            new { name = "Cliente propostas série", email = "propostas-serie@example.test", mobile = "11988888888" }))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await client.PostAsJsonAsync("/api/v2/particular/servicos",
            new { name = "Consulta combinada", durationMinutes = 30, price = 55m }))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<ContextServiceDto>())!;
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(20);
        return (await (await client.PostAsJsonAsync(Base + "/serie", new
        {
            customerId = customer.Id,
            serviceId = service.Id,
            occurrences = Enumerable.Range(0, count).Select(i => new { date = date.AddDays(i * 7), startTime = "10:00" })
        })).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<PersonalSeriesCreatedDto>())!;
    }

    private static SeriesProposalChoice[] Choices(PersonalSeriesCreatedDto series) =>
        series.Bookings.Select(x => new SeriesProposalChoice(x.Id, "propose", x.Date, new(12, 0))).ToArray();
    private static async Task<SeriesProposalPreview> Preview(HttpClient client, string endpoint,
        IReadOnlyList<SeriesProposalChoice> choices) =>
        (await (await client.PostAsJsonAsync(endpoint + "/previa", new SeriesProposalInput(choices), Json))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<SeriesProposalPreview>())!;
    private static Task<HttpResponseMessage> Confirm(HttpClient client, string endpoint,
        IReadOnlyList<SeriesProposalChoice> choices, SeriesProposalPreview preview) =>
        client.PostAsJsonAsync(endpoint, new SeriesProposalCreateInput(choices, preview.Fingerprint), Json);

    [Fact]
    public async Task PreviewIsReadOnlyAndDoesNotExpireAnExistingHold()
    {
        var observer = new ObserveWrites();
        await using var api = Api(observer);
        var (owner, _) = await Account(api);
        using var account = owner;
        var series = await Series(owner);
        var original = series.Bookings[0];
        var existing = (await (await owner.PostAsJsonAsync($"{Base}/{original.Id}/propostas",
            new { original.Date, startTime = "11:00" })).EnsureSuccessStatusCode()
            .Content.ReadFromJsonAsync<BookingChangeProposalDto>())!;
        await using (var setup = Fixture.CreateContext())
        {
            await setup.BookingChangeProposals.Where(x => x.Id == existing.Id)
                .ExecuteUpdateAsync(x => x.SetProperty(p => p.CreatedAtUtc, DateTime.UtcNow.AddHours(-2))
                    .SetProperty(p => p.ExpiresAtUtc, DateTime.UtcNow.AddHours(-1)));
        }
        await using var before = Fixture.CreateContext();
        var audits = await before.AuditEvents.CountAsync();
        var jobs = await before.NotificationJobs.CountAsync();
        observer.Enabled = true;
        var occurrences = (await owner.GetFromJsonAsync<SeriesCancellationPreview>(Path(original.Id) + "/ocorrencias"))!;
        var preview = await Preview(owner, Path(original.Id), Choices(series));
        Assert.Equal(3, occurrences.Occurrences.Count);
        Assert.True(preview.CanCreate);
        Assert.True(observer.Reads > 0);
        Assert.Equal(0, observer.Writes);
        await using var after = Fixture.CreateContext();
        Assert.Equal(BookingProposalStatus.Pending, await after.BookingChangeProposals
            .Where(x => x.Id == existing.Id).Select(x => x.Status).SingleAsync());
        Assert.Equal(audits, await after.AuditEvents.CountAsync());
        Assert.Equal(jobs, await after.NotificationJobs.CountAsync());
    }

    [Fact]
    public async Task CreatingBatchPreservesOriginalsAndAcceptingOneDoesNotAcceptOthers()
    {
        await using var api = Api();
        var (owner, _) = await Account(api);
        using var account = owner;
        using var customer = api.CreateClient();
        var series = await Series(owner);
        var choices = Choices(series);
        choices[2] = new(series.Bookings[2].Id, "keep");
        var endpoint = Path(series.Bookings[0].Id);
        var preview = await Preview(owner, endpoint, choices);
        Assert.True(preview.CanCreate);
        var response = await Confirm(owner, endpoint, choices, preview);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<SeriesProposalResult>())!;
        Assert.Equal(2, created.Proposals.Count);
        Assert.Equal(new[] { series.Bookings[2].Id }, created.KeptIds);
        await using (var unchanged = Fixture.CreateContext())
        {
            Assert.All(await unchanged.ContextBookings.ToListAsync(), x =>
            {
                Assert.Equal(new TimeOnly(10, 0), x.StartTime);
                Assert.Equal(55m, x.Price);
                Assert.Equal(30, x.DurationMinutes);
                Assert.Equal(ContextBookingStatus.Agendado, x.Status);
                Assert.Equal(series.SeriesId, x.SeriesId);
            });
            Assert.Equal(2, await unchanged.AuditEvents.CountAsync(x => x.Action == "PropostaAtendimento.Criada"));
            Assert.Equal(2, await unchanged.NotificationJobs.CountAsync(x => x.ProposalId != null));
        }
        var link = (await (await owner.PostAsync($"{Base}/{series.Bookings[0].Id}/link-cliente", null))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        (await customer.PostAsJsonAsync("/api/v2/cliente/atendimento/proposta/aceitar", new { link.Token }))
            .EnsureSuccessStatusCode();
        await using var after = Fixture.CreateContext();
        var rows = await after.ContextBookings.OrderBy(x => x.SeriesIndex).ToListAsync();
        Assert.Equal(new[] { new TimeOnly(12, 0), new TimeOnly(10, 0), new TimeOnly(10, 0) },
            rows.Select(x => x.StartTime));
        Assert.Equal(BookingProposalStatus.Accepted, await after.BookingChangeProposals
            .Where(x => x.BookingId == rows[0].Id).Select(x => x.Status).SingleAsync());
        Assert.Equal(BookingProposalStatus.Pending, await after.BookingChangeProposals
            .Where(x => x.BookingId == rows[1].Id).Select(x => x.Status).SingleAsync());
        Assert.Equal(series.Bookings.Select(x => x.Id), rows.Select(x => x.Id));
        Assert.Equal(new[] { 1, 2, 3 }, rows.Select(x => x.SeriesIndex!.Value));
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("duplicate")]
    [InlineData("foreign")]
    [InlineData("all-keep")]
    [InlineData("action")]
    [InlineData("keep-date")]
    public async Task ChoicesMustExplicitlyCoverExactlyTheAuthorizedSet(string invalid)
    {
        await using var api = Api();
        var (owner, _) = await Account(api);
        using var account = owner;
        var series = await Series(owner);
        var choices = Choices(series);
        switch (invalid)
        {
            case "missing": choices = choices[..2]; break;
            case "duplicate": choices[2] = choices[0]; break;
            case "foreign": choices[2] = choices[2] with { BookingId = Guid.NewGuid() }; break;
            case "all-keep": choices = choices.Select(x => new SeriesProposalChoice(x.BookingId, "keep")).ToArray(); break;
            case "action": choices[2] = choices[2] with { Action = "cancel" }; break;
            case "keep-date": choices[2] = choices[2] with { Action = "keep" }; break;
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(
            Path(series.Bookings[0].Id) + "/previa", new SeriesProposalInput(choices), Json)).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.False(await db.BookingChangeProposals.AnyAsync());
    }

    [Fact]
    public async Task AlternativesCannotOverlapEachOtherOrTheOtherOriginals()
    {
        await using var api = Api();
        var (owner, _) = await Account(api);
        using var account = owner;
        var series = await Series(owner);
        var endpoint = Path(series.Bookings[0].Id);
        var choices = Choices(series);
        choices[1] = choices[1] with { Date = choices[0].Date };
        var preview = await Preview(owner, endpoint, choices);
        Assert.False(preview.CanCreate);
        Assert.All(preview.Occurrences.Take(2), x => Assert.Equal("PROPOSTAS_CONFLITANTES", x.ProblemCode));
        Assert.Equal(HttpStatusCode.Conflict, (await Confirm(owner, endpoint, choices, preview)).StatusCode);
        choices = Choices(series);
        choices[0] = choices[0] with { Date = series.Bookings[1].Date, StartTime = new(10, 0) };
        preview = await Preview(owner, endpoint, choices);
        Assert.Equal("HORARIO_INDISPONIVEL", preview.Occurrences[0].ProblemCode);
        Assert.False(preview.CanCreate);
        await using var db = Fixture.CreateContext();
        Assert.False(await db.BookingChangeProposals.AnyAsync());
    }

    [Fact]
    public async Task PreviewListsEveryInvalidOccurrenceAndKeepsPendingProposalUnchanged()
    {
        await using var api = Api();
        var (owner, _) = await Account(api);
        using var account = owner;
        var series = await Series(owner);
        var target = series.Bookings[2];
        (await owner.PostAsJsonAsync($"{Base}/{target.Id}/propostas", new { target.Date, startTime = "11:00" }))
            .EnsureSuccessStatusCode();
        var choices = Choices(series);
        choices[0] = choices[0] with { Date = null };
        choices[1] = choices[1] with { StartTime = new(23, 50) };
        var preview = await Preview(owner, Path(series.Bookings[0].Id), choices);
        Assert.False(preview.CanCreate);
        Assert.Equal(new[] { "DADOS_INVALIDOS", "HORARIO_INVALIDO", "PROPOSTA_PENDENTE" },
            preview.Occurrences.Select(x => x.ProblemCode));
        Assert.All(preview.Occurrences, x => Assert.Null(x.ProposedDate));
        await using var db = Fixture.CreateContext();
        Assert.Equal(1, await db.BookingChangeProposals.CountAsync());
        Assert.Equal(BookingProposalStatus.Pending, await db.BookingChangeProposals.Select(x => x.Status).SingleAsync());
    }

    [Theory]
    [InlineData("catalog")]
    [InlineData("customer")]
    [InlineData("booking")]
    [InlineData("choices")]
    [InlineData("cancelled")]
    [InlineData("completed")]
    public async Task ChangedFactsOrChoicesRejectThePreviewWithoutAnyPartialWrites(string changed)
    {
        await using var api = Api();
        var (owner, _) = await Account(api);
        using var account = owner;
        var series = await Series(owner);
        var choices = Choices(series);
        var endpoint = Path(series.Bookings[0].Id);
        var preview = await Preview(owner, endpoint, choices);
        await using (var setup = Fixture.CreateContext())
        {
            switch (changed)
            {
                case "catalog": await setup.ContextServices.ExecuteUpdateAsync(x => x.SetProperty(s => s.Price, 99m)); break;
                case "customer": await setup.ContextCustomers.ExecuteUpdateAsync(x => x.SetProperty(s => s.Email, "alterado@example.test")); break;
                case "booking":
                    await setup.ContextBookings.Where(x => x.Id == series.Bookings[1].Id)
                        .ExecuteUpdateAsync(x => x.SetProperty(s => s.Price, 75m)); break;
                case "choices": choices[0] = choices[0] with { StartTime = new(13, 0) }; break;
                case "cancelled": (await owner.PutAsync($"{Base}/{series.Bookings[1].Id}/cancelar", null)).EnsureSuccessStatusCode(); break;
                case "completed":
                    await setup.ContextBookings.Where(x => x.Id == series.Bookings[1].Id)
                        .ExecuteUpdateAsync(x => x.SetProperty(s => s.Status, ContextBookingStatus.Concluido)); break;
            }
        }
        Assert.Equal(HttpStatusCode.Conflict, (await Confirm(owner, endpoint, choices, preview)).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.False(await db.BookingChangeProposals.AnyAsync());
        Assert.False(await db.AuditEvents.AnyAsync(x => x.Action == "PropostaAtendimento.Criada"));
        Assert.False(await db.NotificationJobs.AnyAsync(x => x.ProposalId != null));
    }

    [Fact]
    public async Task FingerprintSurvivesClockAdvancementButStartedAlternativeCannotBeConfirmed()
    {
        var clock = new AdjustableClock();
        await using var api = Api(clock: clock);
        var (owner, _) = await Account(api);
        using var account = owner;
        var series = await Series(owner);
        var (secondOwner, _) = await Account(api);
        using var secondAccount = secondOwner;
        var remaining = await Series(secondOwner, 1);
        var choices = Choices(series);
        var endpoint = Path(series.Bookings[0].Id);
        var first = await Preview(owner, endpoint, choices);
        clock.Now = DateTimeOffset.UtcNow.AddMinutes(5);
        var second = await Preview(owner, endpoint, choices);
        Assert.Equal(first.Fingerprint, second.Fingerprint);
        Assert.NotEqual(first.Occurrences[0].ExpiresAtUtc, second.Occurrences[0].ExpiresAtUtc);
        Assert.Equal(HttpStatusCode.Created, (await Confirm(owner, endpoint, choices, first)).StatusCode);
        choices = Choices(remaining);
        endpoint = Path(remaining.Bookings[0].Id);
        first = await Preview(secondOwner, endpoint, choices);
        clock.Now = new(remaining.Bookings[0].Date.ToDateTime(new(12, 0), DateTimeKind.Utc));
        Assert.Equal(HttpStatusCode.Conflict, (await Confirm(secondOwner, endpoint, choices, first)).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.Equal(3, await db.BookingChangeProposals.CountAsync());
    }

    [Fact]
    public async Task AnotherOwnerCannotReadOrSubmitTheSeries()
    {
        await using var api = Api();
        var (owner, _) = await Account(api);
        var (other, _) = await Account(api);
        using var account = owner;
        using var outsider = other;
        var series = await Series(owner);
        var endpoint = Path(series.Bookings[0].Id);
        var choices = Choices(series);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(endpoint + "/ocorrencias")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync(endpoint + "/previa",
            new SeriesProposalInput(choices), Json)).StatusCode);
        var preview = await Preview(owner, endpoint, choices);
        Assert.Equal(HttpStatusCode.NotFound, (await Confirm(other, endpoint, choices, preview)).StatusCode);
    }

    [Fact]
    public async Task CompetingBatchesHaveOneWinnerAndNoDuplicateNotices()
    {
        await using var api = Api();
        var (owner, _) = await Account(api);
        using var account = owner;
        var series = await Series(owner);
        var choices = Choices(series);
        var endpoint = Path(series.Bookings[0].Id);
        var preview = await Preview(owner, endpoint, choices);
        var results = await Task.WhenAll(Confirm(owner, endpoint, choices, preview),
            Confirm(owner, endpoint, choices, preview));
        Assert.Equal(1, results.Count(x => x.StatusCode == HttpStatusCode.Created));
        Assert.Equal(1, results.Count(x => x.StatusCode == HttpStatusCode.Conflict));
        await using var db = Fixture.CreateContext();
        Assert.Equal(3, await db.BookingChangeProposals.CountAsync());
        Assert.Equal(3, await db.NotificationJobs.CountAsync(x => x.ProposalId != null));
        Assert.Equal(3, await db.AuditEvents.CountAsync(x => x.Action == "PropostaAtendimento.Criada"));
    }

    [Fact]
    public async Task IndividualProposalWinningBeforeBatchInsertReturnsConflictWithoutPartialWrites()
    {
        var gate = new PauseProposal(1);
        await using var api = Api(gate);
        var (owner, _) = await Account(api);
        using var account = owner;
        var series = await Series(owner);
        var choices = Choices(series);
        var endpoint = Path(series.Bookings[0].Id);
        var preview = await Preview(owner, endpoint, choices);
        var batch = Confirm(owner, endpoint, choices, preview);
        BookingChangeProposalDto winner;
        try
        {
            await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(20));
            winner = (await (await owner.PostAsJsonAsync($"{Base}/{series.Bookings[0].Id}/propostas",
                new { date = choices[0].Date, startTime = "13:00" }))
                .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<BookingChangeProposalDto>())!;
        }
        finally { gate.Release.TrySetResult(); }
        using var response = await batch;
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.Equal(winner.Id, (await db.BookingChangeProposals.SingleAsync()).Id);
        Assert.Equal(1, await db.NotificationJobs.CountAsync(x => x.ProposalId != null));
        Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.Action == "PropostaAtendimento.Criada"));
        Assert.Equal(3, await db.ContextBookings.CountAsync(x => x.Status == ContextBookingStatus.Agendado &&
            x.StartTime == new TimeOnly(10, 0) && x.Price == 55m));
    }

    [Fact]
    public async Task ReservationWinningDuringBatchRollsBackAllProposalsAndNotices()
    {
        var gate = new PauseProposal(2);
        await using var api = Api(gate);
        var (owner, _) = await Account(api);
        using var account = owner;
        var series = await Series(owner);
        var choices = Choices(series);
        var endpoint = Path(series.Bookings[0].Id);
        var preview = await Preview(owner, endpoint, choices);
        await using var setup = Fixture.CreateContext();
        var original = await setup.ContextBookings.SingleAsync(x => x.Id == series.Bookings[1].Id);
        var jobs = await setup.NotificationJobs.CountAsync();
        var batch = Confirm(owner, endpoint, choices, preview);
        try
        {
            await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(20));
            (await owner.PostAsJsonAsync(Base, new
            {
                customerId = original.CustomerId,
                serviceId = original.ServiceId,
                date = choices[1].Date,
                startTime = choices[1].StartTime!.Value.ToString("HH:mm")
            })).EnsureSuccessStatusCode();
        }
        finally { gate.Release.TrySetResult(); }
        Assert.Equal(HttpStatusCode.Conflict, (await batch).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.False(await db.BookingChangeProposals.AnyAsync());
        Assert.False(await db.AuditEvents.AnyAsync(x => x.Action == "PropostaAtendimento.Criada"));
        Assert.False(await db.NotificationJobs.AnyAsync(x => x.ProposalId != null));
        Assert.True(await db.NotificationJobs.CountAsync() > jobs);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancellationDuringBatchPreventsCreatingAProposalForCancelledOccurrence(bool byCustomer)
    {
        var gate = new PauseProposal(2);
        await using var api = Api(gate);
        var (owner, _) = await Account(api);
        using var account = owner;
        var series = await Series(owner);
        var choices = Choices(series);
        var endpoint = Path(series.Bookings[0].Id);
        using var customer = api.CreateClient();
        var link = byCustomer ? (await (await owner.PostAsync($"{Base}/{series.Bookings[1].Id}/link-cliente", null))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<CustomerBookingLinkDto>())! : null;
        var preview = await Preview(owner, endpoint, choices);
        var batch = Confirm(owner, endpoint, choices, preview);
        try
        {
            await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(20));
            var cancelled = byCustomer
                ? await customer.PostAsJsonAsync("/api/v2/cliente/atendimento/cancelar", new { link!.Token })
                : await owner.PutAsync($"{Base}/{series.Bookings[1].Id}/cancelar", null);
            cancelled.EnsureSuccessStatusCode();
        }
        finally { gate.Release.TrySetResult(); }
        Assert.Equal(HttpStatusCode.Conflict, (await batch).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.False(await db.BookingChangeProposals.AnyAsync());
        Assert.False(await db.NotificationJobs.AnyAsync(x => x.ProposalId != null));
        Assert.Equal(ContextBookingStatus.Cancelado, await db.ContextBookings
            .Where(x => x.Id == series.Bookings[1].Id).Select(x => x.Status).SingleAsync());
    }

    [Fact]
    public async Task CompanyRequiresAccessToEveryOccurrenceAndRechecksDelegatedPermission()
    {
        await using var api = Api();
        var (owner, ownerId) = await Account(api);
        var (professional, professionalId) = await Account(api);
        var (peer, peerId) = await Account(api);
        var (outsider, _) = await Account(api);
        using var ownerClient = owner;
        using var professionalClient = professional;
        using var peerClient = peer;
        using var outsiderClient = outsider;
        var seeded = await CompanySeries(ownerId, professionalId, peerId);
        var company = seeded.Company;
        var rows = seeded.Rows;
        await using var setup = Fixture.CreateContext();
        var endpoint = $"/api/v2/empresas/{company.Id}/agendamentos/{rows[0].Id}/serie/propostas";
        var choices = rows.Select(x => new SeriesProposalChoice(x.Id, "propose", x.Date, new(12, 0))).ToArray();
        var refused = await professional.GetAsync(endpoint + "/ocorrencias");
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.DoesNotContain(rows[0].Customer.Name, await refused.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync(endpoint + "/ocorrencias")).StatusCode);
        setup.PermissoesVinculo.Add(new PermissaoVinculo
        {
            VinculoId = seeded.MembershipId,
            Funcao = FuncoesEmpresa.AgendaGerir,
            ConcedidaPorId = ownerId,
            ConcedidaEm = DateTime.UtcNow
        });
        await setup.SaveChangesAsync();
        var preview = await Preview(professional, endpoint, choices);
        Assert.True(preview.CanCreate);
        await setup.PermissoesVinculo.ExecuteDeleteAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await Confirm(professional, endpoint, choices, preview)).StatusCode);
        Assert.False(await setup.BookingChangeProposals.AnyAsync());
        preview = await Preview(owner, endpoint, choices);
        Assert.True(preview.CanCreate);
        Assert.Equal(HttpStatusCode.Created, (await Confirm(owner, endpoint, choices, preview)).StatusCode);
        Assert.All(await setup.ContextBookings.AsNoTracking().ToListAsync(), x =>
        {
            Assert.Equal(new TimeOnly(10, 0), x.StartTime);
            Assert.Equal(55m, x.Price);
            Assert.Equal("Snapshot empresarial", x.ServiceName);
        });
        Assert.Equal(2, await setup.BookingChangeProposals.CountAsync());
    }

    [Fact]
    public async Task DestinationMonthQuotaIsRevalidatedAndProposalCreationDoesNotConsumeIt()
    {
        await using var api = Api();
        var (owner, _) = await Account(api);
        using var account = owner;
        using var customer = api.CreateClient();
        var series = await Series(owner);
        await using var setup = Fixture.CreateContext();
        var original = await setup.ContextBookings.SingleAsync(x => x.Id == series.Bookings[0].Id);
        var targetMonth = original.Date.AddMonths(2);
        var date = new DateOnly(targetMonth.Year, targetMonth.Month, 1);
        var occupants = Enumerable.Range(0, 30).Select(index =>
        {
            var start = new TimeOnly(index / 2, index % 2 * 30);
            var end = start.AddMinutes(30);
            return new ContextBooking
            {
                PersonalOwnerId = original.PersonalOwnerId,
                ProfessionalId = original.ProfessionalId,
                CustomerId = original.CustomerId,
                ServiceId = original.ServiceId,
                ServiceName = original.ServiceName,
                DurationMinutes = 30,
                Price = 55,
                Date = date,
                StartTime = start,
                EndTime = end,
                StartsAtUtc = date.ToDateTime(start, DateTimeKind.Utc),
                EndsAtUtc = date.ToDateTime(end, DateTimeKind.Utc),
                CreatedAtUtc = DateTime.UtcNow
            };
        }).ToArray();
        setup.ContextBookings.AddRange(occupants);
        await setup.SaveChangesAsync();
        var choices = series.Bookings.Select(x => new SeriesProposalChoice(x.Id, "keep")).ToArray();
        choices[0] = new(original.Id, "propose", date, new(16, 0));
        var endpoint = Path(original.Id);
        var preview = await Preview(owner, endpoint, choices);
        Assert.False(preview.CanCreate);
        Assert.Equal("LIMITE_AGENDAMENTOS", preview.Occurrences[0].ProblemCode);
        occupants[0].Status = ContextBookingStatus.Cancelado;
        await setup.SaveChangesAsync();
        preview = await Preview(owner, endpoint, choices);
        Assert.True(preview.CanCreate);
        Assert.Equal(HttpStatusCode.Created, (await Confirm(owner, endpoint, choices, preview)).StatusCode);
        Assert.Equal(29, await setup.ContextBookings.CountAsync(x => x.Date == date && x.Status != ContextBookingStatus.Cancelado));
        var link = (await (await owner.PostAsync($"{Base}/{original.Id}/link-cliente", null))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        (await customer.PostAsJsonAsync("/api/v2/cliente/atendimento/proposta/aceitar", new { link.Token }))
            .EnsureSuccessStatusCode();
        Assert.Equal(30, await setup.ContextBookings.CountAsync(x => x.Date == date && x.Status != ContextBookingStatus.Cancelado));
    }

    [Fact]
    public async Task ClockCrossingAnEarlierProposalWhileWritingTheLastRollsBackTheBatch()
    {
        var gate = new PauseProposal(3);
        var clock = new AdjustableClock();
        await using var api = Api(gate, clock);
        var (owner, _) = await Account(api);
        using var account = owner;
        var series = await Series(owner);
        var choices = Choices(series);
        var endpoint = Path(series.Bookings[0].Id);
        var preview = await Preview(owner, endpoint, choices);
        var batch = Confirm(owner, endpoint, choices, preview);
        try
        {
            await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(20));
            clock.Now = new(series.Bookings[0].Date.ToDateTime(new(12, 0), DateTimeKind.Utc));
        }
        finally { gate.Release.TrySetResult(); }
        Assert.Equal(HttpStatusCode.Conflict, (await batch).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.False(await db.BookingChangeProposals.AnyAsync());
        Assert.False(await db.AuditEvents.AnyAsync(x => x.Action == "PropostaAtendimento.Criada"));
        Assert.False(await db.NotificationJobs.AnyAsync(x => x.ProposalId != null));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompanyCancellationDuringBatchRollsBackAllProposals(bool byCustomer)
    {
        var gate = new PauseProposal(2);
        await using var api = Api(gate);
        var (owner, ownerId) = await Account(api);
        var (professional, professionalId) = await Account(api);
        var (peer, peerId) = await Account(api);
        using var ownerClient = owner;
        using var professionalClient = professional;
        using var peerClient = peer;
        using var customer = api.CreateClient();
        var seeded = await CompanySeries(ownerId, professionalId, peerId);
        var basePath = $"/api/v2/empresas/{seeded.Company.Id}/agendamentos";
        var endpoint = $"{basePath}/{seeded.Rows[0].Id}/serie/propostas";
        var choices = seeded.Rows.Select(x => new SeriesProposalChoice(x.Id, "propose", x.Date, new(12, 0))).ToArray();
        var link = byCustomer ? (await (await owner.PostAsync($"{basePath}/{seeded.Rows[1].Id}/link-cliente", null))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<CustomerBookingLinkDto>())! : null;
        var preview = await Preview(owner, endpoint, choices);
        var batch = Confirm(owner, endpoint, choices, preview);
        try
        {
            await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(20));
            var cancelled = byCustomer
                ? await customer.PostAsJsonAsync("/api/v2/cliente/atendimento/cancelar", new { link!.Token })
                : await owner.PutAsync($"{basePath}/{seeded.Rows[1].Id}/cancelar", null);
            cancelled.EnsureSuccessStatusCode();
        }
        finally { gate.Release.TrySetResult(); }
        Assert.Equal(HttpStatusCode.Conflict, (await batch).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.False(await db.BookingChangeProposals.AnyAsync());
        Assert.False(await db.NotificationJobs.AnyAsync(x => x.ProposalId != null));
        Assert.Equal(ContextBookingStatus.Cancelado, await db.ContextBookings
            .Where(x => x.Id == seeded.Rows[1].Id).Select(x => x.Status).SingleAsync());
    }

    private async Task<(Empresa Company, ContextBooking[] Rows, Guid MembershipId)> CompanySeries(
        Guid ownerId, Guid professionalId, Guid peerId)
    {
        await using var setup = Fixture.CreateContext();
        var company = new Empresa { Nome = "Empresa série propostas", ProprietarioId = ownerId, PilotoAtivo = true };
        var customer = new ContextCustomer
        {
            Company = company,
            RegisteredById = ownerId,
            Name = "Cliente empresarial restrito",
            Email = "empresa-serie@example.test",
            Mobile = "11977777777"
        };
        var service = new ContextService { Company = company, Name = "Catálogo central", DurationMinutes = 30, Price = 55 };
        var seriesId = Guid.NewGuid();
        var rows = new List<ContextBooking>();
        var memberships = new List<VinculoEmpresa>();
        foreach (var (professionalUser, index) in new[] { (professionalId, 0), (peerId, 1) })
        {
            var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30 + index * 7);
            var space = new EspacoEmpresa { Empresa = company, Nome = $"Cadeira {index}" };
            var invite = new CompanyInvitation
            {
                Company = company,
                InviteeId = professionalUser,
                Role = PapelVinculo.Profissional,
                Status = InvitationStatus.Accepted,
                CreatedAtUtc = DateTime.UtcNow.AddHours(-1),
                ExpiresAtUtc = DateTime.UtcNow.AddDays(7)
            };
            var membership = new VinculoEmpresa
            {
                Empresa = company,
                UsuarioId = professionalUser,
                Papel = PapelVinculo.Profissional,
                Estado = EstadoVinculo.Ativo,
                AcceptedInvitationId = invite.Id
            };
            setup.VinculosEmpresa.Add(membership);
            memberships.Add(membership);
            setup.ContractedPeriods.Add(new ContractedPeriod
            {
                Invitation = invite,
                Space = space,
                DayOfWeek = (int)date.DayOfWeek,
                StartsAt = new(8, 0),
                EndsAt = new(16, 0)
            });
            rows.Add(new ContextBooking
            {
                Company = company,
                Space = space,
                ProfessionalId = professionalUser,
                Customer = customer,
                Service = service,
                ServiceName = "Snapshot empresarial",
                DurationMinutes = 30,
                Price = 55,
                Date = date,
                StartTime = new(10, 0),
                EndTime = new(10, 30),
                StartsAtUtc = date.ToDateTime(new(10, 0), DateTimeKind.Utc),
                EndsAtUtc = date.ToDateTime(new(10, 30), DateTimeKind.Utc),
                CreatedAtUtc = DateTime.UtcNow,
                SeriesId = seriesId,
                SeriesIndex = index + 1
            });
        }
        setup.ContextBookings.AddRange(rows);
        await setup.SaveChangesAsync();
        return (company, rows.ToArray(), memberships[0].Id);
    }

    private sealed class AdjustableClock : TimeProvider
    {
        public DateTimeOffset? Now { get; set; }
        public override DateTimeOffset GetUtcNow() => Now ?? DateTimeOffset.UtcNow;
    }

    private sealed class PauseProposal(int atWrite) : SaveChangesInterceptor
    {
        private int _writes;
        public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<BookingChangeProposal>().Any(x =>
                x.State == EntityState.Added) && Interlocked.Increment(ref _writes) == atWrite)
            {
                Reached.TrySetResult();
                await Release.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            }
            return result;
        }
    }

    private sealed class ObserveWrites : DbCommandInterceptor
    {
        public bool Enabled { get; set; }
        public int Reads { get; private set; }
        public int Writes { get; private set; }
        private void Observe(DbCommand command)
        {
            if (!Enabled) return;
            if (Regex.IsMatch(command.CommandText, @"\b(INSERT|UPDATE|DELETE)\b", RegexOptions.IgnoreCase)) Writes++;
            else Reads++;
        }
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Observe(command);
            return ValueTask.FromResult(result);
        }
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Observe(command);
            return ValueTask.FromResult(result);
        }
    }
}

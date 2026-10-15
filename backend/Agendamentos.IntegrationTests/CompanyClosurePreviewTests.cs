using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Configuration;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Agendamentos.IntegrationTests;

public sealed class CompanyClosurePreviewTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private TestApi Api(SqlObserver? observer = null, string zone = "Etc/UTC") => new(Fixture.ConnectionString, services =>
    {
        services.PostConfigure<AgendaOptions>(options => options.TimeZoneId = zone);
        if (observer is null) return;
        services.RemoveAll<IDbContextFactory<AppDbContext>>();
        services.AddSingleton<IDbContextFactory<AppDbContext>>(new PooledDbContextFactory<AppDbContext>(
            new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Fixture.ConnectionString).AddInterceptors(observer).Options));
    });
    private static async Task<(HttpClient Client, Guid Id)> Account(TestApi api)
    {
        var (user, email, password) = await api.AccountAsync();
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        return (client, user.Id);
    }
    private static string Route(Guid company, DateOnly? date = null) =>
        $"/api/v2/empresas/{company}/fechamentos/previa" + (date is DateOnly day ? $"?date={day:yyyy-MM-dd}" : "");
    private async Task<(Empresa Company, ContextBooking[] Bookings)> Seed(Guid owner, DateOnly date, int count = 2)
    {
        await using var db = Fixture.CreateContext();
        var company = new Empresa { Nome = "Empresa sintética", ProprietarioId = owner };
        var space = new EspacoEmpresa { Empresa = company, Nome = "Cadeira histórica", Ativo = false };
        var customer = new ContextCustomer
        {
            Company = company,
            RegisteredById = owner,
            Name = "Cliente da data",
            Email = "contato-nao-exportado@example.test",
            Mobile = "11999991111",
            Active = false
        };
        var service = new ContextService
        {
            Company = company,
            Name = "Catálogo atual diferente",
            DurationMinutes = 45,
            Price = 999,
            Active = false
        };
        var seriesId = Guid.NewGuid();
        var rows = Enumerable.Range(0, count).Select(index =>
        {
            var start = new TimeOnly(8, 0).AddMinutes(index * 5);
            var end = start.AddMinutes(1);
            return new ContextBooking
            {
                Company = company,
                Space = space,
                ProfessionalId = owner,
                Customer = customer,
                Service = service,
                ServiceName = "Snapshot combinado",
                DurationMinutes = 1,
                Price = 55,
                Date = date,
                StartTime = start,
                EndTime = end,
                StartsAtUtc = date.ToDateTime(start, DateTimeKind.Utc),
                EndsAtUtc = date.ToDateTime(end, DateTimeKind.Utc),
                CreatedAtUtc = date.AddDays(-1).ToDateTime(new(8, 0), DateTimeKind.Utc),
                SeriesId = seriesId,
                SeriesIndex = index + 1
            };
        }).ToArray();
        db.ContextBookings.AddRange(rows);
        await db.SaveChangesAsync();
        return (company, rows);
    }
    private async Task<BookingChangeProposal> Proposal(ContextBooking booking, DateOnly destination,
        int hour, BookingProposalStatus status = BookingProposalStatus.Pending, bool expired = false)
    {
        await using var db = Fixture.CreateContext();
        var now = DateTime.UtcNow;
        var proposal = new BookingChangeProposal
        {
            BookingId = booking.Id,
            CompanyId = booking.CompanyId,
            CustomerId = booking.CustomerId,
            ProfessionalId = booking.ProfessionalId,
            SpaceId = booking.SpaceId,
            OriginalProfessionalId = booking.ProfessionalId,
            OriginalSpaceId = booking.SpaceId,
            OriginalDate = booking.Date,
            OriginalStartTime = booking.StartTime,
            OriginalEndTime = booking.EndTime,
            OriginalStartsAtUtc = booking.StartsAtUtc,
            OriginalEndsAtUtc = booking.EndsAtUtc,
            Date = destination,
            StartTime = new(hour, 0),
            EndTime = new(hour, 1),
            StartsAtUtc = destination.ToDateTime(new(hour, 0), DateTimeKind.Utc),
            EndsAtUtc = destination.ToDateTime(new(hour, 1), DateTimeKind.Utc),
            CreatedAtUtc = now.AddDays(-2),
            ExpiresAtUtc = expired ? now.AddDays(-1) : now.AddDays(1),
            Status = status,
            DecidedAtUtc = status == BookingProposalStatus.Pending ? null : now
        };
        db.BookingChangeProposals.Add(proposal);
        await db.SaveChangesAsync();
        return proposal;
    }

    [Fact]
    public async Task OwnerOnlyEvenWithAgendaPermissionAndNoSubscription()
    {
        await using var api = Api();
        var (owner, ownerId) = await Account(api); using var ownerClient = owner;
        var (member, memberId) = await Account(api); using var memberClient = member;
        var (outsider, outsiderId) = await Account(api); using var otherClient = outsider;
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(5);
        var (company, rows) = await Seed(ownerId, date);
        var (foreignCompany, _) = await Seed(outsiderId, date);
        await using (var setup = Fixture.CreateContext())
        {
            var membership = new VinculoEmpresa
            {
                EmpresaId = company.Id,
                UsuarioId = memberId,
                Papel = PapelVinculo.Atendente,
                Estado = EstadoVinculo.Ativo
            };
            setup.VinculosEmpresa.Add(membership);
            setup.PermissoesVinculo.Add(new PermissaoVinculo
            {
                Vinculo = membership,
                Funcao = FuncoesEmpresa.AgendaGerir,
                ConcedidaPorId = ownerId,
                ConcedidaEm = DateTime.UtcNow
            });
            await setup.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync(Route(company.Id, date))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync(Route(company.Id, date))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(Route(foreignCompany.Id, date))).StatusCode);
        var response = (await owner.GetAsync(Route(company.Id, date))).EnsureSuccessStatusCode();
        Assert.Contains("no-store", response.Headers.CacheControl!.ToString());
        var preview = (await response.Content.ReadFromJsonAsync<CompanyClosurePreview>())!;
        Assert.Equal(rows.Select(x => x.Id), preview.Bookings.Select(x => x.Id));
        Assert.False(company.OperacaoHabilitada);
    }

    [Fact]
    public async Task PastScheduledIsReportedButTerminalAndOtherDatesStayOutside()
    {
        await using var api = Api();
        var (owner, ownerId) = await Account(api); using var ownerClient = owner;
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-7);
        var (company, rows) = await Seed(ownerId, day, 5);
        await using (var setup = Fixture.CreateContext())
        {
            (await setup.ContextBookings.SingleAsync(x => x.Id == rows[1].Id)).Status = ContextBookingStatus.Concluido;
            (await setup.ContextBookings.SingleAsync(x => x.Id == rows[2].Id)).Status = ContextBookingStatus.Cancelado;
            (await setup.ContextBookings.SingleAsync(x => x.Id == rows[3].Id)).Status = ContextBookingStatus.NaoCompareceu;
            var other = await setup.ContextBookings.SingleAsync(x => x.Id == rows[4].Id);
            other.Date = day.AddDays(1);
            other.StartsAtUtc = other.Date.ToDateTime(other.StartTime, DateTimeKind.Utc);
            other.EndsAtUtc = other.Date.ToDateTime(other.EndTime, DateTimeKind.Utc);
            await setup.SaveChangesAsync();
        }
        var preview = (await owner.GetFromJsonAsync<CompanyClosurePreview>(Route(company.Id, day)))!;
        var booking = Assert.Single(preview.Bookings);
        Assert.Equal(rows[0].Id, booking.Id); Assert.True(booking.HasStarted);
        Assert.Equal(55, booking.Price); Assert.Equal(1, booking.DurationMinutes);
        Assert.Equal("Snapshot combinado", booking.ServiceName);
        Assert.Equal(rows[0].SeriesId, booking.SeriesId); Assert.Equal(1, booking.SeriesIndex);
        await using var db = Fixture.CreateContext();
        Assert.Equal(ContextBookingStatus.Agendado, (await db.ContextBookings.SingleAsync(x => x.Id == rows[0].Id)).Status);
    }

    [Fact]
    public async Task SeparatesOutgoingAndIncomingProposalsWithoutChangingExternalOriginal()
    {
        await using var api = Api();
        var (owner, ownerId) = await Account(api); using var ownerClient = owner;
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(5);
        var (company, rows) = await Seed(ownerId, day, 6);
        await using (var setup = Fixture.CreateContext())
        {
            foreach (var row in await setup.ContextBookings.Where(x => x.Id != rows[0].Id).ToListAsync())
            {
                row.Date = day.AddDays(1);
                row.StartsAtUtc = row.Date.ToDateTime(row.StartTime, DateTimeKind.Utc);
                row.EndsAtUtc = row.Date.ToDateTime(row.EndTime, DateTimeKind.Utc);
                var copy = rows.Single(x => x.Id == row.Id);
                copy.Date = row.Date; copy.StartsAtUtc = row.StartsAtUtc; copy.EndsAtUtc = row.EndsAtUtc;
            }
            await setup.SaveChangesAsync();
        }
        var outgoing = await Proposal(rows[0], day.AddDays(2), 12);
        var incoming = await Proposal(rows[1], day, 13);
        await Proposal(rows[2], day, 14, expired: true);
        await Proposal(rows[3], day, 15, BookingProposalStatus.Rejected);
        await Proposal(rows[4], day, 16);
        await using (var setup = Fixture.CreateContext())
        {
            (await setup.ContextBookings.SingleAsync(x => x.Id == rows[4].Id)).Status = ContextBookingStatus.Cancelado;
            await setup.SaveChangesAsync();
        }
        var preview = (await owner.GetFromJsonAsync<CompanyClosurePreview>(Route(company.Id, day)))!;
        Assert.Single(preview.Bookings);
        Assert.Equal(outgoing.Id, Assert.Single(preview.BookingProposals).Id);
        var entering = Assert.Single(preview.IncomingProposals);
        Assert.Equal(incoming.Id, entering.Id);
        Assert.Equal(day.AddDays(1), entering.OriginalDate); Assert.Equal(day, entering.ProposedDate);
        await using var db = Fixture.CreateContext();
        Assert.Equal(day.AddDays(1), (await db.ContextBookings.SingleAsync(x => x.Id == rows[1].Id)).Date);
        Assert.Equal(BookingProposalStatus.Pending, (await db.BookingChangeProposals.SingleAsync(x => x.Id == incoming.Id)).Status);
    }

    [Fact]
    public async Task MissingInvalidDateAndAnonymousAreRejectedAndEmptyDateIsValid()
    {
        await using var api = Api();
        var (owner, ownerId) = await Account(api); using var ownerClient = owner;
        using var anonymous = api.CreateClient();
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(5);
        var (company, _) = await Seed(ownerId, day);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync(Route(company.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync(Route(company.Id) + "?date=not-a-date")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Route(company.Id, day))).StatusCode);
        var empty = (await owner.GetFromJsonAsync<CompanyClosurePreview>(Route(company.Id, day.AddDays(7))))!;
        Assert.Empty(empty.Bookings); Assert.Empty(empty.BookingProposals); Assert.Empty(empty.IncomingProposals);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await owner.PostAsJsonAsync(Route(company.Id, day), new { reason = "consulta" })).StatusCode);
    }

    [Fact]
    public async Task WholeDateIncludesMoreThanOneHundredBookings()
    {
        await using var api = Api();
        var (owner, ownerId) = await Account(api); using var ownerClient = owner;
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(5);
        var (company, rows) = await Seed(ownerId, day, 105);
        var preview = (await owner.GetFromJsonAsync<CompanyClosurePreview>(Route(company.Id, day)))!;
        Assert.Equal(105, preview.Bookings.Count);
        Assert.Equal(rows.Select(x => x.Id), preview.Bookings.Select(x => x.Id));
    }

    [Fact]
    public async Task BusinessDateUsesConfiguredZoneRatherThanUtcDay()
    {
        await using var api = Api(zone: "America/Fortaleza");
        var (owner, ownerId) = await Account(api); using var ownerClient = owner;
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(5);
        var (company, rows) = await Seed(ownerId, day, 1);
        await using (var setup = Fixture.CreateContext())
        {
            var row = await setup.ContextBookings.SingleAsync();
            row.StartTime = new(23, 30); row.EndTime = new(23, 31);
            row.StartsAtUtc = day.AddDays(1).ToDateTime(new(2, 30), DateTimeKind.Utc);
            row.EndsAtUtc = row.StartsAtUtc.AddMinutes(1);
            await setup.SaveChangesAsync();
        }
        var preview = (await owner.GetFromJsonAsync<CompanyClosurePreview>(Route(company.Id, day)))!;
        Assert.Equal("America/Fortaleza", preview.TimeZoneId);
        Assert.Equal(rows[0].Id, Assert.Single(preview.Bookings).Id);
        Assert.False(preview.Bookings[0].HasStarted);
        Assert.Empty((await owner.GetFromJsonAsync<CompanyClosurePreview>(Route(company.Id, day.AddDays(1))))!.Bookings);
    }

    [Fact]
    public async Task SqlIsReadOnlyAndResponseDoesNotExportContactsOrTokens()
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        var (owner, ownerId) = await Account(api); using var ownerClient = owner;
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(5);
        var (company, rows) = await Seed(ownerId, day);
        await Proposal(rows[0], day.AddDays(1), 12);
        await using (var setup = Fixture.CreateContext())
        {
            (await setup.ContextBookings.SingleAsync(x => x.Id == rows[0].Id)).CustomerLinkHash = new string('A', 64);
            await setup.SaveChangesAsync();
        }
        observer.Enabled = true;
        var response = (await owner.GetAsync(Route(company.Id, day))).EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("contato-nao-exportado@example.test", body);
        Assert.DoesNotContain("11999991111", body);
        Assert.DoesNotContain(new string('A', 64), body);
        Assert.DoesNotContain("customerLink", body, StringComparison.OrdinalIgnoreCase);
        Assert.NotEmpty(observer.Commands);
        Assert.All(observer.Commands, sql => Assert.StartsWith("SELECT", sql.TrimStart(), StringComparison.OrdinalIgnoreCase));
        await using var db = Fixture.CreateContext();
        Assert.Equal(2, await db.ContextBookings.CountAsync());
        Assert.Equal(1, await db.BookingChangeProposals.CountAsync());
        Assert.False(await db.AuditEvents.AnyAsync(x => x.EmpresaId == company.Id));
        Assert.False(await db.NotificationJobs.AnyAsync());
        Assert.False(await db.LocalInboxEntries.AnyAsync());
        Assert.All(await db.ContextBookings.ToListAsync(), x => Assert.Equal(ContextBookingStatus.Agendado, x.Status));
    }

    [Fact]
    public async Task SnapshotRemainsCoherentDuringConcurrentChanges()
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        var (owner, ownerId) = await Account(api); using var ownerClient = owner;
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(5);
        var (company, rows) = await Seed(ownerId, day);
        var proposal = await Proposal(rows[0], day.AddDays(1), 12);
        observer.DuringBookings = async () =>
        {
            await using var concurrent = Fixture.CreateContext();
            (await concurrent.ContextBookings.SingleAsync(x => x.Id == rows[0].Id)).Price = 99;
            (await concurrent.BookingChangeProposals.SingleAsync(x => x.Id == proposal.Id)).Status = BookingProposalStatus.Invalidated;
            await concurrent.SaveChangesAsync();
        };
        observer.Enabled = true;
        var preview = (await owner.GetFromJsonAsync<CompanyClosurePreview>(Route(company.Id, day)))!;
        Assert.True(observer.Invoked);
        Assert.Equal(55, preview.Bookings[0].Price);
        Assert.Equal(proposal.Id, Assert.Single(preview.BookingProposals).Id);
        await using var db = Fixture.CreateContext();
        Assert.Equal(99, (await db.ContextBookings.SingleAsync(x => x.Id == rows[0].Id)).Price);
        Assert.Equal(BookingProposalStatus.Invalidated, (await db.BookingChangeProposals.SingleAsync()).Status);
    }

    [Theory]
    [InlineData("customer")]
    [InlineData("service")]
    [InlineData("space")]
    [InlineData("professional")]
    public async Task ContaminatedBookingReferenceRefusesPreviewWithoutForeignData(string field)
    {
        await using var api = Api();
        var (owner, ownerId) = await Account(api); using var ownerClient = owner;
        var (other, otherId) = await Account(api); using var otherClient = other;
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(5);
        var (company, rows) = await Seed(ownerId, day, 1);
        var (_, foreign) = await Seed(otherId, day.AddDays(1), 1);
        await using (var setup = Fixture.CreateContext())
        {
            if (field == "customer")
            {
                await using var transaction = await setup.Database.BeginTransactionAsync();
                await CustomerIdentityTestGuards.SetBookingGuardsAsync(setup, false);
                (await setup.ContextBookings.SingleAsync(x => x.Id == rows[0].Id)).CustomerId = foreign[0].CustomerId;
                await setup.SaveChangesAsync();
                await CustomerIdentityTestGuards.SetBookingGuardsAsync(setup, true);
                await transaction.CommitAsync();
            }
            else
            {
                var row = await setup.ContextBookings.SingleAsync(x => x.Id == rows[0].Id);
                if (field == "service") row.ServiceId = foreign[0].ServiceId;
                if (field == "space") row.SpaceId = foreign[0].SpaceId;
                if (field == "professional") row.ProfessionalId = foreign[0].ProfessionalId;
                await setup.SaveChangesAsync();
            }
        }
        var response = await owner.GetAsync(Route(company.Id, day));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.DoesNotContain(foreign[0].Id.ToString(), await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("booking")]
    [InlineData("company")]
    [InlineData("customer")]
    [InlineData("space")]
    [InlineData("professional")]
    public async Task ContaminatedIncomingProposalRefusesPreview(string field)
    {
        await using var api = Api();
        var (owner, ownerId) = await Account(api); using var ownerClient = owner;
        var (other, otherId) = await Account(api); using var otherClient = other;
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(5);
        var (company, rows) = await Seed(ownerId, day.AddDays(1), 1);
        var (foreignCompany, foreign) = await Seed(otherId, day.AddDays(1), 1);
        var proposal = await Proposal(rows[0], day, 12);
        await using (var setup = Fixture.CreateContext())
        {
            if (field is "company" or "customer")
            {
                await using var transaction = await setup.Database.BeginTransactionAsync();
                await CustomerIdentityTestGuards.SetProposalGuardsAsync(setup, false);
                var row = await setup.BookingChangeProposals.SingleAsync();
                if (field == "company") row.CompanyId = foreignCompany.Id;
                else row.CustomerId = foreign[0].CustomerId;
                await setup.SaveChangesAsync();
                await CustomerIdentityTestGuards.SetProposalGuardsAsync(setup, true);
                await transaction.CommitAsync();
            }
            else
            {
                var row = await setup.BookingChangeProposals.SingleAsync();
                if (field == "booking") row.BookingId = foreign[0].Id;
                if (field == "space") row.SpaceId = foreign[0].SpaceId;
                if (field == "professional") row.ProfessionalId = foreign[0].ProfessionalId;
                await setup.SaveChangesAsync();
            }
        }
        var response = await owner.GetAsync(Route(company.Id, day));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.DoesNotContain(proposal.Id.ToString(), await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ContaminatedOutgoingCompanyRefusesPreviewInsteadOfHidingProposal()
    {
        await using var api = Api();
        var (owner, ownerId) = await Account(api); using var ownerClient = owner;
        var (other, otherId) = await Account(api); using var otherClient = other;
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(5);
        var (company, rows) = await Seed(ownerId, day, 1);
        var (foreign, _) = await Seed(otherId, day, 1);
        var proposal = await Proposal(rows[0], day.AddDays(1), 12);
        await using (var setup = Fixture.CreateContext())
        {
            await using var transaction = await setup.Database.BeginTransactionAsync();
            await CustomerIdentityTestGuards.SetProposalGuardsAsync(setup, false);
            (await setup.BookingChangeProposals.SingleAsync()).CompanyId = foreign.Id;
            await setup.SaveChangesAsync();
            await CustomerIdentityTestGuards.SetProposalGuardsAsync(setup, true);
            await transaction.CommitAsync();
        }
        var response = await owner.GetAsync(Route(company.Id, day));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.DoesNotContain(proposal.Id.ToString(), await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ForeignCompanyProposalsOnSameDateRemainOutsidePreview()
    {
        await using var api = Api();
        var (owner, ownerId) = await Account(api); using var ownerClient = owner;
        var (other, otherId) = await Account(api); using var otherClient = other;
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(5);
        var (company, _) = await Seed(ownerId, day, 1);
        var (_, foreignRows) = await Seed(otherId, day.AddDays(1), 1);
        await Proposal(foreignRows[0], day, 12);
        var preview = (await owner.GetFromJsonAsync<CompanyClosurePreview>(Route(company.Id, day)))!;
        Assert.Single(preview.Bookings);
        Assert.Empty(preview.BookingProposals);
        Assert.Empty(preview.IncomingProposals);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EndedProfessionalRemainsVisibleInBookingsAndEligibleProposals(bool hasStarted)
    {
        await using var api = Api();
        var (owner, ownerId) = await Account(api); using var ownerClient = owner;
        var (professional, professionalId) = await Account(api); using var professionalClient = professional;
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(hasStarted ? -5 : 5);
        var (company, rows) = await Seed(ownerId, day, 1);
        await using (var setup = Fixture.CreateContext())
        {
            setup.VinculosEmpresa.Add(new VinculoEmpresa
            {
                EmpresaId = company.Id,
                UsuarioId = professionalId,
                Papel = PapelVinculo.Profissional,
                Estado = EstadoVinculo.Encerrado
            });
            (await setup.ContextBookings.SingleAsync(x => x.Id == rows[0].Id)).ProfessionalId = professionalId;
            await setup.SaveChangesAsync();
        }
        rows[0].ProfessionalId = professionalId;
        if (!hasStarted) await Proposal(rows[0], day.AddDays(1), 12);
        var preview = (await owner.GetFromJsonAsync<CompanyClosurePreview>(Route(company.Id, day)))!;
        Assert.Equal(professionalId, Assert.Single(preview.Bookings).ProfessionalId);
        if (hasStarted) Assert.Empty(preview.BookingProposals);
        else Assert.Equal(professionalId, Assert.Single(preview.BookingProposals).ProfessionalId);
        Assert.Equal(hasStarted, preview.Bookings[0].HasStarted);
    }

    private sealed class SqlObserver : DbCommandInterceptor
    {
        private int _invoked;
        public bool Enabled { get; set; }
        public bool Invoked => _invoked == 1;
        public List<string> Commands { get; } = [];
        public Func<Task>? DuringBookings { get; set; }
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            if (Enabled) Commands.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
        {
            if (Enabled) Commands.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }
        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command,
            CommandExecutedEventData eventData, DbDataReader result, CancellationToken ct = default)
        {
            if (Enabled && DuringBookings is not null && command.CommandText.Contains("\"AgendamentosContextuais\"") &&
                Interlocked.Exchange(ref _invoked, 1) == 0) await DuringBookings();
            return result;
        }
    }
}

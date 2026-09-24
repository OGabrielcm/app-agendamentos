using System.Net;
using System.Net.Http.Json;
using System.Data.Common;
using System.Text.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class ContextBookingTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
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
        var customer = (await (await client.PostAsJsonAsync("/api/v2/particular/clientes",
            new { name = "Cliente", email = "cliente@example.test", mobile = "11999999999" }))
            .Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var service = (await (await client.PostAsJsonAsync("/api/v2/particular/servicos",
            new { name = "Consulta", durationMinutes = 30, price = 70m }))
            .Content.ReadFromJsonAsync<ContextServiceDto>())!;
        return (customer, service);
    }

    private static object Booking(Guid customer, Guid service, DateOnly date, string startTime) =>
        new { customerId = customer, serviceId = service, date, startTime };

    private static object Series(Guid customer, Guid service, params DateOnly[] dates) =>
        new
        {
            customerId = customer,
            serviceId = service,
            occurrences = dates.Select(date => new { date, startTime = "10:00" }).ToArray()
        };

    [Fact]
    public async Task PersonalSeriesPreviewShowsConflictAndCreationIsAllOrNothing()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (client, actor) = await User(api);
        using (client)
        {
            var (customer, service) = await Catalog(client);
            var first = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10));
            var second = first.AddDays(7);
            var third = first.AddDays(14);
            var path = "/api/v2/particular/agendamentos";
            Assert.Equal(HttpStatusCode.BadRequest,
                (await client.PostAsJsonAsync($"{path}/serie/previa",
                    new
                    {
                        customerId = customer.Id,
                        serviceId = service.Id,
                        occurrences = new object?[] { null }
                    })).StatusCode);
            (await client.PostAsJsonAsync(path, Booking(customer.Id, service.Id, second, "10:00")))
                .EnsureSuccessStatusCode();

            var proposal = Series(customer.Id, service.Id, first, second);
            var preview = (await client.PostAsJsonAsync($"{path}/serie/previa", proposal))
                .EnsureSuccessStatusCode();
            var details = (await preview.Content.ReadFromJsonAsync<PersonalSeriesPreviewDto>())!;
            Assert.False(details.CanCreate);
            Assert.True(details.Occurrences[0].CanCreate);
            Assert.Equal("HORARIO_INDISPONIVEL", details.Occurrences[1].IssueCode);
            Assert.Equal(HttpStatusCode.Conflict,
                (await client.PostAsJsonAsync($"{path}/serie", proposal)).StatusCode);
            await using (var check = Fixture.CreateContext())
                Assert.Equal(1, await check.ContextBookings.CountAsync(x => x.PersonalOwnerId == actor));

            var confirmed = (await (await client.PostAsJsonAsync($"{path}/serie",
                Series(customer.Id, service.Id, first, third))).Content
                .ReadFromJsonAsync<PersonalSeriesCreatedDto>())!;
            Assert.Equal(2, confirmed.Bookings.Count);
            Assert.All(confirmed.Bookings, booking => Assert.Equal(confirmed.SeriesId, booking.SeriesId));
            Assert.Equal(new int?[] { 1, 2 }, confirmed.Bookings.Select(x => x.SeriesIndex));
            Assert.Equal(HttpStatusCode.OK,
                (await client.PutAsync($"{path}/{confirmed.Bookings[0].Id}/cancelar", null)).StatusCode);
            await using var db = Fixture.CreateContext();
            Assert.Equal(2, await db.ContextBookings.CountAsync(x => x.SeriesId == confirmed.SeriesId));
            Assert.Equal(ContextBookingStatus.Agendado,
                (await db.ContextBookings.SingleAsync(x => x.Id == confirmed.Bookings[1].Id)).Status);
            var invalid = await db.ContextBookings.SingleAsync(x => x.Id == confirmed.Bookings[1].Id);
            invalid.SeriesIndex = null;
            var rejected = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Equal(PostgresErrorCodes.CheckViolation,
                Assert.IsType<PostgresException>(rejected.InnerException).SqlState);
        }
    }

    [Fact]
    public async Task PersonalSeriesQuotaAndConcurrentRequestsNeverCreatePartialSeries()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (client, actor) = await User(api);
        using (client)
        {
            var (customer, service) = await Catalog(client);
            var month = new DateOnly(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1).AddMonths(2);
            while (DateTime.DaysInMonth(month.Year, month.Month) < 31) month = month.AddMonths(1);
            var path = "/api/v2/particular/agendamentos";
            var firstBatch = Enumerable.Range(0, 29).Select(month.AddDays).ToArray();
            Assert.Equal(HttpStatusCode.Created,
                (await client.PostAsJsonAsync($"{path}/serie", Series(customer.Id, service.Id,
                    firstBatch))).StatusCode);
            var excess = Series(customer.Id, service.Id, month.AddDays(29), month.AddDays(30));
            var preview = (await (await client.PostAsJsonAsync($"{path}/serie/previa", excess))
                .Content.ReadFromJsonAsync<PersonalSeriesPreviewDto>())!;
            Assert.True(preview.Occurrences[0].CanCreate);
            Assert.Equal("LIMITE_AGENDAMENTOS", preview.Occurrences[1].IssueCode);
            Assert.Equal(HttpStatusCode.Conflict,
                (await client.PostAsJsonAsync($"{path}/serie", excess)).StatusCode);

            var next = month.AddMonths(1);
            var race = Series(customer.Id, service.Id, next.AddDays(2), next.AddDays(9));
            var responses = await Task.WhenAll(
                client.PostAsJsonAsync($"{path}/serie", race),
                client.PostAsJsonAsync($"{path}/serie", race));
            Assert.Single(responses, x => x.StatusCode == HttpStatusCode.Created);
            Assert.Single(responses, x => x.StatusCode == HttpStatusCode.Conflict);
            await using var db = Fixture.CreateContext();
            Assert.Equal(29, await db.ContextBookings.CountAsync(x => x.PersonalOwnerId == actor &&
                x.Date >= month && x.Date < next));
            Assert.Equal(2, await db.ContextBookings.CountAsync(x => x.PersonalOwnerId == actor &&
                x.Date >= next && x.Date < next.AddMonths(1)));
        }
    }

    [Fact]
    public async Task PersonalBookingUsesOnlyOwnCatalogAndKeepsServiceSnapshot()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (first, firstId) = await User(api);
        var (second, _) = await User(api);
        using (first)
        using (second)
        {
            var (customer, service) = await Catalog(first);
            var (otherCustomer, otherService) = await Catalog(second);
            var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
            var url = "/api/v2/particular/agendamentos";
            Assert.Equal(HttpStatusCode.NotFound,
                (await second.PostAsJsonAsync(url, Booking(customer.Id, service.Id, date, "10:00"))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,
                (await first.PostAsJsonAsync(url, Booking(otherCustomer.Id, service.Id, date, "10:00"))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,
                (await first.PostAsJsonAsync(url, Booking(customer.Id, otherService.Id, date, "10:00"))).StatusCode);

            var response = await first.PostAsJsonAsync(url, Booking(customer.Id, service.Id, date, "10:00"));
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var created = (await response.Content.ReadFromJsonAsync<ContextBookingDto>())!;
            Assert.Equal(70m, created.Price);
            Assert.Equal("10:30:00", created.EndTime.ToString("HH:mm:ss"));
            Assert.Equal("Agendado", created.Status);
            var ownPath = $"/api/v2/minha-agenda?from={date:yyyy-MM-dd}&to={date:yyyy-MM-dd}";
            Assert.Equal(created.Id, Assert.Single((await first.GetFromJsonAsync<MyContextCalendarDto>(ownPath))!.Bookings).Id);
            Assert.Empty((await second.GetFromJsonAsync<MyContextCalendarDto>(ownPath))!.Bookings);
            Assert.Equal(HttpStatusCode.NotFound, (await second.GetAsync($"{url}/{created.Id}")).StatusCode);
            Assert.Single((await first.GetFromJsonAsync<ContextBookingDto[]>($"{url}?from={date:yyyy-MM-dd}&to={date:yyyy-MM-dd}"))!);
            Assert.Empty((await second.GetFromJsonAsync<ContextBookingDto[]>($"{url}?from={date:yyyy-MM-dd}&to={date:yyyy-MM-dd}"))!);

            (await first.PutAsJsonAsync($"/api/v2/particular/servicos/{service.Id}",
                new { name = "Consulta nova", durationMinutes = 45, price = 90m, active = true })).EnsureSuccessStatusCode();
            var unchanged = (await first.GetFromJsonAsync<ContextBookingDto>($"{url}/{created.Id}"))!;
            Assert.Equal(70m, unchanged.Price);
            Assert.Equal(30, unchanged.DurationMinutes);
            Assert.Equal("Consulta", unchanged.ServiceName);
            await using var db = Fixture.CreateContext();
            Assert.True(await db.ContextBookings.AnyAsync(x => x.Id == created.Id && x.PersonalOwnerId == firstId && x.CompanyId == null));
        }
    }

    [Fact]
    public async Task DeadlockAtCommitReturnsConflictWithoutPersistingBooking()
    {
        await using var api = new TestApi(Fixture.ConnectionString, services =>
        {
            services.RemoveAll<IDbContextFactory<AppDbContext>>();
            services.AddSingleton<IDbContextFactory<AppDbContext>>(new PooledDbContextFactory<AppDbContext>(
                new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Fixture.ConnectionString)
                    .AddInterceptors(new RejectBookingCommit()).Options));
        });
        var (client, actor) = await User(api);
        using (client)
        {
            var (customer, service) = await Catalog(client);
            var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(4));
            var response = await client.PostAsJsonAsync("/api/v2/particular/agendamentos",
                Booking(customer.Id, service.Id, date, "10:00"));
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("CONCORRENCIA_REPETIR", (await response.Content.ReadFromJsonAsync<JsonElement>())
                .GetProperty("codigo").GetString());
            await using var db = Fixture.CreateContext();
            Assert.False(await db.ContextBookings.AnyAsync(x => x.PersonalOwnerId == actor));
        }
    }

    private sealed class RejectBookingCommit : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction,
            TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context?.ChangeTracker.Entries<ContextBooking>().Any() == true)
                throw new PostgresException("Deadlock controlado", "ERROR", "ERROR", PostgresErrorCodes.DeadlockDetected);
            return base.TransactionCommittingAsync(transaction, eventData, result, cancellationToken);
        }
    }

    [Fact]
    public async Task OverlapIsRejectedEvenWhenTwoRequestsRaceAndCancellationReleasesSlot()
    {
        var diagnostics = new SafeApiErrorDiagnostics();
        await using var api = new TestApi(Fixture.ConnectionString, diagnostics.Register);
        var (client, _) = await User(api);
        using (client)
        {
            var (customer, service) = await Catalog(client);
            var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(4));
            var url = "/api/v2/particular/agendamentos";
            var responses = await Task.WhenAll(
                client.PostAsJsonAsync(url, Booking(customer.Id, service.Id, date, "10:00")),
                client.PostAsJsonAsync(url, Booking(customer.Id, service.Id, date, "10:00")));
            var outcomes = await Task.WhenAll(responses.Select(async response =>
                $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}"));
            var details = string.Join(" | ", outcomes) + " | diagnostics: " + diagnostics.Codes;
            Assert.True(responses.Count(x => x.StatusCode == HttpStatusCode.Created) == 1, details);
            Assert.True(responses.Count(x => x.StatusCode == HttpStatusCode.Conflict) == 1, details);
            var created = (await Assert.Single(responses, x => x.StatusCode == HttpStatusCode.Created)
                .Content.ReadFromJsonAsync<ContextBookingDto>())!;
            Assert.Equal(HttpStatusCode.Conflict,
                (await client.PostAsJsonAsync(url, Booking(customer.Id, service.Id, date, "10:15"))).StatusCode);
            Assert.Equal(HttpStatusCode.Created,
                (await client.PostAsJsonAsync(url, Booking(customer.Id, service.Id, date, "10:30"))).StatusCode);
            var cancelled = (await (await client.PutAsync($"{url}/{created.Id}/cancelar", null))
                .Content.ReadFromJsonAsync<ContextBookingDto>())!;
            Assert.Equal("Cancelado", cancelled.Status);
            Assert.Equal(HttpStatusCode.Created,
                (await client.PostAsJsonAsync(url, Booking(customer.Id, service.Id, date, "10:00"))).StatusCode);
        }
    }

    [Fact]
    public async Task FreeLimitCountsServiceMonthAndRescheduleMovesQuota()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (client, _) = await User(api);
        using (client)
        {
            var (customer, service) = await Catalog(client);
            var month = new DateOnly(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1).AddMonths(2);
            var nextMonth = month.AddMonths(1);
            var url = "/api/v2/particular/agendamentos";
            var bookings = new List<ContextBookingDto>();
            for (var day = 1; day <= 15; day++)
            {
                foreach (var hour in new[] { "10:00", "11:00" })
                {
                    var response = await client.PostAsJsonAsync(url, Booking(customer.Id, service.Id, month.AddDays(day - 1), hour));
                    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
                    bookings.Add((await response.Content.ReadFromJsonAsync<ContextBookingDto>())!);
                }
            }
            Assert.Equal(HttpStatusCode.Conflict,
                (await client.PostAsJsonAsync(url, Booking(customer.Id, service.Id, month.AddDays(16), "10:00"))).StatusCode);
            var first = bookings[0];
            var moved = (await (await client.PutAsJsonAsync($"{url}/{first.Id}/reagendar",
                new { date = nextMonth, startTime = "10:00" })).Content.ReadFromJsonAsync<ContextBookingDto>())!;
            Assert.Equal(nextMonth, moved.Date);
            Assert.Equal(HttpStatusCode.Created,
                (await client.PostAsJsonAsync(url, Booking(customer.Id, service.Id, month.AddDays(16), "10:00"))).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PutAsync($"{url}/{bookings[1].Id}/cancelar", null)).StatusCode);
            Assert.Equal(HttpStatusCode.Created,
                (await client.PostAsJsonAsync(url, Booking(customer.Id, service.Id, month.AddDays(16), "11:00"))).StatusCode);
        }
    }

    [Fact]
    public async Task FutureBookingCannotBeMarkedCompletedOrNoShow()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (client, _) = await User(api);
        using (client)
        {
            var (customer, service) = await Catalog(client);
            var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
            var url = "/api/v2/particular/agendamentos";
            var booking = (await (await client.PostAsJsonAsync(url, Booking(customer.Id, service.Id, date, "10:00")))
                .Content.ReadFromJsonAsync<ContextBookingDto>())!;
            Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsync($"{url}/{booking.Id}/concluir", null)).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsync($"{url}/{booking.Id}/nao-compareceu", null)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PutAsync($"{url}/{booking.Id}/cancelar", null)).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsync($"{url}/{booking.Id}/cancelar", null)).StatusCode);
        }
    }

    [Fact]
    public async Task PersonalCancellationWindowIsConfigurableAndLegacyProviderMustBeReconciled()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (client, _) = await User(api);
        using (client)
        {
            var (customer, service) = await Catalog(client);
            var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
            var url = "/api/v2/particular/agendamentos";
            Assert.Equal(12, (await client.GetFromJsonAsync<PersonalBookingSettingsDto>($"{url}/configuracao"))!.CancellationNoticeHours);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await client.PutAsJsonAsync($"{url}/configuracao", new { cancellationNoticeHours = 169 })).StatusCode);
            (await client.PutAsJsonAsync($"{url}/configuracao", new { cancellationNoticeHours = 168 })).EnsureSuccessStatusCode();
            var booking = (await (await client.PostAsJsonAsync(url, Booking(customer.Id, service.Id, date, "10:00")))
                .Content.ReadFromJsonAsync<ContextBookingDto>())!;
            var cancelled = (await (await client.PutAsync($"{url}/{booking.Id}/cancelar", null))
                .Content.ReadFromJsonAsync<ContextBookingDto>())!;
            Assert.True(cancelled.LateCancellation);
        }

        var (_, _, provider) = await Fixture.SeedAsync();
        var (legacyUser, email, password) = await api.AccountAsync(PapelUsuario.Prestador, provider.Id);
        using var legacy = api.CreateClient();
        legacy.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(legacy, email, password));
        var (legacyCustomer, legacyService) = await Catalog(legacy);
        var legacyDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(4));
        Assert.Equal(HttpStatusCode.Conflict,
            (await legacy.PostAsJsonAsync("/api/v2/particular/agendamentos",
                Booking(legacyCustomer.Id, legacyService.Id, legacyDate, "10:00"))).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.False(await db.ContextBookings.AnyAsync(x => x.PersonalOwnerId == legacyUser.Id));
    }

    [Fact]
    public async Task DatabaseProtectsSharedSpaceAndProfessionalAcrossCompanyBookings()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, ownerId) = await User(api);
        var (first, firstId) = await User(api);
        var (second, secondId) = await User(api);
        using var ownerClient = owner;
        using var firstClient = first;
        using var secondClient = second;
        var company = new Empresa { Nome = "Estúdio", ProprietarioId = ownerId, AssinaturaAtiva = true };
        var spaces = new[]
        {
            new EspacoEmpresa { EmpresaId = company.Id, Nome = "Sala A" },
            new EspacoEmpresa { EmpresaId = company.Id, Nome = "Sala B" },
            new EspacoEmpresa { EmpresaId = company.Id, Nome = "Sala C" }
        };
        var customer = new ContextCustomer
        {
            CompanyId = company.Id,
            RegisteredById = ownerId,
            Name = "Cliente",
            Email = "cliente@example.test",
            Mobile = "11999999999"
        };
        var secondCustomer = new ContextCustomer
        {
            CompanyId = company.Id,
            RegisteredById = ownerId,
            Name = "Outro cliente",
            Email = "outro@example.test",
            Mobile = "11988888888"
        };
        var thirdCustomer = new ContextCustomer
        {
            CompanyId = company.Id,
            RegisteredById = ownerId,
            Name = "Terceiro cliente",
            Email = "terceiro@example.test",
            Mobile = "11977777777"
        };
        var service = new ContextService { CompanyId = company.Id, Name = "Sessão", DurationMinutes = 30, Price = 50m };
        await using (var db = Fixture.CreateContext())
        {
            db.AddRange(company, customer, secondCustomer, thirdCustomer, service);
            db.AddRange(spaces);
            await db.SaveChangesAsync();
        }

        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        ContextBooking Booking(Guid professional, Guid space, Guid selectedCustomer) => new()
        {
            CompanyId = company.Id,
            ProfessionalId = professional,
            SpaceId = space,
            CustomerId = selectedCustomer,
            ServiceId = service.Id,
            ServiceName = service.Name,
            DurationMinutes = 30,
            Price = 50m,
            Date = date,
            StartTime = new TimeOnly(10, 0),
            EndTime = new TimeOnly(10, 30),
            StartsAtUtc = date.ToDateTime(new TimeOnly(10, 0), DateTimeKind.Utc),
            EndsAtUtc = date.ToDateTime(new TimeOnly(10, 30), DateTimeKind.Utc),
            CreatedAtUtc = DateTime.UtcNow
        };
        await using (var db = Fixture.CreateContext())
        {
            db.ContextBookings.Add(Booking(firstId, spaces[0].Id, customer.Id));
            await db.SaveChangesAsync();
        }
        await using (var db = Fixture.CreateContext())
        {
            db.ContextBookings.Add(Booking(secondId, spaces[0].Id, secondCustomer.Id));
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Equal("excl_v2_espaco", Assert.IsType<PostgresException>(error.InnerException).ConstraintName);
        }
        await using (var db = Fixture.CreateContext())
        {
            db.ContextBookings.Add(Booking(secondId, spaces[1].Id, secondCustomer.Id));
            await db.SaveChangesAsync();
        }
        await using (var db = Fixture.CreateContext())
        {
            db.ContextBookings.Add(Booking(ownerId, spaces[2].Id, customer.Id));
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Equal("excl_v2_cliente_empresa", Assert.IsType<PostgresException>(error.InnerException).ConstraintName);
        }
        await using (var db = Fixture.CreateContext())
        {
            db.ContextBookings.Add(Booking(firstId, spaces[2].Id, thirdCustomer.Id));
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Equal("excl_v2_profissional", Assert.IsType<PostgresException>(error.InnerException).ConstraintName);
        }
    }
}

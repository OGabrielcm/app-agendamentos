using System.Security.Cryptography;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Seed;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Agendamentos.IntegrationTests;

public sealed class StagingPlanStatesSeedTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static readonly Guid Free29Id = Guid.Parse("10000000-0000-4000-8000-000000000009");
    private static readonly Guid Free30Id = Guid.Parse("10000000-0000-4000-8000-000000000010");
    private static readonly Guid ExpiredId = Guid.Parse("10000000-0000-4000-8000-000000000011");
    private static readonly Guid ExpiredCycleId = Guid.Parse("90000000-0000-4000-8000-000000000003");
    private static readonly string[] BaseKeys =
    [
        "ManagerPassword", "ProfessionalPassword", "TesterOnePassword", "TesterTwoPassword",
        "KitBManagerPassword", "KitBProfessionalPassword", "KitBGuestPassword", "IndependentProfessionalPassword"
    ];

    [Fact]
    public async Task Seed_without_the_plan_states_password_creates_no_plan_accounts()
    {
        await using var api = new TestApi(Fixture.ConnectionString,
            services => services.AddScoped<StagingSyntheticSeed>());

        await RunSeedAsync(api, Configuration(false));

        await using var db = Fixture.CreateContext();
        Assert.False(await db.Users.AnyAsync(x => x.Id == Free29Id || x.Id == Free30Id || x.Id == ExpiredId));
        Assert.False(await db.Set<SubscriptionPaidCycle>().IgnoreQueryFilters().AnyAsync(x => x.Id == ExpiredCycleId));
    }

    [Fact]
    public async Task Seed_creates_free_29_free_30_and_expired_paid_states_with_real_quota()
    {
        await using var api = new TestApi(Fixture.ConnectionString,
            services => services.AddScoped<StagingSyntheticSeed>());
        var configuration = Configuration(true);
        await RunSeedAsync(api, configuration);

        DateOnly month;
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var clock = scope.ServiceProvider.GetRequiredService<AgendaClock>();
            month = new DateOnly(clock.LocalNow.Year, clock.LocalNow.Month, 1).AddMonths(1);
        }

        await using (var db = Fixture.CreateContext())
        {
            Assert.Equal(29, await UsedAsync(db, Free29Id, month));
            Assert.Equal(30, await UsedAsync(db, Free30Id, month));
            Assert.Equal(0, await UsedAsync(db, ExpiredId, month));
            var cycle = await db.Set<SubscriptionPaidCycle>().SingleAsync(x => x.Id == ExpiredCycleId);
            Assert.Equal(ExpiredId, cycle.PersonalOwnerId);
            Assert.Equal(PaidCycleOrigin.SyntheticTest, cycle.Origin);
            Assert.True(cycle.EndsAtUtc < DateTime.UtcNow);
            Assert.False(await db.Set<SubscriptionPaidCycle>().AnyAsync(x =>
                x.PersonalOwnerId == Free29Id || x.PersonalOwnerId == Free30Id));
            Assert.All(await db.Users.Where(x => x.Id == Free29Id || x.Id == Free30Id || x.Id == ExpiredId).ToListAsync(),
                user => Assert.False(user.CanManageUsers));
        }

        await using (var scope = api.Services.CreateAsyncScope())
        {
            var plans = scope.ServiceProvider.GetRequiredService<PlanEntitlementService>();
            var expired = await plans.PersonalAsync(ExpiredId, default);
            Assert.Equal("Expired", expired.State);
            Assert.Equal(30, expired.MonthlyBookingLimit);
            Assert.False(expired.CanCreateFinancialEntries);
            var free = await plans.PersonalAsync(Free30Id, default);
            Assert.Equal("Free", free.State);
            Assert.False(free.CanCreateFinancialEntries);
            Assert.False(free.CanReadFinancialHistory);
            var trial = await plans.PersonalAsync(Free29Id, default);
            Assert.True(trial.CanReadFinancialHistory);
            Assert.True(trial.CanCreateFinancialEntries);
            Assert.NotNull(trial.FinanceTrialEndsAtUtc);
        }

        var lastDay = month.AddMonths(1).AddDays(-1);
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var bookings = scope.ServiceProvider.GetRequiredService<ContextBookingService>();
            var refused = await Assert.ThrowsAsync<BusinessException>(() => CreateAsync(bookings, Free30Id, 2, lastDay));
            Assert.Equal("LIMITE_AGENDAMENTOS", refused.Code);
            await CreateAsync(bookings, Free29Id, 1, lastDay);
        }
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var bookings = scope.ServiceProvider.GetRequiredService<ContextBookingService>();
            var refused = await Assert.ThrowsAsync<BusinessException>(() =>
                CreateAsync(bookings, Free29Id, 1, lastDay, new TimeOnly(16, 0)));
            Assert.Equal("LIMITE_AGENDAMENTOS", refused.Code);
        }

        await using (var db = Fixture.CreateContext())
        {
            var first = await db.ContextBookings.Where(x => x.PersonalOwnerId == Free30Id && x.Date >= month)
                .OrderBy(x => x.Date).ThenBy(x => x.StartTime).FirstAsync();
            first.Status = ContextBookingStatus.Cancelado;
            first.CancelledAtUtc = DateTime.UtcNow;
            first.LateCancellation = false;
            await db.SaveChangesAsync();
        }

        await RunSeedAsync(api, configuration);

        await using (var db = Fixture.CreateContext())
        {
            Assert.Equal(30, await UsedAsync(db, Free29Id, month));
            Assert.Equal(30, await UsedAsync(db, Free30Id, month));
            Assert.Equal(1, await db.Set<SubscriptionPaidCycle>().CountAsync(x => x.PersonalOwnerId == ExpiredId));
        }
    }

    private static async Task<ContextBookingDto> CreateAsync(ContextBookingService bookings, Guid owner, int index,
        DateOnly date, TimeOnly? start = null)
    {
        var customer = Guid.Parse($"52000000-0000-4000-8000-{index:000000000000}");
        var service = Guid.Parse($"62000000-0000-4000-8000-{index:000000000000}");
        return await bookings.PersonalCreateAsync(owner,
            new CreateContextBookingInput(customer, service, date, start ?? new TimeOnly(15, 0)), default);
    }

    private static Task<int> UsedAsync(AppDbContext db, Guid owner, DateOnly month)
    {
        var next = month.AddMonths(1);
        return db.ContextBookings.CountAsync(x => x.PersonalOwnerId == owner && x.Date >= month && x.Date < next &&
            x.Status != ContextBookingStatus.Cancelado);
    }

    private static async Task RunSeedAsync(TestApi api, IConfiguration configuration)
    {
        await using var scope = api.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<StagingSyntheticSeed>()
            .RunAsync(configuration, CancellationToken.None);
    }

    private static IConfiguration Configuration(bool planStates)
    {
        static string Password() => "T!a9" + Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        var keys = planStates ? BaseKeys.Append("PlanStatesPassword") : BaseKeys;
        return new ConfigurationBuilder().AddInMemoryCollection(
            keys.Select(key => new KeyValuePair<string, string?>("SyntheticStaging:" + key, Password()))).Build();
    }
}

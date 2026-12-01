using Agendamentos.Api.Accounts;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Models;
using Agendamentos.Api.Seed;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Agendamentos.IntegrationTests;

public sealed class PresentationDemoSeedTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private async Task<Guid> CreateAccountAsync(TestApi api, string email, bool paid = true, bool admin = false,
        bool confirmed = true, string evidence = "Cortesia - conta demo")
    {
        await using var scope = api.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
        var user = new Usuario
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            Nome = "Barbearia Demo",
            AccessEnabled = true,
            EmailConfirmed = confirmed,
            CanManageUsers = admin
        };
        Assert.True((await users.CreateAsync(user, TestApi.Password())).Succeeded);
        if (paid)
        {
            await using var db = Fixture.CreateContext();
            var now = DateTime.UtcNow;
            db.Set<SubscriptionPaidCycle>().Add(new SubscriptionPaidCycle
            {
                PersonalOwnerId = user.Id,
                StartsAtUtc = now.AddDays(-1),
                EndsAtUtc = now.AddDays(300),
                RecordedAtUtc = now,
                Origin = PaidCycleOrigin.ApprovedPayment,
                EvidenceReference = $"{evidence} {user.Id:N}"
            });
            await db.SaveChangesAsync();
        }
        return user.Id;
    }

    private static async Task<PresentationDemoResult> RunAsync(TestApi api, string email)
    {
        await using var scope = api.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<PresentationDemoSeed>().RunAsync(email, CancellationToken.None);
    }

    private static string NewEmail() => $"demo-{Guid.NewGuid():N}@synthetic.invalid";

    [Fact]
    public async Task Fills_a_barber_shop_and_rolls_forward_without_duplicates_or_external_messages()
    {
        var clock = new ManualReceiptTestData.MutableClock(DateTimeOffset.UtcNow);
        await using var api = new TestApi(Fixture.ConnectionString, services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(clock);
        });
        var email = NewEmail();
        var owner = await CreateAccountAsync(api, email);

        var first = await RunAsync(api, email);
        Assert.Equal(40, first.Customers);
        Assert.Equal(8, first.Services);
        Assert.True(first.PastBookings > 500, $"{first.PastBookings}");
        Assert.InRange(first.FutureBookings, 20, 200);
        Assert.True(first.Receipts > first.PastBookings * 0.75, $"{first.Receipts} de {first.PastBookings}");
        Assert.Equal(28, first.Expenses);

        await using (var db = Fixture.CreateContext())
        {
            Assert.Equal("Barbeiro", (await db.Set<ProfessionalProfile>().SingleAsync(x => x.UserId == owner)).Profession);
            Assert.Equal(10, await db.Set<ProfessionalWorkingHours>().CountAsync(x => x.UserId == owner));
            Assert.All(await db.ContextCustomers.Where(x => x.PersonalOwnerId == owner).Select(x => x.Email).ToListAsync(),
                mail => Assert.EndsWith(PresentationDemoSeed.CustomerEmailDomain, mail));
            Assert.False(await db.Set<AccountMessageJob>().AnyAsync(x => x.UserId == owner));
            Assert.True(await db.ContextBookings.AnyAsync(x => x.PersonalOwnerId == owner && x.Status == ContextBookingStatus.NaoCompareceu));
            Assert.True(await db.ContextBookings.AnyAsync(x => x.PersonalOwnerId == owner && x.Status == ContextBookingStatus.Cancelado));
        }

        Assert.Equal(first, await RunAsync(api, email));

        // Duas novas execuções, uma semana e duas semanas depois: os bloqueios viram passado e o histórico não pode
        // cair em cima deles, e as despesas que venceram entre uma e outra ganham pagamento.
        clock.Now = clock.Now.AddDays(7);
        await RunAsync(api, email);
        clock.Now = clock.Now.AddDays(7);
        var later = await RunAsync(api, email);
        Assert.True(later.PastBookings > first.PastBookings);
        Assert.True(later.Receipts > first.Receipts);
        await using (var db = Fixture.CreateContext())
        {
            var now = clock.Now.UtcDateTime;
            Assert.False(await db.ContextBookings.AnyAsync(x => x.PersonalOwnerId == owner &&
                x.Status == ContextBookingStatus.Agendado && x.EndsAtUtc < now));
            var active = await db.ContextBookings.Where(x => x.PersonalOwnerId == owner && x.Status != ContextBookingStatus.Cancelado)
                .Select(x => new { x.StartsAtUtc, x.EndsAtUtc }).OrderBy(x => x.StartsAtUtc).ToListAsync();
            Assert.All(active.Zip(active.Skip(1)), pair => Assert.True(pair.First.EndsAtUtc <= pair.Second.StartsAtUtc));
            var blocks = await db.Set<PersonalTimeBlock>().Where(x => x.OwnerId == owner).ToListAsync();
            Assert.NotEmpty(blocks);
            Assert.All(blocks, block => Assert.DoesNotContain(active,
                booking => booking.StartsAtUtc < block.EndsAtUtc && booking.EndsAtUtc > block.StartsAtUtc));
            var expenses = await db.Set<PersonalExpense>().Where(x => x.PersonalOwnerId == owner).ToListAsync();
            Assert.All(expenses, expense => Assert.True(expense.CreatedAtUtc <= now));
            var today = DateOnly.FromDateTime(now);
            var paid = await db.Set<PersonalExpensePayment>().Where(x => x.PersonalOwnerId == owner).Select(x => x.ExpenseId).ToListAsync();
            Assert.All(expenses.Where(x => x.OccurrenceDate <= today), expense => Assert.Contains(expense.Id, paid));
            Assert.All(await db.ContextCustomers.Where(x => x.PersonalOwnerId == owner).Select(x => x.Mobile).ToListAsync(),
                mobile => Assert.StartsWith("1100000", mobile));
        }
        // Despesa futura pode ser paga hoje pelo próprio app.
        await using (var db = Fixture.CreateContext())
        {
            var future = await db.Set<PersonalExpense>().Where(x => x.PersonalOwnerId == owner &&
                !db.Set<PersonalExpensePayment>().Any(p => p.ExpenseId == x.Id)).FirstOrDefaultAsync();
            if (future is not null)
            {
                db.Set<PersonalExpensePayment>().Add(new PersonalExpensePayment
                {
                    Id = Guid.NewGuid(),
                    CommandId = Guid.NewGuid(),
                    ExpenseId = future.Id,
                    PersonalOwnerId = owner,
                    PaidById = owner,
                    PaidAtUtc = clock.Now.UtcDateTime,
                    PaidOn = DateOnly.FromDateTime(clock.Now.UtcDateTime)
                });
                await db.SaveChangesAsync();
            }
        }
    }

    [Fact]
    public async Task Refuses_admin_unpaid_unconfirmed_and_accounts_with_real_data()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var admin = NewEmail();
        await CreateAccountAsync(api, admin, admin: true);
        var unpaid = NewEmail();
        await CreateAccountAsync(api, unpaid, paid: false);
        var unconfirmed = NewEmail();
        await CreateAccountAsync(api, unconfirmed, confirmed: false);
        var noMarker = NewEmail();
        await CreateAccountAsync(api, noMarker, evidence: "Pix 123");
        var withData = NewEmail();
        var withDataId = await CreateAccountAsync(api, withData);
        await using (var scope = api.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<ContextCustomerService>().PersonalCreateAsync(withDataId,
                new CreateContextCustomerInput("Cliente de verdade", "cliente@synthetic.invalid", "11987654321"), CancellationToken.None);

        foreach (var email in new[] { admin, unpaid, unconfirmed, noMarker, withData, "ninguem@synthetic.invalid" })
            await Assert.ThrowsAsync<PresentationDemoRefusedException>(() => RunAsync(api, email));
        await using var db = Fixture.CreateContext();
        Assert.Equal(1, await db.ContextCustomers.CountAsync(x => x.PersonalOwnerId == withDataId));
        Assert.False(await db.ContextBookings.AnyAsync(x => x.PersonalOwnerId == withDataId));
    }

    [Fact]
    public async Task Command_requires_the_confirmation_argument()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        await using var scope = api.Services.CreateAsyncScope();
        var seed = scope.ServiceProvider.GetRequiredService<PresentationDemoSeed>();
        Assert.Equal(2, await PresentationDemoCommand.RunAsync(["seed-presentation-demo", "x@synthetic.invalid"], seed));
        Assert.Equal(3, await PresentationDemoCommand.RunAsync(
            ["seed-presentation-demo", "x@synthetic.invalid", PresentationDemoCommand.ConfirmationArgument], seed));
    }
}

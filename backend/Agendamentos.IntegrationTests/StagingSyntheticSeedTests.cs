using System.Security.Cryptography;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Models;
using Agendamentos.Api.Seed;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Agendamentos.IntegrationTests;

public sealed class StagingSyntheticSeedTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static readonly Guid ManagerId = Guid.Parse("10000000-0000-4000-8000-000000000001");
    private static readonly Guid TesterOneId = Guid.Parse("10000000-0000-4000-8000-000000000003");
    private static readonly Guid CompanyId = Guid.Parse("20000000-0000-4000-8000-000000000001");
    private static readonly Guid SpaceId = Guid.Parse("30000000-0000-4000-8000-000000000001");
    private static readonly Guid CompanyCustomerId = Guid.Parse("50000000-0000-4000-8000-000000000001");
    private static readonly Guid CompanyServiceId = Guid.Parse("60000000-0000-4000-8000-000000000001");
    private static readonly Guid CompletionMarkerId = Guid.Parse("80000000-0000-4000-8000-000000000001");

    [Fact]
    public async Task Seed_refuses_an_existing_global_administrator_without_changing_it()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
            var account = new Usuario
            {
                Id = ManagerId,
                UserName = "staging.manager@synthetic.invalid",
                Email = "staging.manager@synthetic.invalid",
                Nome = "Gestor sintético preexistente",
                AccessEnabled = true,
                CanManageUsers = true
            };
            var created = await users.CreateAsync(account,
                "T!a9" + Convert.ToHexString(RandomNumberGenerator.GetBytes(24)));
            Assert.True(created.Succeeded);
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => RunSeedAsync(api, SeedConfiguration()));

        await using var db = Fixture.CreateContext();
        Assert.Equal(1, await db.Users.CountAsync());
        Assert.True((await db.Users.SingleAsync(x => x.Id == ManagerId)).CanManageUsers);
        Assert.Empty(await db.Empresas.ToListAsync());
        Assert.False(await db.AuditEvents.AnyAsync(x => x.Id == CompletionMarkerId));
    }

    [Fact]
    public async Task Completed_seed_is_repeatable_and_preserves_later_test_activity()
    {
        await using var api = new TestApi(Fixture.ConnectionString,
            services => services.AddScoped<StagingSyntheticSeed>());
        var configuration = SeedConfiguration();

        await RunSeedAsync(api, configuration);

        SeedCounts firstCounts;
        await using (var db = Fixture.CreateContext())
        {
            firstCounts = await CountsAsync(db);
            Assert.Equal(4, firstCounts.Users);
            Assert.Equal(1, firstCounts.Companies);
            Assert.Equal(1, firstCounts.Spaces);
            Assert.Equal(1, firstCounts.Memberships);
            Assert.Equal(1, firstCounts.Invitations);
            Assert.Equal(7, firstCounts.Periods);
            Assert.Equal(3, firstCounts.Customers);
            Assert.Equal(3, firstCounts.Services);
            Assert.Equal(3, firstCounts.Bookings);
            Assert.Equal(3, firstCounts.Snapshots);
            Assert.True(firstCounts.NotificationJobs > 0);
            Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.Id == CompletionMarkerId));
            var pilotAudit = await db.AuditEvents.SingleAsync(x => x.Action == "Empresa.PilotoAtivado");
            Assert.Null(pilotAudit.ActorId);
            Assert.Equal("Seed sintético autorizado para teste interno em staging.", pilotAudit.Reason);
        }

        await using (var scope = api.Services.CreateAsyncScope())
        {
            var companyBookings = scope.ServiceProvider.GetRequiredService<CompanyBookingService>();
            var personalBookings = scope.ServiceProvider.GetRequiredService<ContextBookingService>();
            await using var db = Fixture.CreateContext();
            var companyBookingId = await db.ContextBookings.Where(x => x.CompanyId == CompanyId)
                .Select(x => x.Id).SingleAsync();
            var personalBookingId = await db.ContextBookings.Where(x => x.PersonalOwnerId == TesterOneId)
                .Select(x => x.Id).SingleAsync();
            await companyBookings.CancelAsync(ManagerId, CompanyId, companyBookingId, default);
            await personalBookings.PersonalCancelAsync(TesterOneId, personalBookingId, default);
        }

        await using (var db = Fixture.CreateContext())
        {
            var manager = await db.Users.SingleAsync(x => x.Id == ManagerId);
            manager.Nome = "Gestor renomeado pelo testador";
            manager.AccessEnabled = false;
            var company = await db.Empresas.SingleAsync(x => x.Id == CompanyId);
            company.Nome = "Empresa renomeada pelo testador";
            company.PilotoAtivo = false;
            var space = await db.EspacosEmpresa.SingleAsync(x => x.Id == SpaceId);
            space.Nome = "Sala renomeada pelo testador";
            space.Ativo = false;
            var customer = await db.ContextCustomers.SingleAsync(x => x.Id == CompanyCustomerId);
            customer.Name = "Cliente renomeado pelo testador";
            customer.Active = false;
            var service = await db.ContextServices.SingleAsync(x => x.Id == CompanyServiceId);
            service.Name = "Serviço renomeado pelo testador";
            service.Active = false;
            await db.SaveChangesAsync();
        }

        SeedCounts afterActivity;
        await using (var db = Fixture.CreateContext())
        {
            afterActivity = await CountsAsync(db);
            Assert.Equal(firstCounts with
            {
                NotificationJobs = afterActivity.NotificationJobs,
                AuditEvents = afterActivity.AuditEvents
            }, afterActivity);
            Assert.Equal(2, await db.ContextBookings.CountAsync(x => x.Status == ContextBookingStatus.Cancelado));
            Assert.Equal(1, await db.ContextBookings.CountAsync(x => x.Status == ContextBookingStatus.Agendado));
        }

        await RunSeedAsync(api, new ConfigurationBuilder().Build());

        await using (var db = Fixture.CreateContext())
        {
            Assert.Equal(afterActivity, await CountsAsync(db));
            Assert.Equal("Gestor renomeado pelo testador", (await db.Users.SingleAsync(x => x.Id == ManagerId)).Nome);
            Assert.False((await db.Users.SingleAsync(x => x.Id == ManagerId)).AccessEnabled);
            Assert.Equal("Empresa renomeada pelo testador", (await db.Empresas.SingleAsync(x => x.Id == CompanyId)).Nome);
            Assert.False((await db.Empresas.SingleAsync(x => x.Id == CompanyId)).PilotoAtivo);
            Assert.False((await db.EspacosEmpresa.SingleAsync(x => x.Id == SpaceId)).Ativo);
            Assert.False((await db.ContextCustomers.SingleAsync(x => x.Id == CompanyCustomerId)).Active);
            Assert.False((await db.ContextServices.SingleAsync(x => x.Id == CompanyServiceId)).Active);
            Assert.Equal(2, await db.ContextBookings.CountAsync(x => x.Status == ContextBookingStatus.Cancelado));
            Assert.True(await db.AuditEvents.AnyAsync(x => x.Id == CompletionMarkerId &&
                x.Action == "Staging.SeedConcluido"));
        }
    }

    private static async Task RunSeedAsync(TestApi api, IConfiguration configuration)
    {
        await using var scope = api.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<StagingSyntheticSeed>()
            .RunAsync(configuration, CancellationToken.None);
    }

    private static IConfiguration SeedConfiguration()
    {
        static string Password() => "T!a9" + Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        return new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SyntheticStaging:ManagerPassword"] = Password(),
            ["SyntheticStaging:ProfessionalPassword"] = Password(),
            ["SyntheticStaging:TesterOnePassword"] = Password(),
            ["SyntheticStaging:TesterTwoPassword"] = Password()
        }).Build();
    }

    private static async Task<SeedCounts> CountsAsync(AppDbContext db) => new(
        await db.Users.CountAsync(),
        await db.Empresas.CountAsync(),
        await db.EspacosEmpresa.CountAsync(),
        await db.VinculosEmpresa.CountAsync(),
        await db.CompanyInvitations.CountAsync(),
        await db.ContractedPeriods.CountAsync(),
        await db.ContextCustomers.CountAsync(),
        await db.ContextServices.CountAsync(),
        await db.ContextBookings.CountAsync(),
        await db.Set<Agendamentos.Api.Finance.BookingFinancialSnapshot>().CountAsync(),
        await db.NotificationJobs.CountAsync(),
        await db.AuditEvents.CountAsync());

    private sealed record SeedCounts(int Users, int Companies, int Spaces, int Memberships,
        int Invitations, int Periods, int Customers, int Services, int Bookings, int Snapshots,
        int NotificationJobs, int AuditEvents);
}

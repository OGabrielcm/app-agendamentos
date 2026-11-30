using System.Security.Cryptography;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Models;
using Agendamentos.Api.Seed;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Agendamentos.Api.Accounts;

namespace Agendamentos.IntegrationTests;

public sealed class StagingSyntheticSeedTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static readonly Guid ManagerId = Guid.Parse("10000000-0000-4000-8000-000000000001");
    private static readonly Guid TesterOneId = Guid.Parse("10000000-0000-4000-8000-000000000003");
    private static readonly Guid IndependentProfessionalId = Guid.Parse("10000000-0000-4000-8000-000000000008");
    private static readonly Guid CompanyId = Guid.Parse("20000000-0000-4000-8000-000000000001");
    private static readonly Guid SpaceId = Guid.Parse("30000000-0000-4000-8000-000000000001");
    private static readonly Guid CompanyCustomerId = Guid.Parse("50000000-0000-4000-8000-000000000001");
    private static readonly Guid CompanyServiceId = Guid.Parse("60000000-0000-4000-8000-000000000001");
    private static readonly Guid CompletionMarkerId = Guid.Parse("80000000-0000-4000-8000-000000000001");
    private static readonly Guid KitBCompanyId = Guid.Parse("20000000-0000-4000-8000-000000000002");
    private static readonly Guid KitBManagerId = Guid.Parse("10000000-0000-4000-8000-000000000005");
    private static readonly Guid KitBProfessionalId = Guid.Parse("10000000-0000-4000-8000-000000000006");
    private static readonly Guid KitBCompletionMarkerId = Guid.Parse("80000000-0000-4000-8000-000000000002");
    private static readonly Guid IndependentProfessionalCompletionMarkerId =
        Guid.Parse("80000000-0000-4000-8000-000000000003");
    private static readonly Guid IndependentProfessionalPaidCycleId =
        Guid.Parse("90000000-0000-4000-8000-000000000001");
    private static readonly Guid ManagerPaidCycleId = Guid.Parse("90000000-0000-4000-8000-000000000002");
    private static readonly Guid ManagerDemoMarkerId = Guid.Parse("80000000-0000-4000-8000-000000000004");
    private const int DemoCustomers = 8;
    private const int DemoServices = 5;
    private const int DemoPastBookings = 24;
    private const string IndependentProfessionalPasswordKey = "IndependentProfessionalPassword";
    private static readonly string[] KitAPasswordKeys =
        ["ManagerPassword", "ProfessionalPassword", "TesterOnePassword", "TesterTwoPassword"];
    private static readonly string[] KitBPasswordKeys =
        ["KitBManagerPassword", "KitBProfessionalPassword", "KitBGuestPassword"];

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
            Assert.Equal(8, firstCounts.Users);
            Assert.Equal(2, firstCounts.Companies);
            Assert.Equal(2, firstCounts.Spaces);
            Assert.Equal(2, firstCounts.Memberships);
            Assert.Equal(2, firstCounts.Invitations);
            Assert.Equal(14, firstCounts.Periods);
            var demoBookings = DemoPastBookings + DemoFutureBookings();
            Assert.Equal(4 + DemoCustomers, firstCounts.Customers);
            Assert.Equal(4 + DemoServices, firstCounts.Services);
            Assert.Equal(4 + demoBookings, firstCounts.Bookings);
            Assert.Equal(4 + demoBookings, firstCounts.Snapshots);
            Assert.True(firstCounts.NotificationJobs > 0);
            Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.Id == CompletionMarkerId));
            Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.Id == KitBCompletionMarkerId));
            Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.Id == IndependentProfessionalCompletionMarkerId));
            await AssertKitBIsolatedAsync(db);
            await AssertIndependentProfessionalIsolatedAsync(db);
            var pilotAudit = await db.AuditEvents.SingleAsync(x => x.Action == "Empresa.PilotoAtivado" &&
                x.EmpresaId == CompanyId);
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
            Assert.Equal(2, await db.ContextBookings.CountAsync(x => x.PersonalOwnerId != ManagerId &&
                x.Status == ContextBookingStatus.Cancelado));
            Assert.Equal(2, await db.ContextBookings.CountAsync(x => x.PersonalOwnerId != ManagerId &&
                x.Status == ContextBookingStatus.Agendado));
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
            Assert.Equal(2, await db.ContextBookings.CountAsync(x => x.PersonalOwnerId != ManagerId &&
                x.Status == ContextBookingStatus.Cancelado));
            Assert.True(await db.AuditEvents.AnyAsync(x => x.Id == CompletionMarkerId &&
                x.Action == "Staging.SeedConcluido"));
            Assert.True(await db.AuditEvents.AnyAsync(x => x.Id == KitBCompletionMarkerId &&
                x.Action == "Staging.KitBConcluido"));
            Assert.True(await db.AuditEvents.AnyAsync(x => x.Id == IndependentProfessionalCompletionMarkerId &&
                x.Action == "Staging.ProfissionalAutonomoConcluido"));
            await AssertIndependentProfessionalIsolatedAsync(db);
        }
    }

    [Fact]
    public async Task Independent_professional_is_added_after_legacy_markers_without_changing_existing_seed_data()
    {
        await using var api = new TestApi(Fixture.ConnectionString,
            services => services.AddScoped<StagingSyntheticSeed>());
        var legacyPasswordKeys = KitAPasswordKeys.Concat(KitBPasswordKeys).ToArray();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            RunSeedAsync(api, SeedConfiguration(legacyPasswordKeys)));

        SeedCounts legacyCounts;
        await using (var db = Fixture.CreateContext())
        {
            Assert.True(await db.AuditEvents.AnyAsync(x => x.Id == CompletionMarkerId));
            Assert.True(await db.AuditEvents.AnyAsync(x => x.Id == KitBCompletionMarkerId));
            Assert.False(await db.AuditEvents.AnyAsync(x => x.Id == IndependentProfessionalCompletionMarkerId));
            var manager = await db.Users.SingleAsync(x => x.Id == ManagerId);
            manager.Nome = "Gestor preservado durante a adição";
            var company = await db.Empresas.SingleAsync(x => x.Id == CompanyId);
            company.Nome = "Empresa preservada durante a adição";
            await db.SaveChangesAsync();
            legacyCounts = await CountsAsync(db);
            Assert.Equal(7, legacyCounts.Users);
        }

        await RunSeedAsync(api, SeedConfiguration(IndependentProfessionalPasswordKey));

        SeedCounts expandedCounts;
        await using (var db = Fixture.CreateContext())
        {
            expandedCounts = await CountsAsync(db);
            var demoBookings = DemoPastBookings + DemoFutureBookings();
            Assert.Equal(legacyCounts with
            {
                Users = legacyCounts.Users + 1,
                Customers = legacyCounts.Customers + DemoCustomers,
                Services = legacyCounts.Services + DemoServices,
                Bookings = legacyCounts.Bookings + demoBookings,
                Snapshots = legacyCounts.Snapshots + demoBookings,
                NotificationJobs = expandedCounts.NotificationJobs,
                AuditEvents = expandedCounts.AuditEvents
            }, expandedCounts);
            Assert.True(await db.AuditEvents.AnyAsync(x => x.Id == ManagerDemoMarkerId));
            Assert.Equal("Gestor preservado durante a adição",
                (await db.Users.SingleAsync(x => x.Id == ManagerId)).Nome);
            Assert.Equal("Empresa preservada durante a adição",
                (await db.Empresas.SingleAsync(x => x.Id == CompanyId)).Nome);
            await AssertIndependentProfessionalIsolatedAsync(db);
        }

        await RunSeedAsync(api, new ConfigurationBuilder().Build());

        await using (var db = Fixture.CreateContext())
        {
            Assert.Equal(expandedCounts, await CountsAsync(db));
            Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.Id == IndependentProfessionalCompletionMarkerId));
            await AssertIndependentProfessionalIsolatedAsync(db);
        }
    }

    [Fact]
    public async Task Manager_and_independent_professional_get_one_synthetic_paid_cycle_each_once()
    {
        await using var api = new TestApi(Fixture.ConnectionString,
            services => services.AddScoped<StagingSyntheticSeed>());
        await RunSeedAsync(api, SeedConfiguration());

        await using (var db = Fixture.CreateContext())
        {
            var cycles = await db.Set<SubscriptionPaidCycle>().OrderBy(x => x.Id).ToArrayAsync();
            Assert.Equal([IndependentProfessionalPaidCycleId, ManagerPaidCycleId], cycles.Select(x => x.Id));
            Assert.Equal([IndependentProfessionalId, ManagerId], cycles.Select(x => x.PersonalOwnerId!.Value));
            Assert.Equal(["staging-sintetico-profissional-autonomo", "staging-sintetico-gestor"],
                cycles.Select(x => x.EvidenceReference));
            Assert.All(cycles, cycle =>
            {
                Assert.Null(cycle.CompanyId);
                Assert.Null(cycle.SpaceLimit);
                Assert.Equal(PaidCycleOrigin.SyntheticTest, cycle.Origin);
                Assert.Equal(TimeSpan.FromDays(365), cycle.EndsAtUtc - cycle.StartsAtUtc);
            });
            foreach (var owner in new[] { IndependentProfessionalId, ManagerId })
                Assert.True(await PlanEntitlementPolicy.HasPersonalPaidCycleAsync(db, owner, DateTime.UtcNow, default));
            Assert.False(await PlanEntitlementPolicy.HasPersonalPaidCycleAsync(db, TesterOneId, DateTime.UtcNow, default));
        }

        await RunSeedAsync(api, new ConfigurationBuilder().Build());
        await using (var db = Fixture.CreateContext())
            Assert.Equal(2, await db.Set<SubscriptionPaidCycle>().IgnoreQueryFilters().CountAsync());
    }

    [Fact]
    public async Task Manager_gets_a_frozen_demo_with_bookings_receipts_blocks_and_pix_key()
    {
        await using var api = new TestApi(Fixture.ConnectionString,
            services => services.AddScoped<StagingSyntheticSeed>());
        await RunSeedAsync(api, SeedConfiguration());
        var future = DemoFutureBookings();

        SeedCounts counts;
        await using (var db = Fixture.CreateContext())
        {
            var bookings = await db.ContextBookings.Where(x => x.PersonalOwnerId == ManagerId).ToListAsync();
            Assert.Equal(DemoPastBookings + future, bookings.Count);
            Assert.Equal(21, bookings.Count(x => x.Status == ContextBookingStatus.Concluido));
            Assert.Equal(2, bookings.Count(x => x.Status == ContextBookingStatus.NaoCompareceu));
            Assert.Equal(1, bookings.Count(x => x.Status == ContextBookingStatus.Cancelado));
            Assert.Equal(future, bookings.Count(x => x.Status == ContextBookingStatus.Agendado));
            Assert.Equal(future / 3, bookings.Count(x => x.ConfirmedAtUtc != null));
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            Assert.All(bookings.Where(x => x.Status != ContextBookingStatus.Agendado), x => Assert.True(x.Date < today));
            Assert.All(bookings.Where(x => x.Status == ContextBookingStatus.Agendado), x => Assert.True(x.Date > today));

            var receipts = await db.Set<ManualBookingReceipt>().Where(x => x.PersonalOwnerId == ManagerId).ToListAsync();
            Assert.Equal(15, receipts.Count);
            Assert.All(receipts, receipt =>
            {
                var booking = bookings.Single(x => x.Id == receipt.BookingId);
                Assert.Equal(ContextBookingStatus.Concluido, booking.Status);
                Assert.Equal(booking.EndsAtUtc.AddMinutes(10), receipt.ConfirmedAtUtc);
            });
            Assert.Equal(4, receipts.Select(x => x.PaymentMethod).Distinct().Count());
            Assert.Equal(1, receipts.Count(x => x.DiscountCents > 0));
            Assert.Equal("pix.demo@synthetic.invalid", await db.Set<ProfessionalPaymentSettings>()
                .Where(x => x.UserId == ManagerId).Select(x => x.PixKey).SingleAsync());
            Assert.InRange(await db.Set<PersonalTimeBlock>().CountAsync(x => x.OwnerId == ManagerId), 1, 2);
            Assert.Equal(DemoCustomers, await db.ContextCustomers.CountAsync(x => x.PersonalOwnerId == ManagerId));
            Assert.All(await db.ContextCustomers.Where(x => x.PersonalOwnerId == ManagerId).ToListAsync(),
                customer => Assert.StartsWith("00000000", customer.Mobile));
            Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.Id == ManagerDemoMarkerId));
            counts = await CountsAsync(db);
        }

        await RunSeedAsync(api, new ConfigurationBuilder().Build());
        await using (var db = Fixture.CreateContext())
        {
            Assert.Equal(counts, await CountsAsync(db));
            Assert.Equal(15, await db.Set<ManualBookingReceipt>().CountAsync(x => x.PersonalOwnerId == ManagerId));
        }
    }

    [Fact]
    public async Task Manager_demo_skips_slots_already_taken_without_failing_the_seed()
    {
        await using var api = new TestApi(Fixture.ConnectionString,
            services => services.AddScoped<StagingSyntheticSeed>());
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
            Assert.True((await users.CreateAsync(new Usuario
            {
                Id = ManagerId,
                UserName = "staging.manager@synthetic.invalid",
                Email = "staging.manager@synthetic.invalid",
                Nome = "QA SINTÉTICO Staging Gestor",
                AccessEnabled = true
            }, TestPassword())).Succeeded);
        }
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var future = Enumerable.Range(1, 10).Select(today.AddDays)
            .First(x => x.DayOfWeek != DayOfWeek.Sunday && (x.DayNumber - today.DayNumber) % 3 != 0);
        var past = Enumerable.Range(1, 14).Select(x => today.AddDays(-x))
            .First(x => x.DayOfWeek != DayOfWeek.Sunday && (today.DayNumber - x.DayNumber) % 2 == 0);
        await using (var db = Fixture.CreateContext())
        {
            var customer = new ContextCustomer
            {
                PersonalOwnerId = ManagerId,
                RegisteredById = ManagerId,
                Name = "Cliente do testador",
                Email = "cliente-do-testador@synthetic.invalid",
                Mobile = "00000000999",
                Active = true
            };
            var service = new ContextService { PersonalOwnerId = ManagerId, Name = "Serviço do testador", DurationMinutes = 60, Price = 10m, Active = true };
            db.AddRange(customer, service);
            foreach (var (date, start) in new[] { (past, new TimeOnly(9, 15)), (future, new TimeOnly(9, 15)) })
            {
                var startsAt = date.ToDateTime(start, DateTimeKind.Utc);
                db.ContextBookings.Add(new ContextBooking
                {
                    PersonalOwnerId = ManagerId,
                    ProfessionalId = ManagerId,
                    Customer = customer,
                    IdentityCustomer = customer,
                    Service = service,
                    ServiceName = service.Name,
                    DurationMinutes = 60,
                    Price = 10m,
                    Date = date,
                    StartTime = start,
                    EndTime = start.AddMinutes(60),
                    StartsAtUtc = startsAt,
                    EndsAtUtc = startsAt.AddMinutes(60),
                    CreatedAtUtc = DateTime.UtcNow.AddDays(-20)
                });
            }
            await db.SaveChangesAsync();
        }

        await RunSeedAsync(api, SeedConfiguration());

        await using (var db = Fixture.CreateContext())
        {
            Assert.True(await db.AuditEvents.AnyAsync(x => x.Id == ManagerDemoMarkerId));
            Assert.Equal(DemoPastBookings + DemoFutureBookings(),
                await db.ContextBookings.CountAsync(x => x.PersonalOwnerId == ManagerId));
            Assert.False(await db.ContextBookings.AnyAsync(x => x.PersonalOwnerId == ManagerId &&
                x.ServiceName != "Serviço do testador" && x.StartTime == new TimeOnly(9, 0) &&
                (x.Date == past || x.Date == future)));
        }
    }

    [Fact]
    public async Task Divergent_synthetic_paid_cycle_stops_the_seed_without_changes()
    {
        await using var api = new TestApi(Fixture.ConnectionString,
            services => services.AddScoped<StagingSyntheticSeed>());
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
            Assert.True((await users.CreateAsync(new Usuario
            {
                Id = IndependentProfessionalId,
                UserName = "staging.independent.professional@synthetic.invalid",
                Email = "staging.independent.professional@synthetic.invalid",
                Nome = "QA SINTÉTICO Staging Profissional Autônomo",
                AccessEnabled = true
            }, TestPassword())).Succeeded);
        }
        await using (var db = Fixture.CreateContext())
        {
            var now = DateTime.UtcNow;
            db.Set<SubscriptionPaidCycle>().Add(new SubscriptionPaidCycle
            {
                Id = IndependentProfessionalPaidCycleId,
                PersonalOwnerId = IndependentProfessionalId,
                StartsAtUtc = now,
                EndsAtUtc = now.AddDays(30),
                RecordedAtUtc = now,
                Origin = PaidCycleOrigin.SyntheticTest,
                EvidenceReference = "divergente"
            });
            await db.SaveChangesAsync();
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => RunSeedAsync(api, SeedConfiguration()));
        await using (var db = Fixture.CreateContext())
        {
            var cycle = await db.Set<SubscriptionPaidCycle>().IgnoreQueryFilters()
                .SingleAsync(x => x.Id == IndependentProfessionalPaidCycleId);
            Assert.Equal("divergente", cycle.EvidenceReference);
        }
    }

    [Fact]
    public async Task Independent_professional_seed_refuses_an_existing_company_invitation()
    {
        await using var api = new TestApi(Fixture.ConnectionString,
            services => services.AddScoped<StagingSyntheticSeed>());
        var legacyPasswordKeys = KitAPasswordKeys.Concat(KitBPasswordKeys).ToArray();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            RunSeedAsync(api, SeedConfiguration(legacyPasswordKeys)));

        var now = DateTime.UtcNow;
        string passwordHash;
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
            var user = new Usuario
            {
                Id = IndependentProfessionalId,
                UserName = "staging.independent.professional@synthetic.invalid",
                Email = "staging.independent.professional@synthetic.invalid",
                Nome = "Profissional autônomo preservado",
                AccessEnabled = true
            };
            var created = await users.CreateAsync(user, TestPassword());
            Assert.True(created.Succeeded);
            passwordHash = user.PasswordHash!;
        }

        var invitation = new CompanyInvitation
        {
            Id = Guid.NewGuid(),
            CompanyId = CompanyId,
            InviteeId = IndependentProfessionalId,
            Role = PapelVinculo.Profissional,
            Status = InvitationStatus.Accepted,
            CreatedAtUtc = now.AddDays(-1),
            ExpiresAtUtc = now.AddDays(6),
            ResolvedAtUtc = now
        };
        var membership = new VinculoEmpresa
        {
            Id = Guid.NewGuid(),
            EmpresaId = CompanyId,
            UsuarioId = IndependentProfessionalId,
            Papel = PapelVinculo.Profissional,
            Estado = EstadoVinculo.Ativo,
            AcceptedInvitationId = invitation.Id
        };
        await using (var db = Fixture.CreateContext())
        {
            db.CompanyInvitations.Add(invitation);
            db.VinculosEmpresa.Add(membership);
            await db.SaveChangesAsync();
        }

        SeedCounts beforeRejectedRun;
        await using (var db = Fixture.CreateContext())
            beforeRejectedRun = await CountsAsync(db);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            RunSeedAsync(api, SeedConfiguration(IndependentProfessionalPasswordKey)));
        Assert.Contains("vínculo empresarial", error.Message, StringComparison.OrdinalIgnoreCase);

        await using (var db = Fixture.CreateContext())
        {
            var user = await db.Users.SingleAsync(x => x.Id == IndependentProfessionalId);
            Assert.Equal("Profissional autônomo preservado", user.Nome);
            Assert.False(user.CanManageUsers);
            Assert.Equal(passwordHash, user.PasswordHash);
            Assert.Equal(invitation.Id, (await db.CompanyInvitations.SingleAsync(x => x.InviteeId == user.Id)).Id);
            Assert.Equal(membership.Id, (await db.VinculosEmpresa.SingleAsync(x => x.UsuarioId == user.Id)).Id);
            Assert.False(await db.AuditEvents.AnyAsync(x => x.Id == IndependentProfessionalCompletionMarkerId));
            Assert.Equal(beforeRejectedRun, await CountsAsync(db));
        }
    }

    [Fact]
    public async Task Kit_b_is_added_to_a_completed_kit_a_using_only_its_own_passwords()
    {
        await using var api = new TestApi(Fixture.ConnectionString,
            services => services.AddScoped<StagingSyntheticSeed>());

        await Assert.ThrowsAsync<InvalidOperationException>(() => RunSeedAsync(api, SeedConfiguration(KitAPasswordKeys)));

        int kitAAudit;
        await using (var db = Fixture.CreateContext())
        {
            Assert.True(await db.AuditEvents.AnyAsync(x => x.Id == CompletionMarkerId));
            Assert.False(await db.AuditEvents.AnyAsync(x => x.Id == KitBCompletionMarkerId));
            Assert.Equal(1, await db.Empresas.CountAsync());
            Assert.Equal(4, await db.Users.CountAsync());
            kitAAudit = await db.AuditEvents.CountAsync(x => x.EmpresaId == CompanyId);
        }

        await RunSeedAsync(api,
            SeedConfiguration(KitBPasswordKeys.Concat([IndependentProfessionalPasswordKey]).ToArray()));

        await using (var db = Fixture.CreateContext())
        {
            Assert.Equal(8, await db.Users.CountAsync());
            Assert.Equal(2, await db.Empresas.CountAsync());
            Assert.Equal(kitAAudit, await db.AuditEvents.CountAsync(x => x.EmpresaId == CompanyId));
            Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.Id == KitBCompletionMarkerId &&
                x.Action == "Staging.KitBConcluido" && x.EmpresaId == KitBCompanyId));
            await AssertKitBIsolatedAsync(db);
        }

        await RunSeedAsync(api, new ConfigurationBuilder().Build());
        await using (var db = Fixture.CreateContext())
            Assert.Equal(8, await db.Users.CountAsync());
    }

    private static async Task AssertKitBIsolatedAsync(AppDbContext db)
    {
        var company = await db.Empresas.SingleAsync(x => x.Id == KitBCompanyId);
        Assert.Equal(KitBManagerId, company.ProprietarioId);
        Assert.True(company.PilotoAtivo);
        var membership = await db.VinculosEmpresa.SingleAsync(x => x.EmpresaId == KitBCompanyId);
        Assert.Equal(KitBProfessionalId, membership.UsuarioId);
        Assert.False(await db.VinculosEmpresa.AnyAsync(x => x.EmpresaId == CompanyId &&
            (x.UsuarioId == KitBManagerId || x.UsuarioId == KitBProfessionalId)));
        Assert.Equal(KitBProfessionalId, (await db.ContextBookings.SingleAsync(x => x.CompanyId == KitBCompanyId)).ProfessionalId);
        Assert.False(await db.Users.AnyAsync(x => x.CanManageUsers));
    }

    private static async Task AssertIndependentProfessionalIsolatedAsync(AppDbContext db)
    {
        var user = await db.Users.SingleAsync(x => x.Id == IndependentProfessionalId);
        Assert.Equal("staging.independent.professional@synthetic.invalid", user.Email);
        Assert.Equal("staging.independent.professional@synthetic.invalid", user.UserName);
        Assert.True(user.AccessEnabled);
        Assert.False(user.CanManageUsers);
        Assert.False(user.PendingInvitation);
        Assert.False(await db.Empresas.AnyAsync(x => x.ProprietarioId == IndependentProfessionalId));
        Assert.False(await db.CompanyInvitations.AnyAsync(x => x.InviteeId == IndependentProfessionalId));
        Assert.False(await db.VinculosEmpresa.AnyAsync(x => x.UsuarioId == IndependentProfessionalId));
        Assert.False(await db.ContractedPeriods.AnyAsync(x => x.Invitation.InviteeId == IndependentProfessionalId));
        var marker = await db.AuditEvents.SingleAsync(x => x.Id == IndependentProfessionalCompletionMarkerId);
        Assert.Null(marker.ActorId);
        Assert.Null(marker.EmpresaId);
        Assert.Equal(IndependentProfessionalId, marker.ResourceId);
        Assert.Equal("Staging.ProfissionalAutonomoConcluido", marker.Action);
    }

    [Fact]
    public async Task Independent_demo_fills_six_months_and_three_weeks_and_rolls_forward_without_duplicates()
    {
        var clock = new ManualReceiptTestData.MutableClock(DateTimeOffset.UtcNow);
        await using var api = new TestApi(Fixture.ConnectionString, services =>
        {
            services.AddScoped<StagingSyntheticSeed>();
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(clock);
        });
        var configuration = new ConfigurationBuilder()
            .AddConfiguration(SeedConfiguration())
            .AddInMemoryCollection([new KeyValuePair<string, string?>("SyntheticStaging:IndependentDemo", "true")])
            .Build();

        await RunSeedAsync(api, configuration);
        var first = await IndependentDemoAsync(clock.Now.UtcDateTime);
        var today = DateOnly.FromDateTime(clock.Now.UtcDateTime);
        var months = Enumerable.Range(1, 6).Select(x => new DateOnly(today.Year, today.Month, 1).AddMonths(-x)).ToArray();
        Assert.All(months, month => Assert.True(first.PastByMonth.GetValueOrDefault(month) >= 40, $"{month}: {first.PastByMonth.GetValueOrDefault(month)}"));
        Assert.Equal(0, first.StalePending);
        Assert.InRange(first.Future, 15, 120);
        Assert.True(first.Receipts >= first.Concluded * 0.85, $"{first.Receipts} de {first.Concluded}");
        Assert.True(first.NoShows > 0 && first.Cancelled > 0);
        Assert.Equal(28, first.Expenses);
        Assert.InRange(first.ExpensePayments, 24, 28);
        Assert.Equal(40, first.Customers);
        Assert.Equal(10, first.WorkingHours);
        Assert.True(first.ProfileAndPix);

        await RunSeedAsync(api, configuration);
        Assert.Equal(first, await IndependentDemoAsync(clock.Now.UtcDateTime));

        clock.Now = clock.Now.AddDays(10);
        await RunSeedAsync(api, configuration);
        var later = await IndependentDemoAsync(clock.Now.UtcDateTime);
        Assert.Equal(0, later.StalePending);
        Assert.InRange(later.Future, 15, 120);
        Assert.True(later.Concluded > first.Concluded);
        Assert.True(later.Receipts > first.Receipts);
        await using (var db = Fixture.CreateContext())
            Assert.False(await db.ContextBookings.Where(x => x.PersonalOwnerId == IndependentProfessionalId &&
                    x.Status != ContextBookingStatus.Cancelado)
                .GroupBy(x => new { x.Date, x.StartTime }).AnyAsync(x => x.Count() > 1));
    }

    [Fact]
    public async Task Independent_demo_rerun_a_week_later_adds_a_second_block_on_a_date_that_already_has_one()
    {
        var clock = new ManualReceiptTestData.MutableClock(DateTimeOffset.UtcNow);
        await using var api = IndependentDemoApi(clock);
        var configuration = IndependentDemoConfiguration(SeedConfiguration());
        await RunSeedAsync(api, configuration);

        DateOnly morningBlockDate;
        List<Guid> afternoon;
        await using (var db = Fixture.CreateContext())
        {
            morningBlockDate = await db.Set<PersonalTimeBlock>()
                .Where(x => x.OwnerId == IndependentProfessionalId && x.StartTime == new TimeOnly(9, 0))
                .Select(x => x.Date).SingleAsync();
            afternoon = await db.ContextBookings.Where(x => x.PersonalOwnerId == IndependentProfessionalId &&
                    x.Date == morningBlockDate && x.Status == ContextBookingStatus.Agendado &&
                    x.StartTime < new TimeOnly(17, 30) && x.EndTime > new TimeOnly(14, 30))
                .Select(x => x.Id).ToListAsync();
        }
        foreach (var id in afternoon)
        {
            await using var scope = api.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ContextBookingService>()
                .PersonalCancelAsync(IndependentProfessionalId, id, CancellationToken.None);
        }

        var days = morningBlockDate.DayNumber - 4 - (await AgendaTodayAsync(api)).DayNumber;
        Assert.InRange(days, 7, 9);
        clock.Now = clock.Now.AddDays(days);
        await RunSeedAsync(api, configuration);

        await using (var db = Fixture.CreateContext())
            Assert.Equal([new TimeOnly(9, 0), new TimeOnly(14, 30)], await db.Set<PersonalTimeBlock>()
                .Where(x => x.OwnerId == IndependentProfessionalId && x.Date == morningBlockDate)
                .OrderBy(x => x.StartTime).Select(x => x.StartTime).ToListAsync());
    }

    [Fact]
    public async Task Independent_demo_history_never_fills_time_that_was_blocked()
    {
        var clock = new ManualReceiptTestData.MutableClock(DateTimeOffset.UtcNow);
        await using var api = IndependentDemoApi(clock);
        var baseConfiguration = SeedConfiguration();
        await RunSeedAsync(api, baseConfiguration);

        var today = await AgendaTodayAsync(api);
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var blocks = scope.ServiceProvider.GetRequiredService<PersonalTimeBlockService>();
            foreach (var date in Enumerable.Range(1, 6).Select(today.AddDays)
                         .Where(x => x.DayOfWeek is >= DayOfWeek.Tuesday and <= DayOfWeek.Saturday))
                await blocks.CreateAsync(IndependentProfessionalId, new CreateTimeBlockInput(date, new TimeOnly(9, 0),
                    new TimeOnly(19, 0), "Férias"), CancellationToken.None);
        }

        var configuration = IndependentDemoConfiguration(baseConfiguration);
        await RunSeedAsync(api, configuration);
        clock.Now = clock.Now.AddDays(10);
        await RunSeedAsync(api, configuration);

        await using var db = Fixture.CreateContext();
        var active = await db.ContextBookings.Where(x => x.PersonalOwnerId == IndependentProfessionalId &&
                x.Status != ContextBookingStatus.Cancelado)
            .Select(x => new { x.StartsAtUtc, x.EndsAtUtc }).ToListAsync();
        var blocked = await db.Set<PersonalTimeBlock>().Where(x => x.OwnerId == IndependentProfessionalId).ToListAsync();
        Assert.Contains(blocked, x => x.Reason == "Férias" && x.Date < DateOnly.FromDateTime(clock.Now.UtcDateTime));
        Assert.All(blocked, block => Assert.DoesNotContain(active,
            booking => booking.StartsAtUtc < block.EndsAtUtc && booking.EndsAtUtc > block.StartsAtUtc));
    }

    [Fact]
    public async Task Independent_demo_receipt_at_nine_avoids_a_command_already_taken_by_an_earlier_off_grid_receipt()
    {
        var clock = new ManualReceiptTestData.MutableClock(DateTimeOffset.UtcNow);
        await using var api = IndependentDemoApi(clock);
        var configuration = IndependentDemoConfiguration(SeedConfiguration());
        await RunSeedAsync(api, configuration);

        var owner = IndependentProfessionalId;
        var nine = new TimeOnly(9, 0);
        var offGrid = new List<(Guid Id, DateOnly Date)>();
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var bookings = scope.ServiceProvider.GetRequiredService<ContextBookingService>();
            var today = DateOnly.FromDateTime(scope.ServiceProvider.GetRequiredService<AgendaClock>().LocalNow);
            var customer = await db.ContextCustomers.Where(x => x.PersonalOwnerId == owner).OrderBy(x => x.Email)
                .Select(x => x.Id).FirstAsync();
            var service = await db.ContextServices.Where(x => x.PersonalOwnerId == owner && x.Name == "Corte masculino")
                .Select(x => new { x.Id, x.DurationMinutes }).SingleAsync();
            foreach (var date in Enumerable.Range(1, 10).Select(today.AddDays)
                         .Where(x => x.DayOfWeek is >= DayOfWeek.Tuesday and <= DayOfWeek.Saturday))
            {
                if (!await db.ContextBookings.AnyAsync(x => x.PersonalOwnerId == owner && x.Date == date &&
                        x.StartTime == nine && x.Status != ContextBookingStatus.Cancelado))
                    await bookings.PersonalCreateAsync(owner, new CreateContextBookingInput(customer, service.Id, date, nine),
                        CancellationToken.None);
                db.ChangeTracker.Clear();
                var taken = await db.ContextBookings.Where(x => x.PersonalOwnerId == owner && x.Date == date &&
                        x.Status != ContextBookingStatus.Cancelado)
                    .Select(x => new { x.StartTime, x.EndTime }).ToListAsync();
                taken.AddRange(await db.Set<PersonalTimeBlock>().Where(x => x.OwnerId == owner && x.Date == date)
                    .Select(x => new { x.StartTime, x.EndTime }).ToListAsync());
                var free = Enumerable.Range(0, 120).Select(x => new TimeOnly(9, 5).AddMinutes(x * 5))
                    .Where(start => start.Minute is not (0 or 30))
                    .Select(start => (Start: start, End: start.AddMinutes(service.DurationMinutes)))
                    .Where(x => x.Start < x.End && x.End <= new TimeOnly(19, 0) &&
                        !taken.Any(t => t.StartTime < x.End && t.EndTime > x.Start))
                    .Select(x => (TimeOnly?)x.Start).FirstOrDefault();
                if (free is TimeOnly start)
                    offGrid.Add(((await bookings.PersonalCreateAsync(owner,
                        new CreateContextBookingInput(customer, service.Id, date, start), CancellationToken.None)).Id, date));
                db.ChangeTracker.Clear();
            }
        }
        Assert.NotEmpty(offGrid);

        clock.Now = clock.Now.AddDays(20);
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var bookings = scope.ServiceProvider.GetRequiredService<ContextBookingService>();
            var receipts = scope.ServiceProvider.GetRequiredService<ManualBookingReceiptService>();
            var stamp = await db.Users.Where(x => x.Id == owner).Select(x => x.SecurityStamp).SingleAsync();
            var credential = new PersonalExportCredential(owner, stamp ?? "", false, null, null);
            foreach (var (id, date) in offGrid)
            {
                await bookings.PersonalFinishAsync(owner, id, ContextBookingStatus.Concluido, CancellationToken.None);
                db.ChangeTracker.Clear();
                var booking = await db.ContextBookings.AsNoTracking().SingleAsync(x => x.Id == id);
                var customerName = await db.ContextCustomers.Where(x => x.Id == booking.CustomerId).Select(x => x.Name).SingleAsync();
                await receipts.ConfirmAsync(credential, id, new ConfirmManualBookingReceiptInput(
                    Guid.Parse($"82000000-0000-4000-8000-{date.DayNumber * 10:000000000000}"), "Personal", owner,
                    checked((long)(booking.Price * 100m)), booking.CustomerId, customerName, booking.ServiceId,
                    booking.ServiceName, "Pix", 0), CancellationToken.None);
            }
        }
        await RunSeedAsync(api, configuration);

        await using (var db = Fixture.CreateContext())
        {
            var dates = offGrid.Select(x => x.Date).ToList();
            var atNine = await db.ContextBookings.Where(x => x.PersonalOwnerId == owner && x.StartTime == nine &&
                    dates.Contains(x.Date) && x.Status == ContextBookingStatus.Concluido)
                .Select(x => x.Id).ToListAsync();
            var receipted = await db.Set<ManualBookingReceipt>().Where(x => x.PersonalOwnerId == owner)
                .Select(x => x.BookingId).ToListAsync();
            Assert.NotEmpty(atNine);
            Assert.All(offGrid, x => Assert.Contains(x.Id, receipted));
            Assert.Contains(atNine, receipted.Contains);
        }
    }

    private TestApi IndependentDemoApi(TimeProvider clock) => new(Fixture.ConnectionString, services =>
    {
        services.AddScoped<StagingSyntheticSeed>();
        services.RemoveAll<TimeProvider>();
        services.AddSingleton(clock);
    });

    private static IConfiguration IndependentDemoConfiguration(IConfiguration seed) => new ConfigurationBuilder()
        .AddConfiguration(seed)
        .AddInMemoryCollection([new KeyValuePair<string, string?>("SyntheticStaging:IndependentDemo", "true")])
        .Build();

    private static async Task<DateOnly> AgendaTodayAsync(TestApi api)
    {
        await using var scope = api.Services.CreateAsyncScope();
        return DateOnly.FromDateTime(scope.ServiceProvider.GetRequiredService<AgendaClock>().LocalNow);
    }

    private sealed record IndependentDemoCounts(Dictionary<DateOnly, int> PastByMonth, int StalePending, int Future,
        int Concluded, int NoShows, int Cancelled, int Receipts, int Expenses, int ExpensePayments, int Customers,
        int WorkingHours, bool ProfileAndPix)
    {
        public bool Equals(IndependentDemoCounts? other) => other is not null &&
            PastByMonth.OrderBy(x => x.Key).SequenceEqual(other.PastByMonth.OrderBy(x => x.Key)) &&
            (StalePending, Future, Concluded, NoShows, Cancelled, Receipts, Expenses, ExpensePayments, Customers, WorkingHours, ProfileAndPix) ==
            (other.StalePending, other.Future, other.Concluded, other.NoShows, other.Cancelled, other.Receipts, other.Expenses,
                other.ExpensePayments, other.Customers, other.WorkingHours, other.ProfileAndPix);

        public override int GetHashCode() => HashCode.Combine(Future, Concluded, Receipts, Expenses);
    }

    private async Task<IndependentDemoCounts> IndependentDemoAsync(DateTime now)
    {
        await using var db = Fixture.CreateContext();
        var owner = IndependentProfessionalId;
        var bookings = await db.ContextBookings.AsNoTracking().Where(x => x.PersonalOwnerId == owner).ToListAsync();
        var today = DateOnly.FromDateTime(now);
        return new(
            bookings.Where(x => x.Date < today).GroupBy(x => new DateOnly(x.Date.Year, x.Date.Month, 1))
                .ToDictionary(x => x.Key, x => x.Count()),
            bookings.Count(x => x.Status == ContextBookingStatus.Agendado && x.EndsAtUtc < now),
            bookings.Count(x => x.Status == ContextBookingStatus.Agendado && x.StartsAtUtc > now),
            bookings.Count(x => x.Status == ContextBookingStatus.Concluido),
            bookings.Count(x => x.Status == ContextBookingStatus.NaoCompareceu),
            bookings.Count(x => x.Status == ContextBookingStatus.Cancelado),
            await db.Set<ManualBookingReceipt>().CountAsync(x => x.PersonalOwnerId == owner),
            await db.Set<PersonalExpense>().CountAsync(x => x.PersonalOwnerId == owner),
            await db.Set<PersonalExpensePayment>().CountAsync(x => x.PersonalOwnerId == owner),
            await db.ContextCustomers.CountAsync(x => x.PersonalOwnerId == owner),
            await db.Set<ProfessionalWorkingHours>().CountAsync(x => x.UserId == owner),
            await db.Set<ProfessionalProfile>().AnyAsync(x => x.UserId == owner && x.Profession != null) &&
                await db.Set<ProfessionalPaymentSettings>().AnyAsync(x => x.UserId == owner));
    }

    private static async Task RunSeedAsync(TestApi api, IConfiguration configuration)
    {
        await using var scope = api.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<StagingSyntheticSeed>()
            .RunAsync(configuration, CancellationToken.None);
    }

    private static IConfiguration SeedConfiguration(params string[] keys)
    {
        static string Password() => "T!a9" + Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        var selected = keys.Length == 0
            ? KitAPasswordKeys.Concat(KitBPasswordKeys).Concat([IndependentProfessionalPasswordKey])
            : keys;
        return new ConfigurationBuilder().AddInMemoryCollection(
            selected.Select(key => new KeyValuePair<string, string?>("SyntheticStaging:" + key, Password()))).Build();
    }

    private static int DemoFutureBookings()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return 2 * Enumerable.Range(1, 10).Count(offset => today.AddDays(offset).DayOfWeek != DayOfWeek.Sunday);
    }

    private static string TestPassword() => "T!a9" + Convert.ToHexString(RandomNumberGenerator.GetBytes(24));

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

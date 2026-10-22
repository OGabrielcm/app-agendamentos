using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Models;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace Agendamentos.Api.Seed;

public sealed record StagingSeedGuardContext(string EnvironmentName, string? Enabled,
    string? RailwayProjectId, string? RailwayEnvironmentId, string? RailwayServiceId);

public static class StagingSyntheticSeedCommand
{
    public const string CommandName = "seed-staging";
    public const string ValidationCommandName = "validate-staging";
    public const string ConfirmationArgument = "--confirm-staging-synthetic";
    public const string ExpectedProjectId = "aaa85d4b-ac94-409f-a4e9-d33d550f1fe9";
    public const string ExpectedEnvironmentId = "aaaf302f-0be4-40c0-a56c-47df4449b394";
    public const string ExpectedServiceId = "24084704-4808-4ffb-9acc-3b7774a3da5e";
    public const string ExpectedDatabaseHost = "postgres.railway.internal";

    public static bool IsAllowed(string[] args, StagingSeedGuardContext context) =>
        args.Length == 2 && args[0] is CommandName or ValidationCommandName && args[1] == ConfirmationArgument &&
        string.Equals(context.EnvironmentName, Environments.Staging, StringComparison.Ordinal) &&
        string.Equals(context.Enabled, "true", StringComparison.OrdinalIgnoreCase) &&
        string.Equals(context.RailwayProjectId, ExpectedProjectId, StringComparison.Ordinal) &&
        string.Equals(context.RailwayEnvironmentId, ExpectedEnvironmentId, StringComparison.Ordinal) &&
        string.Equals(context.RailwayServiceId, ExpectedServiceId, StringComparison.Ordinal);

    public static StagingSeedGuardContext ReadContext(IConfiguration configuration, IHostEnvironment environment) =>
        new(environment.EnvironmentName, configuration["SyntheticStaging:Enabled"],
            Environment.GetEnvironmentVariable("RAILWAY_PROJECT_ID"),
            Environment.GetEnvironmentVariable("RAILWAY_ENVIRONMENT_ID"),
            Environment.GetEnvironmentVariable("RAILWAY_SERVICE_ID"));

    public static bool IsDatabaseConfigurationSafe(string? connectionString, string? expectedHost,
        string? assistantEnabled)
    {
        if (!bool.TryParse(assistantEnabled, out var enabled) || enabled ||
            string.IsNullOrWhiteSpace(connectionString) || string.IsNullOrWhiteSpace(expectedHost) ||
            !string.Equals(expectedHost, ExpectedDatabaseHost, StringComparison.OrdinalIgnoreCase)) return false;
        try
        {
            var actualHost = new NpgsqlConnectionStringBuilder(connectionString).Host;
            return string.Equals(actualHost, expectedHost, StringComparison.OrdinalIgnoreCase);
        }
        catch (ArgumentException) { return false; }
    }

    public static async Task<int> RunAsync(string[] args, StagingSyntheticSeed seed,
        IConfiguration configuration, IHostEnvironment environment, CancellationToken ct = default)
    {
        var guard = ReadContext(configuration, environment);
        if (!IsAllowed(args, guard))
        {
            Console.Error.WriteLine("Seed recusado: a confirmação e as guardas exatas de staging não foram atendidas.");
            return 2;
        }
        if (!IsDatabaseConfigurationSafe(configuration.GetConnectionString("Default"),
            configuration["SyntheticStaging:DatabaseHost"], configuration["AgendaAssistant:Enabled"]))
        {
            Console.Error.WriteLine("Seed recusado: IA precisa estar desligada e o PostgreSQL deve corresponder ao host de staging autorizado.");
            return 2;
        }

        if (args[0] == ValidationCommandName)
        {
            Console.WriteLine("Destino sintético de staging validado sem conexão ao banco.");
            return 0;
        }

        try
        {
            await seed.RunAsync(configuration, ct);
            Console.WriteLine("Seed sintético de staging concluído. Nenhuma credencial foi exibida.");
            return 0;
        }
        catch (Exception)
        {
            Console.Error.WriteLine("Seed sintético de staging interrompido. Confira a configuração e os registros de staging antes de repetir.");
            return 1;
        }
    }
}

public sealed class StagingSyntheticSeed(AppDbContext db, UserManager<Usuario> users,
    AgendaClock agendaClock, ContextBookingService personalBookings,
    CompanyBookingService companyBookings, TimeProvider clock)
{
    private const long AdvisoryLockKey = 5_601_090_683_053_010_125;
    private const string PilotReason = "Seed sintético autorizado para teste interno em staging.";
    private static readonly Guid CompletionMarkerId = Guid.Parse("80000000-0000-4000-8000-000000000001");
    private static readonly Guid KitBCompletionMarkerId = Guid.Parse("80000000-0000-4000-8000-000000000002");
    private static readonly Guid IndependentProfessionalCompletionMarkerId =
        Guid.Parse("80000000-0000-4000-8000-000000000003");
    private static readonly Guid IndependentProfessionalPaidCycleId =
        Guid.Parse("90000000-0000-4000-8000-000000000001");
    private const string IndependentProfessionalPaidCycleEvidence = "staging-sintetico-profissional-autonomo";
    private static readonly Guid ManagerPaidCycleId = Guid.Parse("90000000-0000-4000-8000-000000000002");
    private const string ManagerPaidCycleEvidence = "staging-sintetico-gestor";

    private static readonly AccountDefinition Manager = new(
        Guid.Parse("10000000-0000-4000-8000-000000000001"), "staging.manager@synthetic.invalid",
        "QA SINTÉTICO Staging Gestor", "SyntheticStaging:ManagerPassword");
    private static readonly AccountDefinition Professional = new(
        Guid.Parse("10000000-0000-4000-8000-000000000002"), "staging.professional@synthetic.invalid",
        "QA SINTÉTICO Staging Profissional", "SyntheticStaging:ProfessionalPassword");
    private static readonly AccountDefinition TesterOne = new(
        Guid.Parse("10000000-0000-4000-8000-000000000003"), "staging.tester-one@synthetic.invalid",
        "QA SINTÉTICO Staging Testador Um", "SyntheticStaging:TesterOnePassword");
    private static readonly AccountDefinition TesterTwo = new(
        Guid.Parse("10000000-0000-4000-8000-000000000004"), "staging.tester-two@synthetic.invalid",
        "QA SINTÉTICO Staging Testador Dois", "SyntheticStaging:TesterTwoPassword");
    private static readonly AccountDefinition KitBManager = new(
        Guid.Parse("10000000-0000-4000-8000-000000000005"), "staging.kitb.manager@synthetic.invalid",
        "QA SINTÉTICO Kit B Gestor", "SyntheticStaging:KitBManagerPassword");
    private static readonly AccountDefinition KitBProfessional = new(
        Guid.Parse("10000000-0000-4000-8000-000000000006"), "staging.kitb.professional@synthetic.invalid",
        "QA SINTÉTICO Kit B Profissional", "SyntheticStaging:KitBProfessionalPassword");
    private static readonly AccountDefinition KitBGuest = new(
        Guid.Parse("10000000-0000-4000-8000-000000000007"), "staging.kitb.guest@synthetic.invalid",
        "QA SINTÉTICO Kit B Convidado", "SyntheticStaging:KitBGuestPassword");
    private static readonly AccountDefinition IndependentProfessional = new(
        Guid.Parse("10000000-0000-4000-8000-000000000008"), "staging.independent.professional@synthetic.invalid",
        "QA SINTÉTICO Staging Profissional Autônomo", "SyntheticStaging:IndependentProfessionalPassword");

    private static readonly Guid CompanyId = Guid.Parse("20000000-0000-4000-8000-000000000001");
    private static readonly Guid SpaceId = Guid.Parse("30000000-0000-4000-8000-000000000001");

    private static readonly CustomerDefinition CompanyCustomer = new(
        Guid.Parse("50000000-0000-4000-8000-000000000001"), CompanyId, null, Manager.Id,
        "QA SINTÉTICO — Cliente Empresa", "staging.company-customer@synthetic.invalid", "00000000001");
    private static readonly CustomerDefinition TesterOneCustomer = new(
        Guid.Parse("50000000-0000-4000-8000-000000000002"), null, TesterOne.Id, TesterOne.Id,
        "QA SINTÉTICO — Cliente Testador Um", "staging.tester-one-customer@synthetic.invalid", "00000000002");
    private static readonly CustomerDefinition TesterTwoCustomer = new(
        Guid.Parse("50000000-0000-4000-8000-000000000003"), null, TesterTwo.Id, TesterTwo.Id,
        "QA SINTÉTICO — Cliente Testador Dois", "staging.tester-two-customer@synthetic.invalid", "00000000003");

    private static readonly ServiceDefinition CompanyService = new(
        Guid.Parse("60000000-0000-4000-8000-000000000001"), CompanyId, null,
        "QA SINTÉTICO — Atendimento empresa", 30, 0m);
    private static readonly ServiceDefinition TesterOneService = new(
        Guid.Parse("60000000-0000-4000-8000-000000000002"), null, TesterOne.Id,
        "QA SINTÉTICO — Atendimento testador um", 30, 0m);
    private static readonly ServiceDefinition TesterTwoService = new(
        Guid.Parse("60000000-0000-4000-8000-000000000003"), null, TesterTwo.Id,
        "QA SINTÉTICO — Atendimento testador dois", 30, 0m);

    private static readonly CompanyKit KitA = new(CompanyId, "QA SINTÉTICO — Empresa Staging",
        SpaceId, "QA SINTÉTICO — Sala de teste",
        Guid.Parse("40000000-0000-4000-8000-000000000001"), Guid.Parse("41000000-0000-4000-8000-000000000001"),
        "40000000", Manager, Professional, CompanyCustomer, CompanyService,
        Guid.Parse("70000000-0000-4000-8000-000000000001"), Guid.Parse("70000000-0000-4000-8000-000000000002"),
        Guid.Parse("70000000-0000-4000-8000-000000000003"), Guid.Parse("70000000-0000-4000-8000-000000000004"));

    private static readonly Guid KitBCompanyId = Guid.Parse("20000000-0000-4000-8000-000000000002");
    private static readonly CompanyKit KitB = new(KitBCompanyId, "QA SINTÉTICO — Empresa Kit B",
        Guid.Parse("30000000-0000-4000-8000-000000000002"), "QA SINTÉTICO — Sala Kit B",
        Guid.Parse("40000000-0000-4000-8000-000000000002"), Guid.Parse("41000000-0000-4000-8000-000000000002"),
        "42000000", KitBManager, KitBProfessional,
        new(Guid.Parse("50000000-0000-4000-8000-000000000004"), KitBCompanyId, null, KitBManager.Id,
            "QA SINTÉTICO — Cliente Empresa Kit B", "staging.kitb.company-customer@synthetic.invalid", "00000000004"),
        new(Guid.Parse("60000000-0000-4000-8000-000000000004"), KitBCompanyId, null,
            "QA SINTÉTICO — Atendimento empresa Kit B", 30, 0m),
        Guid.Parse("70000000-0000-4000-8000-000000000005"), Guid.Parse("70000000-0000-4000-8000-000000000006"),
        Guid.Parse("70000000-0000-4000-8000-000000000007"), Guid.Parse("70000000-0000-4000-8000-000000000008"));

    public async Task RunAsync(IConfiguration configuration, CancellationToken ct)
    {
        await db.Database.OpenConnectionAsync(ct);
        var lockAcquired = false;
        try
        {
            await db.Database.ExecuteSqlRawAsync($"SELECT pg_advisory_lock({AdvisoryLockKey})", ct);
            lockAcquired = true;

            if (!await IsCompletedAsync(CompletionMarkerId, "Staging.SeedConcluido", CompanyId, ct))
            {
                var passwords = ReadPasswords(configuration);

                await EnsureAccountAsync(Manager, passwords.Manager, ct);
                await EnsureAccountAsync(Professional, passwords.Professional, ct);
                await EnsureAccountAsync(TesterOne, passwords.TesterOne, ct);
                await EnsureAccountAsync(TesterTwo, passwords.TesterTwo, ct);

                await EnsureCompanyFoundationAsync(KitA, ct);
                await EnsureCustomerAsync(CompanyCustomer, ct);
                await EnsureCustomerAsync(TesterOneCustomer, ct);
                await EnsureCustomerAsync(TesterTwoCustomer, ct);
                await EnsureServiceAsync(CompanyService, Manager.Id, ct);
                await EnsureServiceAsync(TesterOneService, Manager.Id, ct);
                await EnsureServiceAsync(TesterTwoService, Manager.Id, ct);

                await EnsureCompanyBookingAsync(KitA, ct);
                await EnsurePersonalBookingAsync(TesterOne, TesterOneCustomer, TesterOneService, TimeOnly.FromTimeSpan(TimeSpan.FromHours(11)), ct);
                await EnsurePersonalBookingAsync(TesterTwo, TesterTwoCustomer, TesterTwoService, TimeOnly.FromTimeSpan(TimeSpan.FromHours(12)), ct);

                await MarkCompletedAsync(CompletionMarkerId, "Staging.SeedConcluido", Manager.Id, CompanyId,
                    "Seed sintético inicial aplicado.", ct);
            }

            if (!await IsCompletedAsync(KitBCompletionMarkerId, "Staging.KitBConcluido", KitBCompanyId, ct))
            {
                var passwords = ReadKitBPasswords(configuration);

                await EnsureAccountAsync(KitBManager, passwords.Manager, ct);
                await EnsureAccountAsync(KitBProfessional, passwords.Professional, ct);
                await EnsureAccountAsync(KitBGuest, passwords.Guest, ct);

                await EnsureCompanyFoundationAsync(KitB, ct);
                await EnsureCustomerAsync(KitB.Customer, ct);
                await EnsureServiceAsync(KitB.Service, KitBManager.Id, ct);
                await EnsureCompanyBookingAsync(KitB, ct);

                await MarkCompletedAsync(KitBCompletionMarkerId, "Staging.KitBConcluido", KitBManager.Id, KitBCompanyId,
                    "Kit B sintético aplicado.", ct);
            }

            if (!await IsIndependentProfessionalCompletedAsync(ct))
            {
                var password = ReadIndependentProfessionalPassword(configuration);
                await EnsureAccountAsync(IndependentProfessional, password, ct);
                await EnsureIndependentProfessionalHasNoCompanyAssociationAsync(ct);
                await MarkIndependentProfessionalCompletedAsync(ct);
            }

            await EnsurePaidCycleAsync(ManagerPaidCycleId, Manager.Id, ManagerPaidCycleEvidence, ct);
            await EnsurePaidCycleAsync(IndependentProfessionalPaidCycleId, IndependentProfessional.Id,
                IndependentProfessionalPaidCycleEvidence, ct);
        }
        finally
        {
            if (lockAcquired)
            {
                try { await db.Database.ExecuteSqlRawAsync($"SELECT pg_advisory_unlock({AdvisoryLockKey})", CancellationToken.None); }
                catch (Exception) { }
            }
            await db.Database.CloseConnectionAsync();
        }
    }

    private async Task<bool> IsCompletedAsync(Guid markerId, string action, Guid companyId, CancellationToken ct)
    {
        var marker = await db.AuditEvents.AsNoTracking().SingleOrDefaultAsync(x => x.Id == markerId, ct);
        if (marker is null) return false;
        if (marker.Action != action || marker.EmpresaId != companyId || marker.ResourceId != companyId)
            throw new InvalidOperationException("O marcador append-only do seed diverge.");
        return true;
    }

    private async Task MarkCompletedAsync(Guid markerId, string action, Guid actorId, Guid companyId,
        string reason, CancellationToken ct)
    {
        db.AuditEvents.Add(new AuditEvent
        {
            Id = markerId,
            ActorId = actorId,
            EmpresaId = companyId,
            Action = action,
            Reason = reason,
            ResourceId = companyId,
            OccurredAt = clock.GetUtcNow().UtcDateTime
        });
        await db.SaveChangesAsync(ct);
    }

    private async Task<bool> IsIndependentProfessionalCompletedAsync(CancellationToken ct)
    {
        var marker = await db.AuditEvents.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == IndependentProfessionalCompletionMarkerId, ct);
        if (marker is null) return false;
        if (marker.Action != "Staging.ProfissionalAutonomoConcluido" || marker.EmpresaId is not null ||
            marker.ActorId is not null || marker.ResourceId != IndependentProfessional.Id)
            throw new InvalidOperationException("O marcador append-only do profissional autônomo diverge.");
        return true;
    }

    private async Task MarkIndependentProfessionalCompletedAsync(CancellationToken ct)
    {
        db.AuditEvents.Add(new AuditEvent
        {
            Id = IndependentProfessionalCompletionMarkerId,
            Action = "Staging.ProfissionalAutonomoConcluido",
            ResourceId = IndependentProfessional.Id,
            OccurredAt = clock.GetUtcNow().UtcDateTime
        });
        await db.SaveChangesAsync(ct);
    }

    private async Task EnsureIndependentProfessionalHasNoCompanyAssociationAsync(CancellationToken ct)
    {
        var userId = IndependentProfessional.Id;
        var user = await db.Users.SingleAsync(x => x.Id == userId, ct);
        if (user.PendingInvitation || await db.Empresas.AnyAsync(x => x.ProprietarioId == userId, ct) ||
            await db.CompanyInvitations.AnyAsync(x => x.InviteeId == userId, ct) ||
            await db.VinculosEmpresa.AnyAsync(x => x.UsuarioId == userId, ct) ||
            await db.ContractedPeriods.AnyAsync(x => x.Invitation.InviteeId == userId, ct))
            throw new InvalidOperationException(
                "A conta profissional autônoma possui vínculo empresarial; nenhuma alteração foi aplicada.");
    }

    private async Task EnsurePaidCycleAsync(Guid cycleId, Guid ownerId, string evidence, CancellationToken ct)
    {
        var cycles = db.Set<SubscriptionPaidCycle>().IgnoreQueryFilters();
        var existing = await cycles.AsNoTracking().SingleOrDefaultAsync(x => x.Id == cycleId, ct);
        if (existing is not null)
        {
            if (existing.PersonalOwnerId != ownerId || existing.CompanyId is not null ||
                existing.Origin != PaidCycleOrigin.SyntheticTest || existing.EvidenceReference != evidence)
                throw new InvalidOperationException("O ciclo pago sintético existente diverge; nenhuma alteração foi aplicada.");
            return;
        }
        if (await cycles.AnyAsync(x => x.Origin == PaidCycleOrigin.SyntheticTest && x.EvidenceReference == evidence, ct))
            throw new InvalidOperationException("Existe um ciclo pago sintético fora do ID fixo.");
        var now = clock.GetUtcNow().UtcDateTime;
        db.Set<SubscriptionPaidCycle>().Add(new SubscriptionPaidCycle
        {
            Id = cycleId,
            PersonalOwnerId = ownerId,
            StartsAtUtc = now,
            EndsAtUtc = now.AddDays(365),
            RecordedAtUtc = now,
            Origin = PaidCycleOrigin.SyntheticTest,
            EvidenceReference = evidence
        });
        await db.SaveChangesAsync(ct);
    }

    private static KitBPasswordSet ReadKitBPasswords(IConfiguration configuration)
    {
        var values = new[]
        {
            configuration[KitBManager.PasswordKey], configuration[KitBProfessional.PasswordKey],
            configuration[KitBGuest.PasswordKey]
        };
        if (values.Any(x => !IsAcceptablePassword(x)))
            throw new InvalidOperationException("As três senhas sintéticas do Kit B precisam estar configuradas em variáveis privadas.");
        return new(values[0]!, values[1]!, values[2]!);
    }

    private static PasswordSet ReadPasswords(IConfiguration configuration)
    {
        var values = new[]
        {
            configuration[Manager.PasswordKey], configuration[Professional.PasswordKey],
            configuration[TesterOne.PasswordKey], configuration[TesterTwo.PasswordKey]
        };
        if (values.Any(x => !IsAcceptablePassword(x)))
            throw new InvalidOperationException("As quatro senhas sintéticas precisam estar configuradas em variáveis privadas.");
        return new(values[0]!, values[1]!, values[2]!, values[3]!);
    }

    private static string ReadIndependentProfessionalPassword(IConfiguration configuration)
    {
        var password = configuration[IndependentProfessional.PasswordKey];
        if (!IsAcceptablePassword(password))
            throw new InvalidOperationException(
                "A senha sintética do profissional autônomo precisa estar configurada em variável privada.");
        return password!;
    }

    private static bool IsAcceptablePassword(string? password) => password is { Length: >= 12 } &&
        password.Any(char.IsUpper) && password.Any(char.IsLower) && password.Any(char.IsDigit) &&
        password.Any(c => !char.IsLetterOrDigit(c));

    private async Task EnsureAccountAsync(AccountDefinition definition, string password, CancellationToken ct)
    {
        var existingById = await db.Users.SingleOrDefaultAsync(x => x.Id == definition.Id, ct);
        var existingByEmail = await users.FindByEmailAsync(definition.Email);
        if (existingById is null && existingByEmail is null)
        {
            var user = new Usuario
            {
                Id = definition.Id,
                UserName = definition.Email,
                Email = definition.Email,
                Nome = definition.Name,
                AccessEnabled = true,
                PendingInvitation = false,
                CanManageUsers = false,
                LockoutEnabled = true
            };
            var result = await users.CreateAsync(user, password);
            if (!result.Succeeded) throw new InvalidOperationException("Identity recusou a criação da conta sintética.");
            return;
        }

        if (existingById is null || existingByEmail is null || existingById.Id != existingByEmail.Id ||
            existingById.Email != definition.Email || existingById.UserName != definition.Email ||
            existingById.CanManageUsers)
            throw new InvalidOperationException("Uma identidade sintética existente diverge; nenhuma conta foi alterada.");
    }

    private async Task EnsureCompanyFoundationAsync(CompanyKit kit, CancellationToken ct)
    {
        var existing = await db.Empresas.SingleOrDefaultAsync(x => x.Id == kit.CompanyId, ct);
        if (existing is null)
        {
            if (await db.Empresas.AnyAsync(x => x.ProprietarioId == kit.Manager.Id && x.Nome == kit.CompanyName, ct))
                throw new InvalidOperationException("Existe uma empresa homônima fora dos IDs sintéticos fixos.");
            existing = new Empresa
            {
                Id = kit.CompanyId,
                ProprietarioId = kit.Manager.Id,
                Nome = kit.CompanyName,
                LimiteEspacos = 5,
                AssinaturaAtiva = false,
                PilotoAtivo = true,
                ModoCatalogo = ModoCatalogo.Centralizado
            };
            db.Empresas.Add(existing);
            AddAudit(kit.CompanyAuditId, kit.Manager.Id, kit.CompanyId, "Empresa.Criada", kit.CompanyId);
            AddAudit(kit.PilotAuditId, null, kit.CompanyId, "Empresa.PilotoAtivado", kit.CompanyId, PilotReason);
            await db.SaveChangesAsync(ct);
        }
        else if (existing.ProprietarioId != kit.Manager.Id || existing.Nome != kit.CompanyName || !existing.PilotoAtivo)
            throw new InvalidOperationException("A empresa sintética existente diverge; nenhuma alteração foi aplicada.");

        await EnsureSpaceAsync(kit, ct);
        await EnsureProfessionalAgreementAsync(kit, ct);
    }

    private async Task EnsureSpaceAsync(CompanyKit kit, CancellationToken ct)
    {
        var space = await db.EspacosEmpresa.SingleOrDefaultAsync(x => x.Id == kit.SpaceId, ct);
        if (space is null)
        {
            if (await db.EspacosEmpresa.AnyAsync(x => x.EmpresaId == kit.CompanyId && x.Nome == kit.SpaceName, ct))
                throw new InvalidOperationException("Existe um espaço homônimo fora dos IDs sintéticos fixos.");
            space = new EspacoEmpresa { Id = kit.SpaceId, EmpresaId = kit.CompanyId, Nome = kit.SpaceName, Ativo = true };
            db.EspacosEmpresa.Add(space);
            AddAudit(kit.SpaceAuditId, kit.Manager.Id, kit.CompanyId, "Espaco.Criado", kit.SpaceId);
            await db.SaveChangesAsync(ct);
        }
        else if (space.EmpresaId != kit.CompanyId || space.Nome != kit.SpaceName || !space.Ativo)
            throw new InvalidOperationException("O espaço sintético existente diverge; nenhuma alteração foi aplicada.");
    }

    private async Task EnsureProfessionalAgreementAsync(CompanyKit kit, CancellationToken ct)
    {
        var invitation = await db.CompanyInvitations.SingleOrDefaultAsync(x => x.Id == kit.InvitationId, ct);
        if (invitation is null)
        {
            if (await db.CompanyInvitations.AnyAsync(x => x.CompanyId == kit.CompanyId && x.InviteeId == kit.Professional.Id, ct) ||
                await db.VinculosEmpresa.AnyAsync(x => x.EmpresaId == kit.CompanyId && x.UsuarioId == kit.Professional.Id, ct))
                throw new InvalidOperationException("Já existe um vínculo empresarial fora dos IDs sintéticos fixos.");
            var now = clock.GetUtcNow().UtcDateTime;
            invitation = new CompanyInvitation
            {
                Id = kit.InvitationId,
                CompanyId = kit.CompanyId,
                InviteeId = kit.Professional.Id,
                Role = PapelVinculo.Profissional,
                Status = InvitationStatus.Accepted,
                CreatedAtUtc = now,
                ExpiresAtUtc = now.AddDays(7),
                ResolvedAtUtc = now,
                Periods = Enumerable.Range(0, 7).Select(day => new ContractedPeriod
                {
                    Id = kit.PeriodId(day),
                    SpaceId = kit.SpaceId,
                    DayOfWeek = day,
                    StartsAt = TimeOnly.FromTimeSpan(TimeSpan.FromHours(8)),
                    EndsAt = TimeOnly.FromTimeSpan(TimeSpan.FromHours(18))
                }).ToList()
            };
            db.CompanyInvitations.Add(invitation);
            db.VinculosEmpresa.Add(new VinculoEmpresa
            {
                Id = kit.MembershipId,
                EmpresaId = kit.CompanyId,
                UsuarioId = kit.Professional.Id,
                Papel = PapelVinculo.Profissional,
                Estado = EstadoVinculo.Ativo,
                AcceptedInvitationId = kit.InvitationId
            });
            AddAudit(kit.InvitationAuditId, kit.Professional.Id, kit.CompanyId, "ConviteEmpresa.Accepted", kit.InvitationId);
            await db.SaveChangesAsync(ct);
            return;
        }

        var membership = await db.VinculosEmpresa.SingleOrDefaultAsync(x => x.EmpresaId == kit.CompanyId &&
            x.UsuarioId == kit.Professional.Id, ct);
        var periods = await db.ContractedPeriods.Where(x => x.InvitationId == kit.InvitationId)
            .OrderBy(x => x.DayOfWeek).ToArrayAsync(ct);
        if (invitation.CompanyId != kit.CompanyId || invitation.InviteeId != kit.Professional.Id ||
            invitation.Role != PapelVinculo.Profissional || invitation.Status != InvitationStatus.Accepted ||
            membership is null || membership.Id != kit.MembershipId ||
            membership.Papel != PapelVinculo.Profissional || membership.Estado != EstadoVinculo.Ativo ||
            membership.AcceptedInvitationId != kit.InvitationId || periods.Length != 7 ||
            periods.Where((period, index) => period.Id != kit.PeriodId(index) ||
                period.DayOfWeek != index || period.SpaceId != kit.SpaceId ||
                period.StartsAt != TimeOnly.FromTimeSpan(TimeSpan.FromHours(8)) ||
                period.EndsAt != TimeOnly.FromTimeSpan(TimeSpan.FromHours(18))).Any())
            throw new InvalidOperationException("O acordo profissional sintético existente diverge; nenhuma alteração foi aplicada.");
    }

    private async Task EnsureCustomerAsync(CustomerDefinition definition, CancellationToken ct)
    {
        var existing = await db.ContextCustomers.SingleOrDefaultAsync(x => x.Id == definition.Id, ct);
        var natural = db.ContextCustomers.Where(x => x.Email == definition.Email &&
            x.CompanyId == definition.CompanyId && x.PersonalOwnerId == definition.PersonalOwnerId);
        var byNaturalKey = await natural.ToArrayAsync(ct);
        if (existing is null)
        {
            if (byNaturalKey.Length != 0)
                throw new InvalidOperationException("Existe um cliente sintético homônimo fora do ID fixo.");
            existing = new ContextCustomer
            {
                Id = definition.Id,
                CompanyId = definition.CompanyId,
                PersonalOwnerId = definition.PersonalOwnerId,
                RegisteredById = definition.RegisteredById,
                Name = definition.Name,
                Email = definition.Email,
                Mobile = definition.Mobile,
                Active = true
            };
            db.ContextCustomers.Add(existing);
            AddAudit(CustomerAuditId(definition.Id), definition.RegisteredById,
                definition.CompanyId, "ClienteContextual.Criado", definition.Id);
            await db.SaveChangesAsync(ct);
            return;
        }

        if (byNaturalKey.Length != 1 || byNaturalKey[0].Id != definition.Id ||
            existing.CompanyId != definition.CompanyId || existing.PersonalOwnerId != definition.PersonalOwnerId ||
            existing.RegisteredById != definition.RegisteredById || existing.Name != definition.Name ||
            existing.Email != definition.Email || existing.Mobile != definition.Mobile || !existing.Active)
            throw new InvalidOperationException("O cliente sintético existente diverge; nenhuma alteração foi aplicada.");
    }

    private async Task EnsureServiceAsync(ServiceDefinition definition, Guid companyActorId, CancellationToken ct)
    {
        var existing = await db.ContextServices.SingleOrDefaultAsync(x => x.Id == definition.Id, ct);
        var byNaturalKey = await db.ContextServices.Where(x => x.Name == definition.Name &&
            x.CompanyId == definition.CompanyId && x.PersonalOwnerId == definition.PersonalOwnerId).ToArrayAsync(ct);
        if (existing is null)
        {
            if (byNaturalKey.Length != 0)
                throw new InvalidOperationException("Existe um serviço sintético homônimo fora do ID fixo.");
            existing = new ContextService
            {
                Id = definition.Id,
                CompanyId = definition.CompanyId,
                PersonalOwnerId = definition.PersonalOwnerId,
                Name = definition.Name,
                DurationMinutes = definition.DurationMinutes,
                Price = definition.Price,
                Active = true
            };
            db.ContextServices.Add(existing);
            AddAudit(ServiceAuditId(definition.Id),
                definition.PersonalOwnerId ?? companyActorId, definition.CompanyId,
                "ServicoContextual.Criado", definition.Id);
            await db.SaveChangesAsync(ct);
            return;
        }

        if (byNaturalKey.Length != 1 || byNaturalKey[0].Id != definition.Id ||
            existing.CompanyId != definition.CompanyId || existing.PersonalOwnerId != definition.PersonalOwnerId ||
            existing.Name != definition.Name || existing.DurationMinutes != definition.DurationMinutes ||
            existing.Price != definition.Price || !existing.Active)
            throw new InvalidOperationException("O serviço sintético existente diverge; nenhuma alteração foi aplicada.");
    }

    private async Task EnsureCompanyBookingAsync(CompanyKit kit, CancellationToken ct)
    {
        var existing = await db.ContextBookings.Where(x => x.CompanyId == kit.CompanyId &&
            (x.CustomerId == kit.Customer.Id || x.IdentityCustomerId == kit.Customer.Id)).ToArrayAsync(ct);
        if (existing.Length > 0)
        {
            if (existing.Length != 1 || !Matches(existing[0], kit.Customer, kit.Service,
                kit.Professional.Id, kit.CompanyId, kit.SpaceId))
                throw new InvalidOperationException("O atendimento sintético empresarial existente diverge; nenhuma alteração foi aplicada.");
            return;
        }

        for (var day = 1; day <= 45; day++)
        {
            var date = DateOnly.FromDateTime(agendaClock.LocalNow).AddDays(day);
            try
            {
                await companyBookings.CreateAsync(kit.Manager.Id, kit.CompanyId, new CreateCompanyBookingInput(
                    kit.Customer.Id, kit.Service.Id, kit.Professional.Id, kit.SpaceId, date,
                    TimeOnly.FromTimeSpan(TimeSpan.FromHours(10)), false), ct);
                return;
            }
            catch (BusinessException error) when (RetryBooking(error)) { }
        }
        throw new InvalidOperationException("Não foi possível encontrar um horário livre para o atendimento sintético empresarial.");
    }

    private async Task EnsurePersonalBookingAsync(AccountDefinition actor,
        CustomerDefinition customer, ServiceDefinition service, TimeOnly start, CancellationToken ct)
    {
        var existing = await db.ContextBookings.Where(x => x.PersonalOwnerId == actor.Id &&
            (x.CustomerId == customer.Id || x.IdentityCustomerId == customer.Id)).ToArrayAsync(ct);
        if (existing.Length > 0)
        {
            if (existing.Length != 1 || !Matches(existing[0], customer, service, actor.Id, null, null))
                throw new InvalidOperationException("O atendimento sintético particular existente diverge; nenhuma alteração foi aplicada.");
            return;
        }

        for (var day = 1; day <= 60; day++)
        {
            var date = DateOnly.FromDateTime(agendaClock.LocalNow).AddDays(day);
            try
            {
                await personalBookings.PersonalCreateAsync(actor.Id,
                    new CreateContextBookingInput(customer.Id, service.Id, date, start), ct);
                return;
            }
            catch (BusinessException error) when (RetryBooking(error)) { }
        }
        throw new InvalidOperationException("Não foi possível encontrar um horário livre para o atendimento sintético particular.");
    }

    private static bool Matches(ContextBooking booking, CustomerDefinition customer,
        ServiceDefinition service, Guid professionalId, Guid? companyId, Guid? spaceId) =>
        booking.CustomerId == customer.Id && booking.IdentityCustomerId == customer.Id &&
        booking.ProfessionalId == professionalId && booking.CompanyId == companyId &&
        booking.PersonalOwnerId == customer.PersonalOwnerId && booking.SpaceId == spaceId &&
        booking.ServiceId == service.Id && booking.ServiceName == service.Name &&
        booking.DurationMinutes == service.DurationMinutes && booking.Price == service.Price &&
        booking.Status is ContextBookingStatus.Agendado or ContextBookingStatus.Concluido or
            ContextBookingStatus.Cancelado or ContextBookingStatus.NaoCompareceu;

    private static bool RetryBooking(BusinessException error) => error.Status == 409 && error.Code is
        "HORARIO_INDISPONIVEL" or "HORARIO_EM_PROPOSTA" or "HORARIO_CONTRATADO" or
        "HORARIO_INVALIDO" or "ESPACO_RESERVADO" or "LIMITE_AGENDAMENTOS";

    private void AddAudit(Guid id, Guid? actorId, Guid? companyId, string action,
        Guid resourceId, string? reason = null)
    {
        db.AuditEvents.Add(new AuditEvent
        {
            Id = id,
            ActorId = actorId,
            EmpresaId = companyId,
            Action = action,
            Reason = reason,
            ResourceId = resourceId,
            OccurredAt = clock.GetUtcNow().UtcDateTime
        });
    }

    private static Guid CustomerAuditId(Guid customerId) =>
        new(customerId.ToByteArray().Select((value, index) => index < 4 ? (byte)(value ^ 0xA5) : value).ToArray());

    private static Guid ServiceAuditId(Guid serviceId) =>
        new(serviceId.ToByteArray().Select((value, index) => index < 4 ? (byte)(value ^ 0x5A) : value).ToArray());

    private sealed record AccountDefinition(Guid Id, string Email, string Name, string PasswordKey);
    private sealed record PasswordSet(string Manager, string Professional, string TesterOne, string TesterTwo);
    private sealed record KitBPasswordSet(string Manager, string Professional, string Guest);
    private sealed record CompanyKit(Guid CompanyId, string CompanyName, Guid SpaceId, string SpaceName,
        Guid InvitationId, Guid MembershipId, string PeriodPrefix, AccountDefinition Manager,
        AccountDefinition Professional, CustomerDefinition Customer, ServiceDefinition Service,
        Guid CompanyAuditId, Guid PilotAuditId, Guid SpaceAuditId, Guid InvitationAuditId)
    {
        public Guid PeriodId(int day) => Guid.Parse($"{PeriodPrefix}-0000-4000-8000-{day + 10:000000000000}");
    }
    private sealed record CustomerDefinition(Guid Id, Guid? CompanyId, Guid? PersonalOwnerId,
        Guid RegisteredById, string Name, string Email, string Mobile);
    private sealed record ServiceDefinition(Guid Id, Guid? CompanyId, Guid? PersonalOwnerId,
        string Name, int DurationMinutes, decimal Price);
}

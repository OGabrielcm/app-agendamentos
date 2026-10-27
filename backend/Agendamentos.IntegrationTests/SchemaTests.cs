using Agendamentos.Api.Data;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Models;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Agendamentos.IntegrationTests;

public sealed class SchemaTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    [Theory]
    [InlineData("20260924224030_TrackBookingScheduleConcurrency")]
    [InlineData("0")]
    public async Task RetirementCannotBeReversedAndLeavesDatabaseUntouched(string target)
    {
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("20260928152848_RetireLegacyPrototype");
        var migrations = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        var error = await Assert.ThrowsAsync<NotSupportedException>(() => db.GetService<IMigrator>().MigrateAsync(target));
        Assert.Contains("não permite reversão", error.Message);
        Assert.Equal(migrations, (await db.Database.GetAppliedMigrationsAsync()).ToArray());
        Assert.Equal(0, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM information_schema.tables
            WHERE table_schema = 'public' AND table_name = 'Agendamentos'
            """).SingleAsync());
        Assert.Equal(3, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM pg_constraint
            WHERE conname IN ('excl_v2_profissional', 'excl_v2_espaco', 'excl_v2_cliente_empresa')
            """).SingleAsync());
    }

    [Fact]
    public async Task CompanyOnboardingLinkBindingCannotBeDropped()
    {
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("20260928233740_AddCompanyOnboardingLinks");
        var migrations = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        var error = await Assert.ThrowsAsync<NotSupportedException>(() => db.GetService<IMigrator>()
            .MigrateAsync("20260928185229_AddCompanyPilotAccess"));
        Assert.Contains("vínculo dos links empresariais", error.Message);
        Assert.Equal(migrations, (await db.Database.GetAppliedMigrationsAsync()).ToArray());
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'AccountLinks'
              AND column_name = 'CompanyInvitationId'
            """).SingleAsync());
    }

    [Fact]
    public async Task LocalCommunicationHistoryCannotBeDropped()
    {
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("20260929013012_AddLocalCommunicationOutbox");
        var migrations = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        var error = await Assert.ThrowsAsync<NotSupportedException>(() => db.GetService<IMigrator>()
            .MigrateAsync("20260928233740_AddCompanyOnboardingLinks"));
        Assert.Contains("fila e a caixa de testes", error.Message);
        Assert.Equal(migrations, (await db.Database.GetAppliedMigrationsAsync()).ToArray());
        Assert.Equal(2, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM information_schema.tables
            WHERE table_schema = 'public' AND table_name IN ('NotificationJobs', 'LocalInboxEntries')
            """).SingleAsync());
        Assert.Equal(6, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM pg_constraint
            WHERE conname LIKE 'CK_NotificationJob_%'
            """).SingleAsync());
    }

    [Fact]
    public async Task BookingProposalDecisionsCannotBeDropped()
    {
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("20260929054601_AddBookingChangeProposals");
        var migrations = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        var error = await Assert.ThrowsAsync<NotSupportedException>(() => db.GetService<IMigrator>()
            .MigrateAsync("20260929013012_AddLocalCommunicationOutbox"));
        Assert.Contains("propostas e decisões", error.Message);
        Assert.Equal(migrations, (await db.Database.GetAppliedMigrationsAsync()).ToArray());
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM information_schema.tables
            WHERE table_schema = 'public' AND table_name = 'PropostasMudancaAtendimento'
            """).SingleAsync());
        Assert.Equal(3, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM pg_constraint
            WHERE conname IN ('excl_proposta_profissional', 'excl_proposta_espaco',
                              'excl_proposta_cliente_empresa')
            """).SingleAsync());
    }

    [Fact]
    public async Task ProposalNotificationHistoryCannotBeDropped()
    {
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("20260929071359_AddBookingProposalNotifications");
        var migrations = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        var error = await Assert.ThrowsAsync<NotSupportedException>(() => db.GetService<IMigrator>()
            .MigrateAsync("20260929054601_AddBookingChangeProposals"));
        Assert.Contains("vínculo histórico", error.Message);
        Assert.Equal(migrations, (await db.Database.GetAppliedMigrationsAsync()).ToArray());
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'NotificationJobs'
              AND column_name = 'ProposalId'
            """).SingleAsync());
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM pg_constraint
            WHERE conname = 'CK_NotificationJob_Proposal'
            """).SingleAsync());
    }

    [Fact]
    public async Task BookingTransferOriginsCannotBeDropped()
    {
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("20260929092606_AddBookingTransferOrigins");
        var migrations = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        var error = await Assert.ThrowsAsync<NotSupportedException>(() => db.GetService<IMigrator>()
            .MigrateAsync("20260929071359_AddBookingProposalNotifications"));
        Assert.Contains("origem histórica", error.Message);
        Assert.Equal(migrations, (await db.Database.GetAppliedMigrationsAsync()).ToArray());
        Assert.Equal(2, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'PropostasMudancaAtendimento'
              AND column_name IN ('OriginalProfessionalId', 'OriginalSpaceId')
            """).SingleAsync());
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM pg_constraint
            WHERE conname = 'CK_PropostaAtendimento_Origem'
            """).SingleAsync());
    }

    [Fact]
    public async Task CompanyAgreementHistoryCannotBeDropped()
    {
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("20260929123723_AddCompanyAgreementChanges");
        var migrations = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        var error = await Assert.ThrowsAsync<NotSupportedException>(() => db.GetService<IMigrator>()
            .MigrateAsync("20260929092606_AddBookingTransferOrigins"));
        Assert.Contains("histórico das alterações de acordo", error.Message);
        Assert.Equal(migrations, (await db.Database.GetAppliedMigrationsAsync()).ToArray());
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'ConvitesEmpresa'
              AND column_name = 'ReplacesInvitationId'
            """).SingleAsync());
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM pg_constraint
            WHERE conname = 'FK_ConvitesEmpresa_ConvitesEmpresa_ReplacesInvitationId'
            """).SingleAsync());
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task MembershipExitHistoryCannotBeDropped()
    {
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("20260929183135_AddCompanyMembershipExits");
        var migrations = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        var error = await Assert.ThrowsAsync<NotSupportedException>(() => db.GetService<IMigrator>()
            .MigrateAsync("20260929123723_AddCompanyAgreementChanges"));
        Assert.Contains("histórico das solicitações de saída", error.Message);
        Assert.Equal(migrations, (await db.Database.GetAppliedMigrationsAsync()).ToArray());
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM information_schema.tables
            WHERE table_schema = 'public' AND table_name = 'SolicitacoesSaidaVinculo'
            """).SingleAsync());
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM pg_constraint
            WHERE conname = 'CK_SaidaVinculo_Estado'
            """).SingleAsync());
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM pg_indexes
            WHERE schemaname = 'public' AND tablename = 'SolicitacoesSaidaVinculo'
              AND indexname = 'IX_SolicitacoesSaidaVinculo_MembershipId'
            """).SingleAsync());
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task CustomerReviewHistoryCannotBeDropped()
    {
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("20261002143730_AddCustomerDuplicateReviews");
        var migrations = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        var error = await Assert.ThrowsAsync<NotSupportedException>(() => db.GetService<IMigrator>()
            .MigrateAsync("20260929183135_AddCompanyMembershipExits"));
        Assert.Contains("revisões de clientes", error.Message);
        Assert.Equal(migrations, (await db.Database.GetAppliedMigrationsAsync()).ToArray());
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM information_schema.tables
            WHERE table_schema = 'public' AND table_name = 'RevisoesClientesSemelhantes'
            """).SingleAsync());
        Assert.Equal(4, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM pg_constraint
            WHERE conname LIKE 'CK_RevisaoClientes_%'
            """).SingleAsync());
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task TransferOriginMigrationBackfillsExistingProposal()
    {
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connection).Options);
        const string baselineMigration = "20260929071359_AddBookingProposalNotifications";
        await db.GetService<IMigrator>().MigrateAsync(baselineMigration);
        await using var historical = HistoricalMigrationModel.CreateContext(connection,
            HistoricalMigrationModel.Target(db, baselineMigration));
        var actor = new Usuario
        {
            Id = Guid.NewGuid(),
            Nome = "Conta histórica",
            UserName = "historico-proposta-conta@example.test",
            NormalizedUserName = "HISTORICO-PROPOSTA-CONTA@EXAMPLE.TEST",
            Email = "historico-proposta-conta@example.test",
            NormalizedEmail = "HISTORICO-PROPOSTA-CONTA@EXAMPLE.TEST",
            SecurityStamp = Guid.NewGuid().ToString("N")
        };
        HistoricalMigrationModel.AddRow(historical, typeof(Usuario).FullName!, actor);
        var customer = new ContextCustomer
        {
            PersonalOwnerId = actor.Id,
            RegisteredById = actor.Id,
            Name = "Cliente histórico",
            Email = "historico-proposta@example.test",
            Mobile = "11999999999"
        };
        var service = new ContextService
        {
            PersonalOwnerId = actor.Id,
            Name = "Consulta histórica",
            DurationMinutes = 30,
            Price = 40m
        };
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(4));
        var booking = new ContextBooking
        {
            PersonalOwnerId = actor.Id,
            ProfessionalId = actor.Id,
            CustomerId = customer.Id,
            ServiceId = service.Id,
            Customer = customer,
            Service = service,
            ServiceName = service.Name,
            DurationMinutes = service.DurationMinutes,
            Price = service.Price,
            Date = date,
            StartTime = new(10, 0),
            EndTime = new(10, 30),
            StartsAtUtc = date.ToDateTime(new(10, 0), DateTimeKind.Utc),
            EndsAtUtc = date.ToDateTime(new(10, 30), DateTimeKind.Utc),
            CreatedAtUtc = DateTime.UtcNow
        };
        HistoricalMigrationModel.AddRow(historical, typeof(ContextCustomer).FullName!, customer);
        HistoricalMigrationModel.AddRow(historical, typeof(ContextService).FullName!, service);
        HistoricalMigrationModel.AddRow(historical, typeof(ContextBooking).FullName!, booking);
        await historical.SaveChangesAsync();
        var proposalId = Guid.NewGuid();
        Assert.Equal(1, await historical.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "PropostasMudancaAtendimento"
              ("Id", "BookingId", "PersonalOwnerId", "CustomerId", "ProfessionalId",
               "Date", "StartTime", "EndTime", "StartsAtUtc", "EndsAtUtc",
               "OriginalDate", "OriginalStartTime", "OriginalEndTime",
               "OriginalStartsAtUtc", "OriginalEndsAtUtc", "Status", "CreatedAtUtc", "ExpiresAtUtc")
            SELECT {proposalId}, "Id", "PersonalOwnerId", "CustomerId", "ProfessionalId",
                   "Date", "StartTime", "EndTime", "StartsAtUtc", "EndsAtUtc",
                   "Date", "StartTime", "EndTime", "StartsAtUtc", "EndsAtUtc",
                   'Pending', now(), now() + interval '1 hour'
            FROM "AgendamentosContextuais" WHERE "Id" = {booking.Id}
            """));
        await db.Database.MigrateAsync();
        var proposal = await db.BookingChangeProposals.SingleAsync(x => x.Id == proposalId);
        Assert.Equal(proposal.ProfessionalId, proposal.OriginalProfessionalId);
        Assert.Null(proposal.OriginalSpaceId);
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task MigrationsAreIdempotentAndMatchTheCurrentModel()
    {
        await using var db = Fixture.CreateContext();
        await db.Database.MigrateAsync();
        var applied = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        Assert.Contains(applied, x => x.EndsWith("InitialCreate", StringComparison.Ordinal));
        Assert.Contains(applied, x => x.EndsWith("RetireLegacyPrototype", StringComparison.Ordinal));
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*)::int AS \"Value\" FROM pg_extension WHERE extname = 'btree_gist'").SingleAsync());
    }

    [Fact]
    public async Task RetiredPrototypeHasNoTablesOrGlobalUserRole()
    {
        await using var db = Fixture.CreateContext();
        var oldTables = await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM information_schema.tables
            WHERE table_schema = 'public' AND table_name IN
              ('Agendamentos', 'Clientes', 'Prestadores', 'Servicos', 'ServicoDisponibilidades')
            """).SingleAsync();
        var oldColumns = await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'AspNetUsers'
              AND column_name IN ('Papel', 'PrestadorId')
            """).SingleAsync();
        Assert.Equal(0, oldTables);
        Assert.Equal(0, oldColumns);
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM information_schema.tables
            WHERE table_schema = 'public' AND table_name = 'AspNetUsers'
            """).SingleAsync());
    }
}

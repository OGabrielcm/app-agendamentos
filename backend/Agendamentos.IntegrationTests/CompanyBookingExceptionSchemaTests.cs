using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class CompanyBookingExceptionSchemaTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task CreationAndItsDecisionCommitTogetherWithoutBookingOrHold()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var proposal = await Create(scope, data);
        await using var db = Fixture.CreateContext();
        var stored = await db.CompanyBookingExceptionProposals.SingleAsync();
        var decision = await db.CompanyBookingExceptionDecisions.SingleAsync();
        Assert.Equal(proposal.Id, stored.Id);
        Assert.Equal(CompanyBookingExceptionStatus.AwaitingBoth, stored.Status);
        Assert.Equal(stored.FactsDigest, decision.FactsDigest);
        Assert.Equal(stored.FactsDigest, CompanyBookingExceptionDigests.Facts(stored));
        Assert.Equal(DateTimeKind.Utc, stored.StartsAtUtc.Kind);
        Assert.Equal(DateTimeKind.Utc, stored.EndsAtUtc.Kind);
        Assert.Equal(DateTimeKind.Utc, stored.CreatedAtUtc.Kind);
        Assert.Null(decision.ObservedIdentityReviewId);
        Assert.Empty(await db.ContextBookings.ToArrayAsync());
        Assert.Empty(await db.BookingChangeProposals.ToArrayAsync());
        var indexes = await db.Database.SqlQuery<string>($"""
            SELECT indexdef AS "Value" FROM pg_indexes WHERE tablename = 'PropostasExcecaoAgenda'
            """).ToArrayAsync();
        Assert.DoesNotContain(indexes, x => x.Contains("EXCLUDE", StringComparison.OrdinalIgnoreCase));
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task ProposalWithoutCreationProofRollsBack()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var proposal = await Facts(scope, data);
        var error = await Record.ExceptionAsync(async () =>
        {
            await using var db = Fixture.CreateContext();
            db.CompanyBookingExceptionProposals.Add(proposal);
            await db.SaveChangesAsync();
        });
        Assert.Equal(PostgresErrorCodes.CheckViolation, Provider(error).SqlState);
        await using var read = Fixture.CreateContext();
        Assert.Empty(await read.CompanyBookingExceptionProposals.ToArrayAsync());
    }

    [Theory]
    [InlineData("price")]
    [InlineData("digest")]
    [InlineData("owner")]
    [InlineData("delete")]
    [InlineData("decisionDigest")]
    [InlineData("decisionDelete")]
    public async Task DirectSqlCannotRewriteOrDeleteConsentHistory(string mutation)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var proposal = await Create(scope, data);
        await using var db = Fixture.CreateContext();
        var error = await Record.ExceptionAsync(async () =>
        {
            switch (mutation)
            {
                case "price": await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "PropostasExcecaoAgenda" SET "Price" = 99.99 WHERE "Id" = {proposal.Id}"""); break;
                case "digest": await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "PropostasExcecaoAgenda" SET "FactsDigest" = {new string('C', 64)} WHERE "Id" = {proposal.Id}"""); break;
                case "owner": await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "PropostasExcecaoAgenda" SET "OwnerIdAtCreation" = {scope.Professional.Id} WHERE "Id" = {proposal.Id}"""); break;
                case "delete": await db.Database.ExecuteSqlInterpolatedAsync($"""DELETE FROM "PropostasExcecaoAgenda" WHERE "Id" = {proposal.Id}"""); break;
                case "decisionDigest": await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "DecisoesExcecaoAgenda" SET "FactsDigest" = {new string('C', 64)} WHERE "ProposalId" = {proposal.Id}"""); break;
                case "decisionDelete": await db.Database.ExecuteSqlInterpolatedAsync($"""DELETE FROM "DecisoesExcecaoAgenda" WHERE "ProposalId" = {proposal.Id}"""); break;
            }
        });
        Assert.Equal(PostgresErrorCodes.CheckViolation, Provider(error).SqlState);
        Assert.Equal(proposal.FactsDigest, await db.CompanyBookingExceptionProposals.Select(x => x.FactsDigest).SingleAsync());
        Assert.Single(await db.CompanyBookingExceptionDecisions.ToArrayAsync());
    }

    [Fact]
    public async Task DuplicateActorCommandRollsBackTheSecondProposal()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var first = await Create(scope, data);
        await using var read = Fixture.CreateContext();
        var original = await read.CompanyBookingExceptionDecisions.SingleAsync();
        var second = await Facts(scope, data);
        var decision = Decision(second, scope, CompanyBookingExceptionDecisionKind.Create, second.CreatedAtUtc);
        decision.CommandId = original.CommandId;
        var error = await Record.ExceptionAsync(async () =>
        {
            await using var db = Fixture.CreateContext();
            db.Add(second);
            db.Add(decision);
            await db.SaveChangesAsync();
        });
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Provider(error).SqlState);
        Assert.Equal(first.Id, await read.CompanyBookingExceptionProposals.Select(x => x.Id).SingleAsync());
        Assert.Single(await read.CompanyBookingExceptionDecisions.ToArrayAsync());
    }

    [Fact]
    public async Task WithdrawingBeforeAnyAcceptanceIsAValidImmutableTerminal()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var created = await Create(scope, data);
        await using (var db = Fixture.CreateContext())
        {
            var proposal = await db.CompanyBookingExceptionProposals.SingleAsync();
            var now = proposal.CreatedAtUtc.AddMinutes(1);
            proposal.Status = CompanyBookingExceptionStatus.Withdrawn;
            proposal.TerminalAtUtc = proposal.TerminalCausalAtUtc = now;
            var decision = Decision(proposal, scope, CompanyBookingExceptionDecisionKind.Withdraw, now);
            decision.ToStatus = CompanyBookingExceptionStatus.Withdrawn;
            db.Add(decision);
            await db.SaveChangesAsync();
        }
        await using var read = Fixture.CreateContext();
        var terminal = await read.CompanyBookingExceptionProposals.SingleAsync();
        Assert.Null(terminal.ProfessionalAcceptedAtUtc);
        Assert.Null(terminal.OwnerAcceptedAtUtc);
        Assert.Equal(created.FactsDigest, terminal.FactsDigest);
        var error = await Record.ExceptionAsync(() => read.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "PropostasExcecaoAgenda" SET "TerminalAtUtc" = "TerminalAtUtc" + interval '1 minute'
            WHERE "Id" = {terminal.Id}
            """));
        Assert.Equal(PostgresErrorCodes.CheckViolation, Provider(error).SqlState);
    }

    [Fact]
    public async Task ExpirationKeepsCausalStartSeparateFromItsLateRecording()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        await Create(scope, data);
        await using var db = Fixture.CreateContext();
        var proposal = await db.CompanyBookingExceptionProposals.SingleAsync();
        proposal.Status = CompanyBookingExceptionStatus.Expired;
        proposal.TerminalCausalAtUtc = proposal.StartsAtUtc;
        proposal.TerminalAtUtc = proposal.StartsAtUtc.AddDays(1);
        db.Add(new CompanyBookingExceptionDecision
        {
            ProposalId = proposal.Id,
            Kind = CompanyBookingExceptionDecisionKind.Expire,
            FactsDigest = proposal.FactsDigest,
            FromStatus = CompanyBookingExceptionStatus.AwaitingBoth,
            ToStatus = CompanyBookingExceptionStatus.Expired,
            CausalAtUtc = proposal.StartsAtUtc,
            RecordedAtUtc = proposal.TerminalAtUtc.Value
        });
        await db.SaveChangesAsync();
        var expiration = await db.CompanyBookingExceptionDecisions.SingleAsync(x => x.Kind == CompanyBookingExceptionDecisionKind.Expire);
        Assert.Equal(proposal.StartsAtUtc, expiration.CausalAtUtc);
        Assert.True(expiration.RecordedAtUtc > expiration.CausalAtUtc);
        Assert.Null(expiration.ActorId);
        Assert.Null(expiration.CommandId);
    }

    [Theory]
    [InlineData("missingDecision")]
    [InlineData("wrongDigest")]
    [InlineData("wrongSide")]
    [InlineData("falseIdentityWitness")]
    public async Task MissingOrContradictoryDecisionsLeaveThePendingProposalUnchanged(string mutation)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var created = await Create(scope, data);
        var error = await Record.ExceptionAsync(async () =>
        {
            await using var db = Fixture.CreateContext();
            var proposal = await db.CompanyBookingExceptionProposals.SingleAsync();
            var now = proposal.CreatedAtUtc.AddMinutes(1);
            proposal.Status = CompanyBookingExceptionStatus.AwaitingProfessional;
            proposal.OwnerAcceptedAtUtc = now;
            if (mutation != "missingDecision")
            {
                var decision = Decision(proposal, scope, CompanyBookingExceptionDecisionKind.AcceptCompany, now);
                decision.ToStatus = CompanyBookingExceptionStatus.AwaitingProfessional;
                if (mutation == "wrongDigest") decision.FactsDigest = new('C', 64);
                if (mutation == "wrongSide") decision.ActedAsOwner = false;
                if (mutation == "falseIdentityWitness") decision.ObservedIdentityReviewId = Guid.NewGuid();
                db.Add(decision);
            }
            await db.SaveChangesAsync();
        });
        Assert.Equal(PostgresErrorCodes.CheckViolation, Provider(error).SqlState);
        await using var read = Fixture.CreateContext();
        var stored = await read.CompanyBookingExceptionProposals.SingleAsync();
        Assert.Equal(CompanyBookingExceptionStatus.AwaitingBoth, stored.Status);
        Assert.Equal(created.FactsDigest, stored.FactsDigest);
        Assert.Single(await read.CompanyBookingExceptionDecisions.ToArrayAsync());
    }

    [Theory]
    [InlineData(true, true, null)]
    [InlineData(false, true, null)]
    [InlineData(true, false, null)]
    [InlineData(false, false, null)]
    [InlineData(true, true, "state")]
    [InlineData(false, true, "actor")]
    [InlineData(true, true, "price")]
    public async Task EffectuationNeedsBothExplicitAcceptancesAndTheFinancialOrigin(bool ownerFirst, bool includeSnapshot, string? corruption)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        await Create(scope, data, corruption == "state" ? "Known" : "Unknown");
        await using (var first = Fixture.CreateContext())
        {
            var proposal = await first.CompanyBookingExceptionProposals.SingleAsync();
            var now = proposal.CreatedAtUtc.AddMinutes(1);
            if (ownerFirst) proposal.OwnerAcceptedAtUtc = now;
            else proposal.ProfessionalAcceptedAtUtc = now;
            proposal.Status = ownerFirst ? CompanyBookingExceptionStatus.AwaitingProfessional : CompanyBookingExceptionStatus.AwaitingOwner;
            first.Add(Acceptance(proposal, scope, !ownerFirst, CompanyBookingExceptionStatus.AwaitingBoth, proposal.Status, now));
            await first.SaveChangesAsync();
        }
        var error = await Record.ExceptionAsync(async () =>
        {
            await using var db = Fixture.CreateContext();
            await using var transaction = await db.Database.BeginTransactionAsync();
            var proposal = await db.CompanyBookingExceptionProposals.SingleAsync();
            var from = proposal.Status;
            var now = proposal.CreatedAtUtc.AddMinutes(2);
            if (ownerFirst) proposal.ProfessionalAcceptedAtUtc = now;
            else proposal.OwnerAcceptedAtUtc = now;
            var booking = new ContextBooking
            {
                CompanyId = proposal.CompanyId,
                ProfessionalId = proposal.ProfessionalId,
                SpaceId = proposal.SpaceId,
                CustomerId = proposal.CustomerId,
                IdentityCustomerId = proposal.IdentityCustomerId,
                ServiceId = proposal.ServiceId,
                ServiceName = proposal.ServiceName,
                DurationMinutes = proposal.DurationMinutes,
                Price = proposal.Price,
                Date = proposal.Date,
                StartTime = proposal.StartTime,
                EndTime = proposal.EndTime,
                StartsAtUtc = proposal.StartsAtUtc,
                EndsAtUtc = proposal.EndsAtUtc,
                CreatedAtUtc = now
            };
            proposal.Status = CompanyBookingExceptionStatus.Effective;
            proposal.TerminalAtUtc = proposal.TerminalCausalAtUtc = now;
            proposal.BookingId = booking.Id;
            var acceptance = Acceptance(proposal, scope, ownerFirst, from, proposal.Status, now);
            var effectuation = Acceptance(proposal, scope, ownerFirst, from, proposal.Status, now);
            effectuation.Kind = CompanyBookingExceptionDecisionKind.Effectivate;
            effectuation.CommandId = null;
            effectuation.PayloadHash = null;
            effectuation.TriggeredByDecisionId = acceptance.Id;
            db.AddRange(booking, acceptance, effectuation);
            if (includeSnapshot)
                db.Add(new BookingFinancialSnapshot
                {
                    BookingId = booking.Id,
                    State = BookingFinancialState.Unknown,
                    OriginalServiceDate = proposal.Date,
                    PriceCents = checked((long)(proposal.Price * 100m)) + (corruption == "price" ? 1 : 0),
                    CompanyId = proposal.CompanyId,
                    OriginalProfessionalId = proposal.ProfessionalId,
                    MembershipId = proposal.MembershipId,
                    AgreementInvitationId = proposal.RootInvitationId,
                    CapturedById = corruption == "actor" ? scope.Professional.Id : acceptance.ActorId!.Value,
                    CapturedAtUtc = now
                });
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        });
        await using var read = Fixture.CreateContext();
        var stored = await read.CompanyBookingExceptionProposals.SingleAsync();
        if (includeSnapshot && corruption is null)
        {
            Assert.Null(error);
            Assert.Equal(CompanyBookingExceptionStatus.Effective, stored.Status);
            Assert.Equal(4, await read.CompanyBookingExceptionDecisions.CountAsync());
            Assert.Single(await read.ContextBookings.ToArrayAsync());
            Assert.Single(await read.Set<BookingFinancialSnapshot>().ToArrayAsync());
        }
        else
        {
            Assert.Equal(PostgresErrorCodes.CheckViolation, Provider(error).SqlState);
            Assert.Equal(ownerFirst ? CompanyBookingExceptionStatus.AwaitingProfessional : CompanyBookingExceptionStatus.AwaitingOwner, stored.Status);
            Assert.Equal(2, await read.CompanyBookingExceptionDecisions.CountAsync());
            Assert.Empty(await read.ContextBookings.ToArrayAsync());
            Assert.Empty(await read.Set<BookingFinancialSnapshot>().ToArrayAsync());
        }
    }

    private static CompanyBookingExceptionDecision Acceptance(CompanyBookingExceptionProposal proposal,
        ManualReceiptTestData.Scope scope, bool professional, CompanyBookingExceptionStatus from,
        CompanyBookingExceptionStatus to, DateTime now)
    {
        var decision = Decision(proposal, scope, professional ? CompanyBookingExceptionDecisionKind.AcceptProfessional :
            CompanyBookingExceptionDecisionKind.AcceptCompany, now);
        decision.ActorId = professional ? scope.Professional.Id : scope.Owner.Id;
        decision.ActedAsProfessional = professional;
        decision.ActedAsOwner = !professional;
        decision.FromStatus = from;
        decision.ToStatus = to;
        return decision;
    }

    [Theory]
    [InlineData("customer")]
    [InlineData("identity")]
    [InlineData("service")]
    [InlineData("space")]
    [InlineData("membership")]
    [InlineData("head")]
    [InlineData("root")]
    public async Task CreationCannotImportFactsFromAnotherCompany(string field)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        using var foreign = await data.Company(api);
        var proposal = await Facts(scope, data);
        switch (field)
        {
            case "customer": proposal.CustomerId = proposal.IdentityCustomerId = foreign.CustomerId; break;
            case "identity": proposal.IdentityCustomerId = foreign.CustomerId; break;
            case "service": proposal.ServiceId = foreign.ServiceId; break;
            case "space": proposal.SpaceId = foreign.SpaceId!.Value; break;
            case "membership": proposal.MembershipId = foreign.MembershipId!.Value; break;
            case "head": proposal.CurrentInvitationId = foreign.AgreementId!.Value; break;
            case "root": proposal.RootInvitationId = foreign.AgreementId!.Value; break;
        }
        proposal.FactsDigest = CompanyBookingExceptionDigests.Facts(proposal);
        var error = await Record.ExceptionAsync(async () =>
        {
            await using var db = Fixture.CreateContext();
            db.Add(proposal);
            db.Add(Decision(proposal, scope, CompanyBookingExceptionDecisionKind.Create, proposal.CreatedAtUtc));
            await db.SaveChangesAsync();
        });
        Assert.Equal(PostgresErrorCodes.CheckViolation, Provider(error).SqlState);
        await using var read = Fixture.CreateContext();
        Assert.Empty(await read.CompanyBookingExceptionProposals.ToArrayAsync());
        Assert.Empty(await read.CompanyBookingExceptionDecisions.ToArrayAsync());
    }

    [Fact]
    public async Task StoredConsentPreventsDestructiveMigrationRollback()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var proposal = await Create(scope, data);
        await using var db = Fixture.CreateContext();
        var error = await Record.ExceptionAsync(() => db.GetService<IMigrator>()
            .MigrateAsync("20261008221200_AddCustomerIdentityMerges"));
        Assert.Equal(PostgresErrorCodes.RaiseException, Provider(error).SqlState);
        Assert.Equal(proposal.FactsDigest, await db.CompanyBookingExceptionProposals.Select(x => x.FactsDigest).SingleAsync());
        Assert.Single(await db.CompanyBookingExceptionDecisions.ToArrayAsync());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
    }

    [Fact]
    public async Task NewStoragePreservesFilledIdentityAndFinancialBaselineAndCanBeRemovedWhileEmpty()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Personal(api);
        await data.Paid(scope.Owner.Id, null);
        var bookingId = await data.Book(scope, "10:00");
        var preview = await ManualReceiptTestData.Preview(scope.Owner, bookingId);
        var receipt = await ManualReceiptTestData.Confirm(scope.Owner, bookingId,
            ManualReceiptTestData.Input(preview, scope.Owner, "Personal"));
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var migrated = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
        const string previous = "20261008221200_AddCustomerIdentityMerges";
        await migrated.GetService<IMigrator>().MigrateAsync(previous);
        await using var historical = HistoricalMigrationModel.CreateContext(connection,
            HistoricalMigrationModel.Target(migrated, previous));
        Dictionary<string, object?> bookingValues;
        Dictionary<string, object?> snapshotValues;
        Dictionary<string, object?> receiptValues;
        await using (var source = Fixture.CreateContext())
        {
            var user = await source.Users.SingleAsync(x => x.Id == scope.Owner.Id);
            var customer = await source.ContextCustomers.SingleAsync(x => x.Id == scope.CustomerId);
            var service = await source.ContextServices.SingleAsync(x => x.Id == scope.ServiceId);
            var booking = await source.ContextBookings.SingleAsync(x => x.Id == bookingId);
            var snapshot = await source.Set<BookingFinancialSnapshot>().SingleAsync(x => x.BookingId == bookingId);
            var storedReceipt = await source.Set<ManualBookingReceipt>().SingleAsync(x => x.Id == receipt.Id);
            bookingValues = Values(source, booking);
            snapshotValues = Values(source, snapshot);
            receiptValues = Values(source, storedReceipt);
            HistoricalMigrationModel.AddRow(historical, typeof(Usuario).FullName!, user);
            HistoricalMigrationModel.AddRow(historical, typeof(ContextCustomer).FullName!, customer);
            HistoricalMigrationModel.AddRow(historical, typeof(ContextService).FullName!, service);
            HistoricalMigrationModel.AddRow(historical, typeof(ContextBooking).FullName!, booking);
            HistoricalMigrationModel.AddRow(historical, typeof(BookingFinancialSnapshot).FullName!, snapshot);
            HistoricalMigrationModel.AddRow(historical, typeof(ManualBookingReceipt).FullName!, storedReceipt);
            await historical.SaveChangesAsync();
        }
        await migrated.Database.MigrateAsync();
        Assert.Empty(await migrated.CompanyBookingExceptionProposals.ToArrayAsync());
        Assert.Empty(await migrated.CompanyBookingExceptionDecisions.ToArrayAsync());
        EqualValues(bookingValues, Values(migrated, await migrated.ContextBookings.SingleAsync()));
        EqualValues(snapshotValues, Values(migrated, await migrated.Set<BookingFinancialSnapshot>().SingleAsync()));
        EqualValues(receiptValues, Values(migrated, await migrated.Set<ManualBookingReceipt>().SingleAsync()));
        await migrated.GetService<IMigrator>().MigrateAsync(previous);
        Assert.Single(await migrated.ContextBookings.ToArrayAsync());
        Assert.Single(await migrated.Set<ManualBookingReceipt>().ToArrayAsync());
        await migrated.Database.MigrateAsync();
        Assert.Empty(await migrated.Database.GetPendingMigrationsAsync());
        Assert.False(migrated.Database.HasPendingModelChanges());
    }

    private static Dictionary<string, object?> Values<TEntity>(AppDbContext db, TEntity row) where TEntity : class =>
        db.Entry(row).Properties.ToDictionary(x => x.Metadata.Name, x => x.CurrentValue);

    private static void EqualValues(Dictionary<string, object?> expected, Dictionary<string, object?> actual)
    {
        Assert.Equal(expected.Keys.Order(), actual.Keys.Order());
        foreach (var pair in expected) Assert.Equal(pair.Value, actual[pair.Key]);
    }

    private async Task<CompanyBookingExceptionProposal> Create(ManualReceiptTestData.Scope scope, ManualReceiptTestData data,
        string financialState = "Unknown")
    {
        var proposal = await Facts(scope, data);
        proposal.FinancialTermsState = financialState;
        proposal.FactsDigest = CompanyBookingExceptionDigests.Facts(proposal);
        await using var db = Fixture.CreateContext();
        db.Add(proposal);
        db.Add(Decision(proposal, scope, CompanyBookingExceptionDecisionKind.Create, proposal.CreatedAtUtc));
        await db.SaveChangesAsync();
        await db.Entry(proposal).ReloadAsync();
        return proposal;
    }

    private async Task<CompanyBookingExceptionProposal> Facts(ManualReceiptTestData.Scope scope, ManualReceiptTestData data)
    {
        await using var db = Fixture.CreateContext();
        var service = await db.ContextServices.SingleAsync(x => x.Id == scope.ServiceId);
        var starts = scope.Date.ToDateTime(new TimeOnly(19, 0), DateTimeKind.Utc);
        var proposal = new CompanyBookingExceptionProposal
        {
            CompanyId = scope.CompanyId!.Value,
            ProfessionalId = scope.Professional.Id,
            MembershipId = scope.MembershipId!.Value,
            CurrentInvitationId = scope.AgreementId!.Value,
            RootInvitationId = scope.AgreementId.Value,
            OwnerIdAtCreation = scope.Owner.Id,
            CustomerId = scope.CustomerId,
            IdentityCustomerId = scope.CustomerId,
            SpaceId = scope.SpaceId!.Value,
            ServiceId = scope.ServiceId,
            ServiceName = service.Name,
            DurationMinutes = service.DurationMinutes,
            Price = service.Price,
            Date = scope.Date,
            StartTime = new(19, 0),
            EndTime = new TimeOnly(19, 0).AddMinutes(service.DurationMinutes),
            TimeZoneId = "Etc/UTC",
            StartsAtUtc = starts,
            EndsAtUtc = starts.AddMinutes(service.DurationMinutes),
            FinancialTermsState = "Unknown",
            PreviewDigest = new('A', 64),
            FactsDigest = string.Empty,
            CreatedById = scope.Owner.Id,
            CreatedAtUtc = CompanyBookingExceptionDigests.PersistedInstant(data.Clock.Now.UtcDateTime)
        };
        proposal.FactsDigest = CompanyBookingExceptionDigests.Facts(proposal);
        return proposal;
    }

    private static CompanyBookingExceptionDecision Decision(CompanyBookingExceptionProposal proposal,
        ManualReceiptTestData.Scope scope, CompanyBookingExceptionDecisionKind kind, DateTime now) => new()
        {
            ProposalId = proposal.Id,
            Kind = kind,
            ActorId = scope.Owner.Id,
            CommandId = Guid.NewGuid(),
            PayloadHash = new('B', 64),
            FactsDigest = proposal.FactsDigest,
            ActedAsOwner = true,
            ObservedOwnerId = scope.Owner.Id,
            ObservedMembershipId = scope.MembershipId,
            ObservedCurrentInvitationId = scope.AgreementId,
            ObservedRootInvitationId = scope.AgreementId,
            FromStatus = CompanyBookingExceptionStatus.AwaitingBoth,
            ToStatus = CompanyBookingExceptionStatus.AwaitingBoth,
            CausalAtUtc = now,
            RecordedAtUtc = now
        };

    private static PostgresException Provider(Exception? error)
    {
        Assert.NotNull(error);
        for (Exception? current = error; current is not null; current = current.InnerException)
            if (current is PostgresException provider) return provider;
        throw new Xunit.Sdk.XunitException("A recusa esperada não veio do PostgreSQL: " + error.GetType().Name);
    }
}

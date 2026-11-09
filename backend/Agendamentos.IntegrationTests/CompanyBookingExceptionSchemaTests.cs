using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Companies;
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
    [InlineData(true, true, "foreignVersion")]
    public async Task EffectuationNeedsBothExplicitAcceptancesAndTheFinancialOrigin(bool ownerFirst, bool includeSnapshot, string? corruption)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        using var unrelated = corruption == "foreignVersion" ? await data.Company(api, true) : null;
        Guid? foreignVersion = null;
        if (unrelated is not null)
        {
            await using var versionDb = Fixture.CreateContext();
            foreignVersion = await versionDb.Set<FinancialTermsVersion>().Where(x => x.MembershipId == unrelated.MembershipId)
                .Select(x => x.Id).SingleAsync();
        }
        await Create(scope, data, corruption == "state" ? "Known" : "Unknown");
        await FirstAcceptance(scope, ownerFirst);
        var error = await Record.ExceptionAsync(() => Effectuate(scope, ownerFirst, includeSnapshot, corruption, foreignVersion));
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

    private async Task FirstAcceptance(ManualReceiptTestData.Scope scope, bool ownerFirst)
    {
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
    }

    private async Task Effectuate(ManualReceiptTestData.Scope scope, bool ownerFirst, bool includeSnapshot, string? corruption,
        Guid? foreignVersion = null)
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
        {
            var version = foreignVersion is Guid versionId
                ? await db.Set<FinancialTermsVersion>().AsNoTracking().SingleAsync(x => x.Id == versionId) : null;
            db.Add(new BookingFinancialSnapshot
            {
                BookingId = booking.Id,
                State = version is null ? BookingFinancialState.Unknown : BookingFinancialState.Known,
                FinancialTermsVersionId = version?.Id,
                FinancialTermsVersionNumber = version?.VersionNumber,
                FinancialTermsEffectiveFrom = version?.EffectiveFrom,
                RequiresAbsenceApproval = version?.RequiresAbsenceApproval,
                Currency = version?.Currency,
                RentCents = version?.RentCents,
                RentPeriod = version?.RentPeriod,
                CommissionPercent = version?.CommissionPercent,
                CommissionBasis = version?.CommissionBasis,
                SettlementPeriod = version?.SettlementPeriod,
                OriginalServiceDate = proposal.Date,
                PriceCents = checked((long)(proposal.Price * 100m)) + (corruption == "price" ? 1 : 0),
                CompanyId = proposal.CompanyId,
                OriginalProfessionalId = proposal.ProfessionalId,
                MembershipId = proposal.MembershipId,
                AgreementInvitationId = proposal.RootInvitationId,
                CapturedById = corruption == "actor" ? scope.Professional.Id : acceptance.ActorId!.Value,
                CapturedAtUtc = now
            });
        }
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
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
        var migrations = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        var script = db.GetService<IMigrator>().GenerateScript("20261017204052_AddCompanyBookingExceptionProposals",
            "20261017144749_AddCompanyPaidCycleAdministration", MigrationsSqlGenerationOptions.NoTransactions);
        Exception? error;
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            error = await Record.ExceptionAsync(() => db.Database.ExecuteSqlRawAsync(script));
            await transaction.RollbackAsync();
        }
        Assert.Equal(PostgresErrorCodes.RaiseException, Provider(error).SqlState);
        Assert.Equal(proposal.FactsDigest, await db.CompanyBookingExceptionProposals.Select(x => x.FactsDigest).SingleAsync());
        Assert.Single(await db.CompanyBookingExceptionDecisions.ToArrayAsync());
        Assert.Equal(migrations, (await db.Database.GetAppliedMigrationsAsync()).ToArray());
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
        var expenseResponse = await scope.Owner.Client.PostAsJsonAsync("/api/v2/particular/despesas", new
        {
            commandId = Guid.NewGuid(),
            amountCents = 9901L,
            occurrenceDate = DateOnly.FromDateTime(DateTime.UtcNow),
            category = "Baseline financeiro",
            description = "Despesa pessoal anterior à M2"
        });
        Assert.Equal(HttpStatusCode.OK, expenseResponse.StatusCode);
        var expense = (await expenseResponse.Content.ReadFromJsonAsync<PersonalExpenseDto>())!;
        Assert.Equal(HttpStatusCode.OK, (await scope.Owner.Client.PostAsJsonAsync(
            $"/api/v2/particular/despesas/{expense.Id}/marcar-paga", new { commandId = Guid.NewGuid() })).StatusCode);
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var migrated = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
        const string previous = "20261017144749_AddCompanyPaidCycleAdministration";
        await migrated.GetService<IMigrator>().MigrateAsync(previous);
        await using var historical = HistoricalMigrationModel.CreateContext(connection,
            HistoricalMigrationModel.Target(migrated, previous));
        Dictionary<string, object?> bookingValues;
        Dictionary<string, object?> snapshotValues;
        Dictionary<string, object?> receiptValues;
        Dictionary<string, object?> expenseValues;
        Dictionary<string, object?> paymentValues;
        await using (var source = Fixture.CreateContext())
        {
            var user = await source.Users.SingleAsync(x => x.Id == scope.Owner.Id);
            var customer = await source.ContextCustomers.SingleAsync(x => x.Id == scope.CustomerId);
            var service = await source.ContextServices.SingleAsync(x => x.Id == scope.ServiceId);
            var booking = await source.ContextBookings.SingleAsync(x => x.Id == bookingId);
            var snapshot = await source.Set<BookingFinancialSnapshot>().SingleAsync(x => x.BookingId == bookingId);
            var storedReceipt = await source.Set<ManualBookingReceipt>().SingleAsync(x => x.Id == receipt.Id);
            var storedExpense = await source.Set<PersonalExpense>().SingleAsync(x => x.Id == expense.Id);
            var storedPayment = await source.Set<PersonalExpensePayment>().SingleAsync(x => x.ExpenseId == expense.Id);
            expenseValues = Values(source, storedExpense);
            paymentValues = Values(source, storedPayment);
            paymentValues[nameof(PersonalExpensePayment.PaidOn)] = null;
            bookingValues = Values(source, booking);
            snapshotValues = Values(source, snapshot);
            receiptValues = Values(source, storedReceipt);
            HistoricalMigrationModel.AddRow(historical, typeof(Usuario).FullName!, user);
            HistoricalMigrationModel.AddRow(historical, typeof(ContextCustomer).FullName!, customer);
            HistoricalMigrationModel.AddRow(historical, typeof(ContextService).FullName!, service);
            HistoricalMigrationModel.AddRow(historical, typeof(ContextBooking).FullName!, booking);
            HistoricalMigrationModel.AddRow(historical, typeof(BookingFinancialSnapshot).FullName!, snapshot);
            HistoricalMigrationModel.AddRow(historical, typeof(ManualBookingReceipt).FullName!, storedReceipt);
            HistoricalMigrationModel.AddRow(historical, typeof(PersonalExpense).FullName!, storedExpense);
            HistoricalMigrationModel.AddRow(historical, typeof(PersonalExpensePayment).FullName!, storedPayment);
            await historical.SaveChangesAsync();
        }
        await migrated.GetService<IMigrator>().MigrateAsync(migrated.Database.GetMigrations()
            .TakeWhile(x => x != "20261104191048_AddAccountMessageQueue").Last());
        Assert.Empty(await migrated.CompanyBookingExceptionProposals.ToArrayAsync());
        Assert.Empty(await migrated.CompanyBookingExceptionDecisions.ToArrayAsync());
        EqualValues(bookingValues, Values(migrated, await migrated.ContextBookings.SingleAsync()));
        EqualValues(snapshotValues, Values(migrated, await migrated.Set<BookingFinancialSnapshot>().SingleAsync()));
        EqualValues(receiptValues, Values(migrated, await migrated.Set<ManualBookingReceipt>().SingleAsync()));
        EqualValues(expenseValues, Values(migrated, await migrated.Set<PersonalExpense>().SingleAsync()));
        EqualValues(paymentValues, Values(migrated, await migrated.Set<PersonalExpensePayment>()
            .FromSqlRaw("SELECT *, NULL::date AS \"PaidOn\" FROM \"PersonalExpensePayments\"").SingleAsync()));
        await migrated.GetService<IMigrator>().MigrateAsync(previous);
        Assert.Single(await migrated.ContextBookings.Select(x => x.Id).ToArrayAsync());
        Assert.Single(await migrated.Set<ManualBookingReceipt>().Select(x => x.Id).ToArrayAsync());
        EqualValues(expenseValues, Values(migrated, await migrated.Set<PersonalExpense>().SingleAsync()));
        EqualValues(paymentValues, Values(migrated, await migrated.Set<PersonalExpensePayment>()
            .FromSqlRaw("SELECT *, NULL::date AS \"PaidOn\" FROM \"PersonalExpensePayments\"").SingleAsync()));
        await migrated.Database.MigrateAsync();
        Assert.Empty(await migrated.Database.GetPendingMigrationsAsync());
        Assert.False(migrated.Database.HasPendingModelChanges());
        EqualValues(paymentValues, Values(migrated, await migrated.Set<PersonalExpensePayment>().SingleAsync()));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task IdentityMergeInventoriesM2AndOnlyChangesItsProjectionAtTheSameInstant(bool keepOriginal, bool terminal)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var review = await Duplicate(scope);
        var other = new[] { review.FirstCustomer.Id, review.SecondCustomer.Id }.Single(x => x != scope.CustomerId);
        var survivor = keepOriginal ? scope.CustomerId : other;
        var input = MergeInput(review, survivor);
        var initial = await MergePreview(scope, review, input);
        var proposal = await Create(scope, data);
        var withProposal = await MergePreview(scope, review, input);
        Assert.NotEqual(initial.PreviewDigest, withProposal.PreviewDigest);
        Assert.Equal(initial.ReviewFingerprint, withProposal.ReviewFingerprint);
        Assert.Equal(1, withProposal.Associations.Single(x => x.CustomerId == scope.CustomerId).Proposals);
        Assert.Empty(withProposal.Conflicts);
        if (terminal)
        {
            await Withdraw(scope, proposal.Id);
            var stale = await scope.Owner.Client.PostAsJsonAsync($"{Reviews(scope)}/{review.Id}/confirmar-unificacao",
                new CustomerMergeConfirmationInput(withProposal.ReviewFingerprint, withProposal.PreviewDigest, survivor, input.Fields));
            Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        }
        var current = await MergePreview(scope, review, input);
        if (terminal) Assert.NotEqual(withProposal.PreviewDigest, current.PreviewDigest);
        Assert.Equal(current.PreviewDigest, (await MergePreview(scope, review, input)).PreviewDigest);
        Dictionary<string, object?> original;
        Dictionary<Guid, Dictionary<string, object?>> decisions;
        await using (var before = Fixture.CreateContext())
        {
            original = Values(before, await before.CompanyBookingExceptionProposals.SingleAsync());
            original.Remove(nameof(CompanyBookingExceptionProposal.IdentityCustomerId));
            decisions = (await before.CompanyBookingExceptionDecisions.ToArrayAsync()).ToDictionary(x => x.Id, x => Values(before, x));
        }
        var response = await scope.Owner.Client.PostAsJsonAsync($"{Reviews(scope)}/{review.Id}/confirmar-unificacao",
            new CustomerMergeConfirmationInput(current.ReviewFingerprint, current.PreviewDigest, survivor, input.Fields));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var after = Fixture.CreateContext();
        var stored = await after.CompanyBookingExceptionProposals.SingleAsync();
        Assert.Equal(survivor, stored.IdentityCustomerId);
        Assert.Equal(scope.CustomerId, stored.CustomerId);
        var values = Values(after, stored);
        values.Remove(nameof(CompanyBookingExceptionProposal.IdentityCustomerId));
        EqualValues(original, values);
        foreach (var row in await after.CompanyBookingExceptionDecisions.ToArrayAsync())
            EqualValues(decisions[row.Id], Values(after, row));
        var creation = await after.CompanyBookingExceptionDecisions.SingleAsync(x => x.Kind == CompanyBookingExceptionDecisionKind.Create);
        Assert.Null(creation.ObservedIdentityReviewId);
        var member = await after.CustomerIdentityMergeMembers.SingleAsync(x => x.CustomerId == scope.CustomerId);
        Assert.Equal(review.Id, member.ReviewId);
        Assert.NotEqual(creation.ObservedIdentityReviewId, (Guid?)member.ReviewId);
        Assert.Equal(proposal.CreatedAtUtc, (await after.CustomerDuplicateReviews.SingleAsync(x => x.Id == review.Id)).DecidedAtUtc);
        Assert.Equal(terminal ? CompanyBookingExceptionStatus.Withdrawn : CompanyBookingExceptionStatus.AwaitingBoth, stored.Status);
        Assert.Single(await after.AuditEvents.Where(x => x.Action == "ClienteSemelhante.Unificado").ToArrayAsync());
        Assert.Empty(await after.AuditEvents.Where(x => x.Action.StartsWith("ExcecaoAgenda.")).ToArrayAsync());
    }

    [Fact]
    public async Task OverlappingPendingM2ProposalsDoNotBlockAnIdentityMerge()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var review = await Duplicate(scope);
        var other = new[] { review.FirstCustomer.Id, review.SecondCustomer.Id }.Single(x => x != scope.CustomerId);
        await Create(scope, data);
        await Create(scope with { CustomerId = other }, data);
        var input = MergeInput(review, scope.CustomerId);
        var preview = await MergePreview(scope, review, input);
        Assert.Empty(preview.Conflicts);
        Assert.Equal(2, preview.Associations.Sum(x => x.Proposals));
        var response = await scope.Owner.Client.PostAsJsonAsync($"{Reviews(scope)}/{review.Id}/confirmar-unificacao",
            new CustomerMergeConfirmationInput(preview.ReviewFingerprint, preview.PreviewDigest, scope.CustomerId, input.Fields));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var read = Fixture.CreateContext();
        var proposals = await read.CompanyBookingExceptionProposals.ToArrayAsync();
        Assert.Equal(2, proposals.Length);
        Assert.All(proposals, x =>
        {
            Assert.Equal(scope.CustomerId, x.IdentityCustomerId);
            Assert.Equal(CompanyBookingExceptionStatus.AwaitingBoth, x.Status);
        });
        Assert.Equal(2, proposals.Select(x => x.CustomerId).Distinct().Count());
        Assert.Empty(await read.ContextBookings.ToArrayAsync());
    }

    [Fact]
    public async Task ProposalCreatedAfterMergeMustCaptureItsExistingIdentityWitness()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var review = await Duplicate(scope);
        var input = MergeInput(review, scope.CustomerId);
        var preview = await MergePreview(scope, review, input);
        (await scope.Owner.Client.PostAsJsonAsync($"{Reviews(scope)}/{review.Id}/confirmar-unificacao",
            new CustomerMergeConfirmationInput(preview.ReviewFingerprint, preview.PreviewDigest, scope.CustomerId, input.Fields)))
            .EnsureSuccessStatusCode();
        var invalid = await Facts(scope, data);
        var error = await Record.ExceptionAsync(async () =>
        {
            await using var db = Fixture.CreateContext();
            db.Add(invalid);
            db.Add(Decision(invalid, scope, CompanyBookingExceptionDecisionKind.Create, invalid.CreatedAtUtc));
            await db.SaveChangesAsync();
        });
        Assert.Equal(PostgresErrorCodes.CheckViolation, Provider(error).SqlState);
        var valid = await Create(scope, data);
        await using var read = Fixture.CreateContext();
        Assert.Equal(valid.Id, await read.CompanyBookingExceptionProposals.Select(x => x.Id).SingleAsync());
        Assert.Equal(review.Id, await read.CompanyBookingExceptionDecisions.Select(x => x.ObservedIdentityReviewId).SingleAsync());
        Assert.Equal(valid.CreatedAtUtc, (await read.CustomerDuplicateReviews.SingleAsync(x => x.Id == review.Id)).DecidedAtUtc);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task AcceptedReschedulingOrTransferThenIdentityMergePreservesTheEffectiveM2Origin(bool keepOriginal, bool transfer)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var original = await Create(scope, data);
        await FirstAcceptance(scope, ownerFirst: true);
        await Effectuate(scope, ownerFirst: true, includeSnapshot: true, corruption: null);
        Guid bookingId;
        await using (var read = Fixture.CreateContext())
            bookingId = (await read.CompanyBookingExceptionProposals.SingleAsync()).BookingId!.Value;
        using var replacement = transfer ? await ManualReceiptTestData.User(api) : null;
        var targetSpace = scope.SpaceId!.Value;
        if (replacement is not null)
        {
            targetSpace = (await (await scope.Owner.Client.PostAsJsonAsync($"/api/v2/empresas/{scope.CompanyId}/espacos",
                new { nome = "Sala de transferência M2" })).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<EspacoDto>())!.Id;
            await ManualReceiptTestData.Join(scope.Owner, replacement, scope.CompanyId!.Value, targetSpace, scope.Date);
        }
        data.Clock.Now = data.Clock.Now.AddMinutes(3);
        var path = $"{scope.BookingsPath}/{bookingId}";
        var change = await scope.Owner.Client.PostAsJsonAsync(path + "/propostas", new
        {
            date = scope.Date,
            startTime = "10:00",
            professionalId = replacement?.Id ?? scope.Professional.Id,
            spaceId = targetSpace
        });
        Assert.Equal(HttpStatusCode.Created, change.StatusCode);
        var link = (await (await scope.Owner.Client.PostAsync(path + "/link-cliente", null))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        using var customer = api.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await customer.PostAsJsonAsync("/api/v2/cliente/atendimento/proposta/aceitar", new { link.Token })).StatusCode);
        await using (var changed = Fixture.CreateContext())
        {
            Assert.Equal(BookingProposalStatus.Accepted, await changed.BookingChangeProposals.Select(x => x.Status).SingleAsync());
            Assert.Equal(new TimeOnly(10, 0), await changed.ContextBookings.Select(x => x.StartTime).SingleAsync());
        }
        var review = await Duplicate(scope);
        var other = new[] { review.FirstCustomer.Id, review.SecondCustomer.Id }.Single(x => x != scope.CustomerId);
        var survivor = keepOriginal ? scope.CustomerId : other;
        var input = MergeInput(review, survivor);
        var preview = await MergePreview(scope, review, input);
        Assert.Empty(preview.Conflicts);
        var merged = await scope.Owner.Client.PostAsJsonAsync($"{Reviews(scope)}/{review.Id}/confirmar-unificacao",
            new CustomerMergeConfirmationInput(preview.ReviewFingerprint, preview.PreviewDigest, survivor, input.Fields));
        Assert.Equal(HttpStatusCode.OK, merged.StatusCode);
        await using var after = Fixture.CreateContext();
        var proposal = await after.CompanyBookingExceptionProposals.SingleAsync();
        var booking = await after.ContextBookings.SingleAsync();
        Assert.Equal(CompanyBookingExceptionStatus.Effective, proposal.Status);
        Assert.Equal(original.FactsDigest, proposal.FactsDigest);
        Assert.Equal(original.StartTime, proposal.StartTime);
        Assert.Equal(new TimeOnly(10, 0), booking.StartTime);
        Assert.Equal(replacement?.Id ?? scope.Professional.Id, booking.ProfessionalId);
        Assert.Equal(original.ProfessionalId, proposal.ProfessionalId);
        Assert.Equal(original.CustomerId, proposal.CustomerId);
        Assert.Equal(original.CustomerId, booking.CustomerId);
        Assert.Equal(survivor, proposal.IdentityCustomerId);
        Assert.Equal(survivor, booking.IdentityCustomerId);
        Assert.Equal(4, await after.CompanyBookingExceptionDecisions.CountAsync());
        Assert.Equal(original.Date, (await after.Set<BookingFinancialSnapshot>().SingleAsync()).OriginalServiceDate);
        await after.Database.ExecuteSqlInterpolatedAsync($"""SELECT "validate_m2_proposal"({proposal.Id}, false)""");
    }

    [Theory]
    [InlineData("bookingPrice")]
    [InlineData("bookingService")]
    [InlineData("snapshotPrice")]
    [InlineData("snapshotDelete")]
    public async Task DirectSqlCannotCorruptTheStableOriginOfAnEffectiveM2(string mutation)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var original = await Create(scope, data);
        await FirstAcceptance(scope, ownerFirst: true);
        await Effectuate(scope, ownerFirst: true, includeSnapshot: true, corruption: null);
        await using var db = Fixture.CreateContext();
        var error = await Record.ExceptionAsync(async () =>
        {
            switch (mutation)
            {
                case "bookingPrice": await db.Database.ExecuteSqlRawAsync("""UPDATE "AgendamentosContextuais" SET "Price" = "Price" + 1"""); break;
                case "bookingService": await db.Database.ExecuteSqlRawAsync("""UPDATE "AgendamentosContextuais" SET "ServiceName" = 'Altered origin'"""); break;
                case "snapshotPrice": await db.Database.ExecuteSqlRawAsync("""UPDATE "BookingFinancialSnapshots" SET "PriceCents" = "PriceCents" + 1"""); break;
                case "snapshotDelete": await db.Database.ExecuteSqlRawAsync("""DELETE FROM "BookingFinancialSnapshots";"""); break;
            }
        });
        Assert.Equal(PostgresErrorCodes.CheckViolation, Provider(error).SqlState);
        Assert.Equal(original.Price, await db.ContextBookings.Select(x => x.Price).SingleAsync());
        Assert.Equal(original.ServiceName, await db.ContextBookings.Select(x => x.ServiceName).SingleAsync());
        Assert.Equal(checked((long)(original.Price * 100m)), await db.Set<BookingFinancialSnapshot>().Select(x => x.PriceCents).SingleAsync());
    }

    private static string Reviews(ManualReceiptTestData.Scope scope) => $"/api/v2/empresas/{scope.CompanyId}/clientes/revisoes";

    private static async Task<CustomerDuplicateReviewItem> Duplicate(ManualReceiptTestData.Scope scope)
    {
        (await scope.Owner.Client.PostAsJsonAsync($"/api/v2/empresas/{scope.CompanyId}/clientes",
            new { name = "Cadastro alternativo M2", email = "receipt-private@example.test", mobile = "11912345678" }))
            .EnsureSuccessStatusCode();
        return Assert.Single((await scope.Owner.Client.GetFromJsonAsync<CustomerDuplicateReviewPage>(Reviews(scope)))!.Items);
    }

    private static CustomerMergePreviewInput MergeInput(CustomerDuplicateReviewItem review, Guid survivor) =>
        new(review.ReviewFingerprint, survivor, new(survivor, survivor, survivor, survivor));

    private static async Task<CustomerMergePreview> MergePreview(ManualReceiptTestData.Scope scope,
        CustomerDuplicateReviewItem review, CustomerMergePreviewInput input) =>
        (await (await scope.Owner.Client.PostAsJsonAsync($"{Reviews(scope)}/{review.Id}/previa-unificacao", input))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<CustomerMergePreview>())!;

    private async Task Withdraw(ManualReceiptTestData.Scope scope, Guid id)
    {
        await using var db = Fixture.CreateContext();
        var proposal = await db.CompanyBookingExceptionProposals.SingleAsync(x => x.Id == id);
        proposal.Status = CompanyBookingExceptionStatus.Withdrawn;
        proposal.TerminalAtUtc = proposal.TerminalCausalAtUtc = proposal.CreatedAtUtc;
        var decision = Decision(proposal, scope, CompanyBookingExceptionDecisionKind.Withdraw, proposal.TerminalAtUtc.Value);
        decision.ToStatus = proposal.Status;
        db.Add(decision);
        await db.SaveChangesAsync();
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
        var decision = Decision(proposal, scope, CompanyBookingExceptionDecisionKind.Create, proposal.CreatedAtUtc);
        decision.ObservedIdentityReviewId = await db.CustomerIdentityMergeMembers.Where(x => x.CustomerId == proposal.CustomerId)
            .Select(x => (Guid?)x.ReviewId).SingleOrDefaultAsync();
        db.Add(decision);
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

using System.Net.Http.Json;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Agendamentos.IntegrationTests;

public sealed class CustomerIdentityMigrationTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task FilledPostgreSqlBaselineBackfillsBookingsAndProposalsWithoutRewritingHistoryOrF1()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Personal(api);
        await data.Paid(scope.Owner.Id, null);
        var bookingId = await data.Book(scope, "10:00", conclude: false);
        (await scope.Owner.Client.PostAsJsonAsync($"{scope.BookingsPath}/{bookingId}/propostas",
            new { date = scope.Date, startTime = "12:00" })).EnsureSuccessStatusCode();
        var receiptBookingId = await data.Book(scope, "14:00");
        var receiptPreview = await ManualReceiptTestData.Preview(scope.Owner, receiptBookingId);
        var receipt = await ManualReceiptTestData.Confirm(scope.Owner, receiptBookingId,
            ManualReceiptTestData.Input(receiptPreview, scope.Owner, "Personal"));

        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var baseline = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
        const string baselineMigration = "20261007133522_AddManualBookingReceipts";
        await baseline.GetService<IMigrator>().MigrateAsync(baselineMigration);
        await using var historical = HistoricalMigrationModel.CreateContext(connection,
            HistoricalMigrationModel.Target(baseline, baselineMigration));

        Dictionary<Guid, Dictionary<string, object?>> expectedBookings;
        Dictionary<Guid, Dictionary<string, object?>> expectedProposals;
        Dictionary<Guid, Dictionary<string, object?>> expectedSnapshots;
        Dictionary<string, object?> expectedReceipt;
        Dictionary<string, object?> expectedReceiptAudit;
        await using (var source = Fixture.CreateContext())
        {
            var user = await source.Users.SingleAsync(x => x.Id == scope.Owner.Id);
            var customer = await source.ContextCustomers.SingleAsync(x => x.Id == scope.CustomerId);
            var service = await source.ContextServices.SingleAsync(x => x.Id == scope.ServiceId);
            var bookings = await source.ContextBookings.Where(x => x.Id == bookingId || x.Id == receiptBookingId)
                .OrderBy(x => x.Id).ToArrayAsync();
            var proposals = await source.BookingChangeProposals.Where(x => x.BookingId == bookingId).ToArrayAsync();
            var snapshots = await source.Set<BookingFinancialSnapshot>()
                .Where(x => x.BookingId == bookingId || x.BookingId == receiptBookingId).OrderBy(x => x.BookingId).ToArrayAsync();
            var storedReceipt = await source.Set<ManualBookingReceipt>().SingleAsync(x => x.Id == receipt.Id);
            var receiptAudit = await source.AuditEvents.SingleAsync(x =>
                x.Action == "RecebimentoManual.Confirmado" && x.ResourceId == receipt.Id);

            expectedBookings = bookings.ToDictionary(x => x.Id,
                x => ScalarValues(source, x, "IdentityCustomerId"));
            expectedProposals = proposals.ToDictionary(x => x.Id,
                x => ScalarValues(source, x, "IdentityCustomerId"));
            expectedSnapshots = snapshots.ToDictionary(x => x.BookingId, x => ScalarValues(source, x));
            expectedReceipt = ScalarValues(source, storedReceipt);
            expectedReceiptAudit = ScalarValues(source, receiptAudit);

            HistoricalMigrationModel.AddRow(historical, typeof(Usuario).FullName!, user);
            HistoricalMigrationModel.AddRow(historical, typeof(ContextCustomer).FullName!, customer);
            HistoricalMigrationModel.AddRow(historical, typeof(ContextService).FullName!, service);
            foreach (var row in bookings)
                HistoricalMigrationModel.AddRow(historical, typeof(ContextBooking).FullName!, row);
            foreach (var row in proposals)
                HistoricalMigrationModel.AddRow(historical, typeof(BookingChangeProposal).FullName!, row);
            foreach (var row in snapshots)
                HistoricalMigrationModel.AddRow(historical, typeof(BookingFinancialSnapshot).FullName!, row);
            HistoricalMigrationModel.AddRow(historical, typeof(ManualBookingReceipt).FullName!, storedReceipt);
            HistoricalMigrationModel.AddRow(historical, typeof(AuditEvent).FullName!, receiptAudit);
            await historical.SaveChangesAsync();
        }

        await baseline.Database.MigrateAsync();
        Assert.Empty(await baseline.Database.GetPendingMigrationsAsync());
        var bookingIds = expectedBookings.Keys.ToArray();
        var proposalIds = expectedProposals.Keys.ToArray();
        var migratedBookings = await baseline.ContextBookings.Where(x => bookingIds.Contains(x.Id))
            .OrderBy(x => x.Id).ToArrayAsync();
        Assert.Equal(expectedBookings.Keys.Order().ToArray(), migratedBookings.Select(x => x.Id).Order().ToArray());
        foreach (var booking in migratedBookings)
        {
            Assert.Equal(scope.CustomerId, booking.CustomerId);
            Assert.Equal(booking.CustomerId, booking.IdentityCustomerId);
            AssertPropertiesEqual(expectedBookings[booking.Id], ScalarValues(baseline, booking, "IdentityCustomerId"));
        }

        var migratedProposals = await baseline.BookingChangeProposals.Where(x => proposalIds.Contains(x.Id)).ToArrayAsync();
        Assert.Equal(expectedProposals.Keys.Order().ToArray(), migratedProposals.Select(x => x.Id).Order().ToArray());
        foreach (var migratedProposal in migratedProposals)
        {
            Assert.Equal(scope.CustomerId, migratedProposal.CustomerId);
            Assert.Equal(migratedProposal.CustomerId, migratedProposal.IdentityCustomerId);
            AssertPropertiesEqual(expectedProposals[migratedProposal.Id],
                ScalarValues(baseline, migratedProposal, "IdentityCustomerId"));
        }

        var migratedSnapshots = await baseline.Set<BookingFinancialSnapshot>()
            .Where(x => expectedSnapshots.Keys.Contains(x.BookingId)).ToArrayAsync();
        Assert.Equal(expectedSnapshots.Keys.Order().ToArray(), migratedSnapshots.Select(x => x.BookingId).Order().ToArray());
        foreach (var snapshot in migratedSnapshots)
            AssertPropertiesEqual(expectedSnapshots[snapshot.BookingId], ScalarValues(baseline, snapshot));

        var migratedReceipt = await baseline.Set<ManualBookingReceipt>().SingleAsync(x => x.Id == receipt.Id);
        Assert.Equal(scope.CustomerId, migratedReceipt.CustomerId);
        AssertPropertiesEqual(expectedReceipt, ScalarValues(baseline, migratedReceipt));
        var migratedAudit = await baseline.AuditEvents.SingleAsync(x =>
            x.Action == "RecebimentoManual.Confirmado" && x.ResourceId == receipt.Id);
        AssertPropertiesEqual(expectedReceiptAudit, ScalarValues(baseline, migratedAudit));
    }

    private static Dictionary<string, object?> ScalarValues<TEntity>(AppDbContext db, TEntity row,
        params string[] excluded) where TEntity : class
    {
        var excludedNames = excluded.ToHashSet(StringComparer.Ordinal);
        return db.Entry(row).Properties.Where(property => !excludedNames.Contains(property.Metadata.Name))
            .ToDictionary(property => property.Metadata.Name, property => property.CurrentValue);
    }

    private static void AssertPropertiesEqual(IReadOnlyDictionary<string, object?> expected,
        IReadOnlyDictionary<string, object?> actual)
    {
        Assert.Equal(expected.Keys.Order().ToArray(), actual.Keys.Order().ToArray());
        foreach (var property in expected)
            Assert.Equal(property.Value, actual[property.Key]);
    }
}

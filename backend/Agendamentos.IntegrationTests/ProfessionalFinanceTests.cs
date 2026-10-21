using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class ProfessionalFinanceTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private const string PixPath = "/api/v2/financeiro/chave-pix";

    [Fact]
    public async Task ReceiptStoresMethodAndDiscountAndReplayComparesThem()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Personal(api);
        await data.Paid(scope.Owner.Id, null);
        var booking = await data.Book(scope);
        var preview = await ManualReceiptTestData.Preview(scope.Owner, booking);
        var input = ManualReceiptTestData.Input(preview, scope.Owner, "Personal") with
        {
            PaymentMethod = "Pix",
            DiscountCents = 1001
        };
        var receipt = await ManualReceiptTestData.Confirm(scope.Owner, booking, input);
        Assert.Equal("Pix", receipt.PaymentMethod);
        Assert.Equal(1001L, receipt.DiscountCents);
        Assert.Equal(6000L, receipt.ReceivedCents);
        Assert.Equal(7001L, receipt.PriceCents);
        Assert.Equal(receipt, await ManualReceiptTestData.Confirm(scope.Owner, booking, input));
        foreach (var changed in new[] { input with { DiscountCents = 1000 }, input with { PaymentMethod = "Dinheiro" } })
        {
            var response = await scope.Owner.Client.PostAsJsonAsync(ManualReceiptTestData.ReceiptPath(booking), changed);
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Contains("RECEIPT_COMMAND_MISMATCH", await response.Content.ReadAsStringAsync());
        }
        await using var db = Fixture.CreateContext();
        var stored = await db.Set<ManualBookingReceipt>().SingleAsync();
        Assert.Equal(ManualReceiptPaymentMethod.Pix, stored.PaymentMethod);
        Assert.Equal(1001L, stored.DiscountCents);
        stored.DiscountCents = 0;
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Theory]
    [InlineData("pix", null)]
    [InlineData("Boleto", null)]
    [InlineData("Pix", -1L)]
    [InlineData("Pix", 7001L)]
    [InlineData("Pix", 9000L)]
    public async Task InvalidPaymentFieldsAreRejectedWithoutWriting(string method, long? discount)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Personal(api);
        await data.Paid(scope.Owner.Id, null);
        var booking = await data.Book(scope);
        var preview = await ManualReceiptTestData.Preview(scope.Owner, booking);
        var input = ManualReceiptTestData.Input(preview, scope.Owner, "Personal") with
        {
            PaymentMethod = method,
            DiscountCents = discount
        };
        var response = await scope.Owner.Client.PostAsJsonAsync(ManualReceiptTestData.ReceiptPath(booking), input);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await using (var db = Fixture.CreateContext())
            Assert.Empty(await db.Set<ManualBookingReceipt>().ToArrayAsync());
        var legacy = await ManualReceiptTestData.Confirm(scope.Owner, booking,
            ManualReceiptTestData.Input(preview, scope.Owner, "Personal"));
        Assert.Null(legacy.PaymentMethod);
        Assert.Equal(0L, legacy.DiscountCents);
        Assert.Equal(7001L, legacy.ReceivedCents);
    }

    [Fact]
    public async Task PixKeyBelongsOnlyToItsOwnerAndIsValidated()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var owner = await ManualReceiptTestData.User(api);
        using var other = await ManualReceiptTestData.User(api);
        Assert.Null((await owner.Client.GetFromJsonAsync<PixKeyDto>(PixPath))!.PixKey);
        foreach (var invalid in new[] { " chave", "chave ", "", new string('a', 78) })
            Assert.Equal(HttpStatusCode.BadRequest,
                (await owner.Client.PutAsJsonAsync(PixPath, new UpdatePixKeyInput(invalid))).StatusCode);
        var saved = await owner.Client.PutAsJsonAsync(PixPath, new UpdatePixKeyInput("(85) 99999-1234"));
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.True(saved.Headers.CacheControl?.NoStore);
        Assert.Equal("(85) 99999-1234", (await owner.Client.GetFromJsonAsync<PixKeyDto>(PixPath))!.PixKey);
        Assert.Null((await other.Client.GetFromJsonAsync<PixKeyDto>(PixPath))!.PixKey);
        Assert.Equal(HttpStatusCode.OK,
            (await owner.Client.PutAsJsonAsync(PixPath, new UpdatePixKeyInput(new string('b', 77)))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.Client.PutAsJsonAsync(PixPath, new UpdatePixKeyInput(null))).StatusCode);
        Assert.Null((await owner.Client.GetFromJsonAsync<PixKeyDto>(PixPath))!.PixKey);
        await using var db = Fixture.CreateContext();
        Assert.Empty(await db.AuditEvents.Where(x => x.Action.StartsWith("ChavePix")).ToArrayAsync());
    }

    [Fact]
    public async Task SummaryAddsReceiptsByPeriodMethodAndDayAndKeepsReceivablesWithoutPeriod()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Personal(api);
        await data.Paid(scope.Owner.Id, null);
        var pix = await data.Book(scope, "08:00");
        var cash = await data.Book(scope, "09:00");
        var open = await data.Book(scope, "10:00");
        var scheduled = await data.Book(scope, "11:00", conclude: false);
        var missed = await data.Book(scope, "12:00", conclude: false);
        await data.Outcome(scope, missed, "nao-compareceu");
        var cancelled = await data.Book(scope, "13:00", conclude: false);
        Assert.Equal(HttpStatusCode.OK,
            (await scope.Owner.Client.PutAsync($"{scope.BookingsPath}/{cancelled}/cancelar", null)).StatusCode);
        foreach (var (booking, method, discount) in new[] { (pix, "Pix", 1001L), (cash, "Dinheiro", 0L) })
        {
            var preview = await ManualReceiptTestData.Preview(scope.Owner, booking);
            await ManualReceiptTestData.Confirm(scope.Owner, booking, ManualReceiptTestData.Input(preview, scope.Owner,
                "Personal") with
            { PaymentMethod = method, DiscountCents = discount });
        }
        var today = DateOnly.FromDateTime(data.Clock.Now.UtcDateTime);
        var response = await scope.Owner.Client.GetAsync($"/api/v2/financeiro/resumo?from={today:yyyy-MM-dd}&to={scope.Date:yyyy-MM-dd}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var summary = (await response.Content.ReadFromJsonAsync<FinanceSummaryDto>())!;
        Assert.Equal(new FinanceAmountDto(13001, 2), summary.Received);
        Assert.Equal(new FinanceAmountDto(7001, 1), summary.Receivable);
        Assert.Equal(new FinanceAmountDto(7001, 1), summary.Scheduled);
        Assert.Equal(new FinanceAmountDto(7001, 1), summary.Missed);
        Assert.Equal(6000L, summary.ByMethod.Single(x => x.Method == "Pix").Cents);
        Assert.Equal(7001L, summary.ByMethod.Single(x => x.Method == "Dinheiro").Cents);
        Assert.Equal(0L, summary.ByMethod.Single(x => x.Method == "Credito").Cents);
        Assert.Equal(13001L, summary.ByDay.Single(x => x.Date == today).Cents);
        Assert.Equal(summary.ByDay.Count, scope.Date.DayNumber - today.DayNumber + 1);
        var receivable = Assert.Single(summary.Receivables);
        Assert.Equal(open, receivable.BookingId);
        Assert.Equal("AReceber", receivable.Status);
        Assert.Equal("10:00", receivable.StartTime);
        Assert.False(string.IsNullOrWhiteSpace(receivable.CustomerMobile));
        Assert.DoesNotContain(summary.Movements, x => x.BookingId == cancelled);
        Assert.Equal("Pago", summary.Movements.Single(x => x.BookingId == pix).Status);
        Assert.Equal("Agendado", summary.Movements.Single(x => x.BookingId == scheduled).Status);
        Assert.Equal("Faltou", summary.Movements.Single(x => x.BookingId == missed).Status);
        var later = await scope.Owner.Client.GetFromJsonAsync<FinanceSummaryDto>(
            $"/api/v2/financeiro/resumo?from={scope.Date.AddDays(10):yyyy-MM-dd}&to={scope.Date.AddDays(12):yyyy-MM-dd}");
        Assert.Equal(new FinanceAmountDto(0, 0), later!.Received);
        Assert.Equal(new FinanceAmountDto(7001, 1), later.Receivable);
        using var stranger = await ManualReceiptTestData.User(api);
        var foreign = await stranger.Client.GetFromJsonAsync<FinanceSummaryDto>(
            $"/api/v2/financeiro/resumo?from={today:yyyy-MM-dd}&to={scope.Date:yyyy-MM-dd}");
        Assert.Empty(foreign!.Movements);
        Assert.Equal(new FinanceAmountDto(0, 0), foreign.Receivable);
        foreach (var query in new[] { "", $"?from={today:yyyy-MM-dd}", $"?from={scope.Date:yyyy-MM-dd}&to={today:yyyy-MM-dd}",
                     $"?from={today:yyyy-MM-dd}&to={today.AddDays(31):yyyy-MM-dd}" })
            Assert.Equal(HttpStatusCode.BadRequest,
                (await scope.Owner.Client.GetAsync($"/api/v2/financeiro/resumo{query}")).StatusCode);
    }

    [Fact]
    public async Task MigrationRollbackIsRefusedWhileNewPaymentDataExists()
    {
        const string previous = "20261017204052_AddCompanyBookingExceptionProposals";
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync();
        Assert.False(db.Database.HasPendingModelChanges());
        var user = new Usuario { Id = Guid.NewGuid(), Nome = "Pix QA", UserName = "pix@example.test", Email = "pix@example.test" };
        db.Users.Add(user);
        db.Set<ProfessionalPaymentSettings>().Add(new() { UserId = user.Id, PixKey = "pix@example.test", UpdatedAtUtc = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var error = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync(previous));
        Assert.Contains("chave Pix", error.MessageText);
        Assert.Contains("20261021142353_AddReceiptPaymentDetailsAndPixKey", await db.Database.GetAppliedMigrationsAsync());
        await db.Set<ProfessionalPaymentSettings>().ExecuteDeleteAsync();
        await migrator.MigrateAsync(previous);
        Assert.DoesNotContain("20261021142353_AddReceiptPaymentDetailsAndPixKey", await db.Database.GetAppliedMigrationsAsync());
        await migrator.MigrateAsync();
        Assert.False(db.Database.HasPendingModelChanges());
    }
}

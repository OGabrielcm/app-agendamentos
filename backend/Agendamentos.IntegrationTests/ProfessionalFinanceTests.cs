using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Contexts;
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

    [Fact]
    public async Task CompanyCashFinancialDetailsAreVisibleOnlyToCompanyFinancialReaders()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        await data.Paid(null, scope.CompanyId);
        await data.Paid(scope.Professional.Id, null);
        var booking = await data.Book(scope);
        var preview = await ManualReceiptTestData.Preview(scope.Owner, booking);
        var input = ManualReceiptTestData.Input(preview, scope.Owner, "CompanyCash") with
        { PaymentMethod = "Pix", DiscountCents = 501 };
        var confirmed = await ManualReceiptTestData.Confirm(scope.Owner, booking, input);
        Assert.Equal("Pix", confirmed.PaymentMethod);
        Assert.Equal(501L, confirmed.DiscountCents);
        Assert.Equal(6500L, confirmed.ReceivedCents);
        var command = await scope.Owner.Client.GetFromJsonAsync<ManualBookingReceiptCommandDto>(
            ManualReceiptTestData.CommandPath(input.CommandId!.Value));
        Assert.Equal("Confirmed", command!.State);
        Assert.Equal("Pix", command.Receipt!.PaymentMethod);
        Assert.Equal(501L, command.Receipt.DiscountCents);
        Assert.Equal(6500L, command.Receipt.ReceivedCents);

        var ownerReceipt = (await ManualReceiptTestData.Preview(scope.Owner, booking)).Receipt!;
        Assert.Equal("Pix", ownerReceipt.PaymentMethod);
        Assert.Equal(501L, ownerReceipt.DiscountCents);
        Assert.Equal(6500L, ownerReceipt.ReceivedCents);

        var professionalReceipt = (await ManualReceiptTestData.Preview(scope.Professional, booking)).Receipt!;
        Assert.Equal(7001L, professionalReceipt.PriceCents);
        Assert.Null(professionalReceipt.PaymentMethod);
        Assert.Null(professionalReceipt.DiscountCents);
        Assert.Null(professionalReceipt.ReceivedCents);
        var professionalList = await scope.Professional.Client.GetFromJsonAsync<ManualBookingReceiptPageDto>(
            ManualReceiptTestData.ListPath() + "&limit=20");
        var professionalListReceipt = professionalList!.Items.Single(x => x.BookingId == booking).Receipt!;
        Assert.Null(professionalListReceipt.PaymentMethod);
        Assert.Null(professionalListReceipt.DiscountCents);
        Assert.Null(professionalListReceipt.ReceivedCents);

        using var attendant = await data.Attendant(api, scope);
        Assert.Equal(HttpStatusCode.NotFound,
            (await attendant.Client.GetAsync(ManualReceiptTestData.ReceiptPath(booking))).StatusCode);
        await data.Grant(scope, attendant, Agendamentos.Api.Companies.FuncoesEmpresa.FinanceiroDashboardLer, true);
        var employeeReceipt = (await ManualReceiptTestData.Preview(attendant, booking)).Receipt!;
        Assert.Equal("Pix", employeeReceipt.PaymentMethod);
        Assert.Equal(501L, employeeReceipt.DiscountCents);
        Assert.Equal(6500L, employeeReceipt.ReceivedCents);
        var employeeList = await attendant.Client.GetFromJsonAsync<ManualBookingReceiptPageDto>(
            ManualReceiptTestData.ListPath(scope.CompanyId) + "&limit=20");
        Assert.Equal("Pix", employeeList!.Items.Single(x => x.BookingId == booking).Receipt!.PaymentMethod);
    }

    [Fact]
    public async Task CompanyCashAuthorLosesPreviewDetailsWhenFinancialPermissionIsRevokedButKeepsOwnCommandResult()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var professional = scope.Professional;
        await data.Grant(scope, professional, Agendamentos.Api.Companies.FuncoesEmpresa.FinanceiroPagamentosConfirmar, true);
        await data.Paid(null, scope.CompanyId);
        await data.Paid(scope.Professional.Id, null);
        var booking = await data.Book(scope);
        var preview = await ManualReceiptTestData.Preview(professional, booking);
        var input = ManualReceiptTestData.Input(preview, professional, "CompanyCash") with
        { PaymentMethod = "Pix", DiscountCents = 501 };
        var confirmed = await ManualReceiptTestData.Confirm(professional, booking, input);
        Assert.Equal("Pix", confirmed.PaymentMethod);
        Assert.Equal(501L, confirmed.DiscountCents);
        Assert.Equal(6500L, confirmed.ReceivedCents);

        await data.Grant(scope, professional, Agendamentos.Api.Companies.FuncoesEmpresa.FinanceiroPagamentosConfirmar, false);
        var previewAfterRevocation = await ManualReceiptTestData.Preview(professional, booking);
        var previewReceipt = previewAfterRevocation.Receipt!;
        Assert.Equal(7001L, previewReceipt.PriceCents);
        Assert.Null(previewReceipt.PaymentMethod);
        Assert.Null(previewReceipt.DiscountCents);
        Assert.Null(previewReceipt.ReceivedCents);

        var page = await professional.Client.GetFromJsonAsync<ManualBookingReceiptPageDto>(
            ManualReceiptTestData.ListPath() + "&limit=20");
        var listReceipt = page!.Items.Single(x => x.BookingId == booking).Receipt!;
        Assert.Equal(7001L, listReceipt.PriceCents);
        Assert.Null(listReceipt.PaymentMethod);
        Assert.Null(listReceipt.DiscountCents);
        Assert.Null(listReceipt.ReceivedCents);

        var command = await professional.Client.GetFromJsonAsync<ManualBookingReceiptCommandDto>(
            ManualReceiptTestData.CommandPath(input.CommandId!.Value));
        Assert.Equal("Confirmed", command!.State);
        Assert.Equal("Pix", command.Receipt!.PaymentMethod);
        Assert.Equal(501L, command.Receipt.DiscountCents);
        Assert.Equal(6500L, command.Receipt.ReceivedCents);
    }

    [Fact]
    public async Task ProfessionalDirectFinancialDetailsAreHiddenFromCompanyReaders()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        await data.Paid(scope.Professional.Id, null);
        var booking = await data.Book(scope);
        var preview = await ManualReceiptTestData.Preview(scope.Professional, booking);
        var input = ManualReceiptTestData.Input(preview, scope.Professional, "ProfessionalDirect") with
        { PaymentMethod = "Debito", DiscountCents = 1001 };
        var confirmed = await ManualReceiptTestData.Confirm(scope.Professional, booking, input);
        Assert.Equal("Debito", confirmed.PaymentMethod);
        Assert.Equal(1001L, confirmed.DiscountCents);
        Assert.Equal(6000L, confirmed.ReceivedCents);
        var command = await scope.Professional.Client.GetFromJsonAsync<ManualBookingReceiptCommandDto>(
            ManualReceiptTestData.CommandPath(input.CommandId!.Value));
        Assert.Equal("Confirmed", command!.State);
        Assert.Equal("Debito", command.Receipt!.PaymentMethod);
        Assert.Equal(1001L, command.Receipt.DiscountCents);
        Assert.Equal(6000L, command.Receipt.ReceivedCents);

        var professionalReceipt = (await ManualReceiptTestData.Preview(scope.Professional, booking)).Receipt!;
        Assert.Equal("Debito", professionalReceipt.PaymentMethod);
        Assert.Equal(1001L, professionalReceipt.DiscountCents);
        Assert.Equal(6000L, professionalReceipt.ReceivedCents);

        var ownerReceipt = (await ManualReceiptTestData.Preview(scope.Owner, booking)).Receipt!;
        Assert.Equal(7001L, ownerReceipt.PriceCents);
        Assert.Null(ownerReceipt.PaymentMethod);
        Assert.Null(ownerReceipt.DiscountCents);
        Assert.Null(ownerReceipt.ReceivedCents);
        var ownerList = await scope.Owner.Client.GetFromJsonAsync<ManualBookingReceiptPageDto>(
            ManualReceiptTestData.ListPath(scope.CompanyId) + "&limit=20");
        var ownerListReceipt = ownerList!.Items.Single(x => x.BookingId == booking).Receipt!;
        Assert.Null(ownerListReceipt.PaymentMethod);
        Assert.Null(ownerListReceipt.DiscountCents);
        Assert.Null(ownerListReceipt.ReceivedCents);

        using var attendant = await data.Attendant(api, scope);
        await data.Grant(scope, attendant, Agendamentos.Api.Companies.FuncoesEmpresa.FinanceiroDashboardLer, true);
        var employeeReceipt = (await ManualReceiptTestData.Preview(attendant, booking)).Receipt!;
        Assert.Equal(7001L, employeeReceipt.PriceCents);
        Assert.Null(employeeReceipt.PaymentMethod);
        Assert.Null(employeeReceipt.DiscountCents);
        Assert.Null(employeeReceipt.ReceivedCents);
        var employeeList = await attendant.Client.GetFromJsonAsync<ManualBookingReceiptPageDto>(
            ManualReceiptTestData.ListPath(scope.CompanyId) + "&limit=20");
        var employeeListReceipt = employeeList!.Items.Single(x => x.BookingId == booking).Receipt!;
        Assert.Null(employeeListReceipt.PaymentMethod);
        Assert.Null(employeeListReceipt.DiscountCents);
        Assert.Null(employeeListReceipt.ReceivedCents);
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
        await data.Paid(stranger.Id, null);
        var foreign = await stranger.Client.GetFromJsonAsync<FinanceSummaryDto>(
            $"/api/v2/financeiro/resumo?from={today:yyyy-MM-dd}&to={scope.Date:yyyy-MM-dd}");
        Assert.Empty(foreign!.Movements);
        Assert.Equal(new FinanceAmountDto(0, 0), foreign.Receivable);
        var longPeriod = await scope.Owner.Client.GetFromJsonAsync<FinanceSummaryDto>(
            $"/api/v2/financeiro/resumo?from={today.AddDays(-400):yyyy-MM-dd}&to={scope.Date.AddDays(400):yyyy-MM-dd}");
        Assert.Equal(new FinanceAmountDto(13001, 2), longPeriod!.Received);
        Assert.Equal(new FinanceAmountDto(7001, 1), longPeriod.Scheduled);
        Assert.Equal(scope.Date.AddDays(400).DayNumber - today.AddDays(-400).DayNumber + 1, longPeriod.ByDay.Count);
        Assert.Equal(13001L, longPeriod.ByDay.Sum(x => x.Cents));
        Assert.Equal(13001L, longPeriod.ByDay.Single(x => x.Date == today).Cents);
        foreach (var query in new[] { "", $"?from={today:yyyy-MM-dd}", $"?from={scope.Date:yyyy-MM-dd}&to={today:yyyy-MM-dd}",
                     $"?from=1999-12-31&to={today:yyyy-MM-dd}", $"?from={today:yyyy-MM-dd}&to=2100-01-01" })
            Assert.Equal(HttpStatusCode.BadRequest,
                (await scope.Owner.Client.GetAsync($"/api/v2/financeiro/resumo{query}")).StatusCode);
    }

    [Fact]
    public async Task SummaryReturnsEveryReceivableWhenThereAreMoreThanTwoHundred()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Personal(api);
        await data.Paid(scope.Owner.Id, null);
        var booking = await data.Book(scope);
        await using (var db = Fixture.CreateContext())
        {
            var source = await db.ContextBookings.AsNoTracking().SingleAsync(x => x.Id == booking);
            var evidence = await db.Set<BookingFinancialSnapshot>().AsNoTracking()
                .SingleAsync(x => x.BookingId == booking);
            var addedBookings = new List<ContextBooking>();
            var addedEvidence = new List<BookingFinancialSnapshot>();
            for (var i = 1; i <= 205; i++)
            {
                var date = source.Date.AddDays(i);
                var id = Guid.NewGuid();
                addedBookings.Add(new ContextBooking
                {
                    Id = id,
                    PersonalOwnerId = source.PersonalOwnerId,
                    ProfessionalId = source.ProfessionalId,
                    CustomerId = source.CustomerId,
                    IdentityCustomerId = source.IdentityCustomerId,
                    ServiceId = source.ServiceId,
                    ServiceName = source.ServiceName,
                    DurationMinutes = source.DurationMinutes,
                    Price = source.Price,
                    Date = date,
                    StartTime = source.StartTime,
                    EndTime = source.EndTime,
                    StartsAtUtc = DateTime.SpecifyKind(date.ToDateTime(source.StartTime), DateTimeKind.Utc),
                    EndsAtUtc = DateTime.SpecifyKind(date.ToDateTime(source.EndTime), DateTimeKind.Utc),
                    Status = ContextBookingStatus.Concluido,
                    CreatedAtUtc = source.CreatedAtUtc
                });
                addedEvidence.Add(new BookingFinancialSnapshot
                {
                    BookingId = id,
                    State = evidence.State,
                    OriginalServiceDate = date,
                    PriceCents = evidence.PriceCents,
                    PersonalOwnerId = evidence.PersonalOwnerId,
                    OriginalProfessionalId = evidence.OriginalProfessionalId,
                    CapturedById = evidence.CapturedById,
                    CapturedAtUtc = evidence.CapturedAtUtc
                });
            }
            db.ContextBookings.AddRange(addedBookings);
            db.Set<BookingFinancialSnapshot>().AddRange(addedEvidence);
            await db.SaveChangesAsync();
        }

        var today = DateOnly.FromDateTime(data.Clock.Now.UtcDateTime);
        var response = await scope.Owner.Client.GetFromJsonAsync<FinanceSummaryDto>(
            $"/api/v2/financeiro/resumo?from={today:yyyy-MM-dd}&to={scope.Date:yyyy-MM-dd}");
        Assert.NotNull(response);
        Assert.Equal(new FinanceAmountDto(206L * 7001, 206), response!.Receivable);
        Assert.Equal(206, response.Receivables.Count);
        Assert.Equal(206, response.Movements.Count(x => x.Status == "AReceber"));
    }

    [Fact]
    public async Task MigrationRollbackIsRefusedWhileNewPaymentDataExists()
    {
        const string previous = "20261017204052_AddCompanyBookingExceptionProposals";
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261021142353_AddReceiptPaymentDetailsAndPixKey");
        Assert.False(db.Database.HasPendingModelChanges());
        var user = new Usuario { Id = Guid.NewGuid(), Nome = "Pix QA", UserName = "pix@example.test", Email = "pix@example.test" };
        await using (var historical = HistoricalMigrationModel.CreateContext(connection,
            HistoricalMigrationModel.Target(db, "20261021142353_AddReceiptPaymentDetailsAndPixKey")))
        {
            HistoricalMigrationModel.AddRow(historical, typeof(Usuario).FullName!, user);
            HistoricalMigrationModel.AddRow(historical, typeof(ProfessionalPaymentSettings).FullName!,
                new ProfessionalPaymentSettings { UserId = user.Id, PixKey = "pix@example.test", UpdatedAtUtc = DateTime.UtcNow });
            await historical.SaveChangesAsync();
        }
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

using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Models;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Agendamentos.Api.Data;

namespace Agendamentos.IntegrationTests;

public sealed class ManualBookingReceiptTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    [Theory]
    [InlineData("Personal", false)]
    [InlineData("CompanyCash", false)]
    [InlineData("CompanyCash", true)]
    [InlineData("ProfessionalDirect", false)]
    [InlineData("ProfessionalDirect", true)]
    public async Task PositiveCapturedPriceIsReceivedWithoutChangingOutcomeSnapshotOrMonetaryTerms(string kind, bool known)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = kind == "Personal" ? await data.Personal(api) : await data.Company(api, known);
        var actor = kind == "ProfessionalDirect" ? scope.Professional : scope.Owner;
        await data.Paid(kind == "CompanyCash" ? null : actor.Id, kind == "CompanyCash" ? scope.CompanyId : null);
        var booking = await data.Book(scope);
        var snapshotPath = $"/api/v2/financeiro/atendimentos/{booking}/snapshot";
        var before = await scope.Owner.Client.GetFromJsonAsync<BookingFinancialSnapshotDto>(snapshotPath);
        var preview = await ManualReceiptTestData.Preview(actor, booking);
        Assert.Equal(kind == "Personal" ? "Personal" : known ? "Known" : "Unknown", preview.SnapshotState);
        Assert.Equal(7001L, preview.PriceCents);
        Assert.Equal("Pending", preview.Status);
        Assert.Null(preview.Receipt);
        Assert.True(Assert.Single(preview.Receivers, x => x.ReceiverKind == kind).CanConfirm);
        var input = ManualReceiptTestData.Input(preview, actor, kind);
        var receipt = await ManualReceiptTestData.Confirm(actor, booking, input);
        Assert.Equal(booking, receipt.BookingId);
        Assert.Equal(kind, receipt.ReceiverKind);
        Assert.Equal(actor.Id, receipt.ReceiverUserId);
        Assert.Equal(7001L, receipt.PriceCents);
        Assert.Equal("BRL", receipt.Currency);
        Assert.Equal(new DateTime(data.Clock.Now.UtcTicks - data.Clock.Now.UtcTicks % 10, DateTimeKind.Utc), receipt.ConfirmedAtUtc);
        Assert.Equal(before, await scope.Owner.Client.GetFromJsonAsync<BookingFinancialSnapshotDto>(snapshotPath));
        var after = await ManualReceiptTestData.Preview(actor, booking);
        Assert.Equal("Confirmed", after.Status);
        Assert.Equal(receipt, after.Receipt);
        Assert.All(after.Receivers, receiver => Assert.False(receiver.CanConfirm));
        var response = await actor.Client.GetAsync(ManualReceiptTestData.ListPath(scope.CompanyId is null || kind == "ProfessionalDirect" ? null : scope.CompanyId));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("receipt-private@example.test", body);
        Assert.DoesNotContain("11912345678", body);
        Assert.DoesNotContain("rentCents", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("commissionPercent", body, StringComparison.OrdinalIgnoreCase);
        var page = JsonSerializer.Deserialize<ManualBookingReceiptPageDto>(body, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.Equal(receipt, Assert.Single(page.Items).Receipt);
        await using var db = Fixture.CreateContext();
        var stored = await db.Set<ManualBookingReceipt>().SingleAsync();
        Assert.Equal(input.CommandId, stored.CommandId);
        Assert.Equal(actor.Id, stored.ActorId);
        Assert.Equal(scope.CompanyId, stored.CompanyId);
        Assert.Equal(kind == "CompanyCash" ? null : actor.Id, stored.FinancialOwnerUserId);
        Assert.Equal(scope.Professional.Id, stored.OriginalProfessionalId);
        Assert.Equal(scope.CustomerId, stored.CustomerId);
        Assert.Equal(scope.ServiceId, stored.ServiceId);
        Assert.Equal(ContextBookingStatus.Concluido, (await db.ContextBookings.SingleAsync()).Status);
        var audit = Assert.Single(await db.AuditEvents.Where(x => x.Action == "RecebimentoManual.Confirmado").ToArrayAsync());
        Assert.Equal(actor.Id, audit.ActorId);
        Assert.Equal(receipt.Id, audit.ResourceId);
        Assert.Equal(scope.CompanyId, audit.EmpresaId);
        Assert.Equal(receipt.ConfirmedAtUtc, audit.OccurredAt);
        stored.PriceCents++;
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task ProfessionalDirectUsesOwnCompanyBenefitAndCompanyPaidCycleDoesNotPayForOtherProfessional()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        await data.Paid(null, scope.CompanyId);
        var booking = await data.Book(scope);
        var preview = await ManualReceiptTestData.Preview(scope.Professional, booking);
        var input = ManualReceiptTestData.Input(preview, scope.Professional, "ProfessionalDirect");
        Assert.Equal(HttpStatusCode.Forbidden, (await scope.Professional.Client.PostAsJsonAsync(ManualReceiptTestData.ReceiptPath(booking), input)).StatusCode);
        var benefitResponse = await scope.Professional.Client.PostAsJsonAsync("/api/v2/empresas", new { nome = "Benefício próprio" });
        Assert.Equal(HttpStatusCode.Created, benefitResponse.StatusCode);
        var benefit = (await benefitResponse.Content.ReadFromJsonAsync<EmpresaDto>())!;
        await data.Paid(null, benefit.Id);
        var rights = (await scope.Professional.Client.GetFromJsonAsync<PlanEntitlementDto>("/api/v2/particular/direitos"))!;
        Assert.Equal(benefit.Id, rights.BenefitFromCompanyId);
        Assert.Null(rights.PaidCycle);
        await ManualReceiptTestData.Confirm(scope.Professional, booking, input);
    }

    [Fact]
    public async Task PaymentConfirmationGrantAloneListsPreviewsAndConfirmsWithoutAgendaOrDashboard()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api, true);
        using var attendant = await data.Attendant(api, scope);
        await data.Grant(scope, attendant, FuncoesEmpresa.FinanceiroPagamentosConfirmar, true);
        await data.Paid(null, scope.CompanyId);
        var booking = await data.Book(scope);
        Assert.Equal(HttpStatusCode.NotFound, (await attendant.Client.GetAsync($"{scope.BookingsPath}/{booking}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await attendant.Client.GetAsync($"/api/v2/financeiro/atendimentos/{booking}/snapshot")).StatusCode);
        var list = await attendant.Client.GetAsync(ManualReceiptTestData.ListPath(scope.CompanyId));
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Equal(booking, Assert.Single((await list.Content.ReadFromJsonAsync<ManualBookingReceiptPageDto>())!.Items).BookingId);
        var preview = await ManualReceiptTestData.Preview(attendant, booking);
        Assert.DoesNotContain(preview.Receivers, x => x.ReceiverKind == "ProfessionalDirect");
        await ManualReceiptTestData.Confirm(attendant, booking, ManualReceiptTestData.Input(preview, attendant, "CompanyCash"));
    }

    [Theory]
    [InlineData("FinanceiroDashboardLer")]
    [InlineData("FinanceiroDespesasGerir")]
    [InlineData("FinanceiroRelatoriosExportar")]
    [InlineData("AgendaGerir")]
    public async Task OtherPositiveGrantsDoNotAuthorizeCompanyCashOrReceivingForSomeoneElse(string permission)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        using var attendant = await data.Attendant(api, scope);
        await data.Grant(scope, attendant, permission, true);
        await data.Paid(null, scope.CompanyId);
        var booking = await data.Book(scope);
        var preview = await ManualReceiptTestData.Preview(scope.Owner, booking);
        var input = ManualReceiptTestData.Input(preview, attendant, "CompanyCash");
        Assert.Equal(HttpStatusCode.NotFound, (await attendant.Client.PostAsJsonAsync(ManualReceiptTestData.ReceiptPath(booking), input)).StatusCode);
        await data.Grant(scope, attendant, FuncoesEmpresa.FinanceiroPagamentosConfirmar, true);
        Assert.Equal(HttpStatusCode.Conflict, (await attendant.Client.PostAsJsonAsync(ManualReceiptTestData.ReceiptPath(booking),
            input with { ReceiverUserId = scope.Professional.Id })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await attendant.Client.PostAsJsonAsync(ManualReceiptTestData.ReceiptPath(booking),
            input with { ReceiverKind = "ProfessionalDirect" })).StatusCode);
        await AssertNoReceipt();
    }

    [Theory]
    [InlineData("Personal")]
    [InlineData("CompanyCash")]
    public async Task FreeHistoryIsBlockedAndPilotHistoryStaysReadableButNeitherCreatesReceipt(string kind)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = kind == "Personal" ? await data.Personal(api) : await data.Company(api);
        var booking = await data.Book(scope);
        if (kind == "Personal")
        {
            foreach (var path in new[] { ManualReceiptTestData.ReceiptPath(booking), ManualReceiptTestData.ListPath(scope.CompanyId) })
            {
                var blocked = await scope.Owner.Client.GetAsync(path);
                Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
                Assert.Equal("FINANCEIRO_BLOQUEADO",
                    (await blocked.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());
            }
            await AssertNoReceipt();
            return;
        }
        var preview = await ManualReceiptTestData.Preview(scope.Owner, booking);
        Assert.False(Assert.Single(preview.Receivers, x => x.ReceiverKind == kind).CanConfirm);
        Assert.Equal(HttpStatusCode.OK, (await scope.Owner.Client.GetAsync(ManualReceiptTestData.ListPath(scope.CompanyId))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await scope.Owner.Client.PostAsJsonAsync(ManualReceiptTestData.ReceiptPath(booking),
            ManualReceiptTestData.Input(preview, scope.Owner, kind))).StatusCode);
        await AssertNoReceipt();
    }

    [Theory]
    [InlineData("Agendado")]
    [InlineData("Cancelado")]
    [InlineData("NaoCompareceu")]
    [InlineData("zero")]
    [InlineData("legacy")]
    [InlineData("price")]
    public async Task NonConcludedZeroLegacyAndInconsistentCaptureAreBlockedBeforeFirstWriting(string condition)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Personal(api, condition == "zero" ? 0m : 70.01m);
        await data.Paid(scope.Owner.Id, null);
        var booking = await data.Book(scope, conclude: condition is not ("Agendado" or "Cancelado" or "NaoCompareceu"));
        if (condition == "Cancelado") await data.Outcome(scope, booking, "cancelar");
        if (condition == "NaoCompareceu") await data.Outcome(scope, booking, "nao-compareceu");
        await using (var db = Fixture.CreateContext())
        {
            if (condition == "legacy") await db.Set<BookingFinancialSnapshot>().Where(x => x.BookingId == booking).ExecuteDeleteAsync();
            if (condition == "price") await db.Set<BookingFinancialSnapshot>().Where(x => x.BookingId == booking)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.PriceCents, 7002));
        }
        var previewResponse = await scope.Owner.Client.GetAsync(ManualReceiptTestData.ReceiptPath(booking));
        var input = new ConfirmManualBookingReceiptInput(Guid.NewGuid(), "Personal", scope.Owner.Id,
            condition == "zero" ? 0 : 7001, scope.CustomerId, "Cliente recebido", scope.ServiceId, "Serviço recebido");
        if (condition != "price")
        {
            Assert.Equal(HttpStatusCode.OK, previewResponse.StatusCode);
            var preview = (await previewResponse.Content.ReadFromJsonAsync<ManualBookingReceiptPreviewDto>())!;
            Assert.NotEmpty(preview.BlockingReasons);
            Assert.All(preview.Receivers, receiver => Assert.False(receiver.CanConfirm));
            if (condition == "zero") Assert.Contains("ZERO_PRICE_DECISION_PENDING", preview.BlockingReasons);
            if (condition == "legacy") Assert.Contains("FINANCIAL_SNAPSHOT_REQUIRED", preview.BlockingReasons);
        }
        var response = await scope.Owner.Client.PostAsJsonAsync(ManualReceiptTestData.ReceiptPath(booking), input);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await AssertNoReceipt();
    }

    [Theory]
    [InlineData("command")]
    [InlineData("kind")]
    [InlineData("receiver")]
    [InlineData("price")]
    [InlineData("customer")]
    [InlineData("customerName")]
    [InlineData("service")]
    [InlineData("serviceName")]
    [InlineData("unknownField")]
    [InlineData("fraction")]
    public async Task StrictPayloadAndCurrentExpectationsRejectMalformedOrStaleConfirmation(string change)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Personal(api);
        await data.Paid(scope.Owner.Id, null);
        var booking = await data.Book(scope);
        var input = ManualReceiptTestData.Input(await ManualReceiptTestData.Preview(scope.Owner, booking), scope.Owner, "Personal");
        var invalid = change switch
        {
            "command" => input with { CommandId = Guid.Empty },
            "kind" => input with { ReceiverKind = "automatic" },
            "receiver" => input with { ReceiverUserId = Guid.NewGuid() },
            "price" => input with { ExpectedPriceCents = 7002 },
            "customer" => input with { ExpectedCustomerId = Guid.NewGuid() },
            "customerName" => input with { ExpectedCustomerName = "Cliente obsoleto" },
            "service" => input with { ExpectedServiceId = Guid.NewGuid() },
            "serviceName" => input with { ExpectedServiceName = "Serviço obsoleto" },
            _ => input
        };
        HttpResponseMessage response;
        if (change is "unknownField" or "fraction")
        {
            var payload = JsonSerializer.SerializeToElement(input, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            var fields = payload.EnumerateObject().ToDictionary(x => x.Name, x => (object)x.Value);
            if (change == "unknownField") fields["actorId"] = scope.Owner.Id;
            else fields["expectedPriceCents"] = 7001.5m;
            response = await scope.Owner.Client.PostAsJsonAsync(ManualReceiptTestData.ReceiptPath(booking), fields);
        }
        else response = await scope.Owner.Client.PostAsJsonAsync(ManualReceiptTestData.ReceiptPath(booking), invalid);
        Assert.Equal(change is "command" or "kind" or "unknownField" or "fraction" ? HttpStatusCode.BadRequest : HttpStatusCode.Conflict,
            response.StatusCode);
        await AssertNoReceipt();
    }

    [Fact]
    public async Task ReplayKeepsCanonicalPayloadAfterRenameAndLostGrantOrCycleAndCommandLookupIsActorBound()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        using var attendant = await data.Attendant(api, scope);
        using var outsider = await ManualReceiptTestData.User(api);
        await data.Grant(scope, attendant, FuncoesEmpresa.FinanceiroPagamentosConfirmar, true);
        var cycle = await data.Paid(null, scope.CompanyId, data.Clock.Now.UtcDateTime.AddHours(1));
        var booking = await data.Book(scope);
        var input = ManualReceiptTestData.Input(await ManualReceiptTestData.Preview(attendant, booking), attendant, "CompanyCash");
        var receipt = await ManualReceiptTestData.Confirm(attendant, booking, input);
        await data.Grant(scope, attendant, FuncoesEmpresa.FinanceiroPagamentosConfirmar, false);
        await using (var db = Fixture.CreateContext())
        {
            await db.ContextCustomers.Where(x => x.Id == scope.CustomerId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Name, "Nome posterior"));
            await db.Users.Where(x => x.Id == attendant.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Nome, "Autor posterior"));
            await db.ContextServices.Where(x => x.Id == scope.ServiceId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Name, "Catálogo posterior"));
        }
        data.Clock.Now = new DateTimeOffset(cycle.EndsAtUtc);
        Assert.Equal(receipt, await ManualReceiptTestData.Confirm(attendant, booking, input));
        var lookup = await attendant.Client.GetAsync(ManualReceiptTestData.CommandPath(input.CommandId!.Value));
        Assert.Equal(HttpStatusCode.OK, lookup.StatusCode);
        Assert.True(lookup.Headers.CacheControl?.NoStore);
        var command = (await lookup.Content.ReadFromJsonAsync<ManualBookingReceiptCommandDto>())!;
        Assert.Equal("Confirmed", command.State);
        Assert.Equal(receipt, command.Receipt);
        var foreign = await outsider.Client.GetAsync(ManualReceiptTestData.CommandPath(input.CommandId.Value));
        Assert.Equal(HttpStatusCode.OK, foreign.StatusCode);
        Assert.Equal("NotFound", (await foreign.Content.ReadFromJsonAsync<ManualBookingReceiptCommandDto>())!.State);
        Assert.Equal(HttpStatusCode.NotFound, (await attendant.Client.GetAsync(ManualReceiptTestData.ReceiptPath(booking))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await attendant.Client.PostAsJsonAsync(ManualReceiptTestData.ReceiptPath(booking),
            input with { ExpectedCustomerName = "Nome posterior" })).StatusCode);
        var next = await data.Book(scope, "11:00");
        Assert.Equal(HttpStatusCode.NotFound, (await attendant.Client.PostAsJsonAsync(ManualReceiptTestData.ReceiptPath(next),
            input with { CommandId = Guid.NewGuid() })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await attendant.Client.PostAsJsonAsync(ManualReceiptTestData.ReceiptPath(next), input)).StatusCode);
        await using var evidence = Fixture.CreateContext();
        Assert.Single(await evidence.Set<ManualBookingReceipt>().ToArrayAsync());
        Assert.Single(await evidence.AuditEvents.Where(x => x.Action == "RecebimentoManual.Confirmado").ToArrayAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConcurrentConfirmationsPersistExactlyOneReceiptAndOneAudit(bool sameCommand)
    {
        var rendezvous = new InsertRendezvous();
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api(rendezvous);
        using var scope = await data.Personal(api);
        await data.Paid(scope.Owner.Id, null);
        var booking = await data.Book(scope);
        var first = ManualReceiptTestData.Input(await ManualReceiptTestData.Preview(scope.Owner, booking), scope.Owner, "Personal");
        var second = first with { CommandId = sameCommand ? first.CommandId : Guid.NewGuid() };
        rendezvous.Enabled = true;
        var responses = await Task.WhenAll(scope.Owner.Client.PostAsJsonAsync(ManualReceiptTestData.ReceiptPath(booking), first),
            scope.Owner.Client.PostAsJsonAsync(ManualReceiptTestData.ReceiptPath(booking), second)).WaitAsync(TimeSpan.FromSeconds(30));
        rendezvous.Enabled = false;
        Assert.Equal(2, rendezvous.Arrivals);
        Assert.Equal(sameCommand ? new[] { HttpStatusCode.OK, HttpStatusCode.OK } : new[] { HttpStatusCode.OK, HttpStatusCode.Conflict },
            responses.Select(x => x.StatusCode).OrderBy(x => (int)x));
        if (sameCommand)
            Assert.Equal(await responses[0].Content.ReadFromJsonAsync<ManualBookingReceiptDto>(),
                await responses[1].Content.ReadFromJsonAsync<ManualBookingReceiptDto>());
        await using var db = Fixture.CreateContext();
        Assert.Single(await db.Set<ManualBookingReceipt>().ToArrayAsync());
        Assert.Single(await db.AuditEvents.Where(x => x.Action == "RecebimentoManual.Confirmado").ToArrayAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AcceptedProfessionalTransferAndRoundTripNeverRestoreReceiptEligibility(bool roundTrip)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        using var destination = await ManualReceiptTestData.User(api);
        await data.Paid(null, scope.CompanyId);
        await data.Paid(scope.Professional.Id, null);
        var spaceResponse = await scope.Owner.Client.PostAsJsonAsync($"/api/v2/empresas/{scope.CompanyId}/espacos", new { nome = "Sala transferência" });
        Assert.Equal(HttpStatusCode.Created, spaceResponse.StatusCode);
        var space = (await spaceResponse.Content.ReadFromJsonAsync<EspacoDto>())!.Id;
        await ManualReceiptTestData.Join(scope.Owner, destination, scope.CompanyId!.Value, space, scope.Date);
        var booking = await data.Book(scope, conclude: false);
        using var customer = api.CreateClient();
        var destinations = new[] { (Actor: destination, Space: space), (Actor: scope.Professional, Space: scope.SpaceId!.Value) };
        foreach (var target in destinations.Take(roundTrip ? 2 : 1))
        {
            var proposal = await scope.Owner.Client.PostAsJsonAsync($"{scope.BookingsPath}/{booking}/propostas",
                new { date = scope.Date, startTime = target.Actor.Id == destination.Id ? "11:00" : "12:00", professionalId = target.Actor.Id, spaceId = target.Space });
            Assert.Equal(HttpStatusCode.Created, proposal.StatusCode);
            var linkResponse = await scope.Owner.Client.PostAsync($"{scope.BookingsPath}/{booking}/link-cliente", null);
            var link = (await linkResponse.Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
            Assert.Equal(HttpStatusCode.OK, (await customer.PostAsJsonAsync("/api/v2/cliente/atendimento/proposta/aceitar", new { link.Token })).StatusCode);
        }
        await data.Outcome(scope, booking, "concluir");
        var preview = await ManualReceiptTestData.Preview(scope.Owner, booking);
        Assert.True(preview.AttributionNeedsReview);
        Assert.Contains("FINANCIAL_ATTRIBUTION_REVIEW_REQUIRED", preview.BlockingReasons);
        Assert.Equal(HttpStatusCode.Conflict, (await scope.Owner.Client.PostAsJsonAsync(ManualReceiptTestData.ReceiptPath(booking),
            ManualReceiptTestData.Input(preview, scope.Owner, "CompanyCash"))).StatusCode);
        Assert.Equal(roundTrip ? HttpStatusCode.Conflict : HttpStatusCode.NotFound, (await scope.Professional.Client.PostAsJsonAsync(ManualReceiptTestData.ReceiptPath(booking),
            ManualReceiptTestData.Input(preview, scope.Professional, "ProfessionalDirect"))).StatusCode);
        await AssertNoReceipt();
    }

    [Fact]
    public async Task PersonalAndCompanyScopesAreExplicitAndNeverRevealAnotherContextOrPersonalReceipt()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var first = await data.Company(api);
        using var second = await data.Company(api);
        using var personal = await data.Personal(api);
        await data.Paid(null, first.CompanyId);
        await data.Paid(personal.Owner.Id, null);
        var companyBooking = await data.Book(first);
        var otherCompanyBooking = await data.Book(second);
        var personalBooking = await data.Book(personal);
        var ownPreview = await ManualReceiptTestData.Preview(first.Owner, companyBooking);
        await ManualReceiptTestData.Confirm(first.Owner, companyBooking, ManualReceiptTestData.Input(ownPreview, first.Owner, "CompanyCash"));
        var personalPreview = await ManualReceiptTestData.Preview(personal.Owner, personalBooking);
        await ManualReceiptTestData.Confirm(personal.Owner, personalBooking, ManualReceiptTestData.Input(personalPreview, personal.Owner, "Personal"));
        var list = (await first.Owner.Client.GetFromJsonAsync<ManualBookingReceiptPageDto>(ManualReceiptTestData.ListPath(first.CompanyId)))!;
        Assert.Equal(companyBooking, Assert.Single(list.Items).BookingId);
        Assert.Equal(HttpStatusCode.NotFound, (await first.Owner.Client.GetAsync(ManualReceiptTestData.ListPath(second.CompanyId))).StatusCode);
        foreach (var foreign in new[] { otherCompanyBooking, personalBooking })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await first.Owner.Client.GetAsync(ManualReceiptTestData.ReceiptPath(foreign))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await first.Owner.Client.PostAsJsonAsync(ManualReceiptTestData.ReceiptPath(foreign),
                ManualReceiptTestData.Input(ownPreview, first.Owner, "CompanyCash"))).StatusCode);
        }
        foreach (var query in new[] { "", "?context=Company", $"?context=Personal&companyId={first.CompanyId}", "?context=All", "?context=Personal&limit=101" })
            Assert.Equal(HttpStatusCode.BadRequest, (await first.Owner.Client.GetAsync($"/api/v2/financeiro/recebimentos/atendimentos{query}")).StatusCode);
    }

    [Fact]
    public async Task ListCursorPagesInOrderAndIsRejectedWhenTamperedOrReplayedByAnotherActorOrScope()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        using var other = await data.Company(api);
        await data.Paid(null, scope.CompanyId);
        await data.Paid(scope.Owner.Id, null);
        await data.Paid(null, other.CompanyId);
        using var reader = await data.Attendant(api, scope);
        await data.Grant(scope, reader, FuncoesEmpresa.FinanceiroDashboardLer, true);
        var bookings = new[] { await data.Book(scope, "09:00"), await data.Book(scope, "10:00"), await data.Book(scope, "11:00") };
        var expected = bookings.OrderByDescending(x => x.ToString("N"), StringComparer.Ordinal).ToArray();
        var path = ManualReceiptTestData.ListPath(scope.CompanyId);
        var first = await Page(scope.Owner, $"{path}&limit=2");
        Assert.Equal(expected[..2], first.Items.Select(x => x.BookingId));
        Assert.NotNull(first.NextCursor);
        var cursor = first.NextCursor!;
        var second = await Page(scope.Owner, $"{path}&limit=2&cursor={cursor}");
        Assert.Equal(expected[2..], second.Items.Select(x => x.BookingId));
        Assert.Null(second.NextCursor);
        var decoded = Encoding.ASCII.GetString(WebEncoders.Base64UrlDecode(cursor)).Split('|');
        Assert.Equal(7, decoded.Length);
        Assert.Equal(new[] { "1", "manual-receipts", scope.Owner.Id.ToString("N"), "Company", scope.CompanyId!.Value.ToString("N") },
            decoded[..5]);
        Assert.Equal(expected[1].ToString("N"), decoded[6]);
        string Encode(params string[] parts) => WebEncoders.Base64UrlEncode(Encoding.ASCII.GetBytes(string.Join('|', parts)));
        string[] With(int index, string value) => decoded.Select((x, i) => i == index ? value : x).ToArray();
        var tampered = new[]
        {
            "%21%21", new string('A', 513), Encode("not-a-cursor"), cursor[..^2], Encode(With(0, "2")),
            Encode(With(1, "personal-expenses")), Encode(With(5, "-1")), Encode(With(6, Guid.Empty.ToString("N"))),
            Encode(With(2, scope.Owner.Id.ToString("N").ToUpperInvariant())), Encode([.. decoded, "x"])
        };
        foreach (var value in tampered)
            await AssertInvalid(scope.Owner, $"{path}&limit=2&cursor={value}");
        Assert.Equal(cursor, Encode(decoded));
        Assert.Equal(expected[..2], (await Page(reader, $"{path}&limit=2")).Items.Select(x => x.BookingId));
        await AssertInvalid(reader, $"{path}&limit=2&cursor={cursor}");
        Assert.Empty((await Page(scope.Owner, $"{ManualReceiptTestData.ListPath()}&limit=2")).Items);
        await AssertInvalid(scope.Owner, $"{ManualReceiptTestData.ListPath()}&limit=2&cursor={cursor}");
        Assert.Empty((await Page(other.Owner, $"{ManualReceiptTestData.ListPath(other.CompanyId)}&limit=2")).Items);
        await AssertInvalid(other.Owner, $"{ManualReceiptTestData.ListPath(other.CompanyId)}&limit=2&cursor={cursor}");
        await AssertInvalid(scope.Owner, $"{ManualReceiptTestData.ListPath(other.CompanyId)}&limit=2&cursor={cursor}");
        Assert.Equal(HttpStatusCode.NotFound,
            (await scope.Owner.Client.GetAsync($"{ManualReceiptTestData.ListPath(other.CompanyId)}&limit=2")).StatusCode);

        static async Task<ManualBookingReceiptPageDto> Page(ManualReceiptTestData.Actor actor, string url)
        {
            var response = await actor.Client.GetAsync(url);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<ManualBookingReceiptPageDto>())!;
        }

        static async Task AssertInvalid(ManualReceiptTestData.Actor actor, string url)
        {
            var response = await actor.Client.GetAsync(url);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("DADOS_INVALIDOS", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());
        }
    }

    [Fact]
    public async Task ValidForeignKeysCannotLaunderAnotherProfessionalOrCompanyAsCapturedOrigin()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var first = await data.Company(api);
        using var second = await data.Company(api);
        await data.Paid(null, first.CompanyId);
        var booking = await data.Book(first);
        var input = ManualReceiptTestData.Input(await ManualReceiptTestData.Preview(first.Owner, booking), first.Owner, "CompanyCash");
        await using (var db = Fixture.CreateContext())
            await db.Set<BookingFinancialSnapshot>().Where(x => x.BookingId == booking).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.CompanyId, second.CompanyId)
                .SetProperty(x => x.OriginalProfessionalId, second.Professional.Id)
                .SetProperty(x => x.MembershipId, second.MembershipId)
                .SetProperty(x => x.AgreementInvitationId, second.AgreementId));
        Assert.Equal(HttpStatusCode.Conflict, (await first.Owner.Client.PostAsJsonAsync(ManualReceiptTestData.ReceiptPath(booking), input)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await second.Professional.Client.GetAsync(ManualReceiptTestData.ReceiptPath(booking))).StatusCode);
        await AssertNoReceipt();
    }

    [Fact]
    public async Task MigrationAddsReceiptStorageToFilledSnapshotBaselineAndRefusesDroppingFinancialHistory()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Personal(api);
        var booking = await data.Book(scope);
        var connection = await Fixture.CreateEmptyDatabaseAsync();
        await using var baseline = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
        const string baselineMigration = "20261005220758_AddMonetaryTermsAndBookingFinancialSnapshots";
        await baseline.GetService<IMigrator>().MigrateAsync(baselineMigration);
        await using var historical = HistoricalMigrationModel.CreateContext(connection,
            HistoricalMigrationModel.Target(baseline, baselineMigration));
        await using (var source = Fixture.CreateContext())
        {
            var ownerId = scope.Owner.Id;
            var user = await source.Users.AsNoTracking().SingleAsync(x => x.Id == ownerId);
            var customer = await source.ContextCustomers.AsNoTracking().SingleAsync(x => x.Id == scope.CustomerId);
            var service = await source.ContextServices.AsNoTracking().SingleAsync(x => x.Id == scope.ServiceId);
            var bookingRow = await source.ContextBookings.AsNoTracking().SingleAsync(x => x.Id == booking);
            var snapshot = await source.Set<BookingFinancialSnapshot>().AsNoTracking()
                .SingleAsync(x => x.BookingId == booking);
            HistoricalMigrationModel.AddRow(historical, typeof(Usuario).FullName!, user);
            HistoricalMigrationModel.AddRow(historical, typeof(ContextCustomer).FullName!, customer);
            HistoricalMigrationModel.AddRow(historical, typeof(ContextService).FullName!, service);
            HistoricalMigrationModel.AddRow(historical, typeof(ContextBooking).FullName!, bookingRow);
            HistoricalMigrationModel.AddRow(historical, typeof(BookingFinancialSnapshot).FullName!, snapshot);
            await historical.SaveChangesAsync();
        }
        await baseline.GetService<IMigrator>().MigrateAsync(PreExpenseMigration);
        Assert.False(baseline.Database.HasPendingModelChanges());
        Assert.Empty(await baseline.Set<ManualBookingReceipt>().Select(x => x.Id).ToArrayAsync());
        Assert.Equal(7001L, (await baseline.Set<BookingFinancialSnapshot>().SingleAsync(x => x.BookingId == booking)).PriceCents);
        Assert.Equal(ContextBookingStatus.Concluido, await baseline.ContextBookings.Where(x => x.Id == booking)
            .Select(x => x.Status).SingleAsync());
        var applied = (await baseline.Database.GetAppliedMigrationsAsync()).ToArray();
        await baseline.GetService<IMigrator>().MigrateAsync(PreExpenseMigration);
        Assert.Equal(applied, await baseline.Database.GetAppliedMigrationsAsync());
        var error = await Assert.ThrowsAsync<NotSupportedException>(() => baseline.GetService<IMigrator>()
            .MigrateAsync("20261005220758_AddMonetaryTermsAndBookingFinancialSnapshots"));
        Assert.Contains("recebimentos", error.Message, StringComparison.OrdinalIgnoreCase);
        var afterRejectedRollback = (await baseline.Database.GetAppliedMigrationsAsync()).ToArray();
        Assert.Equal(applied.Where(x => x != "20261008221200_AddCustomerIdentityMerges"), afterRejectedRollback);
        Assert.Equal(7001L, (await baseline.Set<BookingFinancialSnapshot>().SingleAsync()).PriceCents);
        await baseline.GetService<IMigrator>().MigrateAsync(PreExpenseMigration);
        Assert.Equal(applied, await baseline.Database.GetAppliedMigrationsAsync());
        Assert.Equal(7001L, (await baseline.Set<BookingFinancialSnapshot>().SingleAsync()).PriceCents);
    }

    private const string PreExpenseMigration = "20261008221200_AddCustomerIdentityMerges";

    private async Task AssertNoReceipt()
    {
        await using var db = Fixture.CreateContext();
        Assert.Empty(await db.Set<ManualBookingReceipt>().ToArrayAsync());
        Assert.Empty(await db.AuditEvents.Where(x => x.Action == "RecebimentoManual.Confirmado").ToArrayAsync());
    }

    private sealed class InsertRendezvous : DbCommandInterceptor
    {
        private readonly TaskCompletionSource _both = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _arrivals;
        public bool Enabled { get; set; }
        public int Arrivals => _arrivals;
        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            if (!Enabled || !command.CommandText.Contains("INSERT INTO \"ManualBookingReceipts\"", StringComparison.Ordinal)) return result;
            if (Interlocked.Increment(ref _arrivals) == 2) _both.TrySetResult();
            await _both.Task.WaitAsync(TimeSpan.FromSeconds(15), ct);
            return result;
        }
    }
}

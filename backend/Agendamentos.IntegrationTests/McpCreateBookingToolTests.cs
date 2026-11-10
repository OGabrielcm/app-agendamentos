using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Contexts;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.IntegrationTests;

public sealed class McpCreateBookingToolTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static readonly DateOnly Date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(8);

    private static async Task<JsonElement> CallAsync(HttpClient client, object arguments)
    {
        var response = await client.PostAsJsonAsync("/api/v2/mcp", new
        {
            jsonrpc = "2.0",
            id = 1,
            method = "tools/call",
            @params = new { name = "criar_atendimento", arguments }
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("result");
    }

    private static string Situation(JsonElement result) =>
        result.GetProperty("structuredContent").GetProperty("situacao").GetString()!;

    private static string Code(JsonElement result)
    {
        Assert.True(result.GetProperty("isError").GetBoolean());
        return result.GetProperty("structuredContent").GetProperty("codigo").GetString()!;
    }

    private static async Task<Guid> CustomerAsync(HttpClient owner, string name)
    {
        var response = await owner.PostAsJsonAsync("/api/v2/particular/clientes",
            new { name, email = $"{Guid.NewGuid():N}@mcp.test", mobile = Random.Shared.NextInt64(10000000000, 99999999999).ToString() });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ContextCustomerDto>())!.Id;
    }

    private static async Task ServiceAsync(HttpClient owner, string name)
    {
        (await owner.PostAsJsonAsync("/api/v2/particular/servicos", new { name, durationMinutes = 45, price = 60m }))
            .EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Preview_asks_for_missing_time_and_writes_only_after_confirmation()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await api.AttendantAsync();
        var customer = await CustomerAsync(owner, "Fábio Nunes");
        await ServiceAsync(owner, "Corte");

        var noTime = await CallAsync(owner, new { cliente = "fabio nunes", servico = "corte", data = Date.ToString("yyyy-MM-dd") });
        Assert.False(noTime.GetProperty("isError").GetBoolean());
        Assert.Equal("informar_horario", Situation(noTime));
        var noDate = await CallAsync(owner, new { cliente = "Fábio", servico = "Corte" });
        Assert.Equal("informar_data", Situation(noDate));

        var preview = await CallAsync(owner, new { cliente = "Fábio Nunes", servico = "Corte", data = Date.ToString("yyyy-MM-dd"), horario = "14:00" });
        Assert.Equal("aguardando_confirmacao", Situation(preview));
        var content = preview.GetProperty("structuredContent");
        Assert.Equal(customer, content.GetProperty("clienteId").GetGuid());
        Assert.Equal("14:45", content.GetProperty("termino").GetString());
        await using (var db = Fixture.CreateContext())
            Assert.Equal(0, await db.ContextBookings.CountAsync());

        var token = content.GetProperty("confirmacao").GetString()!;
        var created = await CallAsync(owner, new { confirmacao = token });
        Assert.Equal("criado", Situation(created));
        var bookingId = created.GetProperty("structuredContent").GetProperty("atendimentoId").GetGuid();
        await using (var db = Fixture.CreateContext())
        {
            var booking = await db.ContextBookings.SingleAsync();
            Assert.Equal(bookingId, booking.Id);
            Assert.Equal(customer, booking.CustomerId);
            Assert.Equal(Date, booking.Date);
            Assert.Equal(new TimeOnly(14, 0), booking.StartTime);
            Assert.Equal(ContextBookingStatus.Agendado, booking.Status);
            Assert.True(await db.AuditEvents.AnyAsync(x => x.ResourceId == bookingId && x.Action == "AgendamentoContextual.Criado"));
        }

        Assert.Equal("CONFIRMACAO_USADA", Code(await CallAsync(owner, new { confirmacao = token })));
        await using (var db = Fixture.CreateContext())
            Assert.Equal(1, await db.ContextBookings.CountAsync());
    }

    [Fact]
    public async Task Repeated_names_and_unknown_records_ask_instead_of_guessing()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await api.AttendantAsync();
        var first = await CustomerAsync(owner, "Ana Souza");
        var second = await CustomerAsync(owner, "ana  souza");
        await ServiceAsync(owner, "Corte");
        await ServiceAsync(owner, "Corte e barba");

        var ambiguous = await CallAsync(owner, new { cliente = "Ana Souza", servico = "Corte", data = Date.ToString("yyyy-MM-dd"), horario = "10:00" });
        Assert.False(ambiguous.GetProperty("isError").GetBoolean());
        Assert.Equal("escolher_cliente", Situation(ambiguous));
        var options = ambiguous.GetProperty("structuredContent").GetProperty("opcoes").EnumerateArray()
            .Select(x => x.GetProperty("id").GetGuid()).ToHashSet();
        Assert.Equal(new HashSet<Guid> { first, second }, options);

        var exactService = await CallAsync(owner, new { cliente_id = first.ToString(), servico = "corte", data = Date.ToString("yyyy-MM-dd"), horario = "10:00" });
        Assert.Equal("aguardando_confirmacao", Situation(exactService));
        var partialService = await CallAsync(owner, new { cliente_id = first.ToString(), servico = "cor", data = Date.ToString("yyyy-MM-dd"), horario = "10:00" });
        Assert.Equal("escolher_servico", Situation(partialService));

        Assert.Equal("CLIENTE_NAO_ENCONTRADO", Code(await CallAsync(owner,
            new { cliente = "Zuleica", servico = "Corte", data = Date.ToString("yyyy-MM-dd"), horario = "10:00" })));
        Assert.Equal("SERVICO_NAO_ENCONTRADO", Code(await CallAsync(owner,
            new { cliente_id = first.ToString(), servico = "Massagem", data = Date.ToString("yyyy-MM-dd"), horario = "10:00" })));
        Assert.Equal("DADOS_INVALIDOS", Code(await CallAsync(owner,
            new { cliente_id = first.ToString(), servico = "Corte", data = Date.ToString("yyyy-MM-dd"), horario = "10h" })));

        await using var db = Fixture.CreateContext();
        Assert.Equal(0, await db.ContextBookings.CountAsync());
    }

    [Fact]
    public async Task Confirmation_belongs_to_its_account_and_preview_reports_conflicts()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await api.AttendantAsync();
        using var stranger = await api.AttendantAsync();
        var customer = await CustomerAsync(owner, "Carla Dias");
        await ServiceAsync(owner, "Escova");
        await ServiceAsync(stranger, "Escova");

        Assert.Equal("CLIENTE_NAO_ENCONTRADO", Code(await CallAsync(stranger,
            new { cliente_id = customer.ToString(), servico = "Escova", data = Date.ToString("yyyy-MM-dd"), horario = "09:00" })));

        var preview = await CallAsync(owner, new { cliente = "Carla", servico = "Escova", data = Date.ToString("yyyy-MM-dd"), horario = "09:00" });
        var token = preview.GetProperty("structuredContent").GetProperty("confirmacao").GetString()!;
        Assert.Equal("CONFIRMACAO_INVALIDA", Code(await CallAsync(stranger, new { confirmacao = token })));
        Assert.Equal("CONFIRMACAO_INVALIDA", Code(await CallAsync(owner, new { confirmacao = token[..^4] + "AAAA" })));
        Assert.Equal("criado", Situation(await CallAsync(owner, new { confirmacao = token })));

        var conflict = await CallAsync(owner, new { cliente = "Carla", servico = "Escova", data = Date.ToString("yyyy-MM-dd"), horario = "09:30" });
        Assert.Equal("HORARIO_INDISPONIVEL", Code(conflict));
        var past = await CallAsync(owner, new { cliente = "Carla", servico = "Escova", data = "2020-01-01", horario = "09:00" });
        Assert.True(past.GetProperty("isError").GetBoolean());

        await using var db = Fixture.CreateContext();
        Assert.Equal(1, await db.ContextBookings.CountAsync());
    }

    private static async Task<string> PreviewTokenAsync(HttpClient owner, object arguments)
    {
        var preview = await CallAsync(owner, arguments);
        Assert.Equal("aguardando_confirmacao", Situation(preview));
        return preview.GetProperty("structuredContent").GetProperty("confirmacao").GetString()!;
    }

    [Fact]
    public async Task Confirmation_cannot_be_reused_after_cancel_or_reschedule()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await api.AttendantAsync();
        await CustomerAsync(owner, "Davi Rocha");
        await ServiceAsync(owner, "Corte");
        var day = Date.ToString("yyyy-MM-dd");

        var cancelled = await PreviewTokenAsync(owner, new { cliente = "Davi", servico = "Corte", data = day, horario = "08:00" });
        var first = (await CallAsync(owner, new { confirmacao = cancelled }))
            .GetProperty("structuredContent").GetProperty("atendimentoId").GetGuid();
        (await owner.PutAsync($"/api/v2/particular/agendamentos/{first}/cancelar", null)).EnsureSuccessStatusCode();
        Assert.Equal("CONFIRMACAO_USADA", Code(await CallAsync(owner, new { confirmacao = cancelled })));

        var moved = await PreviewTokenAsync(owner, new { cliente = "Davi", servico = "Corte", data = day, horario = "10:00" });
        var second = (await CallAsync(owner, new { confirmacao = moved }))
            .GetProperty("structuredContent").GetProperty("atendimentoId").GetGuid();
        (await owner.PostAsJsonAsync($"/api/v2/particular/agendamentos/{second}/remarcar",
            new { date = day, startTime = "16:00" })).EnsureSuccessStatusCode();
        Assert.Equal("CONFIRMACAO_USADA", Code(await CallAsync(owner, new { confirmacao = moved })));

        await using var db = Fixture.CreateContext();
        Assert.Equal(2, await db.ContextBookings.CountAsync());
    }

    [Fact]
    public async Task Two_previews_for_the_same_customer_and_service_are_confirmed_independently()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await api.AttendantAsync();
        await CustomerAsync(owner, "Hugo Teles");
        await ServiceAsync(owner, "Corte");
        var day = Date.ToString("yyyy-MM-dd");
        var morning = await PreviewTokenAsync(owner, new { cliente = "Hugo", servico = "Corte", data = day, horario = "08:00" });
        var afternoon = await PreviewTokenAsync(owner, new { cliente = "Hugo", servico = "Corte", data = day, horario = "15:00" });

        Assert.Equal("criado", Situation(await CallAsync(owner, new { confirmacao = morning })));
        Assert.Equal("criado", Situation(await CallAsync(owner, new { confirmacao = afternoon })));
        Assert.Equal("CONFIRMACAO_USADA", Code(await CallAsync(owner, new { confirmacao = morning })));

        await using var db = Fixture.CreateContext();
        Assert.Equal(2, await db.ContextBookings.CountAsync());
        Assert.Equal(2, await db.AuditEvents.CountAsync(x => x.Action == "Mcp.ConfirmacaoUsada"));
    }

    [Fact]
    public async Task Confirmation_refuses_a_service_duration_changed_after_the_preview()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await api.AttendantAsync();
        await CustomerAsync(owner, "Eva Prado");
        await ServiceAsync(owner, "Escova");
        var token = await PreviewTokenAsync(owner, new { cliente = "Eva", servico = "Escova", data = Date.ToString("yyyy-MM-dd"), horario = "11:00" });

        await using (var db = Fixture.CreateContext())
            await db.ContextServices.ExecuteUpdateAsync(update => update.SetProperty(x => x.DurationMinutes, 90));

        Assert.Equal("PREVIA_DESATUALIZADA", Code(await CallAsync(owner, new { confirmacao = token })));
        await using (var db = Fixture.CreateContext())
            Assert.Equal(0, await db.ContextBookings.CountAsync());
        var fresh = await PreviewTokenAsync(owner, new { cliente = "Eva", servico = "Escova", data = Date.ToString("yyyy-MM-dd"), horario = "11:00" });
        var created = await CallAsync(owner, new { confirmacao = fresh });
        Assert.Equal("12:30", created.GetProperty("structuredContent").GetProperty("termino").GetString());
    }

    [Fact]
    public async Task Merged_customers_resolve_to_the_survivor()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var owner = await api.AttendantAsync();
        var one = await CustomerAsync(owner, "Gil Martins");
        var other = await CustomerAsync(owner, "Gil Martins");
        await ServiceAsync(owner, "Corte");
        Guid survivor, source;
        await using (var db = Fixture.CreateContext())
        {
            var pair = await db.ContextCustomers.Where(x => x.Id == one || x.Id == other).ToListAsync();
            pair = pair.OrderBy(x => x.Id.ToString("N"), StringComparer.Ordinal).ToList();
            var actor = pair[0].PersonalOwnerId!.Value;
            var review = new CustomerDuplicateReview
            {
                PersonalOwnerId = actor,
                FirstCustomer = pair[0],
                SecondCustomer = pair[1],
                EmailMatches = true,
                MobileMatches = false,
                Status = CustomerDuplicateReviewStatus.Merged,
                CreatedAtUtc = DateTime.UtcNow.AddHours(-2),
                InitialDetectedById = actor,
                DecidedAtUtc = DateTime.UtcNow.AddHours(-1),
                DecidedById = actor,
                SurvivorCustomerId = pair[0].Id,
                NameSourceCustomerId = pair[0].Id,
                EmailSourceCustomerId = pair[0].Id,
                MobileSourceCustomerId = pair[0].Id,
                ActiveSourceCustomerId = pair[0].Id
            };
            db.CustomerDuplicateReviews.Add(review);
            db.CustomerIdentityMergeMembers.AddRange(
                new CustomerIdentityMergeMember { Customer = pair[0], Review = review, Role = CustomerIdentityMergeRole.Survivor },
                new CustomerIdentityMergeMember { Customer = pair[1], Review = review, Role = CustomerIdentityMergeRole.Source });
            await db.SaveChangesAsync();
            survivor = pair[0].Id;
            source = pair[1].Id;
        }

        var byName = await CallAsync(owner, new { cliente = "Gil Martins", servico = "Corte", data = Date.ToString("yyyy-MM-dd"), horario = "13:00" });
        Assert.Equal("aguardando_confirmacao", Situation(byName));
        Assert.Equal(survivor, byName.GetProperty("structuredContent").GetProperty("clienteId").GetGuid());
        var byId = await CallAsync(owner, new { cliente_id = source.ToString(), servico = "Corte", data = Date.ToString("yyyy-MM-dd"), horario = "13:00" });
        Assert.Equal(survivor, byId.GetProperty("structuredContent").GetProperty("clienteId").GetGuid());
        var token = byId.GetProperty("structuredContent").GetProperty("confirmacao").GetString()!;
        Assert.Equal("criado", Situation(await CallAsync(owner, new { confirmacao = token })));
        await using (var db = Fixture.CreateContext())
            Assert.Equal(survivor, (await db.ContextBookings.SingleAsync()).IdentityCustomerId);
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Operations;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Agendamentos.IntegrationTests;

public sealed class OperationsTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task ApiWriteCapturesActorAndResourceWithoutPersonalValues()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (user, email, password) = await api.AccountAsync();
        using var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        var response = await client.PostAsJsonAsync("/api/v2/particular/clientes",
            new { name = "Nome privado de teste", email = "cliente@auditoria.test", mobile = "00000000000" });
        response.EnsureSuccessStatusCode();
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await using var db = Fixture.CreateContext();
        var audit = await db.AuditEvents.SingleAsync(x => x.ResourceId == id);
        Assert.Equal(user.Id, audit.ActorId);
        Assert.Equal("ClienteContextual.Criado", audit.Action);
        Assert.DoesNotContain("privado", audit.Action);
        Assert.DoesNotContain("000000000", audit.Action);
    }
    [Fact]
    public async Task RescheduleRecordsOneTransitionAndConflictDoesNotAddAudit()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var client = await api.AttendantAsync();
        var customer = await client.PostAsJsonAsync("/api/v2/particular/clientes",
            new { name = "Cliente QA", email = "booking@auditoria.test", mobile = "00000000000" });
        customer.EnsureSuccessStatusCode();
        var customerId = (await customer.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var service = await client.PostAsJsonAsync("/api/v2/particular/servicos",
            new { name = "Consulta QA", durationMinutes = 30, price = 25 });
        service.EnsureSuccessStatusCode();
        var serviceId = (await service.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(4));
        var url = "/api/v2/particular/agendamentos";
        var created = await client.PostAsJsonAsync(url,
            new { customerId, serviceId, date, startTime = "10:00" });
        created.EnsureSuccessStatusCode();
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"{url}/{id}/reagendar",
            new { date, startTime = "11:00" })).StatusCode);
        var proposal = await client.PostAsJsonAsync($"{url}/{id}/propostas",
            new { date, startTime = "11:00" });
        proposal.EnsureSuccessStatusCode();
        var link = await client.PostAsync($"{url}/{id}/link-cliente", null);
        link.EnsureSuccessStatusCode();
        var token = (await link.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
        using var customerBrowser = api.CreateClient();
        var changed = await customerBrowser.PostAsJsonAsync(
            "/api/v2/cliente/atendimento/proposta/aceitar", new { token });
        changed.EnsureSuccessStatusCode();
        await using var db = Fixture.CreateContext();
        Assert.Equal(id, (await changed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("bookingId").GetGuid());
        Assert.True(await db.AuditEvents.AnyAsync(x => x.ResourceId == id && x.Action == "AgendamentoContextual.Remarcado"));
        var before = await db.AuditEvents.CountAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(url,
            new { customerId, serviceId, date, startTime = "11:00" })).StatusCode);
        Assert.Equal(before, await db.AuditEvents.CountAsync());
    }
    [Fact]
    public async Task OperationsAndAuditAreRestrictedToManagers()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (_, email, password) = await api.AccountAsync();
        using var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/operacao")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/operacao/auditoria")).StatusCode);
        await using var scope = api.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AccountAdministration>().GrantManagerAsync(email, default);
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        var response = await client.GetAsync("/api/operacao");
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("bancoBytes").GetInt64() > 0);
        Assert.False(body.TryGetProperty("iaLocalHabilitada", out _));
        Assert.Contains("no-store", response.Headers.CacheControl!.ToString());
    }
    [Fact]
    public async Task FailedReportDoesNotEraseLastSuccessfulBackupOrMakeOldCopyRecent()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        await using var scope = api.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<OperationsService>();
        var snapshot = DateTimeOffset.UtcNow.AddDays(-2);
        await service.RecordAsync(new("backup", true, "Conferido", 500, 17, snapshot), default);
        await service.RecordAsync(new("backup", false, "Indisponível", null, null), default);
        await using var db = Fixture.CreateContext();
        var row = await db.OperationStates.SingleAsync();
        Assert.False(row.Sucesso);
        Assert.True(Math.Abs((row.UltimoSucesso!.Value - snapshot.UtcDateTime).TotalMilliseconds) < 1);
        Assert.Equal(500, row.Bytes);
        Assert.Equal(17, row.Tabelas);
    }
    [Fact]
    public async Task SuccessfulBackupReportRequiresSnapshotTimestamp()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        await using var scope = api.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<OperationsService>();
        Assert.Equal(400, (await Assert.ThrowsAsync<BusinessException>(() => service.RecordAsync(new("backup", true, "Sem data", 1, 1), default))).Status);
        Assert.Equal(400, (await Assert.ThrowsAsync<BusinessException>(() => service.RecordAsync(new("backup", true, "Futuro", 1, 1, DateTimeOffset.UtcNow.AddDays(1)), default))).Status);
        await using var db = Fixture.CreateContext();
        Assert.Empty(await db.OperationStates.ToListAsync());
    }
}

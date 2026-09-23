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
        var response = await client.PostAsJsonAsync("/api/clientes", new { nome = "Nome privado de teste", telefone = "000000000" });
        response.EnsureSuccessStatusCode();
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await using var db = Fixture.CreateContext();
        var audit = await db.AuditEvents.SingleAsync(x => x.ResourceId == id);
        Assert.Equal(user.Id, audit.ActorId);
        Assert.Equal("Cliente.Criado", audit.Action);
        Assert.DoesNotContain("privado", audit.Action);
        Assert.DoesNotContain("000000000", audit.Action);
    }
    [Fact]
    public async Task RescheduleRecordsBothFlushAndReplacementAndConflictDoesNotAddAudit()
    {
        var data = await BookingSetup.Create(Fixture, true);
        await using var api = new TestApi(Fixture.ConnectionString);
        using var client = await api.AttendantAsync();
        var created = await client.PostAsJsonAsync("/api/agendamentos", data.Input());
        created.EnsureSuccessStatusCode();
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var changed = await client.PutAsJsonAsync($"/api/agendamentos/{id}/reagendar", new { data = data.Date, horaInicio = "09:00", prestadorId = data.Provider.Id });
        changed.EnsureSuccessStatusCode();
        var replacement = (await changed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("novoAgendamento").GetProperty("id").GetGuid();
        await using var db = Fixture.CreateContext();
        Assert.True(await db.AuditEvents.AnyAsync(x => x.ResourceId == id && x.Action == "Agendamento.Cancelado"));
        Assert.True(await db.AuditEvents.AnyAsync(x => x.ResourceId == replacement && x.Action == "Agendamento.Criado"));
        var before = await db.AuditEvents.CountAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/agendamentos", data.Input("09:00"))).StatusCode);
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
        Assert.Equal(0, body.GetProperty("consumoApiIaPago").GetInt32());
        Assert.False(body.GetProperty("iaLocalHabilitada").GetBoolean());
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

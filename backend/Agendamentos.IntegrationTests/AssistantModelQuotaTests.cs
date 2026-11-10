using Agendamentos.Api.Mcp;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Agendamentos.IntegrationTests;

public sealed class AssistantModelQuotaTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task Daily_model_quota_survives_a_restart_and_concurrent_calls()
    {
        await using (var first = new TestApi(Fixture.ConnectionString))
        {
            var quota = first.Services.GetRequiredService<IAssistantModelQuota>();
            var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => quota.TryConsumeAsync(3, default)));
            Assert.Equal(3, results.Count(x => x));
        }
        await using (var restarted = new TestApi(Fixture.ConnectionString))
            Assert.False(await restarted.Services.GetRequiredService<IAssistantModelQuota>().TryConsumeAsync(3, default));

        await using var db = Fixture.CreateContext();
        var calls = await db.AuditEvents.Where(x => x.Action == AuditAssistantModelQuota.Action).ToListAsync();
        Assert.Equal(3, calls.Count);
        Assert.All(calls, call => Assert.Null(call.ActorId));
    }
}

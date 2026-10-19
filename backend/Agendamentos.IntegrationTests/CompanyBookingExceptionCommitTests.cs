using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Contexts;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.IntegrationTests;

public sealed partial class CompanyBookingExceptionCreationTests
{
    [Theory]
    [InlineData("create")]
    [InlineData("desistir")]
    [InlineData("recusar")]
    public async Task DeferredCommitConflictReturnsRevalidationAndPreservesRetryWithoutPartialFacts(string operation)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var input = await Input(scope);
        var proposal = operation == "create" ? null : await Create(scope, input);
        var commandId = Guid.NewGuid();
        var path = operation == "create" ? $"{Path(scope)}/propostas" : $"{Path(scope)}/propostas/{proposal!.Id}/{operation}";
        async Task<HttpResponseMessage> Send() => operation == "create"
            ? await scope.Owner.Client.PostAsJsonAsync(path, Wire(input with { CommandId = commandId }))
            : await scope.Owner.Client.PostAsJsonAsync(path, new CompanyBookingExceptionCommandInput(commandId, proposal!.FactsDigest));
        await using var db = Fixture.CreateContext();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE FUNCTION test_m2_commit_conflict() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN RAISE EXCEPTION 'Synthetic deferred M2 commit conflict' USING ERRCODE = '40001'; END $$;
            CREATE CONSTRAINT TRIGGER test_m2_commit_conflict AFTER INSERT ON "DecisoesExcecaoAgenda"
                DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION test_m2_commit_conflict();
            """);
        HttpResponseMessage failed;
        try
        {
            failed = await Send();
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("""
                DROP TRIGGER test_m2_commit_conflict ON "DecisoesExcecaoAgenda";
                DROP FUNCTION test_m2_commit_conflict();
                """);
        }
        Assert.Equal(HttpStatusCode.Conflict, failed.StatusCode);
        Assert.Contains("M2_CONCORRENCIA_REVALIDAR", await failed.Content.ReadAsStringAsync());
        Assert.True(failed.Headers.CacheControl?.NoStore);
        Assert.Equal(operation == "create" ? 0 : 1, await db.CompanyBookingExceptionProposals.CountAsync());
        Assert.Equal(operation == "create" ? 0 : 1, await db.CompanyBookingExceptionDecisions.CountAsync());
        Assert.Equal(operation == "create" ? 0 : 1, await db.AuditEvents.CountAsync(x => x.Action.StartsWith("ExcecaoAgenda.")));
        if (proposal is not null)
            Assert.Equal(CompanyBookingExceptionStatus.AwaitingBoth, await db.CompanyBookingExceptionProposals.Select(x => x.Status).SingleAsync());
        var missing = await scope.Owner.Client.GetFromJsonAsync<CompanyBookingExceptionCommandDto>($"{Path(scope)}/comandos/{commandId}");
        Assert.Equal("NotFound", missing!.State);
        Assert.Equal(HttpStatusCode.OK, (await Send()).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send()).StatusCode);
        Assert.Single(await db.CompanyBookingExceptionDecisions.Where(x => x.CommandId == commandId).ToArrayAsync());
        Assert.Equal(operation == "create" ? 1 : 2, await db.CompanyBookingExceptionDecisions.CountAsync());
        Assert.Equal(operation == "create" ? 1 : 2, await db.AuditEvents.CountAsync(x => x.Action.StartsWith("ExcecaoAgenda.")));
        Assert.Empty(await db.ContextBookings.ToArrayAsync());
    }
}

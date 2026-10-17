using System.Data;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Agendamentos.IntegrationTests;

public sealed partial class CompanyBookingExceptionCreationTests
{
    private static async Task<CompanyBookingExceptionProposalPageDto> List(ManualReceiptTestData.Scope scope,
        string? status = null, int limit = 50, string? cursor = null, HttpClient? client = null)
    {
        var path = $"{Path(scope)}/propostas?limit={limit}";
        if (status is not null) path += $"&status={status}";
        if (cursor is not null) path += $"&cursor={Uri.EscapeDataString(cursor)}";
        var response = await (client ?? scope.Owner.Client).GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        return (await response.Content.ReadFromJsonAsync<CompanyBookingExceptionProposalPageDto>(Json))!;
    }

    [Theory]
    [InlineData("pending", 1)]
    [InlineData("pending", 2)]
    [InlineData("pending", 3)]
    [InlineData(null, 1)]
    [InlineData(null, 2)]
    [InlineData(null, 3)]
    public async Task ListKeysetVisitsTiedRowsExactlyOnceInTheContractOrder(string? status, int limit)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var created = new List<CompanyBookingExceptionProposalDto>();
        foreach (var day in new[] { 2, 0, 1, 1 })
            created.Add(await Create(scope, await Input(scope, date: scope.Date.AddDays(day))));
        var expected = status == "pending"
            ? created.OrderBy(x => x.StartsAtUtc).ThenBy(x => x.Id).Select(x => x.Id).ToArray()
            : created.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id).Select(x => x.Id).ToArray();
        var visited = new List<Guid>();
        string? cursor = null;
        for (var pageIndex = 0; pageIndex < 5; pageIndex++)
        {
            var page = await List(scope, status, limit, cursor);
            Assert.Equal(scope.CompanyId, page.CompanyId);
            Assert.InRange(page.Items.Count, 1, limit);
            visited.AddRange(page.Items.Select(x => x.Id));
            cursor = page.NextCursor;
            if (cursor is null) break;
        }
        Assert.Null(cursor);
        Assert.Equal(expected, visited);
        Assert.Equal(4, visited.Distinct().Count());
        await using var db = Fixture.CreateContext();
        Assert.Equal(4, await db.CompanyBookingExceptionDecisions.CountAsync());
        Assert.Equal(4, await db.AuditEvents.CountAsync(x => x.Action == "ExcecaoAgenda.Proposta"));
        Assert.Empty(await db.ContextBookings.ToArrayAsync());
    }

    [Fact]
    public async Task ListScopesProfessionalBeforeTakeAndDoesNotExposeOtherRowsThroughNextCursor()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        using var second = await ManualReceiptTestData.User(api);
        var space = (await (await scope.Owner.Client.PostAsJsonAsync($"/api/v2/empresas/{scope.CompanyId}/espacos",
            new { nome = "Segunda sala QA" })).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<EspacoDto>())!;
        await ManualReceiptTestData.Join(scope.Owner, second, scope.CompanyId!.Value, space.Id, scope.Date);
        var otherScope = scope with { Professional = second, SpaceId = space.Id };
        var foreign = await Create(otherScope, await Input(otherScope));
        var own = await Create(scope, await Input(scope, date: scope.Date.AddDays(1)));
        var page = await List(scope, "pending", 1, client: scope.Professional.Client);
        Assert.Equal(own.Id, Assert.Single(page.Items).Id);
        Assert.Null(page.NextCursor);
        Assert.DoesNotContain(page.Items, x => x.Id == foreign.Id);
        Assert.Equal(2, (await List(scope)).Items.Count);
        using var otherCompany = await data.Company(api);
        Assert.Equal(HttpStatusCode.NotFound,
            (await otherCompany.Owner.Client.GetAsync($"{Path(scope)}/propostas")).StatusCode);
    }

    [Fact]
    public async Task ListIncludesLazyInvalidationInPendingWithoutMaterializingOrTreatingItAsClosed()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var proposal = await Create(scope, await Input(scope));
        await using var db = Fixture.CreateContext();
        await db.Empresas.Where(x => x.Id == scope.CompanyId).ExecuteUpdateAsync(s => s.SetProperty(x => x.ProprietarioId, scope.Professional.Id));
        var pending = Assert.Single((await List(scope, "pending", client: scope.Professional.Client)).Items);
        Assert.Equal(proposal.Id, pending.Id);
        Assert.Equal("AwaitingBoth", pending.Status);
        Assert.Equal("Invalidated", pending.EffectiveStatus);
        Assert.Equal("PROPRIETARIO_ALTERADO", pending.EffectiveReason);
        Assert.Empty((await List(scope, "closed", client: scope.Professional.Client)).Items);
        Assert.Equal(CompanyBookingExceptionStatus.AwaitingBoth, await db.CompanyBookingExceptionProposals.Select(x => x.Status).SingleAsync());
        Assert.Single(await db.CompanyBookingExceptionDecisions.ToArrayAsync());
        Assert.Empty(await db.AuditEvents.Where(x => x.Action == "ExcecaoAgenda.Invalidada").ToArrayAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await scope.Owner.Client.GetAsync($"{Path(scope)}/propostas")).StatusCode);
    }

    [Fact]
    public async Task ListAtExactStartSeparatesPendingAndClosedWithoutMaterializingExpiry()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var future = await Create(scope, await Input(scope));
        var target = data.Clock.Now.UtcDateTime.AddMinutes(20);
        var date = DateOnly.FromDateTime(target);
        await using var db = Fixture.CreateContext();
        await db.ContractedPeriods.Where(x => x.InvitationId == scope.AgreementId).ExecuteUpdateAsync(s =>
            s.SetProperty(x => x.DayOfWeek, (int)date.DayOfWeek).SetProperty(x => x.StartsAt, new TimeOnly(0, 0))
                .SetProperty(x => x.EndsAt, new TimeOnly(0, 1)));
        var soon = await Create(scope, await Input(scope, date: date, start: new TimeOnly(target.Hour, target.Minute)));
        data.Clock.Now = new DateTimeOffset(soon.StartsAtUtc);
        Assert.Equal(future.Id, Assert.Single((await List(scope, "pending")).Items).Id);
        var closed = Assert.Single((await List(scope, "closed")).Items);
        Assert.Equal(soon.Id, closed.Id);
        Assert.Equal("AwaitingBoth", closed.Status);
        Assert.Equal("Expired", closed.EffectiveStatus);
        Assert.Equal("EXPIRADA", closed.EffectiveReason);
        Assert.Equal(2, (await List(scope)).Items.Count);
        Assert.Equal(2, await db.CompanyBookingExceptionDecisions.CountAsync());
        Assert.Empty(await db.AuditEvents.Where(x => x.Action == "ExcecaoAgenda.Expirada").ToArrayAsync());
    }

    [Theory]
    [InlineData("?status=Pending")]
    [InlineData("?status=")]
    [InlineData("?status=Effective")]
    [InlineData("?limit=0")]
    [InlineData("?limit=101")]
    [InlineData("?limit=bad")]
    [InlineData("?cursor=!")]
    [InlineData("?cursor=")]
    [InlineData("?cursor=A")]
    public async Task ListRejectsMalformedFilterLimitAndCursorWithoutWrites(string query)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        var response = await scope.Owner.Client.GetAsync($"{Path(scope)}/propostas{query}");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        await using var db = Fixture.CreateContext();
        Assert.Empty(await db.CompanyBookingExceptionProposals.ToArrayAsync());
    }

    [Theory]
    [InlineData("version")]
    [InlineData("schema")]
    [InlineData("actor")]
    [InlineData("company")]
    [InlineData("filter")]
    [InlineData("ticks")]
    [InlineData("precision")]
    [InlineData("id")]
    public async Task ListRejectsCursorFromAnotherScopeOrInvalidPosition(string field)
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        await Create(scope, await Input(scope));
        await Create(scope, (await Input(scope)) with { CommandId = Guid.NewGuid() });
        var cursor = (await List(scope, "pending", 1)).NextCursor!;
        var parts = Encoding.ASCII.GetString(WebEncoders.Base64UrlDecode(cursor)).Split('|');
        switch (field)
        {
            case "version": parts[0] = "2"; break;
            case "schema": parts[1] = "other"; break;
            case "actor": parts[2] = Guid.NewGuid().ToString("N"); break;
            case "company": parts[3] = Guid.NewGuid().ToString("N"); break;
            case "filter": parts[4] = "closed"; break;
            case "ticks": parts[5] = long.MaxValue.ToString(); break;
            case "precision": parts[5] = "1"; break;
            case "id": parts[6] = Guid.Empty.ToString("N"); break;
        }
        var changed = WebEncoders.Base64UrlEncode(Encoding.ASCII.GetBytes(string.Join('|', parts)));
        var response = await scope.Owner.Client.GetAsync($"{Path(scope)}/propostas?status=pending&cursor={changed}");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal(HttpStatusCode.BadRequest, (await scope.Professional.Client.GetAsync(
            $"{Path(scope)}/propostas?status=pending&cursor={cursor}")).StatusCode);
    }

    [Fact]
    public async Task ListAllowsAnAlteredValidOwnPositionWithoutTreatingOpaqueCursorAsAuthorization()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        await Create(scope, await Input(scope));
        await Create(scope, await Input(scope));
        var cursor = (await List(scope, "pending", 1)).NextCursor!;
        var parts = Encoding.ASCII.GetString(WebEncoders.Base64UrlDecode(cursor)).Split('|');
        parts[6] = Guid.NewGuid().ToString("N");
        var changed = WebEncoders.Base64UrlEncode(Encoding.ASCII.GetBytes(string.Join('|', parts)));
        var page = await List(scope, "pending", 1, changed);
        Assert.All(page.Items, x => Assert.Equal(scope.CompanyId, x.CompanyId));
    }

    [Fact]
    public async Task ListRequiresAgendaManagementOrActiveProfessionalNotOnlyCalendarAndFinancialGrants()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var scope = await data.Company(api);
        using var attendant = await data.Attendant(api, scope);
        await data.Grant(scope, attendant, FuncoesEmpresa.AgendaCompletaLer, true);
        await data.Grant(scope, attendant, FuncoesEmpresa.FinanceiroDashboardLer, true);
        var path = $"{Path(scope)}/propostas";
        Assert.Equal(HttpStatusCode.NotFound, (await attendant.Client.GetAsync(path)).StatusCode);
        await data.Grant(scope, attendant, FuncoesEmpresa.AgendaGerir, true);
        Assert.Empty((await List(scope, client: attendant.Client)).Items);
        await using var db = Fixture.CreateContext();
        await db.VinculosEmpresa.Where(x => x.Id == scope.MembershipId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Estado, EstadoVinculo.Encerrado));
        Assert.Equal(HttpStatusCode.NotFound, (await scope.Professional.Client.GetAsync(path)).StatusCode);
        using var anonymous = api.CreateClient();
        var unauthorized = await anonymous.GetAsync(path);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        Assert.True(unauthorized.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task ListRechecksAuthorityAfterReadonlySnapshotBeforeDeliveringPage()
    {
        var data = new ManualReceiptTestData(Fixture);
        Func<Task>? revoke = null;
        var observer = new ListRevocationObserver(() => revoke!());
        await using var api = data.Api(observer);
        using var scope = await data.Company(api);
        using var attendant = await data.Attendant(api, scope);
        await data.Grant(scope, attendant, FuncoesEmpresa.AgendaGerir, true);
        await Create(scope, await Input(scope));
        revoke = () => data.Grant(scope, attendant, FuncoesEmpresa.AgendaGerir, false);
        observer.Enabled = true;
        var response = await attendant.Client.GetAsync($"{Path(scope)}/propostas");
        Assert.True(observer.Invoked);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.DoesNotContain("serviceName", await response.Content.ReadAsStringAsync());
    }

    private sealed class ListRevocationObserver(Func<Task> revoke) : DbCommandInterceptor
    {
        public bool Enabled { get; set; }
        public bool Invoked { get; private set; }
        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
            DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (Enabled && !Invoked && command.Transaction?.IsolationLevel == IsolationLevel.RepeatableRead &&
                command.CommandText.Contains("\"AspNetUsers\"", StringComparison.Ordinal))
            {
                Invoked = true;
                await revoke();
            }
            return result;
        }
    }
}

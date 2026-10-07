using System.Data;
using System.Data.Common;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Agendamentos.IntegrationTests;

public sealed class FinancialTermsReadSecurityTests(PostgresFixture fixture) : DatabaseTest(fixture),
    IClassFixture<PostgresFixture>
{
    private const string OwnAgreements = "/api/v2/financeiro/meus-acordos";

    private sealed record Actor(HttpClient Client, Guid Id, string Email, Guid SessionId);
    private sealed record Actors(Actor Owner, Actor Professional, Guid NewOwnerId, Guid CompanyId,
        Guid MembershipId, Guid VersionId, DateOnly EffectiveFrom) : IDisposable
    {
        public string Path => $"/api/v2/empresas/{CompanyId}/vinculos/{MembershipId}/termos-financeiros";
        public string Route(string route) => route switch
        {
            "list" => Path,
            "effective" => $"{Path}/vigente?date={EffectiveFrom:yyyy-MM-dd}",
            "mine" => OwnAgreements,
            _ => throw new ArgumentOutOfRangeException(nameof(route))
        };
        public void Dispose()
        {
            Owner.Client.Dispose();
            Professional.Client.Dispose();
        }
    }

    private TestApi Api(SqlObserver observer) => new(Fixture.ConnectionString, services =>
    {
        services.RemoveAll<IDbContextFactory<AppDbContext>>();
        services.AddSingleton<IDbContextFactory<AppDbContext>>(new ObservedFactory(Fixture.ConnectionString, observer));
        services.RemoveAll<AppDbContext>();
        services.AddScoped(sp => sp.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext());
    });

    private static async Task<Actor> User(TestApi api)
    {
        var (user, email, password) = await api.AccountAsync();
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Add("X-Agenda-Request", "1");
        var token = await api.LoginAsync(client, email, password);
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        var sessionId = Guid.Parse(new JwtSecurityTokenHandler().ReadJwtToken(token).Claims
            .Single(x => x.Type == "sid").Value);
        return new(client, user.Id, email, sessionId);
    }

    private async Task<Actors> Setup(TestApi api)
    {
        var owner = await User(api);
        var professional = await User(api);
        var (newOwner, _, _) = await api.AccountAsync();
        var companyResponse = await owner.Client.PostAsJsonAsync("/api/v2/empresas",
            new { nome = "Leitura financeira QA" });
        Assert.Equal(HttpStatusCode.Created, companyResponse.StatusCode);
        var company = (await companyResponse.Content.ReadFromJsonAsync<EmpresaDto>())!;
        await using (var db = Fixture.CreateContext())
        {
            var row = await db.Empresas.SingleAsync(x => x.Id == company.Id);
            row.PilotoAtivo = true;
            await db.SaveChangesAsync();
        }
        var spaceResponse = await owner.Client.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos",
            new { nome = "Sala leitura" });
        Assert.Equal(HttpStatusCode.Created, spaceResponse.StatusCode);
        var space = (await spaceResponse.Content.ReadFromJsonAsync<EspacoDto>())!;
        var invitationResponse = await owner.Client.PostAsJsonAsync($"/api/v2/convites-empresa/empresa/{company.Id}", new
        {
            email = professional.Email,
            role = "Profissional",
            periods = new[] { new { spaceId = space.Id, dayOfWeek = 1, startsAt = "08:00", endsAt = "16:00" } }
        });
        Assert.Equal(HttpStatusCode.Created, invitationResponse.StatusCode);
        var invitation = (await invitationResponse.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        Assert.Equal(HttpStatusCode.OK, (await professional.Client.PostAsync(
            $"/api/v2/convites-empresa/{invitation.Id}/aceitar", null)).StatusCode);
        Guid membershipId;
        await using (var db = Fixture.CreateContext())
            membershipId = await db.VinculosEmpresa.Where(x => x.EmpresaId == company.Id &&
                x.UsuarioId == professional.Id).Select(x => x.Id).SingleAsync();
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3);
        var path = $"/api/v2/empresas/{company.Id}/vinculos/{membershipId}/termos-financeiros";
        var proposedResponse = await owner.Client.PostAsJsonAsync(path, new
        {
            effectiveFrom = date,
            requiresAbsenceApproval = true,
            monetaryTerms = new
            {
                rentCents = 654321L,
                rentPeriod = "Fortnightly",
                commissionPercent = 12.3456m,
                commissionBasis = "Received",
                settlementPeriod = "Monthly"
            }
        });
        Assert.Equal(HttpStatusCode.Created, proposedResponse.StatusCode);
        var proposed = (await proposedResponse.Content.ReadFromJsonAsync<FinancialTermsDto>())!;
        Assert.Equal(HttpStatusCode.OK,
            (await professional.Client.PostAsync($"{path}/{proposed.Id}/aceitar", null)).StatusCode);
        return new(owner, professional, newOwner.Id, company.Id, membershipId, proposed.Id, date);
    }

    private static void AssertSnapshotAndFreshCredentialRead(SqlObserver observer)
    {
        Assert.True(observer.Invoked);
        Assert.NotEmpty(observer.SnapshotModes);
        Assert.All(observer.SnapshotModes, mode =>
        {
            Assert.Equal(IsolationLevel.RepeatableRead, mode.Isolation);
            Assert.Equal("on", mode.ReadOnly);
        });
        var snapshot = observer.Reads.First(x => x.Isolation == IsolationLevel.RepeatableRead);
        var lastSnapshot = observer.Reads.FindLastIndex(x => x.Isolation == IsolationLevel.RepeatableRead);
        var finalReads = observer.Reads.Skip(lastSnapshot + 1).ToArray();
        Assert.NotEmpty(finalReads);
        Assert.All(finalReads, read =>
        {
            Assert.Null(read.Isolation);
            Assert.NotEqual(snapshot.ContextId, read.ContextId);
        });
        var credentialRead = finalReads.First(x => x.Sql.Contains("\"AspNetUsers\""));
        Assert.Contains("\"SecurityStamp\"", credentialRead.Sql);
        Assert.Contains("\"AccessEnabled\"", credentialRead.Sql);
        Assert.Contains("\"PendingInvitation\"", credentialRead.Sql);
        Assert.DoesNotContain(observer.Commands, sql => sql.StartsWith("INSERT", StringComparison.OrdinalIgnoreCase) ||
            sql.StartsWith("UPDATE", StringComparison.OrdinalIgnoreCase) || sql.StartsWith("DELETE", StringComparison.OrdinalIgnoreCase));
    }

    private static async Task AssertNoMonetaryBody(HttpResponseMessage response, Guid versionId)
    {
        Assert.True(response.Headers.CacheControl?.NoStore);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("rentCents", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("commissionPercent", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("654321", body);
        Assert.DoesNotContain("12.3456", body);
        Assert.DoesNotContain(versionId.ToString(), body);
    }

    private static void AssertKnown(FinancialTermsDto version, Guid id)
    {
        Assert.Equal(id, version.Id);
        Assert.Equal("Known", version.MonetaryTermsState);
        Assert.Equal("Accepted", version.Status);
        var monetary = Assert.IsType<FinancialMonetaryTermsDto>(version.MonetaryTerms);
        Assert.Equal("BRL", monetary.Currency);
        Assert.Equal(654321L, monetary.RentCents);
        Assert.Equal("Fortnightly", monetary.RentPeriod);
        Assert.Equal(12.3456m, monetary.CommissionPercent);
        Assert.Equal("Received", monetary.CommissionBasis);
        Assert.Equal("Monthly", monetary.SettlementPeriod);
    }

    [Theory]
    [InlineData("list", "session", false)]
    [InlineData("list", "session", true)]
    [InlineData("list", "stamp", false)]
    [InlineData("list", "stamp", true)]
    [InlineData("effective", "session", false)]
    [InlineData("effective", "session", true)]
    [InlineData("effective", "stamp", false)]
    [InlineData("effective", "stamp", true)]
    [InlineData("mine", "session", false)]
    [InlineData("mine", "session", true)]
    [InlineData("mine", "stamp", false)]
    [InlineData("mine", "stamp", true)]
    public async Task CredentialRevokedAfterMonetaryReadCannotDeliverListEffectiveOrOwnHistory(
        string route, string mutation, bool cookie)
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        using var actors = await Setup(api);
        var actor = route == "mine" ? actors.Professional : actors.Owner;
        if (cookie) actor.Client.DefaultRequestHeaders.Authorization = null;
        observer.AfterMonetaryRead = async () =>
        {
            await using var db = Fixture.CreateContext();
            if (mutation == "stamp")
                await db.Users.Where(x => x.Id == actor.Id).ExecuteUpdateAsync(s =>
                    s.SetProperty(x => x.SecurityStamp, Guid.NewGuid().ToString("N")));
            else
            {
                Assert.Equal(1, await db.BrowserSessions.Where(x => x.Id == actor.SessionId && x.UserId == actor.Id)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, DateTime.UtcNow)));
                db.BrowserSessions.Add(new BrowserSession
                {
                    UserId = actor.Id,
                    TokenHash = AccountSecrets.Hash(AccountSecrets.Create())!,
                    SecurityStamp = (await db.Users.SingleAsync(x => x.Id == actor.Id)).SecurityStamp!,
                    ExpiresAt = DateTime.UtcNow.AddHours(1)
                });
                await db.SaveChangesAsync();
            }
        };
        observer.Enabled = true;
        var response = await actor.Client.GetAsync(actors.Route(route));
        observer.Enabled = false;
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        await AssertNoMonetaryBody(response, actors.VersionId);
        AssertSnapshotAndFreshCredentialRead(observer);
    }

    [Theory]
    [InlineData("list", false)]
    [InlineData("effective", true)]
    public async Task OwnerChangedAfterMonetaryReadLosesCompanyScopeButOwnHistoryStaysSubjectBound(
        string route, bool cookie)
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        using var actors = await Setup(api);
        if (cookie) actors.Owner.Client.DefaultRequestHeaders.Authorization = null;
        observer.AfterMonetaryRead = async () =>
        {
            await using var db = Fixture.CreateContext();
            Assert.Equal(1, await db.Empresas.Where(x => x.Id == actors.CompanyId).ExecuteUpdateAsync(s =>
                s.SetProperty(x => x.ProprietarioId, actors.NewOwnerId)));
        };
        observer.Enabled = true;
        var response = await actors.Owner.Client.GetAsync(actors.Route(route));
        observer.Enabled = false;
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertNoMonetaryBody(response, actors.VersionId);
        AssertSnapshotAndFreshCredentialRead(observer);
        var own = Assert.Single((await actors.Professional.Client.GetFromJsonAsync<MyFinancialAgreementDto[]>(
            OwnAgreements))!);
        Assert.Equal(actors.MembershipId, own.MembershipId);
        AssertKnown(Assert.Single(own.Versions), actors.VersionId);
        Assert.Empty((await actors.Owner.Client.GetFromJsonAsync<MyFinancialAgreementDto[]>(OwnAgreements))!);
    }

    [Theory]
    [InlineData("list", false)]
    [InlineData("mine", true)]
    public async Task OwnHistoricalMoneyRemainsReadableAfterExitRoleAndOwnerChangeWithCoherentSnapshot(
        string route, bool cookie)
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        using var actors = await Setup(api);
        if (cookie) actors.Professional.Client.DefaultRequestHeaders.Authorization = null;
        observer.AfterMonetaryRead = async () =>
        {
            await using var db = Fixture.CreateContext();
            Assert.Equal(1, await db.VinculosEmpresa.Where(x => x.Id == actors.MembershipId).ExecuteUpdateAsync(s =>
                s.SetProperty(x => x.Estado, EstadoVinculo.Encerrado).SetProperty(x => x.Papel, PapelVinculo.Atendente)));
            Assert.Equal(1, await db.Empresas.Where(x => x.Id == actors.CompanyId).ExecuteUpdateAsync(s =>
                s.SetProperty(x => x.ProprietarioId, actors.NewOwnerId)));
        };
        observer.Enabled = true;
        var response = await actors.Professional.Client.GetAsync(actors.Route(route));
        observer.Enabled = false;
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        FinancialTermsDto initial;
        if (route == "mine")
        {
            var own = Assert.Single((await response.Content.ReadFromJsonAsync<MyFinancialAgreementDto[]>())!);
            Assert.Equal("Profissional", own.Role);
            Assert.Equal("Ativo", own.Status);
            initial = Assert.Single(own.Versions);
        }
        else initial = Assert.Single((await response.Content.ReadFromJsonAsync<FinancialTermsDto[]>())!);
        AssertKnown(initial, actors.VersionId);
        Assert.True(initial.BelongsToCurrentAgreement);
        AssertSnapshotAndFreshCredentialRead(observer);
        var nextOwn = Assert.Single((await actors.Professional.Client.GetFromJsonAsync<MyFinancialAgreementDto[]>(
            OwnAgreements))!);
        Assert.Equal("Atendente", nextOwn.Role);
        Assert.Equal("Encerrado", nextOwn.Status);
        var historical = Assert.Single(nextOwn.Versions);
        AssertKnown(historical, actors.VersionId);
        Assert.False(historical.BelongsToCurrentAgreement);
        AssertKnown(Assert.Single((await actors.Professional.Client.GetFromJsonAsync<FinancialTermsDto[]>(actors.Path))!),
            actors.VersionId);
        Assert.Equal(HttpStatusCode.NotFound,
            (await actors.Professional.Client.GetAsync(actors.Route("effective"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await actors.Owner.Client.GetAsync(actors.Path)).StatusCode);
        Assert.Empty((await actors.Owner.Client.GetFromJsonAsync<MyFinancialAgreementDto[]>(OwnAgreements))!);
    }

    private sealed record SqlRead(string Sql, Guid ContextId, IsolationLevel? Isolation);
    private sealed record SnapshotMode(IsolationLevel Isolation, string ReadOnly);

    private sealed class ObservedFactory(string connection, SqlObserver observer) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connection).AddInterceptors(observer).Options);
        public Task<AppDbContext> CreateDbContextAsync(CancellationToken ct = default) => Task.FromResult(CreateDbContext());
    }

    private sealed class SqlObserver : DbCommandInterceptor
    {
        private int _invoked;
        public bool Enabled { get; set; }
        public bool Invoked => _invoked == 1;
        public List<string> Commands { get; } = [];
        public List<SqlRead> Reads { get; } = [];
        public List<SnapshotMode> SnapshotModes { get; } = [];
        public Func<Task>? AfterMonetaryRead { get; set; }

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            if (!Enabled) return result;
            Commands.Add(command.CommandText);
            Reads.Add(new(command.CommandText, eventData.Context!.ContextId.InstanceId, command.Transaction?.IsolationLevel));
            if (command.Transaction is not null)
            {
                await using var probe = command.Connection!.CreateCommand();
                probe.Transaction = command.Transaction;
                probe.CommandText = "SELECT current_setting('transaction_read_only')";
                SnapshotModes.Add(new(command.Transaction.IsolationLevel, (string)(await probe.ExecuteScalarAsync(ct))!));
            }
            return result;
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
        {
            if (Enabled) Commands.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }

        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command,
            CommandExecutedEventData eventData, DbDataReader result, CancellationToken ct = default)
        {
            if (Enabled && command.Transaction?.IsolationLevel == IsolationLevel.RepeatableRead &&
                command.CommandText.Contains("\"FinancialTermsVersions\"") && command.CommandText.Contains("\"Currency\"") &&
                AfterMonetaryRead is not null && Interlocked.Exchange(ref _invoked, 1) == 0)
                await AfterMonetaryRead();
            return result;
        }
    }
}

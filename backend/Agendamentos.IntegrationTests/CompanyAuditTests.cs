using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Agendamentos.IntegrationTests;

public sealed class CompanyAuditTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static readonly DateTime OccurredAt = new(2030, 1, 2, 10, 0, 0, DateTimeKind.Utc);

    private TestApi Api(SqlObserver? observer = null) => new(Fixture.ConnectionString, services =>
    {
        if (observer is null) return;
        services.RemoveAll<IDbContextFactory<AppDbContext>>();
        services.AddSingleton<IDbContextFactory<AppDbContext>>(new ObservedFactory(Fixture.ConnectionString, observer));
        services.RemoveAll<AppDbContext>();
        services.AddScoped(sp => sp.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext());
    });

    private static async Task<(HttpClient Client, Guid Id)> Account(TestApi api)
    {
        var (user, email, password) = await api.AccountAsync();
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        return (client, user.Id);
    }

    private static string Route(Guid company, int? limit = null, string? cursor = null) =>
        $"/api/v2/empresas/{company}/auditoria?limit={limit ?? 50}" +
        (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}");

    private async Task<Empresa> Company(Guid owner)
    {
        await using var db = Fixture.CreateContext();
        var company = new Empresa { Nome = "Empresa de auditoria sintética", ProprietarioId = owner };
        db.Empresas.Add(company);
        await db.SaveChangesAsync();
        return company;
    }

    private async Task<AuditEvent[]> Events(Guid company, Guid? actor, int count = 1)
    {
        await using var db = Fixture.CreateContext();
        var events = Enumerable.Range(1, count).Select(index => new AuditEvent
        {
            Id = Guid.Parse($"00000000-0000-0000-0000-{index:x12}"),
            EmpresaId = company,
            ActorId = actor,
            Action = "Empresa.TesteSintetico",
            Reason = $"Motivo sintético {index}",
            ResourceId = Guid.NewGuid(),
            OccurredAt = index <= 120 ? OccurredAt : OccurredAt.AddDays(-1)
        }).ToArray();
        db.AuditEvents.AddRange(events);
        await db.SaveChangesAsync();
        return events;
    }

    [Theory]
    [InlineData(PapelVinculo.Atendente)]
    [InlineData(PapelVinculo.Profissional)]
    public async Task OnlyCurrentOwnerReadsWithoutSubscriptionAndGlobalAuditRemainsRestricted(PapelVinculo role)
    {
        await using var api = Api();
        var (owner, ownerId) = await Account(api); using var ownerClient = owner;
        var (member, memberId) = await Account(api); using var memberClient = member;
        var (other, otherId) = await Account(api); using var otherClient = other;
        var company = await Company(ownerId);
        var foreignCompany = await Company(otherId);
        var events = await Events(company.Id, ownerId);
        await using (var db = Fixture.CreateContext())
        {
            var membership = new VinculoEmpresa
            {
                EmpresaId = company.Id,
                UsuarioId = memberId,
                Papel = role,
                Estado = EstadoVinculo.Ativo
            };
            db.VinculosEmpresa.Add(membership);
            db.PermissoesVinculo.Add(new PermissaoVinculo
            {
                Vinculo = membership,
                Funcao = FuncoesEmpresa.AgendaGerir,
                ConcedidaPorId = ownerId,
                ConcedidaEm = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }
        using var anonymous = api.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Route(company.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync(Route(company.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(Route(company.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(Route(foreignCompany.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(Route(Guid.NewGuid()))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync("/api/operacao/auditoria")).StatusCode);
        var response = (await owner.GetAsync(Route(company.Id))).EnsureSuccessStatusCode();
        Assert.True(response.Headers.CacheControl!.NoStore);
        var page = (await response.Content.ReadFromJsonAsync<CompanyAuditPage>())!;
        Assert.Equal(company.Id, page.CompanyId);
        Assert.Equal(company.Nome, page.CompanyName);
        Assert.Equal("Etc/UTC", page.TimeZoneId);
        Assert.Equal(events[0].Id, Assert.Single(page.Items).Id);
        Assert.Null(page.NextCursor);
        Assert.False(company.OperacaoHabilitada);
    }

    [Fact]
    public async Task GlobalManagerWithoutOwnershipCannotReadContextualAudit()
    {
        await using var api = Api();
        var (owner, ownerId) = await Account(api); using var ownerClient = owner;
        var company = await Company(ownerId);
        await Events(company.Id, ownerId);
        var (_, email, password) = await api.AccountAsync();
        await using (var scope = api.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<AccountAdministration>().GrantManagerAsync(email, default);
        using var manager = api.CreateClient();
        manager.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(manager, email, password));
        Assert.Equal(HttpStatusCode.NotFound, (await manager.GetAsync(Route(company.Id))).StatusCode);
        (await manager.GetAsync("/api/operacao/auditoria")).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task WhitelistKeepsCompanyEventsAndDistinguishesSystemMissingAndExternalActors()
    {
        await using var api = Api();
        var (owner, ownerId) = await Account(api); using var ownerClient = owner;
        var (external, externalId) = await Account(api); using var externalClient = external;
        var company = await Company(ownerId);
        var foreignCompany = await Company(externalId);
        var missingActor = Guid.NewGuid();
        var mergedCustomers = new[]
        {
            new ContextCustomer
            {
                CompanyId = company.Id,
                RegisteredById = ownerId,
                Name = "Cliente origem da unificação",
                Email = "unificado@example.test",
                Mobile = "11911111111"
            },
            new ContextCustomer
            {
                CompanyId = company.Id,
                RegisteredById = ownerId,
                Name = "Cliente sobrevivente da unificação",
                Email = "unificado@example.test",
                Mobile = "11911111111"
            }
        }.OrderBy(x => x.Id.ToString("N"), StringComparer.Ordinal).ToArray();
        var mergedReview = new CustomerDuplicateReview
        {
            CompanyId = company.Id,
            FirstCustomer = mergedCustomers[0],
            SecondCustomer = mergedCustomers[1],
            EmailMatches = true,
            MobileMatches = true,
            Status = CustomerDuplicateReviewStatus.Merged,
            CreatedAtUtc = OccurredAt.AddHours(-2),
            InitialDetectedById = ownerId,
            DecidedAtUtc = OccurredAt.AddHours(-1),
            DecidedById = ownerId,
            SurvivorCustomerId = mergedCustomers[1].Id,
            NameSourceCustomerId = mergedCustomers[0].Id,
            EmailSourceCustomerId = mergedCustomers[1].Id,
            MobileSourceCustomerId = mergedCustomers[0].Id,
            ActiveSourceCustomerId = mergedCustomers[1].Id
        };
        var unifiedEvent = new AuditEvent
        {
            EmpresaId = company.Id,
            ActorId = ownerId,
            Action = "ClienteSemelhante.Unificado",
            ResourceId = mergedReview.Id,
            OccurredAt = OccurredAt
        };
        AuditEvent[] legitimate =
        [
            new() { EmpresaId = company.Id, ActorId = null, Action = "Empresa.Procedimento", OccurredAt = OccurredAt },
            new() { EmpresaId = company.Id, ActorId = missingActor, Action = "Empresa.Historico", OccurredAt = OccurredAt },
            new() { EmpresaId = company.Id, ActorId = externalId, Action = "Empresa.Administracao", Reason = "Motivo preservado", ResourceId = Guid.NewGuid(), OccurredAt = OccurredAt },
            unifiedEvent
        ];
        await using (var db = Fixture.CreateContext())
        {
            (await db.Users.SingleAsync(x => x.Id == externalId)).Nome = "Administrador externo sintético";
            db.CustomerDuplicateReviews.Add(mergedReview);
            db.CustomerIdentityMergeMembers.AddRange(
                new CustomerIdentityMergeMember
                {
                    Customer = mergedCustomers[0],
                    Review = mergedReview,
                    Role = CustomerIdentityMergeRole.Source
                },
                new CustomerIdentityMergeMember
                {
                    Customer = mergedCustomers[1],
                    Review = mergedReview,
                    Role = CustomerIdentityMergeRole.Survivor
                });
            db.AuditEvents.AddRange(legitimate);
            db.AuditEvents.AddRange(
                new AuditEvent { EmpresaId = foreignCompany.Id, ActorId = ownerId, Action = "Empresa.ForaDoContexto", OccurredAt = OccurredAt },
                new AuditEvent { ActorId = ownerId, ResourceId = company.Id, Action = "Particular.NaoInferirEmpresa", OccurredAt = OccurredAt });
            await db.SaveChangesAsync();
        }
        var response = (await owner.GetAsync(Route(company.Id))).EnsureSuccessStatusCode();
        var raw = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(raw);
        Assert.Equal(new[] { "companyId", "companyName", "items", "nextCursor", "queriedAtUtc", "timeZoneId" },
            json.RootElement.EnumerateObject().Select(x => x.Name).Order());
        var page = JsonSerializer.Deserialize<CompanyAuditPage>(raw, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.Equal(4, page.Items.Count);
        foreach (var item in json.RootElement.GetProperty("items").EnumerateArray())
            Assert.Equal(new[] { "acao", "autor", "autorId", "id", "motivo", "ocorridoEm", "recursoId" },
                item.EnumerateObject().Select(x => x.Name).Order());
        Assert.Equal("Procedimento do sistema", page.Items.Single(x => x.AutorId is null).Autor);
        Assert.Equal("Pessoa não disponível", page.Items.Single(x => x.AutorId == missingActor).Autor);
        var externalEvent = page.Items.Single(x => x.AutorId == externalId);
        Assert.Equal("Administrador externo sintético", externalEvent.Autor);
        Assert.Equal("Motivo preservado", externalEvent.Motivo);
        Assert.Equal(legitimate[2].ResourceId, externalEvent.RecursoId);
        Assert.Equal(OccurredAt, externalEvent.OcorridoEm);
        var unifiedEntry = page.Items.Single(x => x.Acao == "ClienteSemelhante.Unificado");
        Assert.Equal(unifiedEvent.ResourceId, unifiedEntry.RecursoId);
        Assert.Equal(ownerId, unifiedEntry.AutorId);
        foreach (var forbidden in new[] { "ForaDoContexto", "NaoInferirEmpresa", foreignCompany.Id.ToString(),
            "email", "phoneNumber", "passwordHash", "securityStamp", "tokenHash", "browserSessions", "customerLinkHash" })
            Assert.DoesNotContain(forbidden, raw, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task EmptyHistoryReturnsExplicitEmptyPage()
    {
        await using var api = Api();
        var (owner, ownerId) = await Account(api); using var ownerClient = owner;
        var company = await Company(ownerId);
        var page = (await owner.GetFromJsonAsync<CompanyAuditPage>(Route(company.Id)))!;
        Assert.Empty(page.Items);
        Assert.Null(page.NextCursor);
        Assert.Equal(company.Id, page.CompanyId);
    }

    [Fact]
    public async Task CursorVisitsAllTiedEventsWithoutDuplicatesAndNewerInsertDoesNotDisplaceContinuation()
    {
        await using var api = Api();
        var (owner, ownerId) = await Account(api); using var ownerClient = owner;
        var company = await Company(ownerId);
        var events = await Events(company.Id, ownerId, 135);
        var first = (await owner.GetFromJsonAsync<CompanyAuditPage>(
            $"/api/v2/empresas/{company.Id}/auditoria"))!;
        Assert.Equal(50, first.Items.Count);
        Assert.NotNull(first.NextCursor);
        var newest = new AuditEvent
        {
            EmpresaId = company.Id,
            ActorId = ownerId,
            Action = "Empresa.NovaAcao",
            OccurredAt = OccurredAt.AddHours(1)
        };
        await using (var db = Fixture.CreateContext())
        {
            db.AuditEvents.Add(newest);
            await db.SaveChangesAsync();
        }
        var observed = first.Items.Select(x => x.Id).ToList();
        var cursors = new HashSet<string>();
        var nextCursor = first.NextCursor;
        while (nextCursor is not null)
        {
            Assert.True(cursors.Add(nextCursor), "A continuação deve avançar, sem repetir cursor.");
            Assert.True(cursors.Count <= 2, "135 eventos em páginas de 50 devem terminar em três páginas.");
            var page = (await owner.GetFromJsonAsync<CompanyAuditPage>(Route(company.Id, cursor: nextCursor)))!;
            Assert.InRange(page.Items.Count, 1, 50);
            observed.AddRange(page.Items.Select(x => x.Id));
            nextCursor = page.NextCursor;
        }
        Assert.Equal(events.OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.Id).Select(x => x.Id), observed);
        Assert.Equal(135, observed.Distinct().Count());
        Assert.DoesNotContain(newest.Id, observed);
        var refreshed = (await owner.GetFromJsonAsync<CompanyAuditPage>(Route(company.Id)))!;
        Assert.Equal(newest.Id, refreshed.Items[0].Id);
        var maximum = (await owner.GetFromJsonAsync<CompanyAuditPage>(Route(company.Id, 100)))!;
        Assert.Equal(100, maximum.Items.Count);
        Assert.NotNull(maximum.NextCursor);
        var minimum = (await owner.GetFromJsonAsync<CompanyAuditPage>(Route(company.Id, 1)))!;
        Assert.Single(minimum.Items);
        Assert.NotNull(minimum.NextCursor);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("101")]
    [InlineData("2147483648")]
    [InlineData("not-a-number")]
    public async Task InvalidLimitsFailWithoutReturningEvents(string limit)
    {
        await using var api = Api();
        var (owner, ownerId) = await Account(api); using var ownerClient = owner;
        var company = await Company(ownerId);
        var events = await Events(company.Id, ownerId);
        var response = await owner.GetAsync($"/api/v2/empresas/{company.Id}/auditoria?limit={limit}");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain(events[0].Id.ToString(), await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task MalformedOversizedAndForeignCompanyCursorsAreRejected()
    {
        await using var api = Api();
        var (owner, ownerId) = await Account(api); using var ownerClient = owner;
        var company = await Company(ownerId);
        var otherCompany = await Company(ownerId);
        await Events(company.Id, ownerId, 2);
        var first = (await owner.GetFromJsonAsync<CompanyAuditPage>(Route(company.Id, 1)))!;
        Assert.NotNull(first.NextCursor);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync(Route(otherCompany.Id, 1, first.NextCursor))).StatusCode);
        var malformedPayloads = new[]
        {
            $"2|{company.Id:N}|{OccurredAt.Ticks}|{Guid.NewGuid():N}",
            $"1|{company.Id:N}|-1|{Guid.NewGuid():N}",
            $"1|{company.Id:N}|3155378976000000000|{Guid.NewGuid():N}",
            $"1|{company.Id:N}|{OccurredAt.Ticks}|invalid-id",
            $"1|{company.Id:N}|{OccurredAt.Ticks}"
        };
        var invalidCursors = new[] { "not-a-cursor!", "e30", new string('A', 2048) }
            .Concat(malformedPayloads.Select(payload => WebEncoders.Base64UrlEncode(Encoding.ASCII.GetBytes(payload))));
        foreach (var invalid in invalidCursors)
        {
            var response = await owner.GetAsync(Route(company.Id, 1, invalid));
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.DoesNotContain("Empresa.TesteSintetico", await response.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task ContinuationRechecksCurrentOwnership()
    {
        await using var api = Api();
        var (owner, ownerId) = await Account(api); using var ownerClient = owner;
        var (other, otherId) = await Account(api); using var otherClient = other;
        var company = await Company(ownerId);
        await Events(company.Id, ownerId, 2);
        var first = (await owner.GetFromJsonAsync<CompanyAuditPage>(Route(company.Id, 1)))!;
        Assert.NotNull(first.NextCursor);
        await using (var db = Fixture.CreateContext())
            await db.Empresas.Where(x => x.Id == company.Id).ExecuteUpdateAsync(set => set.SetProperty(x => x.ProprietarioId, otherId));
        var rejected = await owner.GetAsync(Route(company.Id, 1, first.NextCursor));
        Assert.Equal(HttpStatusCode.NotFound, rejected.StatusCode);
        Assert.DoesNotContain("Empresa.TesteSintetico", await rejected.Content.ReadAsStringAsync());
        (await other.GetAsync(Route(company.Id, 1, first.NextCursor))).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task ReadingOnlyRunsSelectAndPreservesAuditAndCompanyState()
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        var (owner, ownerId) = await Account(api); using var ownerClient = owner;
        var company = await Company(ownerId);
        await Events(company.Id, ownerId, 3);
        string before;
        await using (var db = Fixture.CreateContext())
            before = JsonSerializer.Serialize(await db.AuditEvents.AsNoTracking().OrderBy(x => x.Id).ToListAsync());
        observer.Enabled = true;
        (await owner.GetAsync(Route(company.Id, 2))).EnsureSuccessStatusCode();
        observer.Enabled = false;
        Assert.NotEmpty(observer.Commands);
        Assert.All(observer.Commands, sql => Assert.StartsWith("SELECT", sql.TrimStart(), StringComparison.OrdinalIgnoreCase));
        await using var after = Fixture.CreateContext();
        Assert.Equal(before, JsonSerializer.Serialize(await after.AuditEvents.AsNoTracking().OrderBy(x => x.Id).ToListAsync()));
        var persisted = await after.Empresas.AsNoTracking().SingleAsync();
        Assert.Equal(company.Nome, persisted.Nome);
        Assert.Equal(ownerId, persisted.ProprietarioId);
        Assert.False(persisted.AssinaturaAtiva);
        Assert.False(persisted.PilotoAtivo);
        Assert.Empty(await after.ContextBookings.ToListAsync());
        Assert.Empty(await after.BookingChangeProposals.ToListAsync());
    }

    [Fact]
    public async Task PageSnapshotKeepsCompanyActorAndEventsCoherentDuringConcurrentChanges()
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        var (owner, ownerId) = await Account(api); using var ownerClient = owner;
        var company = await Company(ownerId);
        var events = await Events(company.Id, ownerId);
        observer.AfterCompanyRead = async () =>
        {
            await using var db = Fixture.CreateContext();
            await using var transaction = await db.Database.BeginTransactionAsync();
            (await db.Users.SingleAsync(x => x.Id == ownerId)).Nome = "Autor alterado após início da página";
            (await db.Empresas.SingleAsync(x => x.Id == company.Id)).Nome = "Empresa alterada após início da página";
            db.AuditEvents.Add(new AuditEvent
            {
                EmpresaId = company.Id,
                ActorId = ownerId,
                Action = "Empresa.InseridaDepoisDoSnapshot",
                OccurredAt = OccurredAt.AddDays(1)
            });
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        };
        observer.Enabled = true;
        var page = (await owner.GetFromJsonAsync<CompanyAuditPage>(Route(company.Id)))!;
        observer.Enabled = false;
        Assert.True(observer.Invoked);
        Assert.Equal(company.Nome, page.CompanyName);
        Assert.Equal(events[0].Id, Assert.Single(page.Items).Id);
        Assert.Equal("Conta teste", page.Items[0].Autor);
        await using var after = Fixture.CreateContext();
        Assert.Equal("Autor alterado após início da página", (await after.Users.SingleAsync(x => x.Id == ownerId)).Nome);
        Assert.Equal(2, await after.AuditEvents.CountAsync(x => x.EmpresaId == company.Id));
    }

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
        public Func<Task>? AfterCompanyRead { get; set; }
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            if (Enabled) Commands.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
        {
            if (Enabled) Commands.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }
        public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<object> result, CancellationToken ct = default)
        {
            if (Enabled) Commands.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }
        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command,
            CommandExecutedEventData eventData, DbDataReader result, CancellationToken ct = default)
        {
            if (Enabled && AfterCompanyRead is not null && command.CommandText.Contains("\"Empresas\"") &&
                Interlocked.Exchange(ref _invoked, 1) == 0) await AfterCompanyRead();
            return result;
        }
    }
}

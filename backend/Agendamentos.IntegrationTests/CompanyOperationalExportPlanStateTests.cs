using System.Data.Common;
using System.Text.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class CompanyOperationalExportPlanStateTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    [Theory]
    [InlineData("LegacyFlag", true, false, 0, false, 10)]
    [InlineData("ActiveCycle", false, false, 0, true, 20)]
    [InlineData("ExpiredCycle", true, false, 0, false, 10)]
    [InlineData("FutureCycle", false, false, 0, false, 10)]
    [InlineData("AdministrativePilot", false, true, 0, true, 10)]
    [InlineData("OverCapacity", false, true, 6, false, 5)]
    public async Task ExportUsesEffectivePlanAtExportTimeWithoutFinancialDataOrWrites(string state,
        bool legacyFlag, bool pilot, int activeSpaces, bool expectedEnabled, int expectedLimit)
    {
        var now = DateTimeOffset.UtcNow;
        var clock = new MutableClock(now);
        var observer = new PlanReadObserver(clock);
        using var api = new TestApi(Fixture.ConnectionString, services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(clock);
            services.RemoveAll<IDbContextFactory<AppDbContext>>();
            services.AddSingleton<IDbContextFactory<AppDbContext>>(new ObservedFactory(Fixture.ConnectionString, observer));
            services.RemoveAll<AppDbContext>();
            services.AddScoped(sp => sp.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext());
        });
        var (owner, email, password) = await api.AccountAsync();
        using var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        var company = new Empresa
        {
            Nome = "Empresa sintética do plano",
            ProprietarioId = owner.Id,
            LimiteEspacos = 10,
            AssinaturaAtiva = legacyFlag,
            PilotoAtivo = pilot,
            ModoCatalogo = ModoCatalogo.PorProfissional,
            AllowCustomerOverlap = true,
            CancellationNoticeHours = 24
        };
        var other = new Empresa { Nome = "Outra empresa", ProprietarioId = owner.Id };
        var cycles = new List<SubscriptionPaidCycle>
        {
            Cycle(other.Id, now.UtcDateTime, now.UtcDateTime.AddDays(1), 5)
        };
        if (state == "ActiveCycle") cycles.Add(Cycle(company.Id, now.UtcDateTime, now.UtcDateTime.AddSeconds(30), 20));
        if (state == "ExpiredCycle") cycles.Add(Cycle(company.Id, now.UtcDateTime.AddDays(-1), now.UtcDateTime, 20));
        if (state == "FutureCycle") cycles.Add(Cycle(company.Id, now.UtcDateTime.AddSeconds(30), now.UtcDateTime.AddDays(1), 20));
        if (state == "OverCapacity") cycles.Add(Cycle(company.Id, now.UtcDateTime, now.UtcDateTime.AddSeconds(30), 5));
        await using (var db = Fixture.CreateContext())
        {
            db.Empresas.AddRange(company, other);
            db.Set<SubscriptionPaidCycle>().AddRange(cycles);
            for (var index = 0; index < activeSpaces; index++)
                db.EspacosEmpresa.Add(new EspacoEmpresa { EmpresaId = company.Id, Nome = $"Espaço ativo {index}" });
            db.EspacosEmpresa.Add(new EspacoEmpresa { EmpresaId = company.Id, Nome = "Espaço inativo", Ativo = false });
            await db.SaveChangesAsync();
        }
        var before = await DatabaseSnapshot();
        observer.Enabled = true;
        JsonElement body;
        using (var response = await client.GetAsync($"/api/v2/empresas/{company.Id}/exportacao-operacional"))
        {
            response.EnsureSuccessStatusCode();
            Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
            Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
            var raw = await response.Content.ReadAsStringAsync();
            foreach (var cycle in cycles)
            {
                Assert.DoesNotContain(cycle.Id.ToString(), raw, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(cycle.EvidenceReference, raw, StringComparison.Ordinal);
            }
            body = JsonSerializer.Deserialize<JsonElement>(raw);
        }
        observer.Enabled = false;
        Assert.Equal(before, await DatabaseSnapshot());
        Properties(body, ["schemaVersion", "exportedAtUtc", "scope", "excludedScopes", "company", "settings",
            "people", "spaces", "memberships", "permissions", "invitations", "contractedPeriods", "membershipExits",
            "customers", "services", "bookings", "series", "proposals", "customerReviews", "communications", "communicationCaptures"]);
        Assert.Equal(1, body.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("company-operational-basic", body.GetProperty("scope").GetString());
        Assert.Equal(new[] { "financial", "personal-account", "company-audit", "professional-historical-audit" },
            body.GetProperty("excludedScopes").EnumerateArray().Select(x => x.GetString()));
        Assert.Equal(now, body.GetProperty("exportedAtUtc").GetDateTimeOffset());
        Assert.Equal(company.Id, body.GetProperty("company").GetProperty("id").GetGuid());
        Assert.Equal(owner.Id, body.GetProperty("company").GetProperty("currentOwnerId").GetGuid());
        var settings = body.GetProperty("settings");
        Properties(settings, ["timeZoneId", "spaceLimit", "catalogMode", "allowCustomerOverlap",
            "cancellationNoticeHours", "pilotActive", "operationEnabled"]);
        Assert.Equal(expectedEnabled, settings.GetProperty("operationEnabled").GetBoolean());
        Assert.Equal(expectedLimit, settings.GetProperty("spaceLimit").GetInt32());
        Assert.Equal(pilot, settings.GetProperty("pilotActive").GetBoolean());
        Assert.Equal("Etc/UTC", settings.GetProperty("timeZoneId").GetString());
        Assert.Equal("PorProfissional", settings.GetProperty("catalogMode").GetString());
        Assert.True(settings.GetProperty("allowCustomerOverlap").GetBoolean());
        Assert.Equal(24, settings.GetProperty("cancellationNoticeHours").GetInt32());
        Assert.Equal(activeSpaces, body.GetProperty("spaces").EnumerateArray().Count(x => x.GetProperty("active").GetBoolean()));
        Assert.NotEmpty(observer.PlanReads);
        Assert.NotNull(observer.SpacesContextId);
        Assert.All(observer.PlanReads, read =>
        {
            Assert.Equal(observer.SpacesContextId, read.ContextId);
            Assert.Equal("repeatable read", read.Isolation);
            Assert.Equal("on", read.ReadOnly);
        });
        Assert.Equal(now.AddMinutes(1), clock.Now);
        Assert.DoesNotContain(observer.Commands, command => command.TrimStart().StartsWith("INSERT", StringComparison.OrdinalIgnoreCase) ||
            command.TrimStart().StartsWith("UPDATE", StringComparison.OrdinalIgnoreCase) ||
            command.TrimStart().StartsWith("DELETE", StringComparison.OrdinalIgnoreCase));
    }

    private static SubscriptionPaidCycle Cycle(Guid company, DateTime start, DateTime end, int limit) => new()
    {
        CompanyId = company,
        StartsAtUtc = start,
        EndsAtUtc = end,
        SpaceLimit = limit,
        Origin = PaidCycleOrigin.SyntheticTest,
        RecordedAtUtc = start,
        EvidenceReference = "not-exported-financial-evidence-" + Guid.NewGuid().ToString("N")
    };

    private static void Properties(JsonElement value, string[] expected) =>
        Assert.Equal(expected.Order(StringComparer.Ordinal), value.EnumerateObject().Select(x => x.Name).Order(StringComparer.Ordinal));

    private async Task<string> DatabaseSnapshot()
    {
        await using var db = Fixture.CreateContext();
        var tables = db.Model.GetEntityTypes().Select(x => x.GetTableName()!).Distinct().Order().ToArray();
        await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync();
        var snapshot = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var table in tables)
        {
            var quoted = table.Replace("\"", "\"\"", StringComparison.Ordinal);
            await using var command = new NpgsqlCommand($"SELECT COALESCE(jsonb_agg(row_data ORDER BY row_data::text), '[]'::jsonb)::text FROM (SELECT to_jsonb(t) AS row_data FROM \"{quoted}\" t) rows", connection);
            snapshot.Add(table, (string)(await command.ExecuteScalarAsync())!);
        }
        return JsonSerializer.Serialize(snapshot);
    }

    private sealed class MutableClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class ObservedFactory(string connection, PlanReadObserver observer) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connection).AddInterceptors(observer).Options);
        public Task<AppDbContext> CreateDbContextAsync(CancellationToken ct = default) => Task.FromResult(CreateDbContext());
    }

    private sealed class PlanReadObserver(MutableClock clock) : DbCommandInterceptor
    {
        private bool _advanced;
        public bool Enabled { get; set; }
        public Guid? SpacesContextId { get; private set; }
        public List<string> Commands { get; } = [];
        public List<(Guid ContextId, string Isolation, string ReadOnly)> PlanReads { get; } = [];

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            if (!Enabled) return result;
            Commands.Add(command.CommandText);
            if (command.CommandText.Contains("\"EspacosEmpresa\"", StringComparison.Ordinal))
                SpacesContextId = eventData.Context!.ContextId.InstanceId;
            if (command.CommandText.Contains("\"SubscriptionPaidCycles\"", StringComparison.Ordinal))
            {
                await using var check = command.Connection!.CreateCommand();
                check.Transaction = command.Transaction;
                check.CommandText = "SELECT current_setting('transaction_isolation') || '|' || current_setting('transaction_read_only')";
                var settings = ((string)(await check.ExecuteScalarAsync(ct))!).Split('|');
                PlanReads.Add((eventData.Context!.ContextId.InstanceId, settings[0], settings[1]));
            }
            return result;
        }

        public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command,
            CommandExecutedEventData eventData, DbDataReader result, CancellationToken ct = default)
        {
            if (Enabled && !_advanced && command.CommandText.Contains("\"SubscriptionPaidCycles\"", StringComparison.Ordinal))
            {
                _advanced = true;
                clock.Now = clock.Now.AddMinutes(1);
            }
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
    }
}

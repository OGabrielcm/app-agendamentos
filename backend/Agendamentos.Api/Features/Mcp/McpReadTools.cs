using System.Data;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Mcp;

public sealed record McpPeriod(DateOnly From, DateOnly To);
public sealed record FinanceMonthDto(string Mes, DateOnly De, DateOnly Ate, long RecebidoCentavos,
    int Recebimentos, long DespesasPagasCentavos, long ResultadoCentavos, long AgendadoCentavos,
    int Agendados, int Faltas);
public sealed record FinanceToolDto(DateOnly De, DateOnly Ate, string FusoHorario,
    IReadOnlyList<FinanceMonthDto> Meses, long RecebidoCentavos, long DespesasPagasCentavos,
    long ResultadoCentavos, long AReceberEmAbertoCentavos, int AReceberEmAberto);
public sealed record LoyalCustomerDto(int Posicao, Guid ClienteId, string Nome, int Atendimentos,
    DateOnly UltimoAtendimento);
public sealed record LoyalCustomersToolDto(DateOnly De, DateOnly Ate, IReadOnlyList<LoyalCustomerDto> Clientes);

public static class McpArguments
{
    public const int MaximumPeriodDays = 366;

    public static McpPeriod Period(JsonElement arguments)
    {
        var from = Date(arguments, "de");
        var to = Date(arguments, "ate");
        if (to < from || to.DayNumber - from.DayNumber >= MaximumPeriodDays)
            throw new BusinessException(400, "PERIODO_INVALIDO", "Informe um período de até 12 meses, com início antes do fim.");
        return new(from, to);
    }

    public static DateOnly Date(JsonElement arguments, string name)
    {
        if (!arguments.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String ||
            !DateOnly.TryParseExact(value.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date))
            throw new BusinessException(400, "DADOS_INVALIDOS", $"Informe \"{name}\" no formato AAAA-MM-DD.");
        return date;
    }

    public static int Integer(JsonElement arguments, string name, int fallback, int minimum, int maximum)
    {
        if (!arguments.TryGetProperty(name, out var value)) return fallback;
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var number) ||
            number < minimum || number > maximum)
            throw new BusinessException(400, "DADOS_INVALIDOS", $"Informe \"{name}\" entre {minimum} e {maximum}.");
        return number;
    }

    public static JsonObject PeriodSchema(JsonObject? extra = null)
    {
        var properties = new JsonObject
        {
            ["de"] = new JsonObject { ["type"] = "string", ["format"] = "date", ["description"] = "Primeiro dia, AAAA-MM-DD." },
            ["ate"] = new JsonObject { ["type"] = "string", ["format"] = "date", ["description"] = "Último dia, AAAA-MM-DD." }
        };
        foreach (var (key, value) in extra ?? new JsonObject()) properties[key] = value?.DeepClone();
        return new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["required"] = new JsonArray("de", "ate"),
            ["additionalProperties"] = false
        };
    }

    public static string Money(long cents) =>
        (cents / 100m).ToString("C", CultureInfo.GetCultureInfo("pt-BR"));
}

public sealed class FinanceSummaryTool(ProfessionalFinanceSummaryService summaries,
    IDbContextFactory<AppDbContext> contexts, AgendaClock agendaClock, TimeProvider clock) : IMcpTool
{
    public string Name => "resumo_financeiro";
    public string Description => "Balanço do profissional por mês no período: recebido, despesas pagas, resultado, " +
        "agendado e faltas. Exige plano pago.";
    public JsonObject InputSchema => McpArguments.PeriodSchema();

    public async Task<McpToolResult> CallAsync(PersonalExportCredential credential, JsonElement arguments, CancellationToken ct)
    {
        var period = McpArguments.Period(arguments);
        await using (var db = await contexts.CreateDbContextAsync(ct))
        {
            if (!await PlanEntitlementPolicy.HasPersonalPaidCycleAsync(db, credential.Actor, clock.GetUtcNow().UtcDateTime, ct))
                throw new BusinessException(403, "RECURSO_PAGO", "O resumo financeiro faz parte do plano pago.");
        }
        var months = new List<FinanceMonthDto>();
        FinanceSummaryDto? last = null;
        for (var start = period.From; start <= period.To;)
        {
            var monthEnd = new DateOnly(start.Year, start.Month, 1).AddMonths(1).AddDays(-1);
            var end = monthEnd < period.To ? monthEnd : period.To;
            var summary = await summaries.SummaryAsync(credential, start, end, ct);
            var expenses = await PaidExpensesAsync(credential.Actor, start, end, ct);
            months.Add(new(start.ToString("yyyy-MM", CultureInfo.InvariantCulture), start, end,
                summary.Received.Cents, summary.Received.Count, expenses, summary.Received.Cents - expenses,
                summary.Scheduled.Cents, summary.Scheduled.Count, summary.Missed.Count));
            last = summary;
            start = end.AddDays(1);
        }
        var received = months.Sum(x => x.RecebidoCentavos);
        var paidExpenses = months.Sum(x => x.DespesasPagasCentavos);
        var result = new FinanceToolDto(period.From, period.To, agendaClock.ZoneId, months, received, paidExpenses,
            received - paidExpenses, last!.Receivable.Cents, last.Receivable.Count);
        var text = $"De {period.From:dd/MM/yyyy} a {period.To:dd/MM/yyyy}: recebido {McpArguments.Money(received)}, " +
            $"despesas pagas {McpArguments.Money(paidExpenses)}, resultado {McpArguments.Money(received - paidExpenses)}. " +
            string.Join(" ", months.Select(x => $"{x.Mes}: recebido {McpArguments.Money(x.RecebidoCentavos)}, " +
                $"resultado {McpArguments.Money(x.ResultadoCentavos)}, {x.Faltas} falta(s).")) +
            $" Em aberto hoje: {McpArguments.Money(result.AReceberEmAbertoCentavos)} em {result.AReceberEmAberto} atendimento(s).";
        return new(result, text);
    }

    private async Task<long> PaidExpensesAsync(Guid actor, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var startUtc = TimeZoneInfo.ConvertTimeToUtc(from.ToDateTime(TimeOnly.MinValue), agendaClock.Zone);
        var endUtc = TimeZoneInfo.ConvertTimeToUtc(to.AddDays(1).ToDateTime(TimeOnly.MinValue), agendaClock.Zone);
        await using var db = await contexts.CreateDbContextAsync(ct);
        return await db.Set<PersonalExpensePayment>().AsNoTracking()
            .Where(x => x.PersonalOwnerId == actor && (x.PaidOn != null
                ? x.PaidOn >= from && x.PaidOn <= to
                : x.PaidAtUtc >= startUtc && x.PaidAtUtc < endUtc))
            .Join(db.Set<PersonalExpense>().AsNoTracking(), payment => payment.ExpenseId, expense => expense.Id,
                (_, expense) => expense.AmountCents)
            .SumAsync(ct);
    }
}

public sealed class LoyalCustomersTool(IDbContextFactory<AppDbContext> contexts) : IMcpTool
{
    public string Name => "clientes_assiduos";
    public string Description => "Ranking dos clientes com mais atendimentos concluídos no período.";
    public JsonObject InputSchema => McpArguments.PeriodSchema(new JsonObject
    {
        ["limite"] = new JsonObject { ["type"] = "integer", ["minimum"] = 1, ["maximum"] = 20, ["default"] = 5 }
    });

    public async Task<McpToolResult> CallAsync(PersonalExportCredential credential, JsonElement arguments, CancellationToken ct)
    {
        var period = McpArguments.Period(arguments);
        var limit = McpArguments.Integer(arguments, "limite", 5, 1, 20);
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
        var rows = await db.ContextBookings.AsNoTracking()
            .Where(x => x.PersonalOwnerId == credential.Actor && x.CompanyId == null &&
                x.Status == ContextBookingStatus.Concluido && x.Date >= period.From && x.Date <= period.To)
            .GroupBy(x => new { x.IdentityCustomerId, x.IdentityCustomer.Name })
            .Select(x => new { x.Key.IdentityCustomerId, x.Key.Name, Count = x.Count(), Last = x.Max(b => b.Date) })
            .OrderByDescending(x => x.Count).ThenByDescending(x => x.Last).ThenBy(x => x.Name)
            .ThenBy(x => x.IdentityCustomerId)
            .Take(limit).ToListAsync(ct);
        await transaction.CommitAsync(ct);
        var customers = rows.Select((x, index) => new LoyalCustomerDto(index + 1, x.IdentityCustomerId, x.Name,
            x.Count, x.Last)).ToList();
        var text = customers.Count == 0
            ? $"Nenhum atendimento concluído de {period.From:dd/MM/yyyy} a {period.To:dd/MM/yyyy}."
            : string.Join(" ", customers.Select(x =>
                $"{x.Posicao}. {x.Nome}: {x.Atendimentos} atendimento(s), último em {x.UltimoAtendimento:dd/MM/yyyy}."));
        return new(new LoyalCustomersToolDto(period.From, period.To, customers), text);
    }
}

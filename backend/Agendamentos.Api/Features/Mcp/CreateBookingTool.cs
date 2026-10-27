using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Mcp;

public sealed record CreateBookingOptionDto(Guid Id, string Nome, DateOnly? UltimoAtendimento);
public sealed record CreateBookingToolDto(string Situacao, string Mensagem,
    IReadOnlyList<CreateBookingOptionDto>? Opcoes = null, Guid? ClienteId = null, string? Cliente = null,
    Guid? ServicoId = null, string? Servico = null, DateOnly? Data = null, string? Horario = null,
    string? Termino = null, string? Confirmacao = null, Guid? AtendimentoId = null);

public sealed class CreateBookingTool(AppDbContext db, ContextBookingService bookings,
    IDataProtectionProvider protection, TimeProvider clock) : IMcpTool
{
    private static readonly TimeSpan ConfirmationLifetime = TimeSpan.FromMinutes(10);
    private sealed record Pending(Guid Actor, Guid CustomerId, Guid ServiceId, DateOnly Date, TimeOnly Start,
        int DurationMinutes, DateTime IssuedAtUtc);

    public string Name => "criar_atendimento";
    public string Description => "Prepara um atendimento a partir do cliente, data, serviço e horário. " +
        "Nada é gravado sem a confirmação: a primeira chamada devolve uma prévia e um código de confirmação; " +
        "só a chamada com \"confirmacao\" cria o atendimento. Sem horário ou com nome repetido, devolve uma pergunta.";
    public JsonObject InputSchema => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["cliente"] = new JsonObject { ["type"] = "string", ["description"] = "Nome do cliente." },
            ["cliente_id"] = new JsonObject { ["type"] = "string", ["format"] = "uuid" },
            ["servico"] = new JsonObject { ["type"] = "string", ["description"] = "Nome do serviço." },
            ["servico_id"] = new JsonObject { ["type"] = "string", ["format"] = "uuid" },
            ["data"] = new JsonObject { ["type"] = "string", ["format"] = "date", ["description"] = "AAAA-MM-DD." },
            ["horario"] = new JsonObject { ["type"] = "string", ["description"] = "HH:mm." },
            ["confirmacao"] = new JsonObject { ["type"] = "string", ["description"] = "Código devolvido pela prévia." }
        },
        ["additionalProperties"] = false
    };

    private IDataProtector Protector => protection.CreateProtector("Mcp.CriarAtendimento.v1");

    public async Task<McpToolResult> CallAsync(PersonalExportCredential credential, JsonElement arguments, CancellationToken ct)
    {
        if (Text(arguments, "confirmacao") is { } confirmation)
            return await ConfirmAsync(credential.Actor, confirmation, ct);

        var customer = await ResolveCustomerAsync(credential.Actor, arguments, ct);
        if (customer.Question is not null) return customer.Question;
        var service = await ResolveServiceAsync(credential.Actor, arguments, ct);
        if (service.Question is not null) return service.Question;
        if (Text(arguments, "data") is null)
            return Ask("informar_data", "Para qual data?", customer.Match!, service.Match!);
        var date = McpArguments.Date(arguments, "data");
        if (Text(arguments, "horario") is not { } timeText)
            return Ask("informar_horario", $"Qual horário em {date:dd/MM/yyyy}?", customer.Match!, service.Match!, date);
        if (!TimeOnly.TryParseExact(timeText, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start))
            throw new BusinessException(400, "DADOS_INVALIDOS", "Informe \"horario\" no formato HH:mm.");

        var preview = await bookings.PersonalSeriesPreviewAsync(credential.Actor, new PersonalSeriesInput(
            customer.Match!.Id, service.Match!.Id, [new SeriesOccurrenceInput(date, start)]), ct);
        var occurrence = preview.Occurrences.Single();
        if (!occurrence.CanCreate)
            throw new BusinessException(409, occurrence.IssueCode ?? "HORARIO_INDISPONIVEL",
                occurrence.Issue ?? "Este horário não está disponível.");
        var issued = clock.GetUtcNow();
        var duration = (int)(occurrence.EndTime!.Value.ToTimeSpan() - start.ToTimeSpan()).TotalMinutes;
        var token = Protector.ToTimeLimitedDataProtector().Protect(JsonSerializer.Serialize(new Pending(
            credential.Actor, customer.Match.Id, service.Match.Id, date, start, duration, issued.UtcDateTime)),
            issued.Add(ConfirmationLifetime));
        var message = $"Confirma {service.Match.Nome} para {customer.Match.Nome} em {date:dd/MM/yyyy} " +
            $"das {start:HH:mm} às {occurrence.EndTime:HH:mm}? Nada foi gravado ainda.";
        return new(new CreateBookingToolDto("aguardando_confirmacao", message, null, customer.Match.Id,
            customer.Match.Nome, service.Match.Id, service.Match.Nome, date, start.ToString("HH:mm"),
            occurrence.EndTime?.ToString("HH:mm"), token), message);
    }

    private async Task<McpToolResult> ConfirmAsync(Guid actor, string confirmation, CancellationToken ct)
    {
        Pending? pending;
        try
        {
            pending = JsonSerializer.Deserialize<Pending>(Protector.ToTimeLimitedDataProtector().Unprotect(confirmation));
        }
        catch (Exception error) when (error is System.Security.Cryptography.CryptographicException or JsonException or FormatException)
        {
            pending = null;
        }
        if (pending is null || pending.Actor != actor)
            throw new BusinessException(409, "CONFIRMACAO_INVALIDA",
                "A confirmação venceu ou não pertence a esta conta. Peça uma nova prévia.");
        var identity = await CustomerIdentityResolver.ResolveAsync(db, pending.CustomerId, actor, null, ct);
        if (await db.ContextBookings.AnyAsync(x => x.PersonalOwnerId == actor && x.CompanyId == null &&
                x.IdentityCustomerId == identity && x.ServiceId == pending.ServiceId &&
                x.CreatedAtUtc >= pending.IssuedAtUtc, ct))
            throw new BusinessException(409, "CONFIRMACAO_USADA",
                "Esta confirmação já foi usada. Peça uma nova prévia.");
        var created = await bookings.PersonalCreateAsync(actor, new CreateContextBookingInput(pending.CustomerId,
            pending.ServiceId, pending.Date, pending.Start), ct, pending.DurationMinutes);
        var message = $"Atendimento criado: {created.ServiceName} para {created.CustomerName} em " +
            $"{created.Date:dd/MM/yyyy} das {created.StartTime:HH:mm} às {created.EndTime:HH:mm}.";
        return new(new CreateBookingToolDto("criado", message, null, created.CustomerId, created.CustomerName,
            created.ServiceId, created.ServiceName, created.Date, created.StartTime.ToString("HH:mm"),
            created.EndTime.ToString("HH:mm"), null, created.Id), message);
    }

    private sealed record Resolution(CreateBookingOptionDto? Match, McpToolResult? Question);

    private async Task<Resolution> ResolveCustomerAsync(Guid actor, JsonElement arguments, CancellationToken ct)
    {
        var customers = db.ContextCustomers.AsNoTracking()
            .Where(x => x.PersonalOwnerId == actor && x.CompanyId == null && x.Active &&
                !db.CustomerIdentityMergeMembers.Any(m => m.CustomerId == x.Id &&
                    m.Role == CustomerIdentityMergeRole.Source));
        if (Identifier(arguments, "cliente_id") is Guid requested)
        {
            if (!await db.ContextCustomers.AnyAsync(x => x.Id == requested && x.PersonalOwnerId == actor, ct))
                throw new BusinessException(404, "CLIENTE_NAO_ENCONTRADO", "Cliente não encontrado.");
            var id = await CustomerIdentityResolver.ResolveAsync(db, requested, actor, null, ct);
            var found = await customers.Where(x => x.Id == id).Select(x => new CreateBookingOptionDto(x.Id, x.Name,
                db.ContextBookings.Where(b => b.IdentityCustomerId == x.Id && b.PersonalOwnerId == actor)
                    .Max(b => (DateOnly?)b.Date))).SingleOrDefaultAsync(ct)
                ?? throw new BusinessException(404, "CLIENTE_NAO_ENCONTRADO", "Cliente não encontrado.");
            return new(found, null);
        }
        if (Text(arguments, "cliente") is not { } name)
            return new(null, new(new CreateBookingToolDto("informar_cliente", "Para qual cliente?"), "Para qual cliente?"));
        var all = await customers.Select(x => new CreateBookingOptionDto(x.Id, x.Name,
            db.ContextBookings.Where(b => b.IdentityCustomerId == x.Id && b.PersonalOwnerId == actor)
                .Max(b => (DateOnly?)b.Date))).ToListAsync(ct);
        return Choose(all, name, "cliente", "CLIENTE_NAO_ENCONTRADO", "Nenhum cliente ativo com esse nome.");
    }

    private async Task<Resolution> ResolveServiceAsync(Guid actor, JsonElement arguments, CancellationToken ct)
    {
        var services = db.ContextServices.AsNoTracking()
            .Where(x => x.PersonalOwnerId == actor && x.CompanyId == null && x.Active);
        if (Identifier(arguments, "servico_id") is Guid id)
        {
            var found = await services.Where(x => x.Id == id)
                .Select(x => new CreateBookingOptionDto(x.Id, x.Name, null)).SingleOrDefaultAsync(ct)
                ?? throw new BusinessException(404, "SERVICO_NAO_ENCONTRADO", "Serviço não encontrado.");
            return new(found, null);
        }
        if (Text(arguments, "servico") is not { } name)
            return new(null, new(new CreateBookingToolDto("informar_servico", "Qual serviço?"), "Qual serviço?"));
        var all = await services.Select(x => new CreateBookingOptionDto(x.Id, x.Name, null)).ToListAsync(ct);
        return Choose(all, name, "servico", "SERVICO_NAO_ENCONTRADO", "Nenhum serviço ativo com esse nome.");
    }

    private static Resolution Choose(IReadOnlyList<CreateBookingOptionDto> all, string name, string kind,
        string missingCode, string missingMessage)
    {
        var wanted = Normalize(name);
        var exact = all.Where(x => Normalize(x.Nome) == wanted).ToList();
        var candidates = exact.Count > 0 ? exact : all.Where(x => Normalize(x.Nome).Contains(wanted, StringComparison.Ordinal)).ToList();
        if (candidates.Count == 0) throw new BusinessException(404, missingCode, missingMessage);
        if (candidates.Count == 1) return new(candidates[0], null);
        var options = candidates.OrderBy(x => x.Nome, StringComparer.CurrentCulture).ThenBy(x => x.Id).Take(10).ToList();
        var label = kind == "cliente" ? "clientes" : "serviços";
        var message = $"Há {candidates.Count} {label} com esse nome. Qual deles? " +
            string.Join("; ", options.Select(x => x.UltimoAtendimento is DateOnly last
                ? $"{x.Nome} (último atendimento em {last:dd/MM/yyyy})" : x.Nome)) + ".";
        return new(null, new(new CreateBookingToolDto($"escolher_{kind}", message, options), message));
    }

    private static McpToolResult Ask(string situation, string message, CreateBookingOptionDto customer,
        CreateBookingOptionDto service, DateOnly? date = null) =>
        new(new CreateBookingToolDto(situation, message, null, customer.Id, customer.Nome, service.Id, service.Nome, date),
            message);

    private static string Normalize(string value)
    {
        var decomposed = value.Trim().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
                builder.Append(char.ToLowerInvariant(character));
        return string.Join(' ', builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static string? Text(JsonElement arguments, string name) =>
        arguments.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String &&
        !string.IsNullOrWhiteSpace(value.GetString()) ? value.GetString()!.Trim() : null;

    private static Guid? Identifier(JsonElement arguments, string name)
    {
        if (Text(arguments, name) is not { } text) return null;
        return Guid.TryParse(text, out var id) ? id
            : throw new BusinessException(400, "DADOS_INVALIDOS", $"Informe \"{name}\" como identificador válido.");
    }
}

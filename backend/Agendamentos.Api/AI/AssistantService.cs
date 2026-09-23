using System.Globalization;
using System.Text;
using Agendamentos.Api.DTOs;
using Agendamentos.Api.Interfaces;
using Agendamentos.Api.Services;

namespace Agendamentos.Api.AI;

public sealed class AssistantService(IIntentInterpreter interpreter, ICatalogService catalog, IBookingService booking, AgendaClock clock)
{
    public async Task<AssistantResult> PrepareAsync(AssistantInput input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Pedido) || input.Pedido.Trim().Length is < 3 or > 800) throw BusinessException.Invalid();
        var now = clock.LocalNow;
        var intent = await interpreter.InterpretAsync(input.Pedido.Trim(), now, clock.ZoneId, ct);
        var notices = new List<string>();
        if (intent.Intent != "agendar") return new(new(null, null, null, null, null),
            ["Descreva um novo atendimento por vez, com serviço e data. Para outras ações, use a agenda."], [], [], [], [], clock.ZoneId);
        // Os nomes são resolvidos localmente; o modelo nunca recebe o catálogo nem escolhe IDs.
        var customersTask = catalog.ClientesAsync(true, ct);
        var servicesTask = catalog.ServicosAsync(true, ct);
        var providersTask = catalog.PrestadoresAsync(true, ct);
        await Task.WhenAll(customersTask, servicesTask, providersTask);
        var customers = Match((await customersTask).Select(x => new AssistantChoice(x.Id, x.Nome)), intent.Customer);
        var serviceCatalog = await servicesTask;
        var services = Match(serviceCatalog.Select(x => new AssistantChoice(x.Id, x.Nome)), intent.Service);
        var providers = Match((await providersTask).Select(x => new AssistantChoice(x.Id, x.Nome)), intent.Provider);
        var customer = Resolve(customers, "cliente", intent.Customer, notices);
        var service = Resolve(services, "serviço", intent.Service, notices);
        var selectedService = serviceCatalog.SingleOrDefault(x => x.Id == service);
        Guid? provider = null;
        if (selectedService?.RequerPrestador == true) provider = Resolve(providers, "profissional", intent.Provider, notices);
        else if (selectedService is not null && intent.Provider is not null)
            notices.Add("Este serviço não utiliza profissional vinculado. Revise o serviço escolhido no formulário.");
        DateOnly? date = intent.Date is null ? null : DateOnly.ParseExact(intent.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (date is null) notices.Add("Escolha a data do atendimento no formulário.");
        else if (date < DateOnly.FromDateTime(now)) { notices.Add("A data interpretada já passou. Escolha uma data futura."); date = null; }
        else if (date > DateOnly.FromDateTime(now).AddYears(1)) { notices.Add("Confirme a data: o assistente consulta até um ano à frente."); date = null; }
        IReadOnlyList<SlotDto> slots = [];
        if (service is not null && date is not null && (selectedService?.RequerPrestador != true || provider is not null))
        {
            var available = await booking.AvailableAsync(service.Value, date.Value, provider, null, ct);
            slots = available.Horarios.Where(x => InPeriod(x.HoraInicio, intent.Period) &&
                (intent.Time is null || x.HoraInicio == TimeOnly.ParseExact(intent.Time, "HH:mm", CultureInfo.InvariantCulture))).Take(3).ToArray();
            if (slots.Count == 0) notices.Add("Não há horário livre para esse pedido. Escolha outro horário ou data no formulário.");
        }
        notices.Add("Confira os dados no formulário. Nada foi agendado; o horário será revalidado ao confirmar.");
        return new(new(customer, service, provider, date, intent.Period), notices, customers, services, providers, slots, clock.ZoneId);
    }

    public static IReadOnlyList<AssistantChoice> Match(IEnumerable<AssistantChoice> choices, string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return [];
        var normalized = Normalize(name);
        var all = choices.ToArray();
        var exact = all.Where(x => Normalize(x.Nome) == normalized).ToArray();
        return exact.Length > 0 ? exact : all.Where(x => Normalize(x.Nome).Contains(normalized, StringComparison.Ordinal)).ToArray();
    }
    private static Guid? Resolve(IReadOnlyList<AssistantChoice> candidates, string field, string? supplied, List<string> notices)
    {
        if (candidates.Count == 1) return candidates[0].Id;
        notices.Add(supplied is null ? $"Escolha o {field} no formulário." : candidates.Count == 0
            ? $"Não encontrei um {field} ativo com esse nome. Escolha no formulário."
            : $"Encontrei mais de um {field} com esse nome. Escolha no formulário.");
        return null;
    }
    private static string Normalize(string value) => string.Concat(value.Trim().Normalize(NormalizationForm.FormD)
        .Where(x => CharUnicodeInfo.GetUnicodeCategory(x) != UnicodeCategory.NonSpacingMark)).ToUpperInvariant();
    private static bool InPeriod(TimeOnly time, string? period) => period switch
    {
        "manha" => time.Hour < 12,
        "tarde" => time.Hour is >= 12 and < 18,
        "noite" => time.Hour >= 18,
        _ => true
    };
}

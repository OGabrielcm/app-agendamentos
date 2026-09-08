using System.ComponentModel.DataAnnotations;
using Agendamentos.Api.DTOs;

namespace Agendamentos.Api.AI;

public sealed record AssistantInput([Required, StringLength(800, MinimumLength = 3)] string Pedido);
public sealed record BookingIntent(string Intent, string? Customer, string? Service, string? Provider, string? Date, string? Period, string? Time);
public sealed record AssistantChoice(Guid Id, string Nome);
public sealed record AssistantDraft(Guid? ClienteId, Guid? ServicoId, Guid? PrestadorId, DateOnly? Data, string? Periodo);
public sealed record AssistantResult(AssistantDraft Rascunho, IReadOnlyList<string> Avisos,
    IReadOnlyList<AssistantChoice> Clientes, IReadOnlyList<AssistantChoice> Servicos, IReadOnlyList<AssistantChoice> Prestadores,
    IReadOnlyList<SlotDto> Horarios, string FusoHorario);
public interface IIntentInterpreter
{
    Task<BookingIntent> InterpretAsync(string text, DateTime localNow, string zone, CancellationToken ct);
}

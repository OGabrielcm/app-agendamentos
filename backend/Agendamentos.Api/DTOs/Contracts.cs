using System.ComponentModel.DataAnnotations;
using Agendamentos.Api.Entities;

namespace Agendamentos.Api.DTOs;

public sealed record ApiError(string Codigo, string Mensagem);
public sealed record LoginInput([Required, EmailAddress, StringLength(256)] string Email, [Required, StringLength(1024)] string Senha);
public sealed record UserDto(Guid Id, string Nome, string Papel, Guid? PrestadorId, bool GerenciaContas = false);
public sealed record LoginDto(string AccessToken, string TokenType, DateTime ExpiresAt, UserDto Usuario);
public sealed record PrestadorInput([Required, StringLength(150)] string Nome, bool? Ativo);
public sealed record ClienteInput([Required, StringLength(150)] string Nome, [Required, StringLength(30)] string Telefone, bool? Ativo);
public sealed record ServicoInput([Required, StringLength(150)] string Nome, [Required, Range(1, 1439)] int? DuracaoMinutos, decimal? Preco, [Required] bool? RequerPrestador, bool? Ativo);
public sealed record DisponibilidadeInput([Required] TimeOnly? HorarioAbertura, [Required] TimeOnly? HorarioFechamento, [Required] bool? Ativo);
public sealed record PrestadorDto(Guid Id, string Nome, bool Ativo);
public sealed record ClienteDto(Guid Id, string Nome, string Telefone, bool Ativo);
public sealed record ServicoDto(Guid Id, string Nome, int DuracaoMinutos, decimal? Preco, bool RequerPrestador, bool Ativo);
public sealed record DisponibilidadeDto(Guid Id, Guid ServicoId, DiaSemana DiaSemana, TimeOnly HorarioAbertura, TimeOnly HorarioFechamento, bool Ativo);
public sealed record AgendamentoDto(Guid Id, Guid ClienteId, string ClienteNome, string ClienteTelefone, Guid ServicoId, string ServicoNome, Guid? PrestadorId, string? PrestadorNome, DateOnly Data, TimeOnly HoraInicio, TimeOnly HoraFim, StatusAgendamento Status);
public sealed record AgendaDto(DateOnly Data, string FusoHorario, IReadOnlyList<AgendamentoDto> Agendamentos);
public sealed record DisponibilidadeResult(DisponibilidadeDto Disponibilidade, IReadOnlyList<AgendamentoDto> AgendamentosCancelados);

public static class Dto
{
    public static PrestadorDto From(Prestador x) => new(x.Id, x.Nome, x.Ativo);
    public static ClienteDto From(Cliente x) => new(x.Id, x.Nome, x.Telefone, x.Ativo);
    public static ServicoDto From(Servico x) => new(x.Id, x.Nome, x.DuracaoMinutos, x.Preco, x.RequerPrestador, x.Ativo);
    public static DisponibilidadeDto From(ServicoDisponibilidade x) => new(x.Id, x.ServicoId, x.DiaSemana, x.HorarioAbertura, x.HorarioFechamento, x.Ativo);
}


public sealed record SlotDto(TimeOnly HoraInicio, TimeOnly HoraFim);
public sealed record HorariosDto(Guid ServicoId, DateOnly Data, Guid? PrestadorId, string FusoHorario, IReadOnlyList<SlotDto> Horarios);
public sealed record CriarAgendamentoInput([Required] Guid? ClienteId, [Required] Guid? ServicoId, Guid? PrestadorId, [Required] DateOnly? Data, [Required] TimeOnly? HoraInicio);
public sealed record ReagendarInput([Required] DateOnly? Data, [Required] TimeOnly? HoraInicio, Guid? PrestadorId);
public sealed record ReagendamentoDto(Guid AgendamentoOriginalId, AgendamentoDto NovoAgendamento);

public sealed record AgendaPeriodoDto(DateOnly Inicio, DateOnly Fim, string FusoHorario, IReadOnlyList<AgendamentoDto> Agendamentos);
public sealed record ClienteHistoricoDto(Guid ClienteId, string ClienteNome, bool Proximos, int Pagina, int Total, string FusoHorario, IReadOnlyList<AgendamentoDto> Agendamentos);

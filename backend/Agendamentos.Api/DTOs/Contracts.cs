using System.ComponentModel.DataAnnotations;

namespace Agendamentos.Api.DTOs;

public sealed record ApiError(string Codigo, string Mensagem);
public sealed record LoginInput([Required, EmailAddress, StringLength(256)] string Email, [Required, StringLength(1024)] string Senha);
public sealed record UserDto(Guid Id, string Nome, bool GerenciaContas = false);
public sealed record LoginDto(string AccessToken, string TokenType, DateTime ExpiresAt, UserDto Usuario);

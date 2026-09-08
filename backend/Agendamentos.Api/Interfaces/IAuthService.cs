using Agendamentos.Api.DTOs;

namespace Agendamentos.Api.Interfaces;

public interface IAuthService
{
    Task<LoginDto> LoginAsync(LoginInput input);
}

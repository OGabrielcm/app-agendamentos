using Agendamentos.Api.DTOs;
using Agendamentos.Api.Models;
using Agendamentos.Api.Interfaces;
using Microsoft.AspNetCore.Identity;

namespace Agendamentos.Api.Services;

public sealed class AuthService(UserManager<Usuario> users, TokenIssuer issuer) : IAuthService
{
    private static readonly Usuario Dummy = new() { Nome = "Login inválido" };
    private static readonly PasswordHasher<Usuario> Hasher = new();
    private static readonly string DummyHash = Hasher.HashPassword(Dummy, Guid.NewGuid().ToString());

    public async Task<LoginDto> LoginAsync(LoginInput input)
    {
        var user = await users.FindByEmailAsync(input.Email.Trim());
        if (user is null || !user.AccessEnabled || user.PendingInvitation || user.PendingSignup || await users.IsLockedOutAsync(user))
        {
            Hasher.VerifyHashedPassword(Dummy, DummyHash, input.Senha);
            throw InvalidCredentials();
        }
        if (!await users.CheckPasswordAsync(user, input.Senha))
        {
            await users.AccessFailedAsync(user);
            throw InvalidCredentials();
        }
        await users.ResetAccessFailedCountAsync(user);
        return issuer.Issue(user);
    }
    private static BusinessException InvalidCredentials() => new(401, "CREDENCIAIS_INVALIDAS", "Credenciais inválidas.");
}

using System.ComponentModel.DataAnnotations;
using Agendamentos.Api.DTOs;
using Agendamentos.Api.Models;
using Agendamentos.Api.Interfaces;
using Microsoft.AspNetCore.Identity;

namespace Agendamentos.Api.Services;

public sealed class AccountProvisioner(UserManager<Usuario> users)
{
    public async Task<(UserDto User, bool Created)> CreateAsync(string email, string name, Func<Task<string>> readPassword, CancellationToken ct)
    {
        email = InputText.Required(email, 256);
        name = InputText.Required(name, 150);
        if (!new EmailAddressAttribute().IsValid(email)) throw BusinessException.Invalid();
        var existing = await users.FindByEmailAsync(email);
        if (existing is not null)
        {
            if (existing.Nome != name)
                throw new BusinessException(409, "CONTA_EXISTENTE_DIVERGENTE", "Conta existente tem dados diferentes. Nenhuma alteração foi aplicada.");
            return (new(existing.Id, existing.Nome, existing.CanManageUsers), false);
        }
        var user = new Usuario { Id = Guid.NewGuid(), UserName = email, Email = email, Nome = name, LockoutEnabled = true };
        Ensure(await users.CreateAsync(user, await readPassword()));
        return (new(user.Id, user.Nome, user.CanManageUsers), true);
    }
    public async Task ResetPasswordAsync(string email, Func<Task<string>> readPassword)
    {
        var user = await users.FindByEmailAsync(InputText.Required(email, 256)) ?? throw BusinessException.NotFound();
        var token = await users.GeneratePasswordResetTokenAsync(user);
        Ensure(await users.ResetPasswordAsync(user, token, await readPassword()));
        Ensure(await users.SetLockoutEndDateAsync(user, null));
        Ensure(await users.ResetAccessFailedCountAsync(user));
    }
    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded) throw new BusinessException(400, "CONTA_INVALIDA", "Identity rejeitou a operação: " + string.Join(", ", result.Errors.Select(x => x.Code)));
    }
}

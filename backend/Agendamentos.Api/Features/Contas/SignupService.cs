using System.Data;
using Agendamentos.Api.Data;
using Agendamentos.Api.Models;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Agendamentos.Api.Accounts;

public sealed class SignupService(IServiceScopeFactory scopes, AccountMessageQueue messages,
    IOptions<SignupOptions> options, IOptions<AccountEmailOptions> emailOptions)
{
    public bool Enabled => options.Value.Enabled && emailOptions.Value.AccountMessages;

    public Task<bool> RequestAsync(SignupInput input, CancellationToken ct)
    {
        if (!Enabled) throw BusinessException.NotFound();
        var name = SignupRules.Name(input.Nome);
        var email = InputText.Required(input.Email, 256);
        SignupRules.RequireNotice(input.AceiteVersao, options.Value);
        var password = input.Senha ?? "";
        return RequestWithPasswordAsync(name, email, password, ct);
    }

    private async Task<bool> RequestWithPasswordAsync(string name, string email, string password, CancellationToken ct)
    {
        // A senha é validada e o hash calculado antes de qualquer consulta, em todos os casos: assim nem a
        // resposta nem o tempo dela revelam se o e-mail já tem conta. O hash também fica fora da transação.
        string passwordHash;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var validator = scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
            await SignupRules.RequireStrongPasswordAsync(validator, password);
            passwordHash = validator.PasswordHasher.HashPassword(new Usuario { Nome = "" }, password);
        }
        if (!AccountEmailSafety.Deliverable(email, emailOptions.Value)) return false;
        return await Execute(async (db, users) =>
        {
            var now = await SignupRules.DatabaseNowAsync(db, ct);
            var user = await users.FindByEmailAsync(email);
            if (user is null)
            {
                if (await db.Users.CountAsync(x => x.SignupCreatedAtUtc > now.AddHours(-1), ct) >= 50) return false;
                user = new Usuario
                {
                    Id = Guid.NewGuid(),
                    UserName = email,
                    Email = email,
                    Nome = name,
                    AccessEnabled = true,
                    PendingSignup = true,
                    LockoutEnabled = true,
                    SignupCreatedAtUtc = now,
                    SignupRequestedAtUtc = now
                };
                user.PasswordHash = passwordHash;
                Ensure(await users.CreateAsync(user));
                return await messages.EnqueueInTransactionAsync(db, user.Id, AccountMessageKind.ConfirmacaoCadastro, ct);
            }
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"AspNetUsers\" WHERE \"Id\" = {user.Id} FOR UPDATE", ct);
            if (!user.AccessEnabled || user.PendingInvitation) return false;
            if (user.PendingSignup)
            {
                user.SignupRequestedAtUtc = now;
                Ensure(await users.UpdateAsync(user));
                // Só troca a senha (e invalida os links já enviados) quando um e-mail novo vai sair com o link da
                // senha nova. Pedido barrado pelos limites de envio não derruba o link que a pessoa já tem.
                var willSend = await messages.EnqueueInTransactionAsync(db, user.Id, AccountMessageKind.ConfirmacaoCadastro, ct) ||
                    await db.Set<AccountMessageJob>().AnyAsync(x => x.UserId == user.Id &&
                        x.Kind == AccountMessageKind.ConfirmacaoCadastro && x.Status == AccountMessageStatus.Queued, ct);
                if (!willSend) return false;
                user.Nome = name;
                user.PasswordHash = passwordHash;
                Ensure(await users.UpdateSecurityStampAsync(user));
                return true;
            }
            return user.EmailConfirmed && await messages.EnqueueInTransactionAsync(db, user.Id, AccountMessageKind.AvisoCadastroExistente, ct);
        }, ct);
    }

    public Task<SignupLinkDetails> ConsultAsync(string token, CancellationToken ct)
    {
        if (!Enabled) throw BusinessException.NotFound();
        return Execute(async (db, users) =>
        {
            var hash = AccountSecrets.Hash(token) ?? throw InvalidLink();
            var link = await db.AccountLinks.Include(x => x.User).SingleOrDefaultAsync(x =>
                x.TokenHash == hash && x.Purpose == "cadastro" && x.CompanyInvitationId == null, ct);
            if (link is null) throw InvalidLink();
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"AspNetUsers\" WHERE \"Id\" = {link.UserId} FOR UPDATE", ct);
            var now = await SignupRules.DatabaseNowAsync(db, ct);
            if (link.UsedAt is not null || link.ExpiresAt <= now || link.SecurityStamp != link.User.SecurityStamp ||
                !SignupRules.Eligible(link.User, now)) throw InvalidLink();
            return new SignupLinkDetails(link.User.Nome, options.Value.PrivacyNoticeVersion,
                options.Value.PrivacyNoticeUrl, options.Value.TermsUrl, emailOptions.Value.AppName,
                link.User.PasswordHash is not null);
        }, ct);
    }

    private static BusinessException InvalidLink() => new(400, "LINK_INVALIDO", "Link inválido, usado ou expirado. Solicite outro ao responsável.");

    private static void Ensure(IdentityResult result)
    {
        if (result.Succeeded) return;
        if (result.Errors.Any(x => x.Code is "DuplicateEmail" or "DuplicateUserName" or "ConcurrencyFailure"))
            throw new DbUpdateConcurrencyException("Cadastro concorrente; a operação será reavaliada.");
        throw BusinessException.Invalid();
    }

    private async Task<T> Execute<T>(Func<AppDbContext, UserManager<Usuario>, Task<T>> action, CancellationToken ct)
    {
        for (var retry = 0; ; retry++)
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            try
            {
                var result = await action(db, users);
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return result;
            }
            catch (Exception error) when (AccountMessageConcurrency.IsConflict(error))
            {
                if (retry >= 7) throw new BusinessException(409, "CONCORRENCIA_REPETIR", "Outra alteração ocorreu. Tente novamente.");
                await transaction.DisposeAsync();
                await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(5, 25)), ct);
            }
        }
    }
}

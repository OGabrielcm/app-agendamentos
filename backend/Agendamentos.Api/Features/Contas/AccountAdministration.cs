using System.ComponentModel.DataAnnotations;
using System.Data;
using Agendamentos.Api.Data;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Models;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Microsoft.Extensions.Options;

namespace Agendamentos.Api.Accounts;

// Cada tentativa de uma alteração de conta usa contexto/Identity novos e uma única transação.
public sealed class AccountAdministration(IServiceScopeFactory scopes, TimeProvider clock,
    AccountMessageQueue messages, IOptions<AccountEmailOptions> emailOptions, IOptions<SignupOptions> signupOptions)
{
    public Task<bool> RequestRecoveryAsync(string email, CancellationToken ct) => Execute(async (db, users) =>
    {
        if (!emailOptions.Value.AccountMessages) return false;
        var user = await users.FindByEmailAsync(InputText.Required(email, 256));
        if (user is null || !await messages.EnqueueInTransactionAsync(db, user.Id, AccountMessageKind.RecuperacaoSenha, ct)) return false;
        Audit(db, null, "RecuperacaoSolicitada", user.Id);
        return true;
    }, ct);

    public Task<bool> RequestVerificationAsync(Guid actor, CancellationToken ct) => Execute(async (db, users) =>
        emailOptions.Value.AccountMessages && await messages.EnqueueInTransactionAsync(db, actor, AccountMessageKind.VerificacaoEmail, ct), ct);

    public Task<bool> VerifyEmailAsync(string token, CancellationToken ct) => Execute(async (db, users) =>
    {
        var hash = AccountSecrets.Hash(token) ?? throw InvalidLink();
        var now = clock.GetUtcNow().UtcDateTime;
        var link = await db.AccountLinks.Include(x => x.User).SingleOrDefaultAsync(x =>
            x.TokenHash == hash && x.Purpose == "verificacao" && x.CompanyInvitationId == null, ct);
        if (link is null || link.UsedAt.HasValue || link.ExpiresAt <= now || !link.User.AccessEnabled ||
            link.User.PendingInvitation || link.User.PendingSignup || link.SecurityStamp != link.User.SecurityStamp) throw InvalidLink();
        link.User.EmailConfirmed = true;
        Ensure(await users.UpdateAsync(link.User));
        link.UsedAt = now;
        Audit(db, link.UserId, "EmailVerificado", link.UserId);
        return true;
    }, ct);

    public Task<AccountPage> ListAsync(Guid actor, int page, CancellationToken ct) => Execute(async (db, users) =>
    {
        await Manager(db, actor, ct);
        if (page is < 1 or > 10000) throw BusinessException.Invalid();
        var query = db.Users.AsNoTracking().OrderBy(x => x.Nome).ThenBy(x => x.Id);
        var total = await query.CountAsync(ct);
        var records = await query.Skip((page - 1) * 25).Take(25).Select(x =>
            new AccountDto(x.Id, x.Nome, x.Email!, x.AccessEnabled, x.CanManageUsers, x.PendingInvitation, x.PendingSignup)).ToListAsync(ct);
        return new AccountPage(records, total, page);
    }, ct);

    public Task<AccountLinkDto> InviteAsync(Guid actor, InviteAccountInput input, CancellationToken ct) => Execute(async (db, users) =>
    {
        await Manager(db, actor, ct);
        var email = InputText.Required(input.Email, 256);
        var name = InputText.Required(input.Nome, 150);
        if (!new EmailAddressAttribute().IsValid(email)) throw BusinessException.Invalid();
        if (await users.FindByEmailAsync(email) is not null)
            throw new BusinessException(409, "CONTA_EXISTENTE", "Já existe uma conta com esse e-mail. Gere um novo link na conta existente.");
        var user = new Usuario
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            Nome = name,
            CanManageUsers = input.GerenciaContas,
            AccessEnabled = true,
            PendingInvitation = true,
            LockoutEnabled = true
        };
        Ensure(await users.CreateAsync(user, "I!a9" + AccountSecrets.Create()));
        Audit(db, actor, "ContaConvidada", user.Id);
        return NewLink(db, user);
    }, ct);

    public Task<AccountDto> UpdateAsync(Guid actor, Guid id, UpdateAccountInput input, CancellationToken ct) => Execute(async (db, users) =>
    {
        await Manager(db, actor, ct);
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw BusinessException.NotFound();
        if (input.Habilitada is null || input.GerenciaContas is null) throw BusinessException.Invalid();
        if (await Agendamentos.Api.Privacy.AccountErasureService.ErasedAsync(db, id, ct)) throw Agendamentos.Api.Privacy.AccountErasureService.Erased();
        if (user.PendingSignup && input.GerenciaContas.Value) throw SignupRules.PendingAccount();
        if (user.CanManageUsers && user.AccessEnabled && !user.PendingInvitation && (!input.Habilitada.Value || !input.GerenciaContas.Value) &&
            await db.Users.CountAsync(x => x.CanManageUsers && x.AccessEnabled && !x.PendingInvitation, ct) <= 1)
            throw new BusinessException(409, "ULTIMO_GESTOR", "Mantenha pelo menos um gestor habilitado com acesso confirmado.");
        if (user.AccessEnabled == input.Habilitada && user.CanManageUsers == input.GerenciaContas) return Dto(user);
        user.AccessEnabled = input.Habilitada.Value;
        user.CanManageUsers = input.GerenciaContas.Value;
        Ensure(await users.UpdateSecurityStampAsync(user));
        Audit(db, actor, input.Habilitada.Value ? "ContaAtualizada" : "ContaBloqueada", user.Id);
        return Dto(user);
    }, ct);

    public Task<AccountLinkDto> LinkAsync(Guid actor, Guid id, CancellationToken ct) => Execute(async (db, users) =>
    {
        await Manager(db, actor, ct);
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw BusinessException.NotFound();
        if (user.PendingSignup) throw SignupRules.PendingAccount();
        if (await Agendamentos.Api.Privacy.AccountErasureService.ErasedAsync(db, id, ct)) throw Agendamentos.Api.Privacy.AccountErasureService.Erased();
        if (!user.AccessEnabled) throw new BusinessException(409, "CONTA_BLOQUEADA", "Desbloqueie a conta antes de gerar um link de acesso.");
        // Reemitir expira links anteriores; sessões só são revogadas quando a senha muda.
        var now = clock.GetUtcNow().UtcDateTime;
        var previousLinks = await db.AccountLinks.Where(x => x.UserId == user.Id && x.UsedAt == null && x.ExpiresAt > now).ToListAsync(ct);
        foreach (var previous in previousLinks) previous.ExpiresAt = now;
        Audit(db, actor, "LinkAcessoGerado", user.Id);
        return NewLink(db, user);
    }, ct);

    public Task<bool> AcceptAsync(AcceptAccountLinkInput input, CancellationToken ct) => Execute(async (db, users) =>
    {
        var hash = AccountSecrets.Hash(input.Token) ?? throw InvalidLink();
        var now = clock.GetUtcNow().UtcDateTime;
        var link = await db.AccountLinks.Include(x => x.User).SingleOrDefaultAsync(x => x.TokenHash == hash, ct);
        if (link?.Purpose == "cadastro")
        {
            if (!signupOptions.Value.Enabled || !emailOptions.Value.AccountMessages) throw InvalidLink();
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"AspNetUsers\" WHERE \"Id\" = {link.UserId} FOR UPDATE", ct);
            now = await SignupRules.DatabaseNowAsync(db, ct);
        }
        if (link is null || link.UsedAt.HasValue || link.ExpiresAt <= now || !link.User.AccessEnabled ||
            link.SecurityStamp != link.User.SecurityStamp || !await ValidPurpose(db, link, now, ct))
            throw InvalidLink();
        var user = link.User;
        // Cadastro com senha escolhida no formulário: o link confirma o e-mail e só vale com a mesma senha.
        // Assim quem cadastra o e-mail de outra pessoa não consegue fazê-la ativar uma conta com senha alheia.
        var signupPasswordSet = link.Purpose == "cadastro" && user.PasswordHash is not null;
        if (signupPasswordSet && (string.IsNullOrEmpty(input.Senha) ||
                users.PasswordHasher.VerifyHashedPassword(user, user.PasswordHash!, input.Senha) == PasswordVerificationResult.Failed))
            throw new BusinessException(400, "SENHA_NAO_CONFERE", "A senha não confere com a que você criou no cadastro.");
        if (link.Purpose == "cadastro")
        {
            SignupRules.RequireNotice(input.AceiteVersao, signupOptions.Value);
            user.Nome = SignupRules.Name(input.Nome);
            user.PrivacyNoticeVersion = signupOptions.Value.PrivacyNoticeVersion;
            user.PrivacyAcceptedAtUtc = now;
            user.PendingSignup = false;
            user.SignupRequestedAtUtc = null;
            user.EmailConfirmed = true;
        }
        if (!signupPasswordSet)
            Ensure(await users.ResetPasswordAsync(user, await users.GeneratePasswordResetTokenAsync(user), input.Senha));
        user.PendingInvitation = false;
        user.AccessFailedCount = 0;
        user.LockoutEnd = null;
        Ensure(await users.UpdateAsync(user));
        link.UsedAt = now;
        Audit(db, user.Id, link.Purpose == "cadastro" ? "CadastroConcluido" : "AcessoDefinido", user.Id);
        if (link.Purpose == "recuperacao")
            await messages.EnqueueInTransactionAsync(db, user.Id, AccountMessageKind.SenhaAlterada, ct);
        return true;
    }, ct);

    public Task<bool> ChangePasswordAsync(Guid actor, ChangePasswordInput input, CancellationToken ct) => Execute(async (db, users) =>
    {
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == actor && x.AccessEnabled && !x.PendingInvitation && !x.PendingSignup, ct) ?? throw BusinessException.Forbidden();
        Ensure(await users.ChangePasswordAsync(user, input.SenhaAtual, input.NovaSenha));
        Audit(db, actor, "SenhaAlterada", actor);
        await messages.EnqueueInTransactionAsync(db, actor, AccountMessageKind.SenhaAlterada, ct);
        return true;
    }, ct);

    public Task<bool> GrantManagerAsync(string email, CancellationToken ct) => Execute(async (db, users) =>
    {
        var user = await users.FindByEmailAsync(InputText.Required(email, 256)) ?? throw BusinessException.NotFound();
        if (!user.AccessEnabled || user.PendingInvitation || user.PendingSignup) throw BusinessException.Invalid();
        if (user.CanManageUsers) return true;
        user.CanManageUsers = true;
        Ensure(await users.UpdateSecurityStampAsync(user));
        Audit(db, null, "GestorProvisionadoCLI", user.Id);
        return true;
    }, ct);

    private AccountLinkDto NewLink(AppDbContext db, Usuario user)
    {
        var token = AccountSecrets.Create();
        var purpose = user.PendingInvitation ? "convite" : "recuperacao";
        var expires = clock.GetUtcNow().UtcDateTime.AddMinutes(user.PendingInvitation ? 1440 : 30);
        db.AccountLinks.Add(new() { UserId = user.Id, TokenHash = AccountSecrets.Hash(token)!, SecurityStamp = user.SecurityStamp!, Purpose = purpose, ExpiresAt = expires });
        return new(token, expires, purpose);
    }
    private void Audit(AppDbContext db, Guid? actor, string action, Guid? resource) =>
        db.AuditEvents.Add(new() { ActorId = actor, Action = action, ResourceId = resource, OccurredAt = clock.GetUtcNow().UtcDateTime });
    private static async Task Manager(AppDbContext db, Guid actor, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(x => x.Id == actor && x.CanManageUsers && x.AccessEnabled && !x.PendingInvitation, ct)) throw BusinessException.Forbidden();
    }
    private static AccountDto Dto(Usuario x) => new(x.Id, x.Nome, x.Email!, x.AccessEnabled, x.CanManageUsers, x.PendingInvitation, x.PendingSignup);
    private static BusinessException InvalidLink() => new(400, "LINK_INVALIDO", "Link inválido, usado ou expirado. Solicite outro ao responsável.");
    private static Task<bool> ValidPurpose(AppDbContext db, AccountLink link, DateTime now, CancellationToken ct) =>
        link.Purpose switch
        {
            "convite" => Task.FromResult(!link.User.PendingSignup && link.User.PendingInvitation && link.CompanyInvitationId is null),
            "recuperacao" => Task.FromResult(!link.User.PendingSignup && !link.User.PendingInvitation && link.CompanyInvitationId is null),
            "cadastro" => Task.FromResult(link.CompanyInvitationId is null && SignupRules.Eligible(link.User, now)),
            "empresa" when link.User.PendingInvitation && link.CompanyInvitationId is { } invitationId =>
                db.CompanyInvitations.AnyAsync(x => x.Id == invitationId && x.InviteeId == link.UserId &&
                    x.Status == InvitationStatus.Pending && x.ExpiresAtUtc > now, ct),
            _ => Task.FromResult(false)
        };
    private static void Ensure(IdentityResult result)
    {
        if (result.Errors.Any(x => x.Code == "ConcurrencyFailure"))
            throw new BusinessException(409, "CONCORRENCIA_REPETIR", "A conta mudou durante a operação. Atualize e tente novamente.");
        if (result.Errors.Any(x => x.Code is "DuplicateEmail" or "DuplicateUserName"))
            throw new BusinessException(409, "CONTA_EXISTENTE", "Já existe uma conta com esse e-mail.");
        if (!result.Succeeded) throw new BusinessException(400, "CONTA_INVALIDA", "Confira os dados e a senha: use ao menos 12 caracteres, maiúscula, minúscula, número e símbolo.");
    }
    private async Task<T> Execute<T>(Func<AppDbContext, UserManager<Usuario>, Task<T>> action, CancellationToken ct)
    {
        for (var attempt = 0; attempt < 3; attempt++)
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
            catch (Exception e) when (Retryable(e))
            {
                // Um COMMIT rejeitado pode já ter encerrado a transação no provider.
                // Dispose desfaz somente o que ainda estiver aberto antes da próxima tentativa.
                await transaction.DisposeAsync();
                if (attempt == 2) throw new BusinessException(409, "CONCORRENCIA_REPETIR", "Outra alteração ocorreu ao mesmo tempo. Confira o estado atualizado e tente novamente.");
            }
            catch (Exception e) when (Postgres(e)?.SqlState == PostgresErrorCodes.UniqueViolation)
            { throw new BusinessException(409, "CONTA_EXISTENTE", "Já existe uma conta com esse e-mail."); }
            catch (Exception e) when (Postgres(e)?.SqlState == PostgresErrorCodes.ForeignKeyViolation)
            { throw new BusinessException(409, "VINCULO_ALTERADO", "O cadastro vinculado mudou. Atualize os dados e tente novamente."); }
        }
        throw new InvalidOperationException();
    }
    private static bool Retryable(Exception e) => Postgres(e)?.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected;
    private static PostgresException? Postgres(Exception e)
    {
        for (Exception? current = e; current is not null; current = current.InnerException)
            if (current is PostgresException pg) return pg;
        return null;
    }
}

using System.ComponentModel.DataAnnotations;
using System.Data;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Models;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agendamentos.Api.Companies;

public sealed record InviteNewCompanyAccountInput([Required] string Nome, [Required, EmailAddress] string Email,
    [Required] PapelVinculo? Role, [Required] IReadOnlyList<ProposedPeriodInput> Periods);
public sealed record CompanyOnboardingLinkDto(CompanyInvitationDto Invitation, string Token, DateTime ExpiresAtUtc);
public sealed record OnboardingPeriodDto(int DayOfWeek, TimeOnly StartsAt, TimeOnly EndsAt, string SpaceName);
public sealed record CompanyOnboardingPreviewDto(string CompanyName, string InviteeName, string Email,
    string Role, string TimeZoneId, DateTime ExpiresAtUtc, IReadOnlyList<OnboardingPeriodDto> Periods);
public sealed record PreviewCompanyOnboardingInput([Required, StringLength(64, MinimumLength = 64)] string Token);

public sealed class CompanyOnboardingService(AppDbContext db, UserManager<Usuario> users,
    CompanyInvitationService invitations, AgendaClock agendaClock, TimeProvider clock)
{
    public async Task<CompanyOnboardingLinkDto> InviteAsync(Guid actor, Guid companyId,
        InviteNewCompanyAccountInput input, CancellationToken ct)
    {
        var name = InputText.Required(input.Nome, 150);
        var email = InputText.Required(input.Email, 256);
        if (!new EmailAddressAttribute().IsValid(email) || input.Role is not { } role)
            throw BusinessException.Invalid();
        CompanyInvitationService.ValidatePeriods(role, input.Periods);

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            await Owner(actor, companyId, ct);
            var user = await users.FindByEmailAsync(email);
            if (user is null)
            {
                user = new Usuario
                {
                    Id = Guid.NewGuid(),
                    UserName = email,
                    Email = email,
                    Nome = name,
                    AccessEnabled = true,
                    PendingInvitation = true,
                    CanManageUsers = false,
                    LockoutEnabled = true
                };
                Ensure(await users.CreateAsync(user, "I!a9" + AccountSecrets.Create()));
                Audit(actor, companyId, "ContaEmpresa.Convidada", user.Id);
            }
            else if (!user.PendingInvitation || !user.AccessEnabled ||
                !await db.AccountLinks.AnyAsync(x => x.UserId == user.Id && x.Purpose == "empresa" &&
                    x.CompanyInvitationId != null &&
                    db.CompanyInvitations.Any(i => i.Id == x.CompanyInvitationId && i.CompanyId == companyId), ct))
            {
                throw new BusinessException(409, "CONTA_INDISPONIVEL",
                    "Esta pessoa já possui um acesso. Use o convite para conta existente ou procure o responsável.");
            }

            var invitation = await invitations.CreateForPendingAccountInTransactionAsync(actor,
                companyId, user, role, input.Periods, ct);
            var link = NewLink(user, invitation.Id, invitation.ExpiresAtUtc);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new(invitation, link, invitation.ExpiresAtUtc);
        }
        catch (Exception error) when (Postgres(error)?.SqlState is PostgresErrorCodes.SerializationFailure or
            PostgresErrorCodes.DeadlockDetected)
        {
            throw new BusinessException(409, "CONCORRENCIA_REPETIR",
                "Outra alteração ocorreu ao mesmo tempo. Confira o estado atualizado e tente novamente.");
        }
        catch (Exception error) when (Postgres(error)?.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new BusinessException(409, "CONTA_INDISPONIVEL", "Esta pessoa já possui um acesso.");
        }
    }

    public async Task<CompanyOnboardingLinkDto> RenewAsync(Guid actor, Guid companyId,
        Guid invitationId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            await Owner(actor, companyId, ct);
            var invitation = await db.CompanyInvitations.Include(x => x.Company)
                .Include(x => x.Invitee).Include(x => x.Periods).ThenInclude(x => x.Space)
                .SingleOrDefaultAsync(x => x.Id == invitationId && x.CompanyId == companyId, ct)
                ?? throw BusinessException.NotFound();
            if (invitation.Status != InvitationStatus.Pending ||
                !invitation.Invitee.PendingInvitation || !invitation.Invitee.AccessEnabled ||
                !await db.AccountLinks.AnyAsync(x => x.CompanyInvitationId == invitationId &&
                    x.UserId == invitation.InviteeId && x.Purpose == "empresa", ct))
                throw new BusinessException(409, "CONVITE_ENCERRADO", "Este convite não permite novo link.");
            var now = clock.GetUtcNow().UtcDateTime;
            await invitations.RevalidateRenewalAsync(invitation, now, ct);
            var oldLinks = await db.AccountLinks.Where(x => x.UserId == invitation.InviteeId &&
                x.Purpose == "empresa" && x.UsedAt == null && x.ExpiresAt > now).ToListAsync(ct);
            foreach (var old in oldLinks) old.ExpiresAt = now;
            invitation.ExpiresAtUtc = now.AddDays(7);
            var token = NewLink(invitation.Invitee, invitationId, invitation.ExpiresAtUtc);
            Audit(actor, companyId, "ConviteEmpresa.LinkRenovado", invitationId);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new(invitations.Map(invitation), token, invitation.ExpiresAtUtc);
        }
        catch (Exception error) when (Postgres(error)?.SqlState is PostgresErrorCodes.SerializationFailure or
            PostgresErrorCodes.DeadlockDetected)
        {
            throw new BusinessException(409, "CONCORRENCIA_REPETIR",
                "Outra alteração ocorreu ao mesmo tempo. Confira o estado atualizado e tente novamente.");
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new BusinessException(409, "CONCORRENCIA_REPETIR",
                "O convite mudou ao mesmo tempo. Atualize e tente novamente.");
        }
    }

    public async Task<CompanyOnboardingPreviewDto> PreviewAsync(PreviewCompanyOnboardingInput input,
        CancellationToken ct)
    {
        var hash = AccountSecrets.Hash(input.Token) ?? throw InvalidLink();
        var now = clock.GetUtcNow().UtcDateTime;
        var link = await db.AccountLinks.AsNoTracking().Include(x => x.User)
            .SingleOrDefaultAsync(x => x.TokenHash == hash && x.Purpose == "empresa", ct);
        if (link is null || link.CompanyInvitationId is null || link.UsedAt is not null ||
            link.ExpiresAt <= now || !link.User.PendingInvitation || !link.User.AccessEnabled ||
            link.SecurityStamp != link.User.SecurityStamp)
            throw InvalidLink();
        var invitation = await db.CompanyInvitations.AsNoTracking().Include(x => x.Company)
            .Include(x => x.Periods).ThenInclude(x => x.Space)
            .SingleOrDefaultAsync(x => x.Id == link.CompanyInvitationId && x.InviteeId == link.UserId, ct);
        if (invitation is null || invitation.Status != InvitationStatus.Pending ||
            invitation.ExpiresAtUtc <= now)
            throw InvalidLink();
        return new(invitation.Company.Nome, link.User.Nome, link.User.Email!, invitation.Role.ToString(),
            agendaClock.ZoneId,
            invitation.ExpiresAtUtc, invitation.Periods.OrderBy(x => x.DayOfWeek).ThenBy(x => x.StartsAt)
                .Select(x => new OnboardingPeriodDto(x.DayOfWeek, x.StartsAt, x.EndsAt, x.Space.Nome)).ToArray());
    }

    private string NewLink(Usuario user, Guid invitationId, DateTime expiresAt)
    {
        var token = AccountSecrets.Create();
        db.AccountLinks.Add(new AccountLink
        {
            UserId = user.Id,
            CompanyInvitationId = invitationId,
            TokenHash = AccountSecrets.Hash(token)!,
            SecurityStamp = user.SecurityStamp!,
            Purpose = "empresa",
            ExpiresAt = expiresAt
        });
        return token;
    }

    private async Task<Empresa> Owner(Guid actor, Guid companyId, CancellationToken ct) =>
        await db.Empresas.SingleOrDefaultAsync(x => x.Id == companyId && x.ProprietarioId == actor, ct)
            ?? throw BusinessException.NotFound();

    private void Audit(Guid actor, Guid companyId, string action, Guid resourceId) => db.AuditEvents.Add(new()
    {
        ActorId = actor,
        EmpresaId = companyId,
        Action = action,
        ResourceId = resourceId,
        OccurredAt = clock.GetUtcNow().UtcDateTime
    });

    private static void Ensure(IdentityResult result)
    {
        if (result.Errors.Any(x => x.Code is "DuplicateEmail" or "DuplicateUserName"))
            throw new BusinessException(409, "CONTA_INDISPONIVEL", "Esta pessoa já possui um acesso.");
        if (!result.Succeeded) throw BusinessException.Invalid();
    }

    private static BusinessException InvalidLink() =>
        new(400, "LINK_INVALIDO", "Link inválido, usado ou expirado. Solicite outro ao responsável.");

    private static PostgresException? Postgres(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
            if (current is PostgresException postgres) return postgres;
        return null;
    }
}

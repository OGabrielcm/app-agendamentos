using System.Data;
using Agendamentos.Api.Data;
using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Agendamentos.Api.Accounts;

public sealed class AccountMessageQueue(IDbContextFactory<AppDbContext> contexts,
    IOptions<AccountEmailOptions> options, TimeProvider clock)
{
    public async Task<bool> EnqueueAsync(Guid userId, AccountMessageKind kind, CancellationToken ct)
    {
        if (!options.Value.AccountMessages) return false;
        for (var retry = 0; ; retry++)
        {
            await using var db = await contexts.CreateDbContextAsync(ct);
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            try
            {
                var result = await EnqueueInTransactionAsync(db, userId, kind, ct);
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return result;
            }
            catch (Exception error) when (retry < 2 && AccountMessageConcurrency.IsConflict(error)) { }
        }
    }

    public const int DailyPerRecipient = 8;

    public async Task<bool> EnqueueInTransactionAsync(AppDbContext db, Guid userId,
        AccountMessageKind kind, CancellationToken ct)
    {
        if (!options.Value.AccountMessages) return false;
        if (db.Database.CurrentTransaction?.GetDbTransaction().IsolationLevel != IsolationLevel.Serializable)
            throw new InvalidOperationException("A mensagem de conta exige a transação da operação.");
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"AspNetUsers\" WHERE \"Id\" = {userId} FOR UPDATE", ct);
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == userId, ct);
        var now = kind == AccountMessageKind.ConfirmacaoCadastro ? await SignupRules.DatabaseNowAsync(db, ct) : clock.GetUtcNow().UtcDateTime;
        if (!Eligible(user, kind, options.Value, now)) return false;
        var jobs = db.Set<AccountMessageJob>().Where(x => x.UserId == userId && x.Kind == kind);
        if (await jobs.AnyAsync(x => x.Status == AccountMessageStatus.Queued || x.Status == AccountMessageStatus.Sending, ct)) return false;
        if (kind != AccountMessageKind.SenhaAlterada &&
            (await jobs.CountAsync(x => x.CreatedAtUtc > now.AddHours(-1), ct) >= 3 ||
             await jobs.AnyAsync(x => x.CreatedAtUtc > now.AddSeconds(-60), ct))) return false;
        // Tetos que valem para todos os tipos juntos: por pessoa em 24 h e para o app inteiro por hora.
        if (await db.Set<AccountMessageJob>().CountAsync(x => x.UserId == userId && x.CreatedAtUtc > now.AddHours(-24), ct) >= DailyPerRecipient ||
            await db.Set<AccountMessageJob>().CountAsync(x => x.CreatedAtUtc > now.AddHours(-1), ct) >= options.Value.GlobalHourlyLimit)
            return false;
        db.Set<AccountMessageJob>().Add(new()
        {
            UserId = userId,
            Kind = kind,
            CreatedAtUtc = now,
            NextAttemptAtUtc = now
        });
        return true;
    }

    public static bool Eligible(Usuario? user, AccountMessageKind kind, AccountEmailOptions options, DateTime now) =>
        user is { AccessEnabled: true, PendingInvitation: false } && AccountEmailSafety.Deliverable(user.Email, options) &&
        kind switch
        {
            AccountMessageKind.VerificacaoEmail or AccountMessageKind.SenhaAlterada => !user.PendingSignup,
            AccountMessageKind.RecuperacaoSenha or AccountMessageKind.AvisoCadastroExistente => !user.PendingSignup && user.EmailConfirmed,
            AccountMessageKind.ConfirmacaoCadastro => SignupRules.Eligible(user, now),
            _ => false
        };
}

internal static class AccountMessageConcurrency
{
    public static bool IsConflict(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
            if (current is DbUpdateConcurrencyException || current is PostgresException postgres &&
                postgres.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected or
                    PostgresErrorCodes.UniqueViolation) return true;
        return false;
    }
}

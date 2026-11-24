using System.Data;
using Agendamentos.Api.Configuration;
using Agendamentos.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Agendamentos.Api.Accounts;

public sealed class AccountMessageDispatcher(IDbContextFactory<AppDbContext> contexts,
    IEmailTransport transport, IOptions<AccountEmailOptions> options, TimeProvider clock,
    ILogger<AccountMessageDispatcher>? logger = null)
{
    private sealed record Reservation(Guid JobId, Guid AttemptId, EmailMessage Message);

    public async Task<int> ProcessDueAsync(int limit, CancellationToken ct)
    {
        if (!options.Value.AccountMessages) return 0;
        if (limit is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(limit));
        var processed = 0;
        for (var i = 0; i < limit; i++)
        {
            try
            {
                var (found, reservation) = await ReserveAsync(ct);
                if (!found) break;
                processed++;
                if (reservation is null) continue;
                EmailTransportResult result;
                try
                {
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    timeout.CancelAfter(TimeSpan.FromSeconds(30));
                    result = await transport.SendAsync(reservation.Message, reservation.AttemptId.ToString("N"), timeout.Token);
                }
                catch (Exception) when (!ct.IsCancellationRequested)
                {
                    result = new(AccountMessageOutcome.Ambigua);
                }
                await FinishAsync(reservation, result, ct);
            }
            catch (Exception error) when (AccountMessageConcurrency.IsConflict(error)) { break; }
        }
        return processed;
    }

    private async Task<(bool Found, Reservation? Reservation)> ReserveAsync(CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var ids = await db.Database.SqlQuery<Guid>($"""
            SELECT "Id" AS "Value" FROM "AccountMessageJobs"
            WHERE ("Status" = 'Queued' AND "NextAttemptAtUtc" <= {now})
               OR ("Status" = 'Sending' AND "LeaseUntilUtc" <= {now})
            ORDER BY "NextAttemptAtUtc", "Id" FOR UPDATE SKIP LOCKED LIMIT 1
            """).ToArrayAsync(ct);
        if (ids.Length == 0) return (false, null);
        var job = await db.Set<AccountMessageJob>().SingleAsync(x => x.Id == ids[0], ct);
        if (job.Kind == AccountMessageKind.ConfirmacaoCadastro) now = await SignupRules.DatabaseNowAsync(db, ct);
        if (job.CurrentAttemptId is Guid previousId)
        {
            var previous = await db.Set<AccountMessageAttempt>().SingleAsync(x => x.Id == previousId, ct);
            previous.Outcome = AccountMessageOutcome.Substituida;
            previous.FinishedAtUtc = now;
            await ExpireLinkAsync(db, previous.AccountLinkId, now, ct);
        }
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == job.UserId, ct);
        if (!AccountMessageQueue.Eligible(user, job.Kind, options.Value, now) || job.AttemptCount >= 3)
        {
            job.Status = AccountMessageQueue.Eligible(user, job.Kind, options.Value, now) ? AccountMessageStatus.Failed : AccountMessageStatus.Cancelled;
            job.FailureCode = job.Status == AccountMessageStatus.Failed ? "ORCAMENTO_ESGOTADO" : null;
            ClearLease(job);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return (true, null);
        }

        var attempt = new AccountMessageAttempt
        {
            JobId = job.Id,
            Kind = job.Kind,
            Generation = job.AttemptCount + 1,
            ReservedAtUtc = now
        };
        string? secret = null;
        if (job.Kind is not (AccountMessageKind.SenhaAlterada or AccountMessageKind.AvisoCadastroExistente))
        {
            var purpose = job.Kind switch
            {
                AccountMessageKind.VerificacaoEmail => "verificacao",
                AccountMessageKind.ConfirmacaoCadastro => "cadastro",
                _ => "recuperacao"
            };
            await db.AccountLinks.Where(x => x.UserId == job.UserId && x.Purpose == purpose &&
                x.UsedAt == null && x.ExpiresAt > now).ExecuteUpdateAsync(x => x.SetProperty(l => l.ExpiresAt, now), ct);
            secret = AccountSecrets.Create();
            var link = new AccountLink
            {
                UserId = job.UserId,
                TokenHash = AccountSecrets.Hash(secret)!,
                SecurityStamp = user!.SecurityStamp!,
                Purpose = purpose,
                ExpiresAt = job.Kind switch
                {
                    AccountMessageKind.VerificacaoEmail => now.AddHours(24),
                    AccountMessageKind.ConfirmacaoCadastro => new[] { now.AddHours(24), user.SignupRequestedAtUtc!.Value.AddDays(7) }.Min(),
                    _ => now.AddMinutes(30)
                }
            };
            db.AccountLinks.Add(link);
            attempt.AccountLinkId = link.Id;
            await db.SaveChangesAsync(ct);
        }
        db.Set<AccountMessageAttempt>().Add(attempt);
        await db.SaveChangesAsync(ct);
        job.AttemptCount++;
        job.Status = AccountMessageStatus.Sending;
        job.CurrentAttemptId = attempt.Id;
        job.LeaseUntilUtc = now.AddMinutes(2);
        job.FailureCode = null;
        await db.SaveChangesAsync(ct);
        var message = BuildMessage(user!.Email!, job.Kind, secret);
        await transaction.CommitAsync(ct);
        return (true, new(job.Id, attempt.Id, message));
    }

    private EmailMessage BuildMessage(string recipient, AccountMessageKind kind, string? secret)
    {
        var config = options.Value;
        var app = config.AppName;
        var route = kind switch
        {
            AccountMessageKind.VerificacaoEmail => "/#/verificar-email?token=",
            AccountMessageKind.ConfirmacaoCadastro => "/#/ativar?source=signup&token=",
            _ => "/#/ativar?token="
        };
        var link = secret is null ? null : $"{config.FrontendOrigin}{route}{Uri.EscapeDataString(secret)}";
        var signature = $"\n\n— Equipe {app}\nEste é um e-mail automático e não recebe respostas. Para falar com a gente, use o contato em {config.FrontendOrigin}.";
        // O texto nunca repete dados digitados no formulário (como o nome), para não servir de recado a terceiros.
        var (title, body) = kind switch
        {
            AccountMessageKind.ConfirmacaoCadastro => ("Confirme seu e-mail",
                $"Olá!\n\nRecebemos um pedido para criar uma conta no {app} com este e-mail.\n\n" +
                $"Para confirmar, abra o link abaixo e digite a senha que você escolheu no cadastro:\n{link}\n\n" +
                "O link vale 24 horas.\n\n" +
                "Não foi você? Pode ignorar esta mensagem. Sem a confirmação, nenhuma conta é criada."),
            AccountMessageKind.VerificacaoEmail => ("Confirme seu e-mail",
                $"Olá!\n\nPara confirmar este e-mail na sua conta do {app}, abra o link abaixo:\n{link}\n\n" +
                "Não foi você? Pode ignorar esta mensagem."),
            AccountMessageKind.RecuperacaoSenha => ("Crie uma nova senha",
                $"Olá!\n\nRecebemos um pedido para criar uma nova senha na sua conta do {app}.\n\n" +
                $"Abra o link abaixo para escolher a nova senha:\n{link}\n\n" +
                "O link vale por pouco tempo e só pode ser usado uma vez.\n\n" +
                "Não foi você? Pode ignorar esta mensagem. Sua senha atual continua valendo."),
            AccountMessageKind.AvisoCadastroExistente => ("Você já tem uma conta",
                $"Olá!\n\nAlguém tentou criar uma conta no {app} com este e-mail, mas ele já tem uma conta.\n\n" +
                $"Se foi você, entre em {config.FrontendOrigin}/#/login. Se esqueceu a senha, use \"Esqueci minha senha\" na tela de entrada.\n\n" +
                "Não foi você? Pode ignorar esta mensagem. Nada mudou na sua conta."),
            _ => ("Sua senha foi alterada",
                $"Olá!\n\nA senha da sua conta do {app} acabou de ser alterada.\n\n" +
                $"Se foi você, está tudo certo. Se não foi, crie uma nova senha agora em {config.FrontendOrigin}/#/esqueci-senha e fale com a gente.")
        };
        return new(recipient, config.Sender, $"{app} — {title}", body + signature);
    }

    private async Task FinishAsync(Reservation reservation, EmailTransportResult result, CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"AccountMessageJobs\" WHERE \"Id\" = {reservation.JobId} FOR UPDATE", ct);
        var job = await db.Set<AccountMessageJob>().SingleOrDefaultAsync(x => x.Id == reservation.JobId, ct);
        var attempt = await db.Set<AccountMessageAttempt>().SingleOrDefaultAsync(x => x.Id == reservation.AttemptId && x.JobId == reservation.JobId, ct);
        if (attempt is null)
        {
            logger?.LogInformation("ACCOUNT_MESSAGE_ATTEMPT_MISSING");
            return;
        }
        var now = clock.GetUtcNow().UtcDateTime;
        var outcome = result.Outcome is AccountMessageOutcome.Aceita or AccountMessageOutcome.Capturada or AccountMessageOutcome.Falhou
            ? result.Outcome : AccountMessageOutcome.Ambigua;
        attempt.Outcome = outcome;
        attempt.FinishedAtUtc = now;
        attempt.FailureCode = outcome == AccountMessageOutcome.Ambigua ? "TRANSPORT_AMBIGUOUS" :
            outcome == AccountMessageOutcome.Falhou ? "TRANSPORT_FAILED" : null;
        var providerId = result.ProviderMessageId;
        attempt.ProviderMessageId = providerId is { Length: > 0 and <= 200 } &&
            providerId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') ? providerId : null;

        if (job is not null && job.Status == AccountMessageStatus.Sending && job.CurrentAttemptId == attempt.Id)
        {
            if (outcome is AccountMessageOutcome.Aceita or AccountMessageOutcome.Capturada)
            {
                job.Status = outcome == AccountMessageOutcome.Capturada ? AccountMessageStatus.Captured : AccountMessageStatus.Sent;
                job.SentAtUtc = now;
                if (outcome == AccountMessageOutcome.Capturada)
                    db.Set<AccountMessageCapture>().Add(new() { AttemptId = attempt.Id, CapturedAtUtc = now });
            }
            else
            {
                await ExpireLinkAsync(db, attempt.AccountLinkId, now, ct);
                job.Status = job.AttemptCount >= 3 ? AccountMessageStatus.Failed : AccountMessageStatus.Queued;
                job.NextAttemptAtUtc = now.AddMinutes(job.AttemptCount == 1 ? 1 : 5);
                job.FailureCode = attempt.FailureCode;
            }
            ClearLease(job);
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private static async Task ExpireLinkAsync(AppDbContext db, Guid? linkId, DateTime now, CancellationToken ct)
    {
        if (linkId is Guid id)
            await db.AccountLinks.Where(x => x.Id == id && x.ExpiresAt > now)
                .ExecuteUpdateAsync(x => x.SetProperty(l => l.ExpiresAt, now), ct);
    }

    private static void ClearLease(AccountMessageJob job)
    {
        job.CurrentAttemptId = null;
        job.LeaseUntilUtc = null;
    }
}

public sealed class AccountMessageWorker(IServiceScopeFactory scopes, TimeProvider clock,
    IOptions<AccountEmailOptions> options, ILogger<AccountMessageWorker> logger,
    SyntheticStagingActivity activity) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.AccountMessages) return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await activity.WaitForActivityAsync(stoppingToken);
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<AccountMessageDispatcher>().ProcessDueAsync(50, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception) { logger.LogWarning("A fila local de contas não pôde concluir o lote."); }
            try { await Task.Delay(TimeSpan.FromSeconds(30), clock, stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}

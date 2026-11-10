using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;

namespace Agendamentos.Api.Accounts;

public sealed class AccountEmailOptions
{
    public bool AccountMessages { get; set; }
    public string Transport { get; set; } = "local";
    public string AppName { get; set; } = "";
    public string Sender { get; set; } = "";
    public string FrontendOrigin { get; set; } = "";
    public string SyntheticRecipientDomain { get; set; } = "";
}

public sealed class AccountEmailOptionsValidator : IValidateOptions<AccountEmailOptions>
{
    public ValidateOptionsResult Validate(string? name, AccountEmailOptions options)
    {
        if (options.Transport != "local") return ValidateOptionsResult.Fail("Somente o transporte local de conta está disponível.");
        if (!options.AccountMessages) return ValidateOptionsResult.Success;
        if (string.IsNullOrWhiteSpace(options.AppName) || options.AppName.Length > 120 ||
            !options.SyntheticRecipientDomain.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase) ||
            !new EmailAddressAttribute().IsValid(options.Sender) ||
            !AccountEmailSafety.IsSynthetic(options.Sender, options.SyntheticRecipientDomain) ||
            !Uri.TryCreate(options.FrontendOrigin, UriKind.Absolute, out var origin) ||
            origin.GetLeftPart(UriPartial.Authority) != options.FrontendOrigin ||
            origin.Scheme != "https" && !(origin.Scheme == "http" && origin.IsLoopback))
            return ValidateOptionsResult.Fail("Configure nome, remetente sintético e origem exata para a caixa local de contas.");
        return ValidateOptionsResult.Success;
    }
}

public static class AccountEmailSafety
{
    public static bool IsSynthetic(string? email, string domain) => email is not null &&
        !string.IsNullOrWhiteSpace(domain) && domain.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase) &&
        email.EndsWith("@" + domain, StringComparison.OrdinalIgnoreCase);
}

public sealed record EmailMessage(string Recipient, string Sender, string Subject, string Body)
{
    public override string ToString() => nameof(EmailMessage);
}

public sealed record EmailTransportResult(AccountMessageOutcome Outcome, string? ProviderMessageId = null);

public interface IEmailTransport
{
    Task<EmailTransportResult> SendAsync(EmailMessage message, string idempotencyKey, CancellationToken ct);
}

public sealed class LocalAccountEmailTransport : IEmailTransport
{
    public Task<EmailTransportResult> SendAsync(EmailMessage message, string idempotencyKey, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(new EmailTransportResult(AccountMessageOutcome.Capturada));
    }
}

using System.ComponentModel.DataAnnotations;
using System.Net.Http.Json;
using System.Text.Json;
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
    public string ProviderApiKey { get; set; } = "";
    /// <summary>
    /// Destinatários reais no transporte provider: "none" (padrão, ninguém), "allowlist" (só a lista de ensaio) ou
    /// "open" (qualquer e-mail válido). O modo é explícito para que uma lista mal configurada nunca vire "open".
    /// </summary>
    public string ExternalRecipients { get; set; } = "none";
    /// <summary>Lista de ensaio separada por vírgulas, usada só no modo "allowlist".</summary>
    public string ExternalRecipientAllowlist { get; set; } = "";
    /// <summary>Teto global de e-mails de conta criados por hora, para não esgotar o provedor nem virar spam.</summary>
    public int GlobalHourlyLimit { get; set; } = 100;

    public string[] Allowlist() => ExternalRecipientAllowlist
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

public sealed class AccountEmailOptionsValidator : IValidateOptions<AccountEmailOptions>
{
    public ValidateOptionsResult Validate(string? name, AccountEmailOptions options)
    {
        if (options.Transport == "provider") return ValidateProvider(options);
        if (options.Transport != "local") return ValidateOptionsResult.Fail("Transporte de conta desconhecido.");
        if (options.ExternalRecipients != "none" || !string.IsNullOrWhiteSpace(options.ExternalRecipientAllowlist))
            return ValidateOptionsResult.Fail("Destinatários reais exigem o transporte provider.");
        if (!options.AccountMessages) return ValidateOptionsResult.Success;
        if (string.IsNullOrWhiteSpace(options.AppName) || options.AppName.Length > 120 ||
            !options.SyntheticRecipientDomain.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase) ||
            !new EmailAddressAttribute().IsValid(options.Sender) ||
            !AccountEmailSafety.IsSynthetic(options.Sender, options.SyntheticRecipientDomain) ||
            !IsExactOrigin(options.FrontendOrigin, allowLoopbackHttp: true))
            return ValidateOptionsResult.Fail("Configure nome, remetente sintético e origem exata para a caixa local de contas.");
        return ValidateOptionsResult.Success;
    }

    private static ValidateOptionsResult ValidateProvider(AccountEmailOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.ProviderApiKey) || options.ProviderApiKey.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)) ||
            !IsDisplayName(options.AppName) ||
            !new EmailAddressAttribute().IsValid(options.Sender) ||
            options.Sender.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || c is '<' or '>' or '"' or ',' or ';') ||
            options.Sender.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase) ||
            !IsExactOrigin(options.FrontendOrigin, allowLoopbackHttp: false))
            return ValidateOptionsResult.Fail("Configure chave, nome, remetente do domínio verificado e origem HTTPS exata para o transporte provider.");
        var allowlist = options.Allowlist();
        var valid = options.ExternalRecipients switch
        {
            "none" => true,
            "open" => options.AccountMessages && allowlist.Length == 0,
            "allowlist" => options.AccountMessages && allowlist.Length > 0 && allowlist.All(AccountEmailSafety.RealAddress),
            _ => false
        };
        if (!valid || options.GlobalHourlyLimit is < 1 or > 10_000)
            return ValidateOptionsResult.Fail("Destinatários reais: use \"none\", \"open\" ou \"allowlist\" com e-mails válidos separados por vírgula, com mensagens de conta ligadas e teto por hora entre 1 e 10000.");
        return ValidateOptionsResult.Success;
    }

    private static bool IsDisplayName(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 120 &&
        value.Trim() == value && !value.Any(c => char.IsControl(c) || c is '<' or '>' or '"' or '\\' or ',' or ';' or ':' or '@');

    private static bool IsExactOrigin(string? value, bool allowLoopbackHttp) =>
        Uri.TryCreate(value, UriKind.Absolute, out var origin) && origin.GetLeftPart(UriPartial.Authority) == value &&
        (origin.Scheme == "https" || allowLoopbackHttp && origin.Scheme == "http" && origin.IsLoopback);
}

public static class AccountEmailSafety
{
    /// <summary>
    /// Quem pode receber e-mail de conta. Transporte local: só o domínio sintético. Transporte provider: só endereços
    /// reais, conforme o modo de ExternalRecipients ("allowlist" ou "open"). Nunca .invalid no
    /// provider, para não gerar devoluções que prejudicam a reputação do domínio.
    /// </summary>
    public static bool Deliverable(string? email, AccountEmailOptions options) => options.Transport switch
    {
        "local" => IsSynthetic(email, options.SyntheticRecipientDomain),
        "provider" => RealAddress(email) && options.ExternalRecipients switch
        {
            "open" => true,
            "allowlist" => options.Allowlist().Any(x => string.Equals(x, email!.Trim(), StringComparison.OrdinalIgnoreCase)),
            _ => false
        },
        _ => false
    };

    public static bool RealAddress(string? email) => !string.IsNullOrWhiteSpace(email) && email.Length <= 256 &&
        new EmailAddressAttribute().IsValid(email) && !email.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)) &&
        !email.EndsWith('.') && !email.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase);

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

public sealed class ResendEmailTransport(HttpClient client, IOptions<AccountEmailOptions> options) : IEmailTransport
{
    public static readonly Uri Endpoint = new("https://api.resend.com/emails");

    private sealed record SendRequest(string From, string[] To, string Subject, string Text);

    private sealed record SendResponse(string? Id);

    public async Task<EmailTransportResult> SendAsync(EmailMessage message, string idempotencyKey, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 256)
            throw new ArgumentException("Chave de idempotência inválida.", nameof(idempotencyKey));
        var config = options.Value;
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = JsonContent.Create(new SendRequest($"{config.AppName} <{message.Sender}>", [message.Recipient], message.Subject, message.Body))
        };
        request.Headers.Authorization = new("Bearer", config.ProviderApiKey);
        request.Headers.Add("Idempotency-Key", idempotencyKey);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (response.IsSuccessStatusCode) return new(AccountMessageOutcome.Aceita, await ReadIdAsync(response));
        return new((int)response.StatusCode is 400 or 401 or 403 or 404 or 405 or 422
            ? AccountMessageOutcome.Falhou : AccountMessageOutcome.Ambigua);
    }

    // Depois de um 2xx o provedor já aceitou: falha ao ler o corpo não pode virar Ambigua, senão a nova
    // tentativa usa outra chave de idempotência e a pessoa recebe um e-mail repetido.
    private static async Task<string?> ReadIdAsync(HttpResponseMessage response)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try { return (await response.Content.ReadFromJsonAsync<SendResponse>(timeout.Token))?.Id; }
        catch (Exception) { return null; }
    }
}

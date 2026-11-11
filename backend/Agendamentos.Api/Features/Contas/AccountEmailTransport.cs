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
}

public sealed class AccountEmailOptionsValidator : IValidateOptions<AccountEmailOptions>
{
    public ValidateOptionsResult Validate(string? name, AccountEmailOptions options)
    {
        if (options.Transport == "provider") return ValidateProvider(options);
        if (options.Transport != "local") return ValidateOptionsResult.Fail("Transporte de conta desconhecido.");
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

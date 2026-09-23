using Microsoft.Extensions.Options;

namespace Agendamentos.Api.AI;

public sealed class AssistantOptions
{
    public bool Enabled { get; set; }
    public string Endpoint { get; set; } = "http://127.0.0.1:11434/";
    public string Model { get; set; } = "qwen3:4b";
    public int TimeoutSeconds { get; set; } = 90;
    public int DailyRequestLimit { get; set; } = 100;
}

public sealed class AssistantOptionsValidator : IValidateOptions<AssistantOptions>
{
    public ValidateOptionsResult Validate(string? name, AssistantOptions options)
    {
        if (!options.Enabled) return ValidateOptionsResult.Success;
        if (!Uri.TryCreate(options.Endpoint, UriKind.Absolute, out var uri) || uri.Scheme != "http" ||
            uri.Host != "127.0.0.1" || uri.AbsolutePath != "/" || uri.Query != "" || uri.UserInfo != "" || uri.Fragment != "")
            return ValidateOptionsResult.Fail("Assistant:Endpoint deve ser uma origem HTTP em 127.0.0.1; a IA desta versão é exclusivamente local.");
        if (options.Model != "qwen3:4b" || options.TimeoutSeconds is < 10 or > 180 || options.DailyRequestLimit is < 1 or > 1000)
            return ValidateOptionsResult.Fail("Configuração do assistente local inválida.");
        return ValidateOptionsResult.Success;
    }
}

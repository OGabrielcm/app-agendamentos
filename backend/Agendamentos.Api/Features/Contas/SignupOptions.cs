using Microsoft.AspNetCore.Identity;
using Agendamentos.Api.Data;
using Agendamentos.Api.Models;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Agendamentos.Api.Accounts;

public sealed class SignupOptions
{
    public bool Enabled { get; set; }
    public string PrivacyNoticeVersion { get; set; } = "";
    public string PrivacyNoticeUrl { get; set; } = "";
    public string TermsUrl { get; set; } = "";
}

public sealed class SignupOptionsValidator : IValidateOptions<SignupOptions>
{
    public ValidateOptionsResult Validate(string? name, SignupOptions options)
    {
        if (!options.Enabled) return ValidateOptionsResult.Success;
        if (string.IsNullOrWhiteSpace(options.PrivacyNoticeVersion) || options.PrivacyNoticeVersion.Length > 80 ||
            !ValidUrl(options.PrivacyNoticeUrl) || !ValidUrl(options.TermsUrl))
            return ValidateOptionsResult.Fail("Configure a versão e os endereços do aviso e dos termos sintéticos antes de habilitar cadastro.");
        return ValidateOptionsResult.Success;
    }

    private static bool ValidUrl(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        string.IsNullOrEmpty(uri.UserInfo) && (uri.Scheme == "https" || uri.Scheme == "http" && uri.IsLoopback);
}

public static class SignupRules
{
    public static BusinessException PendingAccount() => new(409, "CADASTRO_PENDENTE", "Conclua o cadastro pelo link enviado ao seu e-mail.");

    public static string Name(string? name)
    {
        var normalized = InputText.Required(name, 120);
        if (normalized.Length < 2) throw BusinessException.Invalid();
        return normalized;
    }

    public static void RequireNotice(string? version, SignupOptions options)
    {
        if (string.IsNullOrWhiteSpace(version) || version.Length > 80) throw BusinessException.Invalid();
        if (version != options.PrivacyNoticeVersion)
            throw new BusinessException(409, "AVISO_DESATUALIZADO", "O aviso mudou. Leia e aceite a versão vigente.");
    }

    public static async Task RequireStrongPasswordAsync(UserManager<Usuario> users, string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length > 1024) throw WeakPassword();
        var probe = new Usuario { Nome = "cadastro" };
        foreach (var validator in users.PasswordValidators)
            if (!(await validator.ValidateAsync(users, probe, password)).Succeeded) throw WeakPassword();
    }

    public static BusinessException WeakPassword() => new(400, "SENHA_FRACA",
        "A senha precisa ter ao menos 12 caracteres, com letra maiúscula, letra minúscula, número e símbolo.");

    public static Task<DateTime> DatabaseNowAsync(AppDbContext db, CancellationToken ct) =>
        db.Database.SqlQuery<DateTime>($"SELECT clock_timestamp() AS \"Value\"").SingleAsync(ct);

    public static bool Eligible(Usuario user, DateTime now) => user is
    { PendingSignup: true, PendingInvitation: false, AccessEnabled: true, SignupRequestedAtUtc: { } requested } &&
        now < requested.AddDays(7);
}

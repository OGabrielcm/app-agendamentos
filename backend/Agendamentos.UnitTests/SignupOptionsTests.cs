using Agendamentos.Api.Accounts;
using Agendamentos.Api.Models;
using Agendamentos.Api.Services;

namespace Agendamentos.UnitTests;

public sealed class SignupOptionsTests
{
    [Fact]
    public void SignupStartsDisabledWithoutLegalTextPlaceholdersInCode()
    {
        var options = new SignupOptions();
        Assert.False(options.Enabled);
        Assert.Empty(options.PrivacyNoticeVersion);
        Assert.True(new SignupOptionsValidator().Validate(null, options).Succeeded);
        options.Enabled = true;
        Assert.True(new SignupOptionsValidator().Validate(null, options).Failed);
        options.PrivacyNoticeVersion = "synthetic-notice-v1";
        options.PrivacyNoticeUrl = "http://localhost/legal/privacy";
        options.TermsUrl = "http://localhost/legal/terms";
        Assert.True(new SignupOptionsValidator().Validate(null, options).Succeeded);
        options.TermsUrl = "javascript:alert(1)";
        Assert.True(new SignupOptionsValidator().Validate(null, options).Failed);
    }

    [Fact]
    public void SignupRequiresTheCurrentNoticeAndAConfirmedName()
    {
        var options = new SignupOptions { PrivacyNoticeVersion = "synthetic-v2" };
        var error = Assert.Throws<BusinessException>(() => SignupRules.RequireNotice("synthetic-v1", options));
        Assert.Equal("AVISO_DESATUALIZADO", error.Code);
        Assert.Equal("DADOS_INVALIDOS", Assert.Throws<BusinessException>(() => SignupRules.RequireNotice(null, options)).Code);
        SignupRules.RequireNotice("synthetic-v2", options);
        Assert.Equal("Pessoa fictícia", SignupRules.Name("  Pessoa fictícia  "));
        Assert.Throws<BusinessException>(() => SignupRules.Name(" A "));
    }

    [Fact]
    public void SignupDeadlineUsesTheLastRequestAndExcludesTheBoundary()
    {
        var requested = new DateTime(2026, 10, 20, 12, 0, 0, DateTimeKind.Utc);
        var user = new Usuario { Nome = "Pessoa fictícia", PendingSignup = true, SignupRequestedAtUtc = requested };
        Assert.True(SignupRules.Eligible(user, requested.AddDays(7).AddTicks(-1)));
        Assert.False(SignupRules.Eligible(user, requested.AddDays(7)));
        user.SignupRequestedAtUtc = requested.AddDays(1);
        Assert.True(SignupRules.Eligible(user, requested.AddDays(7)));
        user.PendingSignup = false;
        Assert.False(SignupRules.Eligible(user, requested.AddDays(7)));
    }
}

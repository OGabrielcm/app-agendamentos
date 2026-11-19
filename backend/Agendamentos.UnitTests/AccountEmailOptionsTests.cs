using Agendamentos.Api.Accounts;

namespace Agendamentos.UnitTests;

public sealed class AccountEmailOptionsTests
{
    [Fact]
    public void Disabled_local_transport_does_not_require_app_identity()
    {
        var options = new AccountEmailOptions();
        Assert.False(options.AccountMessages);
        Assert.True(new AccountEmailOptionsValidator().Validate(null, options).Succeeded);
    }

    [Theory]
    [InlineData("provider")]
    [InlineData("smtp")]
    public void Unknown_or_incomplete_external_transports_are_rejected_even_when_the_feature_is_disabled(string transport)
    {
        Assert.True(new AccountEmailOptionsValidator().Validate(null,
            new() { Transport = transport }).Failed);
    }

    [Theory]
    [InlineData("no-reply@example.com", "synthetic.invalid", "https://test.synthetic.invalid")]
    [InlineData("no-reply@example.com", "example.com", "https://test.synthetic.invalid")]
    [InlineData("no-reply@synthetic.invalid", "synthetic.invalid", "http://example.com")]
    [InlineData("no-reply@synthetic.invalid", "synthetic.invalid", "https://example.com/path")]
    public void Enabled_capture_requires_synthetic_identity_and_an_exact_origin(string sender, string domain, string origin)
    {
        Assert.True(new AccountEmailOptionsValidator().Validate(null, new()
        {
            AccountMessages = true,
            AppName = "Nome configurado",
            Sender = sender,
            SyntheticRecipientDomain = domain,
            FrontendOrigin = origin
        }).Failed);
    }

    [Fact]
    public void Synthetic_domain_and_name_are_configurable_and_message_string_does_not_expose_body()
    {
        var options = new AccountEmailOptions
        {
            AccountMessages = true,
            AppName = "Outro nome de teste",
            Sender = "no-reply@other.invalid",
            SyntheticRecipientDomain = "other.invalid",
            FrontendOrigin = "http://localhost"
        };
        Assert.True(new AccountEmailOptionsValidator().Validate(null, options).Succeeded);
        Assert.True(AccountEmailSafety.IsSynthetic("user@other.invalid", options.SyntheticRecipientDomain));
        Assert.False(AccountEmailSafety.IsSynthetic("user@synthetic.invalid", options.SyntheticRecipientDomain));
        Assert.Equal("EmailMessage", new EmailMessage("user@other.invalid", options.Sender, "assunto", "segredo em memória").ToString());
    }

    private static AccountEmailOptions Provider() => new()
    {
        Transport = "provider",
        ProviderApiKey = "re_test_key",
        AppName = "Atendaly",
        Sender = "nao-responda@atendaly.com",
        FrontendOrigin = "https://app.atendaly.com"
    };

    [Fact]
    public void Complete_provider_configuration_is_accepted_without_enabling_the_feature()
    {
        var options = Provider();
        Assert.False(options.AccountMessages);
        Assert.True(new AccountEmailOptionsValidator().Validate(null, options).Succeeded);
    }

    public static TheoryData<string> IncompleteProviderSettings() =>
        ["no-key", "spaced-key", "no-name", "name-with-bracket", "invalid-sender", "synthetic-sender", "sender-with-bracket",
         "http-origin", "loopback-http-origin", "origin-with-path"];

    [Theory]
    [MemberData(nameof(IncompleteProviderSettings))]
    public void Incomplete_provider_configuration_fails_without_echoing_the_key(string setting)
    {
        var options = Provider();
        switch (setting)
        {
            case "no-key": options.ProviderApiKey = " "; break;
            case "spaced-key": options.ProviderApiKey = "re_test key"; break;
            case "no-name": options.AppName = ""; break;
            case "name-with-bracket": options.AppName = "Atendaly <x@y.com>"; break;
            case "invalid-sender": options.Sender = "nao-responda"; break;
            case "synthetic-sender": options.Sender = "no-reply@synthetic.invalid"; break;
            case "sender-with-bracket": options.Sender = "a>b@atendaly.com"; break;
            case "http-origin": options.FrontendOrigin = "http://app.atendaly.com"; break;
            case "loopback-http-origin": options.FrontendOrigin = "http://localhost"; break;
            case "origin-with-path": options.FrontendOrigin = "https://app.atendaly.com/app"; break;
        }
        var result = new AccountEmailOptionsValidator().Validate(null, options);
        Assert.True(result.Failed);
        Assert.DoesNotContain("re_test", result.FailureMessage);
    }
    [Fact]
    public void Local_transport_delivers_only_to_the_synthetic_domain()
    {
        var options = new AccountEmailOptions { Transport = "local", SyntheticRecipientDomain = "synthetic.invalid" };
        Assert.True(AccountEmailSafety.Deliverable("qa@synthetic.invalid", options));
        Assert.False(AccountEmailSafety.Deliverable("pessoa@gmail.com", options));
    }

    [Fact]
    public void Provider_transport_sends_to_real_addresses_only_in_open_or_allowlist_mode()
    {
        var options = Provider();
        options.AccountMessages = true;
        options.SyntheticRecipientDomain = "synthetic.invalid";
        Assert.False(AccountEmailSafety.Deliverable("pessoa@gmail.com", options));
        options.ExternalRecipients = "open";
        Assert.True(new AccountEmailOptionsValidator().Validate(null, options).Succeeded);
        Assert.True(AccountEmailSafety.Deliverable("pessoa@gmail.com", options));
        Assert.False(AccountEmailSafety.Deliverable("qa@synthetic.invalid", options));
        Assert.False(AccountEmailSafety.Deliverable("qa@exemplo.invalid.", options));
        Assert.False(AccountEmailSafety.Deliverable("pessoa@gmail.com.", options));
        Assert.False(AccountEmailSafety.Deliverable("sem-arroba", options));
        Assert.False(AccountEmailSafety.Deliverable(null, options));
    }

    [Fact]
    public void Allowlist_mode_limits_real_recipients_during_the_rehearsal()
    {
        var options = Provider();
        options.AccountMessages = true;
        options.ExternalRecipients = "allowlist";
        options.ExternalRecipientAllowlist = " ensaio@exemplo.com.br , outra@exemplo.com.br ";
        Assert.True(new AccountEmailOptionsValidator().Validate(null, options).Succeeded);
        Assert.True(AccountEmailSafety.Deliverable("ENSAIO@exemplo.com.br", options));
        Assert.True(AccountEmailSafety.Deliverable("outra@exemplo.com.br", options));
        Assert.False(AccountEmailSafety.Deliverable("terceira@exemplo.com.br", options));
    }

    [Theory]
    [InlineData("local", "open", "", true)]
    [InlineData("provider", "allowlist", "", true)]
    [InlineData("provider", "allowlist", "qa@synthetic.invalid", true)]
    [InlineData("provider", "open", "ensaio@exemplo.com.br", true)]
    [InlineData("provider", "aberto", "", true)]
    [InlineData("provider", "open", "", false)]
    public void External_recipient_settings_fail_closed(string transport, string mode, string allowlist, bool fails)
    {
        var options = Provider();
        options.Transport = transport;
        options.AccountMessages = true;
        options.ExternalRecipients = mode;
        options.ExternalRecipientAllowlist = allowlist;
        Assert.Equal(fails, new AccountEmailOptionsValidator().Validate(null, options).Failed);
    }

    [Fact]
    public void Real_recipients_require_account_messages_on()
    {
        var options = Provider();
        options.ExternalRecipients = "open";
        Assert.True(new AccountEmailOptionsValidator().Validate(null, options).Failed);
    }
}

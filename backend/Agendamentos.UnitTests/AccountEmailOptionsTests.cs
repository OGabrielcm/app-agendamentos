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
    public void External_transports_are_rejected_even_when_the_feature_is_disabled(string transport)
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
}

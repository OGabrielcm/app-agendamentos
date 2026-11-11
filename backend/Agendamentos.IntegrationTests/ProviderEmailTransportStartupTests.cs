using Agendamentos.Api.Accounts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Agendamentos.IntegrationTests;

public sealed class ProviderEmailTransportStartupTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static Dictionary<string, string> Provider(string apiKey) => new()
    {
        ["Email:Transport"] = "provider",
        ["Email:ProviderApiKey"] = apiKey,
        ["Email:AppName"] = "Atendaly",
        ["Email:Sender"] = "nao-responda@atendaly.com",
        ["Email:FrontendOrigin"] = "https://app.atendaly.com"
    };

    [Fact]
    public void Provider_transport_without_api_key_fails_at_startup()
    {
        using var api = new TestApi(Fixture.ConnectionString, settings: Provider(""));
        var error = Record.Exception(() => api.CreateClient());
        Assert.NotNull(error);
        Assert.Contains(Chain(error!), x => x is OptionsValidationException);
    }

    [Fact]
    public async Task Complete_provider_configuration_starts_with_the_resend_transport_and_feature_disabled()
    {
        using var api = new TestApi(Fixture.ConnectionString, settings: Provider("re_test_key"));
        using var client = api.CreateClient();
        await using var scope = api.Services.CreateAsyncScope();
        Assert.IsType<ResendEmailTransport>(scope.ServiceProvider.GetRequiredService<IEmailTransport>());
        Assert.False(scope.ServiceProvider.GetRequiredService<IOptions<AccountEmailOptions>>().Value.AccountMessages);
    }

    [Fact]
    public async Task Default_configuration_keeps_the_local_transport()
    {
        using var api = new TestApi(Fixture.ConnectionString);
        using var client = api.CreateClient();
        await using var scope = api.Services.CreateAsyncScope();
        Assert.IsType<LocalAccountEmailTransport>(scope.ServiceProvider.GetRequiredService<IEmailTransport>());
    }

    private static IEnumerable<Exception> Chain(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
        {
            yield return current;
            if (current is AggregateException aggregate)
                foreach (var inner in aggregate.InnerExceptions.SelectMany(Chain)) yield return inner;
        }
    }
}

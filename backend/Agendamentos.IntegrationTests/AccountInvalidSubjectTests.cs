using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using Agendamentos.Api.Accounts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Agendamentos.IntegrationTests;

public sealed class AccountInvalidSubjectTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private const string SchemeName = "InvalidSubject";

    public static TheoryData<string, string, string?> Routes => new()
    {
        { "GET", "/api/contas", null },
        { "POST", "/api/contas/convites", """{"email":"new@example.test","nome":"Nova","gerenciaContas":false}""" },
        { "PUT", "/api/contas/00000000-0000-0000-0000-000000000001", """{"habilitada":true,"gerenciaContas":false}""" },
        { "POST", "/api/contas/00000000-0000-0000-0000-000000000001/link", null },
        { "POST", "/api/acesso/solicitar-verificacao-email", null },
        { "PUT", "/api/acesso/senha", """{"senhaAtual":"T!a9Atual0000000","novaSenha":"T!a9Nova00000000"}""" },
    };

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task NonGuidSubjectIsForbiddenInsteadOfServerError(string method, string route, string? body)
    {
        await using var api = new TestApi(Fixture.ConnectionString, services =>
        {
            services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, InvalidSubjectHandler>(SchemeName, _ => { });
            services.PostConfigure<PolicySchemeOptions>("Application", options => options.ForwardDefaultSelector = _ => SchemeName);
            services.Configure<AccountEmailOptions>(options => options.AccountMessages = true);
        });
        using var client = api.CreateClient();
        client.DefaultRequestHeaders.Add("X-Agenda-Request", "1");
        using var request = new HttpRequestMessage(new HttpMethod(method), route);
        if (body is not null) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("ACESSO_NEGADO", (await response.Content.ReadFromJsonAsync<ApiErrorBody>())!.Codigo);
    }

    private sealed record ApiErrorBody(string Codigo);

    private sealed class InvalidSubjectHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() => Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(
            new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "not-a-guid"), new Claim("manageUsers", "true")], SchemeName)), SchemeName)));
    }
}

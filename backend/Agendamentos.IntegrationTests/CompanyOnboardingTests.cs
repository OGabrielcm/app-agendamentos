using System.Net;
using System.Net.Http.Json;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Agendamentos.IntegrationTests;

public sealed class CompanyOnboardingTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static async Task<(HttpClient Client, Guid Id, string Email, string Password)> User(TestApi api)
    {
        var (user, email, password) = await api.AccountAsync();
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        return (client, user.Id, email, password);
    }

    private static async Task<(EmpresaDto Company, EspacoDto Space)> Company(HttpClient owner)
    {
        var company = (await (await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Empresa de convite" }))
            .Content.ReadFromJsonAsync<EmpresaDto>())!;
        var space = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos",
            new { nome = "Sala" })).Content.ReadFromJsonAsync<EspacoDto>())!;
        return (company, space);
    }

    private static object Proposal(string email, Guid spaceId) => new
    {
        nome = "Pessoa convidada",
        email,
        role = "Profissional",
        periods = new[] { new { spaceId, dayOfWeek = 2, startsAt = "08:00", endsAt = "12:00" } }
    };

    [Fact]
    public async Task NewPersonReviewsAgreementCreatesAccountThenExplicitlyAccepts()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _, _, _) = await User(api);
        var (outsider, _, _, _) = await User(api);
        using var ownerClient = owner;
        using var outsiderClient = outsider;
        using var guest = api.CreateClient();
        var (company, space) = await Company(owner);
        var email = Guid.NewGuid().ToString("N") + "@example.test";
        var path = $"/api/v2/convites-empresa/empresa/{company.Id}/nova-conta";
        Assert.Equal(HttpStatusCode.NotFound,
            (await outsider.PostAsJsonAsync(path, Proposal(email, space.Id))).StatusCode);
        var response = await owner.PostAsJsonAsync(path, Proposal(email, space.Id));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var issued = (await response.Content.ReadFromJsonAsync<CompanyOnboardingLinkDto>())!;
        Assert.Equal("Pending", issued.Invitation.Status);
        Assert.True(issued.Invitation.InviteeNeedsAccount);
        Assert.Equal(64, issued.Token.Length);
        await using (var db = Fixture.CreateContext())
        {
            var user = await db.Users.SingleAsync(x => x.Email == email);
            Assert.True(user.PendingInvitation);
            Assert.False(user.CanManageUsers);
            Assert.False(user.EmailConfirmed);
            var link = await db.AccountLinks.SingleAsync(x => x.UserId == user.Id);
            Assert.Equal("empresa", link.Purpose);
            Assert.Equal(issued.Invitation.Id, link.CompanyInvitationId);
            Assert.Equal(AccountSecrets.Hash(issued.Token), link.TokenHash);
            Assert.NotEqual(issued.Token, link.TokenHash);
        }
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await guest.PostAsJsonAsync("/api/auth/login", new { email, senha = TestApi.Password() })).StatusCode);
        var preview = await guest.PostAsJsonAsync("/api/v2/convites-empresa/entrada/consultar",
            new { token = issued.Token });
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        var details = (await preview.Content.ReadFromJsonAsync<CompanyOnboardingPreviewDto>())!;
        Assert.Equal(company.Nome, details.CompanyName);
        Assert.Equal(email, details.Email);
        Assert.Equal("Profissional", details.Role);
        Assert.Equal("Etc/UTC", details.TimeZoneId);
        Assert.Equal(space.Nome, Assert.Single(details.Periods).SpaceName);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await guest.PostAsJsonAsync("/api/acesso/definir-senha",
                new { token = issued.Token, senha = "short" })).StatusCode);
        var password = TestApi.Password();
        Assert.Equal(HttpStatusCode.NoContent,
            (await guest.PostAsJsonAsync("/api/acesso/definir-senha",
                new { token = issued.Token, senha = password })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await guest.PostAsJsonAsync("/api/v2/convites-empresa/entrada/consultar",
                new { token = issued.Token })).StatusCode);
        var member = api.CreateClient();
        using var memberClient = member;
        member.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(member, email, password));
        var mine = (await member.GetFromJsonAsync<CompanyInvitationDto[]>("/api/v2/convites-empresa/meus"))!;
        Assert.Equal("Pending", Assert.Single(mine).Status);
        Assert.False(mine[0].InviteeNeedsAccount);
        Assert.Equal(HttpStatusCode.OK,
            (await member.PostAsync($"/api/v2/convites-empresa/{issued.Invitation.Id}/aceitar", null)).StatusCode);
        await using var evidence = Fixture.CreateContext();
        Assert.True(await evidence.VinculosEmpresa.AnyAsync(x => x.EmpresaId == company.Id &&
            x.UsuarioId == issued.Invitation.InviteeId && x.Estado == EstadoVinculo.Ativo));
        Assert.Equal(2, await evidence.AuditEvents.CountAsync(x => x.EmpresaId == company.Id &&
            x.ResourceId == issued.Invitation.Id));
    }

    [Fact]
    public async Task ExistingAndAdministrativePendingAccountsCannotReceiveCompanyPasswordLink()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, ownerId, ownerEmail, ownerPassword) = await User(api);
        using var ownerClient = owner;
        var (company, space) = await Company(owner);
        var path = $"/api/v2/convites-empresa/empresa/{company.Id}/nova-conta";
        Assert.Equal(HttpStatusCode.Conflict,
            (await owner.PostAsJsonAsync(path, Proposal(ownerEmail, space.Id))).StatusCode);
        var pendingEmail = Guid.NewGuid().ToString("N") + "@example.test";
        AccountLinkDto adminLink;
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var accounts = scope.ServiceProvider.GetRequiredService<AccountAdministration>();
            await accounts.GrantManagerAsync(ownerEmail, default);
            adminLink = await accounts.InviteAsync(ownerId,
                new InviteAccountInput(pendingEmail, "Pendente administrativa", false), default);
        }
        owner.DefaultRequestHeaders.Authorization = new("Bearer",
            await api.LoginAsync(owner, ownerEmail, ownerPassword));
        Assert.Equal(HttpStatusCode.Conflict,
            (await owner.PostAsJsonAsync(path, Proposal(pendingEmail, space.Id))).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.Equal(2, await db.Users.CountAsync());
        Assert.Single(await db.AccountLinks.ToListAsync());
        Assert.Null((await db.AccountLinks.SingleAsync()).CompanyInvitationId);
        Assert.False(await db.CompanyInvitations.AnyAsync());
        Assert.True(await db.Users.AnyAsync(x => x.Id == ownerId && !x.PendingInvitation));
        Assert.NotNull(adminLink.Token);
    }

    [Fact]
    public async Task RevokedAndRenewedLinksCannotActivateTheWrongAccount()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _, _, _) = await User(api);
        var (otherOwner, _, _, _) = await User(api);
        using var ownerClient = owner;
        using var otherClient = otherOwner;
        using var guest = api.CreateClient();
        var (company, space) = await Company(owner);
        var (otherCompany, _) = await Company(otherOwner);
        var email = Guid.NewGuid().ToString("N") + "@example.test";
        var issued = (await (await owner.PostAsJsonAsync(
            $"/api/v2/convites-empresa/empresa/{company.Id}/nova-conta", Proposal(email, space.Id)))
            .Content.ReadFromJsonAsync<CompanyOnboardingLinkDto>())!;
        Assert.Equal(HttpStatusCode.Conflict, (await otherOwner.PostAsJsonAsync(
            $"/api/v2/convites-empresa/empresa/{otherCompany.Id}/nova-conta",
            Proposal(email, space.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherOwner.PostAsync(
            $"/api/v2/convites-empresa/empresa/{company.Id}/{issued.Invitation.Id}/renovar-link", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await owner.PostAsync($"/api/v2/convites-empresa/{issued.Invitation.Id}/revogar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await guest.PostAsJsonAsync(
            "/api/v2/convites-empresa/entrada/consultar", new { token = issued.Token })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await guest.PostAsJsonAsync(
            "/api/acesso/definir-senha", new { token = issued.Token, senha = TestApi.Password() })).StatusCode);

        var replacement = (await (await owner.PostAsJsonAsync(
            $"/api/v2/convites-empresa/empresa/{company.Id}/nova-conta", Proposal(email, space.Id)))
            .Content.ReadFromJsonAsync<CompanyOnboardingLinkDto>())!;
        await using (var db = Fixture.CreateContext())
        {
            var row = await db.CompanyInvitations.SingleAsync(x => x.Id == replacement.Invitation.Id);
            row.CreatedAtUtc = DateTime.UtcNow.AddDays(-9);
            row.ExpiresAtUtc = DateTime.UtcNow.AddDays(-1);
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await guest.PostAsJsonAsync(
            "/api/acesso/definir-senha", new { token = replacement.Token, senha = TestApi.Password() })).StatusCode);
        var renewed = (await (await owner.PostAsync(
            $"/api/v2/convites-empresa/empresa/{company.Id}/{replacement.Invitation.Id}/renovar-link", null))
            .Content.ReadFromJsonAsync<CompanyOnboardingLinkDto>())!;
        Assert.NotEqual(replacement.Token, renewed.Token);
        Assert.Equal(HttpStatusCode.BadRequest, (await guest.PostAsJsonAsync(
            "/api/v2/convites-empresa/entrada/consultar", new { token = replacement.Token })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await guest.PostAsJsonAsync(
            "/api/v2/convites-empresa/entrada/consultar", new { token = renewed.Token })).StatusCode);
    }

    [Fact]
    public async Task ConcurrentInvitationCreationForOneEmailLeavesOnePendingAccount()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _, _, _) = await User(api);
        using var ownerClient = owner;
        var (company, space) = await Company(owner);
        var email = Guid.NewGuid().ToString("N") + "@example.test";
        var path = $"/api/v2/convites-empresa/empresa/{company.Id}/nova-conta";
        var responses = await Task.WhenAll(
            owner.PostAsJsonAsync(path, Proposal(email, space.Id)),
            owner.PostAsJsonAsync(path, Proposal(email, space.Id)));
        Assert.Single(responses, x => x.StatusCode == HttpStatusCode.Created);
        Assert.Single(responses, x => x.StatusCode == HttpStatusCode.Conflict);
        await using var db = Fixture.CreateContext();
        Assert.Equal(1, await db.Users.CountAsync(x => x.Email == email));
        Assert.Equal(1, await db.CompanyInvitations.CountAsync(x => x.Invitee.Email == email));
        Assert.Equal(1, await db.AccountLinks.CountAsync(x => x.User.Email == email));
    }

    [Fact]
    public async Task ExpiredInvitationCannotRenewIntoAReservedSpace()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _, _, _) = await User(api);
        var (otherProfessional, _, otherEmail, _) = await User(api);
        using var ownerClient = owner;
        using var otherClient = otherProfessional;
        var (company, space) = await Company(owner);
        var email = Guid.NewGuid().ToString("N") + "@example.test";
        var issued = (await (await owner.PostAsJsonAsync(
            $"/api/v2/convites-empresa/empresa/{company.Id}/nova-conta", Proposal(email, space.Id)))
            .Content.ReadFromJsonAsync<CompanyOnboardingLinkDto>())!;
        await using (var db = Fixture.CreateContext())
        {
            var invitation = await db.CompanyInvitations.SingleAsync(x => x.Id == issued.Invitation.Id);
            invitation.CreatedAtUtc = DateTime.UtcNow.AddDays(-9);
            invitation.ExpiresAtUtc = DateTime.UtcNow.AddDays(-1);
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Created, (await owner.PostAsJsonAsync(
            $"/api/v2/convites-empresa/empresa/{company.Id}", new
            {
                email = otherEmail,
                role = "Profissional",
                periods = new[] { new { spaceId = space.Id, dayOfWeek = 2,
                    startsAt = "08:00", endsAt = "12:00" } }
            })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsync(
            $"/api/v2/convites-empresa/empresa/{company.Id}/{issued.Invitation.Id}/renovar-link", null)).StatusCode);
        await using var evidence = Fixture.CreateContext();
        Assert.True((await evidence.CompanyInvitations.SingleAsync(x => x.Id == issued.Invitation.Id))
            .ExpiresAtUtc < DateTime.UtcNow);
        Assert.Single(await evidence.AccountLinks.Where(x => x.User.Email == email).ToListAsync());
    }

    [Fact]
    public async Task InvalidAgreementDoesNotCreatePendingIdentity()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        var (owner, _, _, _) = await User(api);
        using var ownerClient = owner;
        var (company, _) = await Company(owner);
        var email = Guid.NewGuid().ToString("N") + "@example.test";
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(
            $"/api/v2/convites-empresa/empresa/{company.Id}/nova-conta", new
            {
                nome = "Pessoa",
                email,
                role = "Profissional",
                periods = Array.Empty<object>()
            })).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.False(await db.Users.AnyAsync(x => x.Email == email));
        Assert.Empty(await db.CompanyInvitations.ToArrayAsync());
        Assert.Empty(await db.AccountLinks.ToArrayAsync());
    }
}

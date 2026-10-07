using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Configuration;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Agendamentos.IntegrationTests;

public sealed class FinancialTermsTests(PostgresFixture fixture) : DatabaseTest(fixture),
    IClassFixture<PostgresFixture>
{
    private sealed class MutableTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed record Actors(HttpClient Owner, HttpClient Professional, Guid OwnerId,
        Guid ProfessionalId, string Email, Guid CompanyId, Guid MembershipId,
        Guid AgreementId, Guid SpaceId) : IDisposable
    {
        public string Path => $"/api/v2/empresas/{CompanyId}/vinculos/{MembershipId}/termos-financeiros";
        public void Dispose()
        {
            Owner.Dispose();
            Professional.Dispose();
        }
    }

    private static async Task<(HttpClient Client, Guid Id, string Email)> User(TestApi api)
    {
        var (user, email, password) = await api.AccountAsync();
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        return (client, user.Id, email);
    }

    private async Task<Actors> Setup(TestApi api)
    {
        var (owner, ownerId, _) = await User(api);
        var (professional, professionalId, email) = await User(api);
        var created = await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Condições QA" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var company = (await created.Content.ReadFromJsonAsync<EmpresaDto>())!;
        await using (var db = Fixture.CreateContext())
        {
            var row = await db.Empresas.SingleAsync(x => x.Id == company.Id);
            row.PilotoAtivo = true;
            await db.SaveChangesAsync();
        }
        var space = (await (await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos",
            new { nome = "Sala condições" })).Content.ReadFromJsonAsync<EspacoDto>())!;
        var invitation = await Invite(owner, professional, company.Id, email, space.Id);
        await using var evidence = Fixture.CreateContext();
        var membershipId = await evidence.VinculosEmpresa.Where(x => x.EmpresaId == company.Id &&
            x.UsuarioId == professionalId).Select(x => x.Id).SingleAsync();
        return new(owner, professional, ownerId, professionalId, email, company.Id,
            membershipId, invitation.Id, space.Id);
    }

    private static async Task<CompanyInvitationDto> Invite(HttpClient owner, HttpClient professional,
        Guid companyId, string email, Guid spaceId)
    {
        var response = await owner.PostAsJsonAsync($"/api/v2/convites-empresa/empresa/{companyId}", new
        {
            email,
            role = "Profissional",
            periods = new[] { new { spaceId, dayOfWeek = 1, startsAt = "08:00", endsAt = "16:00" } }
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var invitation = (await response.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        Assert.Equal(HttpStatusCode.OK,
            (await professional.PostAsync($"/api/v2/convites-empresa/{invitation.Id}/aceitar", null)).StatusCode);
        return invitation;
    }

    private static async Task<FinancialTermsDto> Propose(Actors actors, DateOnly date, bool approval)
    {
        var response = await actors.Owner.PostAsJsonAsync(actors.Path,
            new { effectiveFrom = date, requiresAbsenceApproval = approval });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<FinancialTermsDto>())!;
    }

    [Fact]
    public async Task AcceptedVersionsResolveByDateWithImmutableValuesAndAtomicLocalNotices()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var actors = await Setup(api);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var first = await Propose(actors, today.AddDays(2), false);
        Assert.Equal(actors.AgreementId, first.AgreementInvitationId);
        Assert.True(first.CanAccept);
        Assert.True(first.BelongsToCurrentAgreement);
        Assert.Equal("Unknown", first.MonetaryTermsState);
        Assert.Null(first.MonetaryTerms);
        Assert.Equal(HttpStatusCode.OK,
            (await actors.Professional.PostAsync($"{actors.Path}/{first.Id}/aceitar", null)).StatusCode);
        var duplicate = await actors.Owner.PostAsJsonAsync(actors.Path,
            new { effectiveFrom = first.EffectiveFrom, requiresAbsenceApproval = true });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var second = await Propose(actors, today.AddDays(4), true);
        Assert.Equal(2, second.VersionNumber);
        Assert.Equal(HttpStatusCode.OK,
            (await actors.Professional.PostAsync($"{actors.Path}/{second.Id}/aceitar", null)).StatusCode);
        var none = await actors.Professional.GetAsync($"{actors.Path}/vigente?date={today:yyyy-MM-dd}");
        Assert.Equal(HttpStatusCode.NotFound, none.StatusCode);
        Assert.Equal("TERMOS_SEM_VERSAO_VIGENTE", (await none.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("codigo").GetString());
        var earlier = (await actors.Professional.GetFromJsonAsync<FinancialTermsDto>(
            $"{actors.Path}/vigente?date={today.AddDays(3):yyyy-MM-dd}"))!;
        var later = (await actors.Owner.GetFromJsonAsync<FinancialTermsDto>(
            $"{actors.Path}/vigente?date={today.AddDays(4):yyyy-MM-dd}"))!;
        Assert.Equal(first.Id, earlier.Id);
        Assert.False(earlier.RequiresAbsenceApproval);
        Assert.Equal(second.Id, later.Id);
        Assert.True(later.RequiresAbsenceApproval);
        Assert.Equal(HttpStatusCode.NotFound,
            (await actors.Owner.PutAsJsonAsync($"{actors.Path}/{first.Id}",
                new { requiresAbsenceApproval = true })).StatusCode);
        var memberNotices = (await actors.Professional.GetFromJsonAsync<FinancialTermsNoticeDto[]>(
            "/api/v2/financeiro/avisos"))!;
        var ownerNotices = (await actors.Owner.GetFromJsonAsync<FinancialTermsNoticeDto[]>(
            "/api/v2/financeiro/avisos"))!;
        Assert.Equal(2, memberNotices.Length);
        Assert.All(memberNotices, x => Assert.Equal("Proposed", x.Kind));
        Assert.Equal(2, ownerNotices.Length);
        Assert.All(ownerNotices, x => Assert.Equal("Accepted", x.Kind));
        Assert.Equal(HttpStatusCode.NotFound,
            (await actors.Owner.PutAsync($"/api/v2/financeiro/avisos/{memberNotices[0].Id}/lido", null)).StatusCode);
        var marked = (await (await actors.Professional.PutAsync(
            $"/api/v2/financeiro/avisos/{memberNotices[0].Id}/lido", null))
            .Content.ReadFromJsonAsync<FinancialTermsNoticeDto>())!;
        var repeated = (await (await actors.Professional.PutAsync(
            $"/api/v2/financeiro/avisos/{memberNotices[0].Id}/lido", null))
            .Content.ReadFromJsonAsync<FinancialTermsNoticeDto>())!;
        Assert.NotNull(marked.ReadAtUtc);
        Assert.Equal(marked.ReadAtUtc, repeated.ReadAtUtc);
        await using var db = Fixture.CreateContext();
        Assert.Equal(2, await db.Set<FinancialTermsVersion>().CountAsync());
        Assert.Equal(4, await db.Set<FinancialTermsNotice>().CountAsync());
        var audits = await db.AuditEvents.Where(x => x.ResourceId == first.Id || x.ResourceId == second.Id)
            .ToListAsync();
        Assert.Equal(4, audits.Count);
        Assert.Equal(2, audits.Count(x => x.Action == "TermosFinanceiros.Propostos" && x.ActorId == actors.OwnerId));
        Assert.Equal(2, audits.Count(x => x.Action == "TermosFinanceiros.Aceitos" && x.ActorId == actors.ProfessionalId));
        var stored = await db.Set<FinancialTermsVersion>().SingleAsync(x => x.Id == first.Id);
        stored.RequiresAbsenceApproval = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task ScopeRolesInactiveMembershipAndUnknownMonetaryFieldsAreRejected()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var actors = await Setup(api);
        var (outsider, _, _) = await User(api);
        using var outsiderClient = outsider;
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        var input = new { effectiveFrom = date, requiresAbsenceApproval = true };
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync(actors.Path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.PostAsJsonAsync(actors.Path, input)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await actors.Professional.PostAsJsonAsync(actors.Path, input)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await actors.Owner.PostAsJsonAsync(actors.Path,
            new { effectiveFrom = date, requiresAbsenceApproval = true, percentage = 25 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await actors.Owner.PostAsJsonAsync(actors.Path, new { effectiveFrom = date })).StatusCode);
        var terms = await Propose(actors, date, true);
        Assert.Equal(HttpStatusCode.NotFound,
            (await actors.Owner.PostAsync($"{actors.Path}/{terms.Id}/aceitar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await actors.Owner.PostAsync($"{actors.Path}/{terms.Id}/recusar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await actors.Professional.PostAsync($"{actors.Path}/{terms.Id}/revogar", null)).StatusCode);
        var wrongCompany = $"/api/v2/empresas/{Guid.NewGuid()}/vinculos/{actors.MembershipId}/termos-financeiros";
        Assert.Equal(HttpStatusCode.NotFound,
            (await actors.Owner.GetAsync(wrongCompany)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await actors.Professional.PostAsync($"{wrongCompany}/{terms.Id}/aceitar", null)).StatusCode);
        var selector = $"/api/v2/empresas/{actors.CompanyId}/termos-financeiros/vinculos";
        Assert.Equal(actors.MembershipId,
            Assert.Single((await actors.Professional.GetFromJsonAsync<FinancialTermsMembershipDto[]>(selector))!).Id);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync(selector)).StatusCode);
        await using (var db = Fixture.CreateContext())
        {
            var membership = await db.VinculosEmpresa.SingleAsync(x => x.Id == actors.MembershipId);
            membership.Estado = EstadoVinculo.Encerrado;
            await db.SaveChangesAsync();
        }
        var formerHistory = Assert.Single((await actors.Professional.GetFromJsonAsync<MyFinancialAgreementDto[]>(
            "/api/v2/financeiro/meus-acordos"))!);
        Assert.Equal(actors.CompanyId, formerHistory.CompanyId);
        Assert.Equal(actors.MembershipId, formerHistory.MembershipId);
        Assert.Equal("Encerrado", formerHistory.Status);
        Assert.Single(formerHistory.Versions);
        Assert.All(formerHistory.Versions, x => Assert.False(x.CanAccept));
        Assert.Empty((await actors.Owner.GetFromJsonAsync<MyFinancialAgreementDto[]>(
            "/api/v2/financeiro/meus-acordos"))!);
        Assert.Empty((await outsider.GetFromJsonAsync<MyFinancialAgreementDto[]>(
            "/api/v2/financeiro/meus-acordos"))!);
        Assert.Equal(HttpStatusCode.NotFound,
            (await actors.Professional.PostAsync($"{actors.Path}/{terms.Id}/aceitar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await actors.Professional.GetAsync(actors.Path)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await actors.Owner.PostAsJsonAsync(actors.Path, input)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await actors.Owner.PostAsync($"{actors.Path}/{terms.Id}/revogar", null)).StatusCode);
        await using var evidence = Fixture.CreateContext();
        Assert.Equal(FinancialTermsStatus.Revoked, (await evidence.Set<FinancialTermsVersion>().SingleAsync()).Status);
        Assert.Equal(2, await evidence.Set<FinancialTermsNotice>().CountAsync());
    }

    [Fact]
    public async Task ConcurrentProposalsAndAcceptRevokeCommitExactlyOneNoticePerTransition()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var actors = await Setup(api);
        var input = new { effectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3)), requiresAbsenceApproval = true };
        var proposals = await Task.WhenAll(actors.Owner.PostAsJsonAsync(actors.Path, input),
            actors.Owner.PostAsJsonAsync(actors.Path, input));
        var winner = Assert.Single(proposals, x => x.StatusCode == HttpStatusCode.Created);
        Assert.Single(proposals, x => x.StatusCode == HttpStatusCode.Conflict);
        var terms = (await winner.Content.ReadFromJsonAsync<FinancialTermsDto>())!;
        var decisions = await Task.WhenAll(
            actors.Professional.PostAsync($"{actors.Path}/{terms.Id}/aceitar", null),
            actors.Owner.PostAsync($"{actors.Path}/{terms.Id}/revogar", null));
        Assert.Single(decisions, x => x.StatusCode == HttpStatusCode.OK);
        Assert.Single(decisions, x => x.StatusCode == HttpStatusCode.Conflict);
        await using var db = Fixture.CreateContext();
        var stored = await db.Set<FinancialTermsVersion>().SingleAsync();
        Assert.Equal(1, stored.VersionNumber);
        Assert.Contains(stored.Status, new[] { FinancialTermsStatus.Accepted, FinancialTermsStatus.Revoked });
        var notices = await db.Set<FinancialTermsNotice>().ToListAsync();
        Assert.Equal(2, notices.Count);
        Assert.Single(notices, x => x.Kind == FinancialTermsNoticeKind.Proposed && x.RecipientId == actors.ProfessionalId);
        Assert.Single(notices, x => x.Kind == (stored.Status == FinancialTermsStatus.Accepted ?
            FinancialTermsNoticeKind.Accepted : FinancialTermsNoticeKind.Revoked) &&
            x.RecipientId == (stored.Status == FinancialTermsStatus.Accepted ? actors.OwnerId : actors.ProfessionalId));
        Assert.Equal(2, await db.AuditEvents.CountAsync(x => x.ResourceId == terms.Id));
    }

    [Fact]
    public async Task PassingEffectiveDateBlocksAcceptanceButExplicitDeclineAndRevokeReleasePendingSlot()
    {
        var time = new MutableTimeProvider(DateTimeOffset.UtcNow);
        await using var api = new TestApi(Fixture.ConnectionString,
            services => services.AddSingleton(new AgendaClock(time,
                Options.Create(new AgendaOptions { TimeZoneId = "Etc/UTC" }))));
        using var actors = await Setup(api);
        var tomorrow = DateOnly.FromDateTime(time.Now.UtcDateTime).AddDays(1);
        var first = await Propose(actors, tomorrow, true);
        time.Now = new DateTimeOffset(tomorrow.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        var pending = Assert.Single((await actors.Professional.GetFromJsonAsync<FinancialTermsDto[]>(actors.Path))!);
        Assert.False(pending.CanAccept);
        var blocked = await actors.Professional.PostAsync($"{actors.Path}/{first.Id}/aceitar", null);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Equal("TERMOS_VIGENCIA_PASSADA", (await blocked.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("codigo").GetString());
        Assert.Equal(HttpStatusCode.OK,
            (await actors.Professional.PostAsync($"{actors.Path}/{first.Id}/recusar", null)).StatusCode);
        var second = await Propose(actors, tomorrow.AddDays(1), false);
        Assert.Equal(2, second.VersionNumber);
        time.Now = time.Now.AddDays(2);
        Assert.Equal(HttpStatusCode.Conflict,
            (await actors.Professional.PostAsync($"{actors.Path}/{second.Id}/aceitar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await actors.Owner.PostAsync($"{actors.Path}/{second.Id}/revogar", null)).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.False(await db.Set<FinancialTermsVersion>().AnyAsync(x => x.Status == FinancialTermsStatus.Pending));
        Assert.False(await db.Set<FinancialTermsNotice>().AnyAsync(x => x.Kind == FinancialTermsNoticeKind.Accepted));
        Assert.Equal(4, await db.Set<FinancialTermsNotice>().CountAsync());
        Assert.Equal(4, await db.AuditEvents.CountAsync(x => x.Action.StartsWith("TermosFinanceiros.")));
    }

    [Fact]
    public async Task ScheduleAmendmentPreservesConditionsButRejoinedAgreementCannotInheritPriorVersions()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var actors = await Setup(api);
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        var accepted = await Propose(actors, date, true);
        Assert.Equal(HttpStatusCode.OK,
            (await actors.Professional.PostAsync($"{actors.Path}/{accepted.Id}/aceitar", null)).StatusCode);
        var amendmentResponse = await actors.Owner.PostAsJsonAsync(
            $"/api/v2/convites-empresa/empresa/{actors.CompanyId}/profissionais/{actors.ProfessionalId}/alteracao-horarios",
            new { periods = new[] { new { spaceId = actors.SpaceId, dayOfWeek = 1, startsAt = "09:00", endsAt = "16:00" } } });
        Assert.Equal(HttpStatusCode.Created, amendmentResponse.StatusCode);
        var amendment = (await amendmentResponse.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        Assert.Equal(HttpStatusCode.OK, (await actors.Professional.PostAsync(
            $"/api/v2/convites-empresa/{amendment.Id}/aceitar", null)).StatusCode);
        var preserved = (await actors.Professional.GetFromJsonAsync<FinancialTermsDto>(
            $"{actors.Path}/vigente?date={date:yyyy-MM-dd}"))!;
        Assert.Equal(accepted.Id, preserved.Id);
        Assert.True(preserved.BelongsToCurrentAgreement);
        var pending = await Propose(actors, date.AddDays(1), false);
        Assert.Equal(actors.AgreementId, pending.AgreementInvitationId);
        await using (var db = Fixture.CreateContext())
        {
            var membership = await db.VinculosEmpresa.SingleAsync(x => x.Id == actors.MembershipId);
            membership.Estado = EstadoVinculo.Encerrado;
            await db.SaveChangesAsync();
        }
        var rejoined = await Invite(actors.Owner, actors.Professional, actors.CompanyId,
            actors.Email, actors.SpaceId);
        var history = (await actors.Professional.GetFromJsonAsync<FinancialTermsDto[]>(actors.Path))!;
        Assert.Equal(2, history.Length);
        Assert.All(history, x => Assert.False(x.BelongsToCurrentAgreement));
        Assert.All(history, x => Assert.False(x.CanAccept));
        var blocked = await actors.Professional.PostAsync($"{actors.Path}/{pending.Id}/aceitar", null);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Equal("TERMOS_ACORDO_ALTERADO", (await blocked.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("codigo").GetString());
        Assert.Equal(HttpStatusCode.NotFound,
            (await actors.Professional.GetAsync($"{actors.Path}/vigente?date={date:yyyy-MM-dd}")).StatusCode);
        var fresh = await Propose(actors, date, false);
        Assert.Equal(3, fresh.VersionNumber);
        Assert.Equal(rejoined.Id, fresh.AgreementInvitationId);
        Assert.Equal(HttpStatusCode.OK,
            (await actors.Professional.PostAsync($"{actors.Path}/{fresh.Id}/aceitar", null)).StatusCode);
        Assert.Equal(fresh.Id, (await actors.Professional.GetFromJsonAsync<FinancialTermsDto>(
            $"{actors.Path}/vigente?date={date:yyyy-MM-dd}"))!.Id);
        await using (var former = Fixture.CreateContext())
        {
            var membership = await former.VinculosEmpresa.SingleAsync(x => x.Id == actors.MembershipId);
            membership.Papel = PapelVinculo.Atendente;
            await former.SaveChangesAsync();
        }
        Assert.Equal(3, (await actors.Owner.GetFromJsonAsync<FinancialTermsDto[]>(actors.Path))!.Length);
        Assert.Equal(3, (await actors.Professional.GetFromJsonAsync<FinancialTermsDto[]>(actors.Path))!.Length);
        var historicalSelector = (await actors.Professional.GetFromJsonAsync<FinancialTermsMembershipDto[]>(
            $"/api/v2/empresas/{actors.CompanyId}/termos-financeiros/vinculos"))!;
        Assert.Equal("Atendente", Assert.Single(historicalSelector).Role);
        var ownHistory = Assert.Single((await actors.Professional.GetFromJsonAsync<MyFinancialAgreementDto[]>(
            "/api/v2/financeiro/meus-acordos"))!);
        Assert.Equal("Atendente", ownHistory.Role);
        Assert.Equal(3, ownHistory.Versions.Count);
        Assert.All(ownHistory.Versions, x => Assert.False(x.BelongsToCurrentAgreement));
        Assert.Equal(HttpStatusCode.NotFound,
            (await actors.Professional.GetAsync($"{actors.Path}/vigente?date={date:yyyy-MM-dd}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await actors.Professional.PostAsync($"{actors.Path}/{pending.Id}/aceitar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await actors.Owner.PostAsync($"{actors.Path}/{pending.Id}/revogar", null)).StatusCode);
        await using var evidence = Fixture.CreateContext();
        Assert.Equal(3, await evidence.Set<FinancialTermsVersion>().CountAsync());
        Assert.Equal(FinancialTermsStatus.Revoked, (await evidence.Set<FinancialTermsVersion>()
            .SingleAsync(x => x.Id == pending.Id)).Status);
        Assert.Equal(6, await evidence.Set<FinancialTermsNotice>().CountAsync());
    }
}

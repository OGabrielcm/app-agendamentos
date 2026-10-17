using System.Data;
using System.Data.Common;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class ProfessionalAuditTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private const string Scope = "professional-operational-partial";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private sealed record Actor(HttpClient Client, Guid Id, string Email, Guid SessionId) : IDisposable
    {
        public void Dispose() => Client.Dispose();
    }

    private sealed record Graph(Actor Owner, Actor Professional, Guid CompanyId, Guid MembershipId,
        Guid RootId, Guid SpaceId, Guid CustomerId, Guid ServiceId, DateOnly Date) : IDisposable
    {
        public string BookingsPath => $"/api/v2/empresas/{CompanyId}/agendamentos";
        public void Dispose()
        {
            Owner.Dispose();
            Professional.Dispose();
        }
    }

    private sealed record Coverage(IReadOnlyList<string> Included, IReadOnlyList<string> Excluded);
    private sealed record Page(string Scope, Guid EmpresaId, Guid AgreementInvitationId, string TimeZoneId,
        DateTimeOffset QueriedAtUtc, Coverage Coverage, List<Item> Items, string? NextCursor);
    private sealed record Item(Guid Id, string Acao, string RecursoTipo, Guid RecursoId, Guid PessoaAfetadaId,
        Guid AgreementInvitationId, DateTime OcorridoEm, string CategoriaAutor);
    private sealed record SqlRead(string Sql, Guid ContextId, IsolationLevel? Isolation);
    private sealed record SnapshotMode(IsolationLevel Isolation, string ReadOnly);

    private TestApi Api(SqlObserver? observer = null, MutableClock? clock = null) => new(Fixture.ConnectionString, services =>
    {
        if (clock is not null)
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(clock);
        }
        if (observer is null) return;
        services.RemoveAll<IDbContextFactory<AppDbContext>>();
        services.AddSingleton<IDbContextFactory<AppDbContext>>(new ObservedFactory(Fixture.ConnectionString, observer));
        services.RemoveAll<AppDbContext>();
        services.AddScoped(sp => sp.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext());
    });

    private static async Task<Actor> User(TestApi api)
    {
        var (user, email, password) = await api.AccountAsync();
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Add("X-Agenda-Request", "1");
        var token = await api.LoginAsync(client, email, password);
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        var session = Guid.Parse(new JwtSecurityTokenHandler().ReadJwtToken(token).Claims.Single(x => x.Type == "sid").Value);
        return new(client, user.Id, email, session);
    }

    private async Task<Graph> Setup(TestApi api, int dayOffset = 14)
    {
        var owner = await User(api);
        var professional = await User(api);
        var companyResponse = await owner.Client.PostAsJsonAsync("/api/v2/empresas", new { nome = "Auditoria profissional QA" });
        Assert.Equal(HttpStatusCode.Created, companyResponse.StatusCode);
        var company = (await companyResponse.Content.ReadFromJsonAsync<EmpresaDto>())!;
        await using (var db = Fixture.CreateContext())
            await db.Empresas.Where(x => x.Id == company.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.PilotoAtivo, true));
        var spaceResponse = await owner.Client.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos", new { nome = "Sala reservada QA" });
        Assert.Equal(HttpStatusCode.Created, spaceResponse.StatusCode);
        var space = (await spaceResponse.Content.ReadFromJsonAsync<EspacoDto>())!;
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(dayOffset);
        var invitation = await Join(owner, professional, company.Id, space.Id, date);
        var customerResponse = await owner.Client.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/clientes",
            new { name = "Cliente confidencial QA", email = "cliente-confidencial@example.test", mobile = "11987654321" });
        Assert.Equal(HttpStatusCode.Created, customerResponse.StatusCode);
        var customer = (await customerResponse.Content.ReadFromJsonAsync<ContextCustomerDto>())!;
        var serviceResponse = await owner.Client.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/servicos",
            new { name = "Serviço confidencial QA", durationMinutes = 30, price = 987.65m });
        Assert.Equal(HttpStatusCode.Created, serviceResponse.StatusCode);
        var service = (await serviceResponse.Content.ReadFromJsonAsync<ContextServiceDto>())!;
        await using var evidence = Fixture.CreateContext();
        var membership = await evidence.VinculosEmpresa.SingleAsync(x => x.EmpresaId == company.Id && x.UsuarioId == professional.Id);
        return new(owner, professional, company.Id, membership.Id, invitation.Id, space.Id, customer.Id, service.Id, date);
    }

    private static async Task<CompanyInvitationDto> Join(Actor owner, Actor professional, Guid companyId, Guid spaceId, DateOnly date)
    {
        var response = await owner.Client.PostAsJsonAsync($"/api/v2/convites-empresa/empresa/{companyId}", new
        {
            email = professional.Email,
            role = "Profissional",
            periods = new[] { new { spaceId, dayOfWeek = (int)date.DayOfWeek, startsAt = "08:00", endsAt = "16:00" } }
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var invitation = (await response.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        Assert.Equal(HttpStatusCode.OK, (await professional.Client.PostAsync($"/api/v2/convites-empresa/{invitation.Id}/aceitar", null)).StatusCode);
        return invitation;
    }

    private static async Task<CompanyInvitationDto> Amend(Graph graph, string startsAt, string? decision)
    {
        var response = await graph.Owner.Client.PostAsJsonAsync(
            $"/api/v2/convites-empresa/empresa/{graph.CompanyId}/profissionais/{graph.Professional.Id}/alteracao-horarios", new
            {
                periods = new[] { new { spaceId = graph.SpaceId, dayOfWeek = (int)graph.Date.DayOfWeek, startsAt, endsAt = "16:00" } }
            });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var invitation = (await response.Content.ReadFromJsonAsync<CompanyInvitationDto>())!;
        if (decision is not null)
        {
            var client = decision == "revogar" ? graph.Owner.Client : graph.Professional.Client;
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/v2/convites-empresa/{invitation.Id}/{decision}", null)).StatusCode);
        }
        return invitation;
    }

    private static async Task<CompanyBookingDto> Book(Graph graph, string startTime = "10:00", Guid? professionalId = null,
        Guid? spaceId = null)
    {
        var response = await graph.Owner.Client.PostAsJsonAsync(graph.BookingsPath, new
        {
            customerId = graph.CustomerId,
            serviceId = graph.ServiceId,
            professionalId = professionalId ?? graph.Professional.Id,
            spaceId = spaceId ?? graph.SpaceId,
            date = graph.Date,
            startTime
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CompanyBookingDto>())!;
    }

    private static string Route(Guid company, string limit = "50", string? cursor = null) =>
        $"/api/v2/empresas/{company}/auditoria-profissional?limit={limit}" +
        (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}");

    private static async Task<HttpResponseMessage> Get(HttpClient client, string route)
    {
        var response = await client.GetAsync(route);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Contains(response.Headers.Pragma, x => x.Name == "no-cache");
        return response;
    }

    private static async Task<Page> Read(Graph graph, int limit = 50, string? cursor = null)
    {
        var response = (await Get(graph.Professional.Client, Route(graph.CompanyId, limit.ToString(), cursor))).EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<Page>())!;
    }

    private async Task<AuditEvent[]> Events(Graph graph, string action, Guid resource, Guid? actor, DateTime occurredAt,
        int count = 1)
    {
        var rows = Enumerable.Range(0, count).Select(_ => new AuditEvent
        {
            EmpresaId = graph.CompanyId,
            ResourceId = resource,
            ActorId = actor,
            Action = action,
            OccurredAt = occurredAt,
            Reason = "Motivo livre confidencial QA"
        }).ToArray();
        await using var db = Fixture.CreateContext();
        db.AuditEvents.AddRange(rows);
        await db.SaveChangesAsync();
        return rows;
    }

    private async Task<CompanyInvitation> Invitation(Guid id)
    {
        await using var db = Fixture.CreateContext();
        return await db.CompanyInvitations.AsNoTracking().SingleAsync(x => x.Id == id);
    }

    private static async Task AssertFailure(HttpResponseMessage response, HttpStatusCode status, params Guid[] protectedIds)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Contains(response.Headers.Pragma, x => x.Name == "no-cache");
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("\"items\"", body);
        Assert.DoesNotContain("Motivo livre confidencial QA", body);
        foreach (var id in protectedIds) Assert.DoesNotContain(id.ToString(), body);
        if (status == HttpStatusCode.Conflict)
        {
            using var document = JsonDocument.Parse(body);
            Assert.Equal("AUDITORIA_DADOS_INCONSISTENTES", document.RootElement.GetProperty("codigo").GetString());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CurrentProfessionalReadsOwnPartialHistoryWithoutPaidBenefitOrCallerSelectedSubject(bool cookie)
    {
        await using var api = Api();
        using var graph = await Setup(api);
        if (cookie) graph.Professional.Client.DefaultRequestHeaders.Authorization = null;
        await using (var db = Fixture.CreateContext())
            await db.Empresas.Where(x => x.Id == graph.CompanyId).ExecuteUpdateAsync(s =>
                s.SetProperty(x => x.PilotoAtivo, false).SetProperty(x => x.AssinaturaAtiva, false));
        var response = (await Get(graph.Professional.Client, Route(graph.CompanyId) +
            $"&actor={graph.Owner.Id}&professionalId={graph.Owner.Id}&personId={graph.Owner.Id}")).EnsureSuccessStatusCode();
        var page = (await response.Content.ReadFromJsonAsync<Page>())!;
        Assert.Equal(Scope, page.Scope);
        Assert.Equal(graph.CompanyId, page.EmpresaId);
        Assert.Equal(graph.RootId, page.AgreementInvitationId);
        Assert.Equal("Etc/UTC", page.TimeZoneId);
        Assert.InRange(page.QueriedAtUtc, DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(1));
        Assert.Equal(2, page.Items.Count);
        Assert.All(page.Items, x => Assert.Equal(graph.Professional.Id, x.PessoaAfetadaId));
        Assert.Null(page.NextCursor);
        Assert.Equal(new[] { "convites_e_alteracoes_do_acordo_atual", "criacao_de_atendimentos_com_snapshot_da_raiz_atual",
            "propostas_excecao_pontual_m2_contrato_v0_4" }, page.Coverage.Included);
        Assert.Equal(new[] { "transferencias_e_propostas_fora_do_contrato_m2", "demais_transicoes_e_series", "financeiro",
            "clientes_servicos_comunicacoes_e_saidas", "legado_sem_snapshot_e_eventos_desconhecidos" }, page.Coverage.Excluded);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task ThirdPartyCreationIsIncludedWithNeutralAuthorshipAndStrictPrivateProjection()
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        using var graph = await Setup(api);
        var booking = await Book(graph);
        await using (var db = Fixture.CreateContext())
            await db.Users.Where(x => x.Id == graph.Owner.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Nome, "Nome externo confidencial QA"));
        observer.Enabled = true;
        var response = (await Get(graph.Professional.Client, Route(graph.CompanyId))).EnsureSuccessStatusCode();
        observer.Enabled = false;
        var raw = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(raw);
        Assert.Equal(new[] { "agreementInvitationId", "coverage", "empresaId", "items", "nextCursor", "queriedAtUtc", "scope", "timeZoneId" },
            document.RootElement.EnumerateObject().Select(x => x.Name).Order());
        var page = JsonSerializer.Deserialize<Page>(raw, JsonOptions)!;
        Assert.Equal(3, page.Items.Count);
        var creation = Assert.Single(page.Items, x => x.Acao == "AgendamentoEmpresa.Criado");
        Assert.Equal(booking.Id, creation.RecursoId);
        Assert.Equal("atendimento", creation.RecursoTipo);
        Assert.Equal("outra pessoa", creation.CategoriaAutor);
        Assert.Equal("titular", Assert.Single(page.Items, x => x.Acao == "ConviteEmpresa.Accepted").CategoriaAutor);
        Assert.Equal("outra pessoa", Assert.Single(page.Items, x => x.Acao == "ConviteEmpresa.Criado").CategoriaAutor);
        Assert.All(page.Items, item =>
        {
            Assert.Equal(graph.Professional.Id, item.PessoaAfetadaId);
            Assert.Equal(graph.RootId, item.AgreementInvitationId);
        });
        foreach (var item in document.RootElement.GetProperty("items").EnumerateArray())
            Assert.Equal(new[] { "acao", "agreementInvitationId", "categoriaAutor", "id", "ocorridoEm", "pessoaAfetadaId", "recursoId", "recursoTipo" },
                item.EnumerateObject().Select(x => x.Name).Order());
        foreach (var secret in new[] { graph.Owner.Id.ToString(), graph.Owner.Email, graph.Professional.Email,
            graph.CustomerId.ToString(), graph.ServiceId.ToString(), "Nome externo confidencial QA", "Cliente confidencial QA",
            "cliente-confidencial@example.test", "11987654321", "Serviço confidencial QA", "987.65", "98765",
            "Motivo livre confidencial QA", "autorId", "customerId", "professionalId", "price", "rentCents", "commissionPercent",
            "passwordHash", "securityStamp", "tokenHash", "reason", "motivo", "cancellationNote", "recipientEmail" })
            Assert.DoesNotContain(secret, raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(observer.Reads, x => x.Sql.Contains("JOIN \"AspNetUsers\"", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(observer.Reads, x => x.Sql.Contains("\"PriceCents\"") || x.Sql.Contains("\"CommissionPercent\"") ||
            x.Sql.Contains("\"RentCents\"") || x.Sql.Contains("\"FinancialTermsVersions\"") || x.Sql.Contains("\"NotificationJobs\""));
    }

    [Fact]
    public async Task InvitationChainKeepsRootAndIncludesAcceptedDeclinedRevokedAndPendingAmendments()
    {
        await using var api = Api();
        using var graph = await Setup(api);
        var accepted = await Amend(graph, "09:00", "aceitar");
        var declined = await Amend(graph, "09:30", "recusar");
        var revoked = await Amend(graph, "09:30", "revogar");
        var pending = await Amend(graph, "09:30", null);
        var booking = await Book(graph);
        var page = await Read(graph);
        Assert.Equal(graph.RootId, page.AgreementInvitationId);
        Assert.Equal(10, page.Items.Count);
        Assert.Equal("convite", Assert.Single(page.Items, x => x.Acao == "ConviteEmpresa.Criado").RecursoTipo);
        foreach (var id in new[] { accepted.Id, declined.Id, revoked.Id, pending.Id })
        {
            var proposed = Assert.Single(page.Items, x => x.RecursoId == id && x.Acao == "AcordoEmpresa.AlteracaoProposta");
            Assert.Equal("acordo", proposed.RecursoTipo);
            Assert.Equal(graph.RootId, proposed.AgreementInvitationId);
        }
        Assert.Contains(page.Items, x => x.RecursoId == accepted.Id && x.Acao == "AcordoEmpresa.AlteracaoAceita");
        Assert.Contains(page.Items, x => x.RecursoId == declined.Id && x.Acao == "AcordoEmpresa.AlteracaoRecusada");
        Assert.Contains(page.Items, x => x.RecursoId == revoked.Id && x.Acao == "AcordoEmpresa.AlteracaoRevogada");
        Assert.Contains(page.Items, x => x.RecursoId == booking.Id && x.Acao == "AgendamentoEmpresa.Criado");
        await using var evidence = Fixture.CreateContext();
        Assert.Equal(graph.RootId, (await evidence.Set<BookingFinancialSnapshot>().SingleAsync(x => x.BookingId == booking.Id)).AgreementInvitationId);
    }

    [Fact]
    public async Task AcceptedAgreementChainBeyond128InvitationsRetainsRootAndPaginatesAllEvents()
    {
        await using var api = Api();
        using var graph = await Setup(api);
        var invitationIds = new HashSet<Guid> { graph.RootId };
        for (var index = 0; index < 127; index++)
            invitationIds.Add((await Amend(graph, index % 2 == 0 ? "09:00" : "08:00", "aceitar")).Id);

        var before = await Read(graph, 100);
        Assert.Equal(graph.RootId, before.AgreementInvitationId);
        Assert.Equal(100, before.Items.Count);
        Assert.NotNull(before.NextCursor);

        invitationIds.Add((await Amend(graph, "08:00", "aceitar")).Id);
        var items = new List<Item>();
        string? cursor = null;
        var pages = 0;
        do
        {
            var response = await Get(graph.Professional.Client, Route(graph.CompanyId, "100", cursor));
            Assert.True(response.StatusCode == HttpStatusCode.OK,
                $"HTTP {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
            var page = (await response.Content.ReadFromJsonAsync<Page>())!;
            Assert.Equal(graph.RootId, page.AgreementInvitationId);
            items.AddRange(page.Items);
            cursor = page.NextCursor;
            Assert.InRange(++pages, 1, 3);
        } while (cursor is not null);

        Assert.Equal(3, pages);
        Assert.Equal(258, items.Count);
        Assert.Equal(items.Count, items.Select(x => x.Id).Distinct().Count());
        Assert.Equal(invitationIds.Order(), items.Select(x => x.RecursoId).Distinct().Order());
        Assert.All(items, item =>
        {
            Assert.Equal(graph.RootId, item.AgreementInvitationId);
            Assert.Equal(graph.Professional.Id, item.PessoaAfetadaId);
        });
    }

    [Fact]
    public async Task NullActorsAreClassifiedWithoutNamesAndUnknownAuthorshipDoesNotInventAnActor()
    {
        await using var api = Api();
        using var graph = await Setup(api);
        var root = await Invitation(graph.RootId);
        var renewal = (await Events(graph, "ConviteEmpresa.LinkRenovado", graph.RootId, null, root.CreatedAtUtc))[0];
        var pending = await Amend(graph, "09:00", null);
        var invitation = await Invitation(pending.Id);
        await using (var db = Fixture.CreateContext())
            await db.CompanyInvitations.Where(x => x.Id == pending.Id).ExecuteUpdateAsync(s =>
                s.SetProperty(x => x.Status, InvitationStatus.Revoked).SetProperty(x => x.ResolvedAtUtc, invitation.CreatedAtUtc));
        var invalidated = (await Events(graph, "AcordoEmpresa.AlteracaoInvalidadaPelaSaida", pending.Id, null, invitation.CreatedAtUtc))[0];
        var page = await Read(graph);
        Assert.Equal("não registrado", Assert.Single(page.Items, x => x.Id == renewal.Id).CategoriaAutor);
        Assert.Equal("sistema", Assert.Single(page.Items, x => x.Id == invalidated.Id).CategoriaAutor);
    }

    [Fact]
    public async Task ActorOwnershipGrantsAndCurrentAssigneeNeverExposeOtherProfessionalsOrCompanies()
    {
        await using var api = Api();
        using var graph = await Setup(api);
        using var foreign = await Setup(api, 15);
        using var second = await User(api);
        var spaceResponse = await graph.Owner.Client.PostAsJsonAsync($"/api/v2/empresas/{graph.CompanyId}/espacos", new { nome = "Sala segundo QA" });
        var space = (await spaceResponse.Content.ReadFromJsonAsync<EspacoDto>())!;
        var secondRoot = await Join(graph.Owner, second, graph.CompanyId, space.Id, graph.Date);
        var ownBooking = await Book(graph);
        var otherBooking = await Book(graph, "11:00", second.Id, space.Id);
        var foreignBooking = await Book(foreign);
        var root = await Invitation(secondRoot.Id);
        await Events(graph, "ConviteEmpresa.LinkRenovado", secondRoot.Id, graph.Professional.Id, root.CreatedAtUtc);
        var foreignRoot = await Invitation(foreign.RootId);
        await Events(foreign, "ConviteEmpresa.LinkRenovado", foreign.RootId, graph.Professional.Id, foreignRoot.CreatedAtUtc);
        await using (var db = Fixture.CreateContext())
        {
            await db.AuditEvents.Where(x => x.ResourceId == otherBooking.Id || x.ResourceId == foreignBooking.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.ActorId, graph.Professional.Id));
            await db.ContextBookings.Where(x => x.Id == otherBooking.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.ProfessionalId, graph.Professional.Id));
            foreach (var permission in FuncoesEmpresa.Delegaveis)
                db.PermissoesVinculo.Add(new()
                {
                    VinculoId = graph.MembershipId,
                    Funcao = permission,
                    ConcedidaPorId = graph.Owner.Id,
                    ConcedidaEm = DateTime.UtcNow
                });
            await db.SaveChangesAsync();
        }
        var page = await Read(graph);
        Assert.Equal(3, page.Items.Count);
        Assert.Contains(page.Items, x => x.RecursoId == ownBooking.Id);
        Assert.DoesNotContain(page.Items, x => x.RecursoId == otherBooking.Id || x.RecursoId == foreignBooking.Id ||
            x.RecursoId == secondRoot.Id || x.RecursoId == foreign.RootId);
        await AssertFailure(await Get(graph.Professional.Client, Route(foreign.CompanyId)), HttpStatusCode.NotFound, foreignBooking.Id);
        await AssertFailure(await Get(graph.Owner.Client, Route(graph.CompanyId)), HttpStatusCode.NotFound, ownBooking.Id);
    }

    [Fact]
    public async Task ExactCoverageExcludesLegacyUnknownFinancialCatalogProposalsAndAllOtherBookingTransitions()
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        using var graph = await Setup(api);
        var booking = await Book(graph);
        var legacy = await Book(graph, "11:00");
        var unprovable = await Book(graph, "12:00");
        await using (var db = Fixture.CreateContext())
        {
            await db.Set<BookingFinancialSnapshot>().Where(x => x.BookingId == legacy.Id).ExecuteDeleteAsync();
            await db.Set<BookingFinancialSnapshot>().Where(x => x.BookingId == unprovable.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.AgreementInvitationId, (Guid?)null));
        }
        var root = await Invitation(graph.RootId);
        foreach (var action in new[] { "AgendamentoEmpresa.Transferido", "AgendamentoEmpresa.Remarcado", "AgendamentoEmpresa.Cancelado",
            "AgendamentoEmpresa.Concluido", "AgendamentoEmpresa.NaoCompareceu", "AgendamentoEmpresa.SimultaneidadeConfirmada",
            "SerieEmpresa.Criada", "SerieEmpresa.Cancelada", "PropostaAtendimento.Criada", "PropostaAtendimento.AceitaPeloCliente",
            "PropostaAtendimento.RecusadaPeloCliente", "PropostaAtendimento.Expirada", "PropostaAtendimento.Revogada",
            "TermosFinanceiros.Propostos", "TermosFinanceiros.Aceitos", "Recebimento.Criado", "ClienteContextual.Criado",
            "ServicoContextual.Atualizado", "Comunicacao.FalhaPersistente", "VinculoEmpresa.Encerrado", "AgendamentoEmpresa.CriadoExtra",
            "agendamentoempresa.Criado", "AgendamentoEmpresa.Criado ", "Evento.Desconhecido" })
            await Events(graph, action, booking.Id, graph.Professional.Id, root.ResolvedAtUtc!.Value);
        observer.Enabled = true;
        var page = await Read(graph);
        observer.Enabled = false;
        Assert.Equal(3, page.Items.Count);
        Assert.Contains(page.Items, x => x.RecursoId == booking.Id);
        Assert.DoesNotContain(page.Items, x => x.RecursoId == legacy.Id || x.RecursoId == unprovable.Id);
        Assert.DoesNotContain(observer.Reads, x => x.Sql.Contains("\"PropostasMudancaAtendimento\"") ||
            x.Sql.Contains("\"FinancialTermsVersions\"") || x.Sql.Contains("\"PriceCents\"") || x.Sql.Contains("\"RentCents\""));
    }

    [Fact]
    public async Task ActualClientAcceptedAToBToATransfersKeepOnlyOriginalCreationForA()
    {
        await using var api = Api();
        using var graph = await Setup(api);
        using var second = await User(api);
        var spaceResponse = await graph.Owner.Client.PostAsJsonAsync($"/api/v2/empresas/{graph.CompanyId}/espacos", new { nome = "Sala transferência QA" });
        var space = (await spaceResponse.Content.ReadFromJsonAsync<EspacoDto>())!;
        await Join(graph.Owner, second, graph.CompanyId, space.Id, graph.Date);
        var booking = await Book(graph);
        var path = $"{graph.BookingsPath}/{booking.Id}/propostas";
        using var customer = api.CreateClient();
        var linkResponse = await graph.Owner.Client.PostAsync($"{graph.BookingsPath}/{booking.Id}/link-cliente", null);
        var link = (await linkResponse.Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        Assert.Equal(HttpStatusCode.Created, (await graph.Owner.Client.PostAsJsonAsync(path, new
        { date = graph.Date, startTime = "11:00", professionalId = second.Id, spaceId = space.Id })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await customer.PostAsJsonAsync("/api/v2/cliente/atendimento/proposta/aceitar", new { link.Token })).StatusCode);
        var forA = await Read(graph);
        Assert.Equal(3, forA.Items.Count);
        Assert.Contains(forA.Items, x => x.RecursoId == booking.Id && x.Acao == "AgendamentoEmpresa.Criado");
        var forB = (await (await Get(second.Client, Route(graph.CompanyId))).Content.ReadFromJsonAsync<Page>())!;
        Assert.Equal(2, forB.Items.Count);
        Assert.DoesNotContain(forB.Items, x => x.RecursoId == booking.Id);
        Assert.Equal(HttpStatusCode.Created, (await graph.Owner.Client.PostAsJsonAsync(path, new
        { date = graph.Date, startTime = "12:00", professionalId = graph.Professional.Id, spaceId = graph.SpaceId })).StatusCode);
        var returnLinkResponse = await graph.Owner.Client.PostAsync($"{graph.BookingsPath}/{booking.Id}/link-cliente", null);
        var returnLink = (await returnLinkResponse.Content.ReadFromJsonAsync<CustomerBookingLinkDto>())!;
        Assert.Equal(HttpStatusCode.OK, (await customer.PostAsJsonAsync("/api/v2/cliente/atendimento/proposta/aceitar", new { returnLink.Token })).StatusCode);
        var returned = await Read(graph);
        Assert.Equal(forA.Items.Select(x => x.Id), returned.Items.Select(x => x.Id));
        await using var evidence = Fixture.CreateContext();
        Assert.Equal(graph.Professional.Id, (await evidence.ContextBookings.SingleAsync(x => x.Id == booking.Id)).ProfessionalId);
        Assert.Equal(2, await evidence.BookingChangeProposals.CountAsync(x => x.BookingId == booking.Id && x.Status == BookingProposalStatus.Accepted));
    }

    [Theory]
    [InlineData("ended")]
    [InlineData("pending")]
    [InlineData("attendant")]
    [InlineData("no-agreement")]
    public async Task CurrentActiveProfessionalAgreementIsRequiredDespiteAllGrants(string mutation)
    {
        await using var api = Api();
        using var graph = await Setup(api);
        var booking = await Book(graph);
        await using (var db = Fixture.CreateContext())
        {
            foreach (var permission in FuncoesEmpresa.Delegaveis)
                db.PermissoesVinculo.Add(new()
                {
                    VinculoId = graph.MembershipId,
                    Funcao = permission,
                    ConcedidaPorId = graph.Owner.Id,
                    ConcedidaEm = DateTime.UtcNow
                });
            await db.SaveChangesAsync();
            var members = db.VinculosEmpresa.Where(x => x.Id == graph.MembershipId);
            switch (mutation)
            {
                case "ended": await members.ExecuteUpdateAsync(s => s.SetProperty(x => x.Estado, EstadoVinculo.Encerrado)); break;
                case "pending": await members.ExecuteUpdateAsync(s => s.SetProperty(x => x.Estado, EstadoVinculo.Pendente)); break;
                case "attendant": await members.ExecuteUpdateAsync(s => s.SetProperty(x => x.Papel, PapelVinculo.Atendente)); break;
                default: await members.ExecuteUpdateAsync(s => s.SetProperty(x => x.AcceptedInvitationId, (Guid?)null)); break;
            }
        }
        await AssertFailure(await Get(graph.Professional.Client, Route(graph.CompanyId)), HttpStatusCode.NotFound, booking.Id);
    }

    [Fact]
    public async Task ReentryReusesMembershipButRequiresNewRootAndRejectsOldCursorAndBookingProof()
    {
        await using var api = Api();
        using var graph = await Setup(api);
        var oldBooking = await Book(graph);
        var first = await Read(graph, 1);
        Assert.NotNull(first.NextCursor);
        await using (var db = Fixture.CreateContext())
            await db.VinculosEmpresa.Where(x => x.Id == graph.MembershipId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Estado, EstadoVinculo.Encerrado));
        await AssertFailure(await Get(graph.Professional.Client, Route(graph.CompanyId)), HttpStatusCode.NotFound, oldBooking.Id);
        Assert.Equal(HttpStatusCode.OK, (await graph.Owner.Client.PutAsync($"{graph.BookingsPath}/{oldBooking.Id}/cancelar", null)).StatusCode);
        var newInvitation = await Join(graph.Owner, graph.Professional, graph.CompanyId, graph.SpaceId, graph.Date);
        Assert.NotEqual(graph.RootId, newInvitation.Id);
        var newBooking = await Book(graph, "11:00");
        await using (var evidence = Fixture.CreateContext())
            Assert.Equal(graph.MembershipId, (await evidence.VinculosEmpresa.SingleAsync(x => x.EmpresaId == graph.CompanyId &&
                x.UsuarioId == graph.Professional.Id)).Id);
        await AssertFailure(await Get(graph.Professional.Client, Route(graph.CompanyId, "1", first.NextCursor)), HttpStatusCode.BadRequest, oldBooking.Id);
        var page = await Read(graph);
        Assert.Equal(newInvitation.Id, page.AgreementInvitationId);
        Assert.Equal(3, page.Items.Count);
        Assert.All(page.Items, x => Assert.Equal(newInvitation.Id, x.AgreementInvitationId));
        Assert.Contains(page.Items, x => x.RecursoId == newBooking.Id);
        Assert.DoesNotContain(page.Items, x => x.RecursoId == oldBooking.Id || x.RecursoId == graph.RootId);
    }

    [Theory]
    [InlineData("head-status")]
    [InlineData("head-role")]
    [InlineData("head-person")]
    [InlineData("head-company")]
    [InlineData("head-unknown-status")]
    [InlineData("head-unknown-role")]
    [InlineData("cycle")]
    [InlineData("resolved-before-created")]
    [InlineData("resolved-future")]
    [InlineData("creation-event")]
    [InlineData("acceptance-event")]
    [InlineData("renewal-before-creation")]
    [InlineData("renewal-after-decision")]
    public async Task CorruptInvitationReferenceOrEventTimeRejectsWholePage(string corruption)
    {
        await using var api = Api();
        using var graph = await Setup(api);
        using var other = await Setup(api, 15);
        var root = await Invitation(graph.RootId);
        await using (var db = Fixture.CreateContext())
        {
            var invitation = db.CompanyInvitations.Where(x => x.Id == graph.RootId);
            switch (corruption)
            {
                case "head-status": await invitation.ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, InvitationStatus.Declined)); break;
                case "head-role": await invitation.ExecuteUpdateAsync(s => s.SetProperty(x => x.Role, PapelVinculo.Atendente)); break;
                case "head-person": await invitation.ExecuteUpdateAsync(s => s.SetProperty(x => x.InviteeId, other.Professional.Id)); break;
                case "head-company": await invitation.ExecuteUpdateAsync(s => s.SetProperty(x => x.CompanyId, other.CompanyId)); break;
                case "head-unknown-status":
                    await db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE \"ConvitesEmpresa\" SET \"Status\" = 'Unrecognized' WHERE \"Id\" = {graph.RootId}"); break;
                case "head-unknown-role":
                    await db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE \"ConvitesEmpresa\" SET \"Role\" = 'Unrecognized' WHERE \"Id\" = {graph.RootId}"); break;
                case "cycle": await invitation.ExecuteUpdateAsync(s => s.SetProperty(x => x.ReplacesInvitationId, graph.RootId)); break;
                case "resolved-before-created": await invitation.ExecuteUpdateAsync(s => s.SetProperty(x => x.ResolvedAtUtc, root.CreatedAtUtc.AddSeconds(-1))); break;
                case "resolved-future": await invitation.ExecuteUpdateAsync(s => s.SetProperty(x => x.ResolvedAtUtc, DateTime.UtcNow.AddHours(1))); break;
                case "creation-event":
                    await db.AuditEvents.Where(x => x.ResourceId == graph.RootId && x.Action == "ConviteEmpresa.Criado")
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.OccurredAt, root.CreatedAtUtc.AddSeconds(-1))); break;
                case "acceptance-event":
                    await db.AuditEvents.Where(x => x.ResourceId == graph.RootId && x.Action == "ConviteEmpresa.Accepted")
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.OccurredAt, root.ResolvedAtUtc!.Value.AddSeconds(-1))); break;
                case "renewal-after-decision":
                    db.AuditEvents.Add(new()
                    {
                        EmpresaId = graph.CompanyId,
                        ResourceId = graph.RootId,
                        Action = "ConviteEmpresa.LinkRenovado",
                        OccurredAt = DateTime.UtcNow
                    }); await db.SaveChangesAsync(); break;
                default:
                    db.AuditEvents.Add(new()
                    {
                        EmpresaId = graph.CompanyId,
                        ResourceId = graph.RootId,
                        Action = "ConviteEmpresa.LinkRenovado",
                        OccurredAt = root.CreatedAtUtc.AddSeconds(-1)
                    }); await db.SaveChangesAsync(); break;
            }
        }
        await AssertFailure(await Get(graph.Professional.Client, Route(graph.CompanyId, "1")), HttpStatusCode.Conflict, graph.RootId);
    }

    [Theory]
    [InlineData("snapshot-company")]
    [InlineData("snapshot-membership")]
    [InlineData("snapshot-root")]
    [InlineData("snapshot-person")]
    [InlineData("booking-company")]
    [InlineData("booking-customer")]
    [InlineData("booking-service")]
    [InlineData("booking-space")]
    [InlineData("capture-not-creation")]
    [InlineData("capture-before-root")]
    [InlineData("event-before-capture")]
    [InlineData("event-future")]
    public async Task CorruptImmutableBookingProofRejectsEvenAnOlderEventOutsideRequestedPage(string corruption)
    {
        await using var api = Api();
        using var graph = await Setup(api);
        using var other = await Setup(api, 15);
        var booking = await Book(graph);
        var root = await Invitation(graph.RootId);
        await using (var db = Fixture.CreateContext())
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            var bookingIdentityCorruption = corruption is "booking-company" or "booking-customer";
            if (bookingIdentityCorruption) await CustomerIdentityTestGuards.SetBookingGuardsAsync(db, false);
            var snapshot = await db.Set<BookingFinancialSnapshot>().AsNoTracking().SingleAsync(x => x.BookingId == booking.Id);
            var snapshots = db.Set<BookingFinancialSnapshot>().Where(x => x.BookingId == booking.Id);
            switch (corruption)
            {
                case "snapshot-company": await snapshots.ExecuteUpdateAsync(s => s.SetProperty(x => x.CompanyId, other.CompanyId)); break;
                case "snapshot-membership": await snapshots.ExecuteUpdateAsync(s => s.SetProperty(x => x.MembershipId, other.MembershipId)); break;
                case "snapshot-root": await snapshots.ExecuteUpdateAsync(s => s.SetProperty(x => x.AgreementInvitationId, other.RootId)); break;
                case "snapshot-person": await snapshots.ExecuteUpdateAsync(s => s.SetProperty(x => x.OriginalProfessionalId, other.Professional.Id)); break;
                case "booking-company":
                    await db.ContextBookings.Where(x => x.Id == booking.Id)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.CompanyId, other.CompanyId)); break;
                case "booking-customer":
                    await db.ContextBookings.Where(x => x.Id == booking.Id)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.CustomerId, other.CustomerId)); break;
                case "booking-service":
                    await db.ContextBookings.Where(x => x.Id == booking.Id)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.ServiceId, other.ServiceId)); break;
                case "booking-space":
                    await db.ContextBookings.Where(x => x.Id == booking.Id)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.SpaceId, other.SpaceId)); break;
                case "capture-not-creation": await snapshots.ExecuteUpdateAsync(s => s.SetProperty(x => x.CapturedAtUtc, snapshot.CapturedAtUtc.AddSeconds(-1))); break;
                case "capture-before-root":
                    var before = root.CreatedAtUtc.AddSeconds(-1);
                    await snapshots.ExecuteUpdateAsync(s => s.SetProperty(x => x.CapturedAtUtc, before));
                    await db.ContextBookings.Where(x => x.Id == booking.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.CreatedAtUtc, before));
                    break;
                case "event-before-capture":
                    await db.AuditEvents.Where(x => x.ResourceId == booking.Id && x.Action == "AgendamentoEmpresa.Criado")
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.OccurredAt, snapshot.CapturedAtUtc.AddSeconds(-1))); break;
                default:
                    await db.AuditEvents.Where(x => x.ResourceId == booking.Id && x.Action == "AgendamentoEmpresa.Criado")
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.OccurredAt, DateTime.UtcNow.AddHours(1))); break;
            }
            if (bookingIdentityCorruption) await CustomerIdentityTestGuards.SetBookingGuardsAsync(db, true);
            await transaction.CommitAsync();
        }
        await Book(graph, "11:00");
        await AssertFailure(await Get(graph.Professional.Client, Route(graph.CompanyId, "1")), HttpStatusCode.Conflict, booking.Id);
    }

    [Fact]
    public async Task TiedPaginationVisitsEveryEventExactlyOnceAndRefreshSeesNewerInsertion()
    {
        await using var api = Api();
        using var graph = await Setup(api);
        var root = await Invitation(graph.RootId);
        await Events(graph, "ConviteEmpresa.LinkRenovado", graph.RootId, graph.Owner.Id, root.ResolvedAtUtc!.Value, 135);
        await using var before = Fixture.CreateContext();
        var expected = await before.AuditEvents.Where(x => x.ResourceId == graph.RootId).OrderByDescending(x => x.OccurredAt)
            .ThenByDescending(x => x.Id).Select(x => x.Id).ToArrayAsync();
        var first = (await (await Get(graph.Professional.Client,
            $"/api/v2/empresas/{graph.CompanyId}/auditoria-profissional")).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<Page>())!;
        Assert.Equal(50, first.Items.Count);
        Assert.NotNull(first.NextCursor);
        var newestBooking = await Book(graph);
        var newest = await before.AuditEvents.AsNoTracking().SingleAsync(x => x.ResourceId == newestBooking.Id &&
            x.Action == "AgendamentoEmpresa.Criado");
        var seen = first.Items.Select(x => x.Id).ToList();
        var cursors = new HashSet<string>();
        var cursor = first.NextCursor;
        while (cursor is not null)
        {
            Assert.True(cursors.Add(cursor));
            Assert.InRange(cursors.Count, 1, 3);
            var page = await Read(graph, cursor: cursor);
            Assert.InRange(page.Items.Count, 1, 50);
            seen.AddRange(page.Items.Select(x => x.Id));
            cursor = page.NextCursor;
        }
        Assert.Equal(expected, seen);
        Assert.Equal(expected.Length, seen.Distinct().Count());
        Assert.DoesNotContain(newest.Id, seen);
        Assert.Equal(newest.Id, (await Read(graph)).Items[0].Id);
        Assert.Equal(100, (await Read(graph, 100)).Items.Count);
        Assert.Single((await Read(graph, 1)).Items);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("101")]
    [InlineData("2147483648")]
    [InlineData("not-a-number")]
    public async Task InvalidLimitReturnsNoPage(string limit)
    {
        await using var api = Api();
        using var graph = await Setup(api);
        await AssertFailure(await Get(graph.Professional.Client, Route(graph.CompanyId, limit)), HttpStatusCode.BadRequest, graph.RootId);
    }

    [Fact]
    public async Task CursorRejectsForeignPersonCompanyRootScopeVersionAndMalformedPosition()
    {
        await using var api = Api();
        using var graph = await Setup(api);
        using var other = await Setup(api, 15);
        var first = await Read(graph, 1);
        Assert.NotNull(first.NextCursor);
        await AssertFailure(await Get(other.Professional.Client, Route(other.CompanyId, "1", first.NextCursor)), HttpStatusCode.BadRequest);
        using var second = await User(api);
        var spaceResponse = await graph.Owner.Client.PostAsJsonAsync($"/api/v2/empresas/{graph.CompanyId}/espacos", new { nome = "Sala cursor QA" });
        var space = (await spaceResponse.Content.ReadFromJsonAsync<EspacoDto>())!;
        await Join(graph.Owner, second, graph.CompanyId, space.Id, graph.Date);
        await AssertFailure(await Get(second.Client, Route(graph.CompanyId, "1", first.NextCursor)), HttpStatusCode.BadRequest);
        var decoded = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(first.NextCursor!));
        var invalid = new List<string> { "not-a-cursor!", "e30", new string('A', 2048),
            WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(decoded.Replace(Scope, "personal-operational", StringComparison.Ordinal))),
            WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes("2" + decoded[1..])),
            WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(decoded + "|extra")) };
        foreach (var (index, value) in new[] { (2, other.Professional.Id.ToString("N")), (3, other.CompanyId.ToString("N")),
            (4, other.RootId.ToString("N")), (5, "-1"), (5, "3155378976000000000"), (5, "not-a-number"),
            (6, "invalid-id"), (6, Guid.Empty.ToString("N")) })
        {
            var parts = decoded.Split('|');
            parts[index] = value;
            invalid.Add(WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(string.Join('|', parts))));
        }
        foreach (var cursor in invalid)
            await AssertFailure(await Get(graph.Professional.Client, Route(graph.CompanyId, "1", cursor)), HttpStatusCode.BadRequest, graph.RootId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnonymousInvalidAndRevokedBearerOrCookieHaveNoCacheableAuditBody(bool cookie)
    {
        await using var api = Api();
        using var graph = await Setup(api);
        using var anonymous = api.CreateClient();
        await AssertFailure(await Get(anonymous, Route(graph.CompanyId)), HttpStatusCode.Unauthorized);
        anonymous.DefaultRequestHeaders.Authorization = new("Bearer", "invalid-token");
        await AssertFailure(await Get(anonymous, Route(graph.CompanyId)), HttpStatusCode.Unauthorized);
        anonymous.DefaultRequestHeaders.Authorization = null;
        anonymous.DefaultRequestHeaders.Add("Cookie", "AgendaSession=invalid-secret");
        await AssertFailure(await Get(anonymous, Route(graph.CompanyId)), HttpStatusCode.Unauthorized);
        if (cookie) graph.Professional.Client.DefaultRequestHeaders.Authorization = null;
        await using (var db = Fixture.CreateContext())
            await db.BrowserSessions.Where(x => x.Id == graph.Professional.SessionId).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, DateTime.UtcNow));
        await AssertFailure(await Get(graph.Professional.Client, Route(graph.CompanyId)), HttpStatusCode.Unauthorized, graph.RootId);
    }

    [Theory]
    [InlineData("session", false)]
    [InlineData("session", true)]
    [InlineData("stamp", false)]
    [InlineData("stamp", true)]
    [InlineData("disabled", false)]
    [InlineData("disabled", true)]
    [InlineData("pending", false)]
    [InlineData("pending", true)]
    [InlineData("manager", false)]
    [InlineData("manager", true)]
    public async Task FreshConnectionRejectsCredentialChangedAfterSnapshotEvents(string mutation, bool cookie)
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        using var graph = await Setup(api);
        var booking = await Book(graph);
        if (cookie) graph.Professional.Client.DefaultRequestHeaders.Authorization = null;
        observer.AfterSnapshotEvents = async () =>
        {
            await using var db = Fixture.CreateContext();
            var users = db.Users.Where(x => x.Id == graph.Professional.Id);
            switch (mutation)
            {
                case "stamp": await users.ExecuteUpdateAsync(s => s.SetProperty(x => x.SecurityStamp, Guid.NewGuid().ToString("N"))); break;
                case "disabled": await users.ExecuteUpdateAsync(s => s.SetProperty(x => x.AccessEnabled, false)); break;
                case "pending": await users.ExecuteUpdateAsync(s => s.SetProperty(x => x.PendingInvitation, true)); break;
                case "manager": await users.ExecuteUpdateAsync(s => s.SetProperty(x => x.CanManageUsers, true)); break;
                default:
                    await db.BrowserSessions.Where(x => x.Id == graph.Professional.SessionId)
                        .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, DateTime.UtcNow));
                    db.BrowserSessions.Add(new()
                    {
                        UserId = graph.Professional.Id,
                        TokenHash = AccountSecrets.Hash(AccountSecrets.Create())!,
                        SecurityStamp = (await db.Users.SingleAsync(x => x.Id == graph.Professional.Id)).SecurityStamp!,
                        ExpiresAt = DateTime.UtcNow.AddHours(1)
                    });
                    await db.SaveChangesAsync();
                    break;
            }
        };
        observer.Enabled = true;
        var response = await Get(graph.Professional.Client, Route(graph.CompanyId));
        observer.Enabled = false;
        Assert.True(observer.Invoked);
        await AssertFailure(response, HttpStatusCode.Unauthorized, booking.Id);
        AssertFreshCredential(observer);
    }

    [Theory]
    [InlineData("ended", false)]
    [InlineData("ended", true)]
    [InlineData("pending", false)]
    [InlineData("pending", true)]
    [InlineData("attendant", false)]
    [InlineData("attendant", true)]
    [InlineData("no-agreement", false)]
    [InlineData("no-agreement", true)]
    [InlineData("new-root", false)]
    [InlineData("new-root", true)]
    public async Task FreshConnectionRejectsMembershipRoleOrRootChangedDuringSnapshot(string mutation, bool cookie)
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        using var graph = await Setup(api);
        var booking = await Book(graph);
        if (cookie) graph.Professional.Client.DefaultRequestHeaders.Authorization = null;
        observer.AfterSnapshotEvents = async () =>
        {
            await using var db = Fixture.CreateContext();
            var members = db.VinculosEmpresa.Where(x => x.Id == graph.MembershipId);
            switch (mutation)
            {
                case "ended": await members.ExecuteUpdateAsync(s => s.SetProperty(x => x.Estado, EstadoVinculo.Encerrado)); break;
                case "pending": await members.ExecuteUpdateAsync(s => s.SetProperty(x => x.Estado, EstadoVinculo.Pendente)); break;
                case "attendant": await members.ExecuteUpdateAsync(s => s.SetProperty(x => x.Papel, PapelVinculo.Atendente)); break;
                case "no-agreement": await members.ExecuteUpdateAsync(s => s.SetProperty(x => x.AcceptedInvitationId, (Guid?)null)); break;
                default:
                    var now = DateTime.UtcNow;
                    var reentry = new CompanyInvitation
                    {
                        CompanyId = graph.CompanyId,
                        InviteeId = graph.Professional.Id,
                        Role = PapelVinculo.Profissional,
                        Status = InvitationStatus.Accepted,
                        CreatedAtUtc = now,
                        ResolvedAtUtc = now,
                        ExpiresAtUtc = now.AddDays(7)
                    };
                    db.CompanyInvitations.Add(reentry);
                    await db.SaveChangesAsync();
                    await members.ExecuteUpdateAsync(s => s.SetProperty(x => x.AcceptedInvitationId, reentry.Id));
                    break;
            }
        };
        observer.Enabled = true;
        var response = await Get(graph.Professional.Client, Route(graph.CompanyId));
        observer.Enabled = false;
        Assert.True(observer.Invoked);
        await AssertFailure(response, HttpStatusCode.NotFound, booking.Id);
        AssertFreshCredential(observer);
    }

    [Fact]
    public async Task WeeklyAmendmentDuringReadKeepsSameRootAndFreshValidationAllowsDelivery()
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        using var graph = await Setup(api);
        var original = await Read(graph);
        observer.AfterSnapshotEvents = async () =>
        {
            observer.Enabled = false;
            try { await Amend(graph, "09:00", "aceitar"); }
            finally { observer.Enabled = true; }
        };
        observer.Enabled = true;
        var page = await Read(graph);
        observer.Enabled = false;
        Assert.True(observer.Invoked);
        Assert.Equal(graph.RootId, page.AgreementInvitationId);
        Assert.Equal(original.Items.Select(x => x.Id), page.Items.Select(x => x.Id));
        AssertFreshCredential(observer);
        var refreshed = await Read(graph);
        Assert.Equal(graph.RootId, refreshed.AgreementInvitationId);
        Assert.Equal(4, refreshed.Items.Count);
    }

    [Fact]
    public async Task BearerExpirationDuringReadPreventsDelivery()
    {
        var observer = new SqlObserver();
        var clock = new MutableClock(DateTimeOffset.UtcNow);
        await using var api = Api(observer, clock);
        using var graph = await Setup(api);
        observer.AfterSnapshotEvents = () => { clock.Now = clock.Now.AddDays(1); return Task.CompletedTask; };
        observer.Enabled = true;
        var response = await Get(graph.Professional.Client, Route(graph.CompanyId));
        observer.Enabled = false;
        Assert.True(observer.Invoked);
        await AssertFailure(response, HttpStatusCode.Unauthorized, graph.RootId);
        AssertFreshCredential(observer);
    }

    [Fact]
    public async Task RepeatableReadKeepsCreationProofCoherentAndNextRequestDetectsLaterCorruption()
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        using var graph = await Setup(api);
        using var other = await Setup(api, 15);
        var booking = await Book(graph);
        observer.AfterSnapshotEvents = async () =>
        {
            await using var db = Fixture.CreateContext();
            await db.Set<BookingFinancialSnapshot>().Where(x => x.BookingId == booking.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.MembershipId, other.MembershipId));
        };
        observer.Enabled = true;
        var page = await Read(graph);
        observer.Enabled = false;
        Assert.True(observer.Invoked);
        Assert.Contains(page.Items, x => x.RecursoId == booking.Id);
        AssertFreshCredential(observer);
        AssertSnapshotModes(observer);
        await AssertFailure(await Get(graph.Professional.Client, Route(graph.CompanyId)), HttpStatusCode.Conflict, booking.Id);
    }

    [Fact]
    public async Task ReadonlySqlAndWholeDatabaseInventoryProveAuditDoesNotWrite()
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        using var graph = await Setup(api);
        await Book(graph);
        var inventory = await Inventory();
        observer.Enabled = true;
        var response = (await Get(graph.Professional.Client, Route(graph.CompanyId, "1"))).EnsureSuccessStatusCode();
        observer.Enabled = false;
        Assert.False(response.Headers.Contains("Set-Cookie"));
        Assert.Contains(observer.Commands, x => x.Trim().Equals("SET TRANSACTION READ ONLY", StringComparison.OrdinalIgnoreCase));
        Assert.All(observer.Commands, sql => Assert.True(sql.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase) ||
            sql.Trim().Equals("SET TRANSACTION READ ONLY", StringComparison.OrdinalIgnoreCase), sql));
        AssertSnapshotModes(observer);
        AssertFreshCredential(observer);
        Assert.Equal(inventory, await Inventory());
    }

    private static void AssertSnapshotModes(SqlObserver observer)
    {
        Assert.NotEmpty(observer.SnapshotModes);
        Assert.All(observer.SnapshotModes, mode =>
        {
            Assert.Equal(IsolationLevel.RepeatableRead, mode.Isolation);
            Assert.Equal("on", mode.ReadOnly);
        });
    }

    private static void AssertFreshCredential(SqlObserver observer)
    {
        var events = observer.Reads.FindLastIndex(x => x.Sql.Contains("\"AuditEvents\""));
        Assert.True(events >= 0);
        var snapshot = observer.Reads[events];
        var final = observer.Reads.Skip(events + 1).Last(x => x.Sql.Contains("\"AspNetUsers\""));
        Assert.NotEqual(snapshot.ContextId, final.ContextId);
        Assert.Contains("\"SecurityStamp\"", final.Sql);
        Assert.Contains("\"AccessEnabled\"", final.Sql);
        Assert.Contains("\"PendingInvitation\"", final.Sql);
        Assert.Contains("\"CanManageUsers\"", final.Sql);
        Assert.DoesNotContain(observer.Commands, sql => sql.TrimStart().StartsWith("INSERT", StringComparison.OrdinalIgnoreCase) ||
            sql.TrimStart().StartsWith("UPDATE", StringComparison.OrdinalIgnoreCase) || sql.TrimStart().StartsWith("DELETE", StringComparison.OrdinalIgnoreCase));
    }

    private async Task<KeyValuePair<string, string>[]> Inventory()
    {
        await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync();
        var tables = new List<string>();
        await using (var command = new NpgsqlCommand("SELECT table_name FROM information_schema.tables WHERE table_schema = 'public' AND table_type = 'BASE TABLE' ORDER BY table_name", connection))
        await using (var reader = await command.ExecuteReaderAsync())
            while (await reader.ReadAsync()) tables.Add(reader.GetString(0));
        var inventory = new List<KeyValuePair<string, string>>();
        foreach (var table in tables)
        {
            var quoted = '"' + table.Replace("\"", "\"\"") + '"';
            await using var command = new NpgsqlCommand($"SELECT md5(COALESCE(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text)::text, '[]')) FROM {quoted} t", connection);
            inventory.Add(new(table, (string)(await command.ExecuteScalarAsync())!));
        }
        return inventory.ToArray();
    }

    private sealed class MutableClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class ObservedFactory(string connection, SqlObserver observer) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connection).AddInterceptors(observer).Options);
        public Task<AppDbContext> CreateDbContextAsync(CancellationToken ct = default) => Task.FromResult(CreateDbContext());
    }

    private sealed class SqlObserver : DbCommandInterceptor
    {
        private int _invoked;
        public bool Enabled { get; set; }
        public bool Invoked => _invoked == 1;
        public List<string> Commands { get; } = [];
        public List<SqlRead> Reads { get; } = [];
        public List<SnapshotMode> SnapshotModes { get; } = [];
        public Func<Task>? AfterSnapshotEvents { get; set; }

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            if (!Enabled) return result;
            Commands.Add(command.CommandText);
            Reads.Add(new(command.CommandText, eventData.Context!.ContextId.InstanceId, command.Transaction?.IsolationLevel));
            if (command.Transaction is not null)
            {
                await using var probe = command.Connection!.CreateCommand();
                probe.Transaction = command.Transaction;
                probe.CommandText = "SELECT current_setting('transaction_read_only')";
                SnapshotModes.Add(new(command.Transaction.IsolationLevel, (string)(await probe.ExecuteScalarAsync(ct))!));
            }
            return result;
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
        {
            if (Enabled) Commands.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }

        public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<object> result, CancellationToken ct = default)
        {
            if (Enabled) Commands.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }

        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command,
            CommandExecutedEventData eventData, DbDataReader result, CancellationToken ct = default)
        {
            if (Enabled && command.Transaction?.IsolationLevel == IsolationLevel.RepeatableRead &&
                command.CommandText.Contains("\"AuditEvents\"") && AfterSnapshotEvents is not null &&
                Interlocked.Exchange(ref _invoked, 1) == 0) await AfterSnapshotEvents();
            return result;
        }
    }
}

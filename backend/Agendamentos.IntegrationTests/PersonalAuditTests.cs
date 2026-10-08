using System.Data;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Communications;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class PersonalAuditTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private const string Endpoint = "/api/v2/particular/auditoria";
    private static readonly DateTime OccurredAt = new(2030, 1, 2, 10, 0, 0, DateTimeKind.Utc);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private TestApi Api(SqlObserver? observer = null, TimeProvider? clock = null) => new(Fixture.ConnectionString, services =>
    {
        if (clock is not null)
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton(clock);
        }
        if (observer is null) return;
        services.RemoveAll<IDbContextFactory<AppDbContext>>();
        services.AddSingleton<IDbContextFactory<AppDbContext>>(new ObservedFactory(Fixture.ConnectionString, observer));
        services.RemoveAll<AppDbContext>();
        services.AddScoped(sp => sp.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext());
    });

    private static async Task<(HttpClient Client, Guid Id)> Account(TestApi api, bool browser = false)
    {
        var (user, email, password) = await api.AccountAsync();
        var client = api.CreateClient();
        if (browser) client.DefaultRequestHeaders.Add("X-Agenda-Request", "1");
        client.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(client, email, password));
        return (client, user.Id);
    }

    private static string Route(int? limit = null, string? cursor = null) => Endpoint +
        (limit is null ? "?limit=50" : $"?limit={limit}") +
        (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}");

    private async Task<Graph> Seed(Guid actor, Guid? companyId = null)
    {
        await using var db = Fixture.CreateContext();
        var customer = new ContextCustomer
        {
            PersonalOwnerId = companyId is null ? actor : null,
            CompanyId = companyId,
            RegisteredById = actor,
            Name = "Contato particular reservado",
            Email = "contato-reservado@example.test",
            Mobile = "11987654321",
            Active = false
        };
        var second = new ContextCustomer
        {
            PersonalOwnerId = customer.PersonalOwnerId,
            CompanyId = companyId,
            RegisteredById = actor,
            Name = "Segundo contato reservado",
            Email = customer.Email,
            Mobile = customer.Mobile,
            Active = false
        };
        var service = new ContextService
        {
            PersonalOwnerId = customer.PersonalOwnerId,
            CompanyId = companyId,
            ProfessionalOwnerId = companyId is null ? null : actor,
            Name = "Serviço particular reservado",
            DurationMinutes = 30,
            Price = 70,
            Active = false
        };
        EspacoEmpresa? space = companyId is null ? null : new() { EmpresaId = companyId.Value, Nome = "Espaço reservado" };
        var day = new DateOnly(2010, 1, 1);
        var booking = new ContextBooking
        {
            PersonalOwnerId = customer.PersonalOwnerId,
            CompanyId = companyId,
            ProfessionalId = actor,
            Space = space,
            Customer = customer,
            IdentityCustomerId = customer.Id,
            Service = service,
            ServiceName = "Snapshot reservado",
            DurationMinutes = 30,
            Price = 60,
            Date = day,
            StartTime = new(10, 0),
            EndTime = new(10, 30),
            StartsAtUtc = day.ToDateTime(new(10, 0), DateTimeKind.Utc),
            EndsAtUtc = day.ToDateTime(new(10, 30), DateTimeKind.Utc),
            CreatedAtUtc = day.AddDays(-2).ToDateTime(new(8, 0), DateTimeKind.Utc),
            Status = ContextBookingStatus.Cancelado,
            SeriesId = Guid.NewGuid(),
            SeriesIndex = 1,
            CustomerLinkHash = new string('a', 64),
            CancellationNote = "Motivo particular reservado"
        };
        booking.CustomerLinkHash = booking.Id.ToString("N") + booking.Id.ToString("N");
        var proposal = new BookingChangeProposal
        {
            Booking = booking,
            PersonalOwnerId = customer.PersonalOwnerId,
            CompanyId = companyId,
            Customer = customer,
            IdentityCustomerId = customer.Id,
            ProfessionalId = actor,
            OriginalProfessionalId = actor,
            Space = space,
            OriginalSpace = space,
            OriginalDate = booking.Date,
            OriginalStartTime = booking.StartTime,
            OriginalEndTime = booking.EndTime,
            OriginalStartsAtUtc = booking.StartsAtUtc,
            OriginalEndsAtUtc = booking.EndsAtUtc,
            Date = day,
            StartTime = new(12, 0),
            EndTime = new(12, 30),
            StartsAtUtc = booking.StartsAtUtc.AddHours(2),
            EndsAtUtc = booking.EndsAtUtc.AddHours(2),
            CreatedAtUtc = booking.CreatedAtUtc,
            ExpiresAtUtc = booking.StartsAtUtc.AddHours(-1),
            DecidedAtUtc = booking.StartsAtUtc.AddHours(-2),
            Status = BookingProposalStatus.Invalidated
        };
        var pair = new[] { customer, second }.OrderBy(x => x.Id.ToString("N"), StringComparer.Ordinal).ToArray();
        var review = new CustomerDuplicateReview
        {
            PersonalOwnerId = customer.PersonalOwnerId,
            CompanyId = companyId,
            FirstCustomer = pair[0],
            SecondCustomer = pair[1],
            EmailMatches = true,
            MobileMatches = true,
            InitialDetectedById = actor,
            CreatedAtUtc = booking.CreatedAtUtc,
            Status = CustomerDuplicateReviewStatus.Different,
            DecidedAtUtc = booking.CreatedAtUtc.AddHours(1),
            DecidedById = actor
        };
        var job = new NotificationJob
        {
            Booking = booking,
            Proposal = proposal,
            Customer = customer,
            PersonalOwnerId = customer.PersonalOwnerId,
            CompanyId = companyId,
            Kind = NotificationKind.ChangeProposed,
            Status = NotificationStatus.Failed,
            RecipientEmail = "destinatario-reservado@example.test",
            Subject = "Assunto reservado",
            Body = "Corpo reservado",
            DueAtUtc = booking.CreatedAtUtc,
            NextAttemptAtUtc = booking.CreatedAtUtc,
            BookingStartsAtUtc = booking.StartsAtUtc,
            CreatedAtUtc = booking.CreatedAtUtc,
            AttemptCount = 4,
            FailureCode = "FALHA_RESERVADA"
        };
        db.ContextBookings.Add(booking);
        db.BookingChangeProposals.Add(proposal);
        db.CustomerDuplicateReviews.Add(review);
        db.NotificationJobs.Add(job);
        await db.SaveChangesAsync();
        return new(customer, second, service, booking, proposal, review, job);
    }

    private async Task<CustomerDuplicateReview> SeedMergedReview(Guid actor)
    {
        await using var db = Fixture.CreateContext();
        var first = new ContextCustomer
        {
            PersonalOwnerId = actor,
            RegisteredById = actor,
            Name = "Primeiro cadastro unificado",
            Email = "first-merged@example.test",
            Mobile = "11911111111"
        };
        var second = new ContextCustomer
        {
            PersonalOwnerId = actor,
            RegisteredById = actor,
            Name = "Segundo cadastro unificado",
            Email = "second-merged@example.test",
            Mobile = "11922222222"
        };
        var pair = new[] { first, second }
            .OrderBy(x => x.Id.ToString("N"), StringComparer.Ordinal).ToArray();
        var decidedAt = OccurredAt.AddHours(-1);
        var review = new CustomerDuplicateReview
        {
            PersonalOwnerId = actor,
            FirstCustomer = pair[0],
            SecondCustomer = pair[1],
            EmailMatches = true,
            MobileMatches = false,
            Status = CustomerDuplicateReviewStatus.Merged,
            CreatedAtUtc = decidedAt.AddHours(-1),
            InitialDetectedById = actor,
            DecidedAtUtc = decidedAt,
            DecidedById = actor,
            SurvivorCustomerId = pair[0].Id,
            NameSourceCustomerId = pair[1].Id,
            EmailSourceCustomerId = pair[0].Id,
            MobileSourceCustomerId = pair[1].Id,
            ActiveSourceCustomerId = pair[0].Id
        };
        db.CustomerDuplicateReviews.Add(review);
        db.CustomerIdentityMergeMembers.AddRange(
            new CustomerIdentityMergeMember
            {
                Customer = pair[0],
                Review = review,
                Role = CustomerIdentityMergeRole.Survivor
            },
            new CustomerIdentityMergeMember
            {
                Customer = pair[1],
                Review = review,
                Role = CustomerIdentityMergeRole.Source
            });
        await db.SaveChangesAsync();
        return review;
    }

    private static (string Action, Guid Resource, string Type)[] Allowed(Graph graph, Guid actor) =>
    [
        ("AgendamentoContextual.Criado", graph.Booking.Id, "atendimento"),
        ("AgendamentoContextual.Cancelado", graph.Booking.Id, "atendimento"),
        ("AgendamentoContextual.Concluido", graph.Booking.Id, "atendimento"),
        ("AgendamentoContextual.NaoCompareceu", graph.Booking.Id, "atendimento"),
        ("AgendamentoContextual.Remarcado", graph.Booking.Id, "atendimento"),
        ("AgendamentoCliente.LinkGerado", graph.Booking.Id, "atendimento"),
        ("AgendamentoCliente.Cancelado", graph.Booking.Id, "atendimento"),
        ("PropostaAtendimento.Criada", graph.Proposal.Id, "proposta"),
        ("PropostaAtendimento.Revogada", graph.Proposal.Id, "proposta"),
        ("PropostaAtendimento.AceitaPeloCliente", graph.Proposal.Id, "proposta"),
        ("PropostaAtendimento.RecusadaPeloCliente", graph.Proposal.Id, "proposta"),
        ("PropostaAtendimento.Expirada", graph.Proposal.Id, "proposta"),
        ("PropostaAtendimento.Invalidada", graph.Proposal.Id, "proposta"),
        ("SerieParticular.Criada", graph.Booking.SeriesId!.Value, "serie"),
        ("AgendaParticular.PrazoAlterado", actor, "configuracao"),
        ("ClienteContextual.Criado", graph.Customer.Id, "cliente"),
        ("ClienteContextual.Atualizado", graph.Customer.Id, "cliente"),
        ("Comunicacao.DestinatarioCorrigido", graph.Customer.Id, "cliente"),
        ("ServicoContextual.Criado", graph.Service.Id, "servico"),
        ("ServicoContextual.Atualizado", graph.Service.Id, "servico"),
        ("ClienteSemelhante.Detectado", graph.Review.Id, "revisao_cliente"),
        ("ClienteSemelhante.PessoasDiferentes", graph.Review.Id, "revisao_cliente"),
        ("Comunicacao.ReenvioSolicitado", graph.Job.Id, "comunicacao"),
        ("Comunicacao.FalhaPersistente", graph.Job.Id, "comunicacao")
    ];

    [Fact]
    public async Task UnifiedCustomerReviewIsIncludedInPersonalAuditWithItsReviewReference()
    {
        await using var api = Api();
        var (client, actor) = await Account(api);
        using var account = client;
        var review = await SeedMergedReview(actor);
        await Events(actor, "ClienteSemelhante.Unificado", review.Id);

        var page = await Read(client);
        var entry = Assert.Single(page.Items);
        Assert.Equal("ClienteSemelhante.Unificado", entry.Acao);
        Assert.Equal(review.Id, entry.RecursoId);
        Assert.Equal("revisao_cliente", entry.RecursoTipo);
        Assert.Equal(actor, entry.AutorId);
    }

    private async Task<AuditEvent[]> Events(Guid? actor, string action, Guid? resource, int count = 1, Guid? company = null)
    {
        var events = Enumerable.Range(1, count).Select(index => new AuditEvent
        {
            ActorId = actor,
            Action = action,
            ResourceId = resource,
            EmpresaId = company,
            Reason = "Motivo livre reservado",
            OccurredAt = index <= 120 ? OccurredAt : OccurredAt.AddDays(-1)
        }).ToArray();
        await using var db = Fixture.CreateContext();
        db.AuditEvents.AddRange(events);
        await db.SaveChangesAsync();
        return events;
    }

    private static async Task<HttpResponseMessage> Get(HttpClient client, string route)
    {
        var response = await client.GetAsync(route);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Contains(response.Headers.Pragma, x => x.Name == "no-cache");
        return response;
    }

    private static async Task<Page> Read(HttpClient client, int? limit = null, string? cursor = null)
    {
        var response = (await Get(client, Route(limit, cursor))).EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<Page>())!;
    }

    private static async Task AssertConflict(HttpResponseMessage response)
    {
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Contains(response.Headers.Pragma, x => x.Name == "no-cache");
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(raw);
        Assert.Equal("AUDITORIA_DADOS_INCONSISTENTES", json.RootElement.GetProperty("codigo").GetString());
        Assert.False(json.RootElement.TryGetProperty("items", out _));
        Assert.DoesNotContain("Motivo livre reservado", raw);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EmptyFreeAccountReadsOnlyOwnContextWithoutCompanyOrPaidPlan(bool cookie)
    {
        await using var api = Api();
        var (client, actor) = await Account(api, cookie); using var account = client;
        if (cookie) client.DefaultRequestHeaders.Authorization = null;
        var response = (await Get(client, Endpoint + $"?actor={Guid.NewGuid()}&companyId={Guid.NewGuid()}"))
            .EnsureSuccessStatusCode();
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        var page = (await response.Content.ReadFromJsonAsync<Page>())!;
        Assert.Equal("personal-operational", page.Scope);
        Assert.Equal("Etc/UTC", page.TimeZoneId);
        Assert.InRange(page.QueriedAtUtc, DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(1));
        Assert.Empty(page.Items);
        Assert.Null(page.NextCursor);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/operacao/auditoria")).StatusCode);
        await using var db = Fixture.CreateContext();
        Assert.Empty(await db.Empresas.ToListAsync());
        Assert.Empty(await db.ContextBookingSettings.ToListAsync());
        Assert.Equal(actor, (await db.Users.SingleAsync()).Id);
    }

    [Fact]
    public async Task ExactAllowlistIncludesInactiveCatalogAndHistoryWithStrictSafeProjection()
    {
        await using var api = Api();
        var (client, actor) = await Account(api); using var account = client;
        var graph = await Seed(actor);
        var expected = Allowed(graph, actor);
        await using (var db = Fixture.CreateContext())
        {
            foreach (var entry in expected)
                db.AuditEvents.Add(new AuditEvent
                {
                    ActorId = actor,
                    Action = entry.Action,
                    ResourceId = entry.Resource,
                    Reason = "Motivo livre reservado",
                    OccurredAt = OccurredAt
                });
            await db.SaveChangesAsync();
        }
        var response = (await Get(client, Route())).EnsureSuccessStatusCode();
        Assert.True(response.Headers.CacheControl!.NoStore);
        var raw = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(raw);
        Assert.Equal(new[] { "items", "nextCursor", "queriedAtUtc", "scope", "timeZoneId" },
            document.RootElement.EnumerateObject().Select(x => x.Name).Order());
        var page = JsonSerializer.Deserialize<Page>(raw, JsonOptions)!;
        Assert.Equal(24, page.Items.Count);
        Assert.Null(page.NextCursor);
        foreach (var entry in expected)
        {
            var item = Assert.Single(page.Items, x => x.Acao == entry.Action);
            Assert.Equal(entry.Resource, item.RecursoId);
            Assert.Equal(entry.Type, item.RecursoTipo);
            Assert.Equal(actor, item.AutorId);
            Assert.Equal("Conta teste", item.Autor);
            Assert.Equal(OccurredAt, item.OcorridoEm);
        }
        foreach (var item in document.RootElement.GetProperty("items").EnumerateArray())
            Assert.Equal(new[] { "acao", "autor", "autorId", "id", "ocorridoEm", "recursoId", "recursoTipo" },
                item.EnumerateObject().Select(x => x.Name).Order());
        foreach (var forbidden in new[]
        {
            "Motivo livre reservado", "Contato particular reservado", "contato-reservado@example.test", "11987654321",
            graph.Booking.CustomerLinkHash!, "destinatario-reservado@example.test", "Assunto reservado", "Corpo reservado",
            "FALHA_RESERVADA", "Motivo particular reservado", "passwordHash", "securityStamp", "tokenHash", "companyId",
            "email", "phoneNumber", "browserSessions", "customerLinkHash", "motivo", "reason", "professionalId"
        }) Assert.DoesNotContain(forbidden, raw, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ActorAloneUnknownActionsGlobalEventsMissingAndCompanyResourcesNeverAuthorize()
    {
        await using var api = Api();
        var (client, actor) = await Account(api); using var account = client;
        var (otherClient, outsider) = await Account(api); using var other = otherClient;
        var own = await Seed(actor);
        var foreign = await Seed(outsider);
        await using var db = Fixture.CreateContext();
        var companies = new[]
        {
            new Empresa { ProprietarioId = actor, Nome = "Empresa do titular excluída" },
            new Empresa { ProprietarioId = outsider, Nome = "Empresa de terceiro excluída" }
        };
        db.Empresas.AddRange(companies);
        await db.SaveChangesAsync();
        var enterprise = await Seed(actor, companies[0].Id);
        var foreignEnterprise = await Seed(outsider, companies[1].Id);
        var ownEvent = await Events(actor, "ClienteContextual.Criado", own.Customer.Id);
        foreach (var graph in new[] { foreign, enterprise, foreignEnterprise })
            foreach (var entry in Allowed(graph, graph == foreign || graph == foreignEnterprise ? outsider : actor)
                .Where(x => x.Type != "configuracao"))
                db.AuditEvents.Add(new AuditEvent
                {
                    ActorId = actor,
                    Action = entry.Action,
                    ResourceId = entry.Resource,
                    OccurredAt = OccurredAt.AddDays(1)
                });
        foreach (var entry in Allowed(own, actor))
        {
            db.AuditEvents.Add(new AuditEvent
            {
                ActorId = actor,
                Action = entry.Action,
                ResourceId = entry.Resource,
                EmpresaId = companies[0].Id,
                OccurredAt = OccurredAt
            });
            if (entry.Type != "configuracao")
            {
                db.AuditEvents.Add(new AuditEvent { ActorId = actor, Action = entry.Action, ResourceId = Guid.NewGuid(), OccurredAt = OccurredAt });
                db.AuditEvents.Add(new AuditEvent { ActorId = actor, Action = entry.Action, OccurredAt = OccurredAt });
            }
        }
        foreach (var action in new[] { "Usuario.Atualizado", "Empresa.Criada", "Conta.Desabilitada", "AgendamentoContextual.CriadoExtra",
            "clientecontextual.Criado", "ClienteContextual.Criado ", "Comunicacao.Desconhecida", "AgendamentoContextual.Excluido" })
            db.AuditEvents.Add(new AuditEvent { ActorId = actor, Action = action, ResourceId = own.Customer.Id, OccurredAt = OccurredAt });
        db.AuditEvents.Add(new AuditEvent { ActorId = actor, Action = "AgendaParticular.PrazoAlterado", ResourceId = outsider, OccurredAt = OccurredAt });
        await db.SaveChangesAsync();
        var page = await Read(client);
        Assert.Equal(ownEvent[0].Id, Assert.Single(page.Items).Id);
        Assert.Null(page.NextCursor);
    }

    [Fact]
    public async Task NullActorsDistinguishExplicitClientPathsWorkersAndUnregisteredAuthorship()
    {
        await using var api = Api();
        var (client, actor) = await Account(api); using var account = client;
        var graph = await Seed(actor);
        var clientActions = new[] { "AgendamentoCliente.Cancelado", "AgendamentoContextual.Remarcado",
            "PropostaAtendimento.AceitaPeloCliente", "PropostaAtendimento.RecusadaPeloCliente" };
        var systemActions = new[] { "PropostaAtendimento.Expirada", "Comunicacao.FalhaPersistente" };
        foreach (var entry in Allowed(graph, actor)) await Events(null, entry.Action, entry.Resource);
        var page = await Read(client);
        Assert.Equal(24, page.Items.Count);
        foreach (var item in page.Items)
        {
            Assert.Null(item.AutorId);
            Assert.Equal(clientActions.Contains(item.Acao) ? "Cliente via link" :
                systemActions.Contains(item.Acao) ? "Procedimento do sistema" : "Autoria não registrada", item.Autor);
        }
    }

    [Fact]
    public async Task EveryBookingAndProposalStateRetainsOperationalHistory()
    {
        await using var api = Api();
        var (client, actor) = await Account(api); using var account = client;
        var graph = await Seed(actor);
        var events = new List<AuditEvent>();
        foreach (var entry in Allowed(graph, actor).Where(x => x.Type is "atendimento" or "proposta"))
            events.AddRange(await Events(actor, entry.Action, entry.Resource));
        await using var db = Fixture.CreateContext();
        foreach (var state in Enum.GetValues<ContextBookingStatus>())
        {
            await db.ContextBookings.Where(x => x.Id == graph.Booking.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, state));
            Assert.Equal(events.Select(x => x.Id).Order(), (await Read(client)).Items.Select(x => x.Id).Order());
        }
        foreach (var state in Enum.GetValues<BookingProposalStatus>())
        {
            await db.BookingChangeProposals.Where(x => x.Id == graph.Proposal.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, state));
            Assert.Equal(events.Select(x => x.Id).Order(), (await Read(client)).Items.Select(x => x.Id).Order());
        }
    }

    [Theory]
    [InlineData("atendimento")]
    [InlineData("proposta")]
    [InlineData("serie")]
    [InlineData("configuracao")]
    [InlineData("cliente")]
    [InlineData("servico")]
    [InlineData("revisao_cliente")]
    [InlineData("comunicacao")]
    public async Task ForeignAuthorOnOwnResourceFailsEntirePageWithoutThirdPartyNameLookup(string type)
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        var (client, actor) = await Account(api); using var account = client;
        var (otherClient, outsider) = await Account(api); using var other = otherClient;
        var graph = await Seed(actor);
        var entry = Allowed(graph, actor).First(x => x.Type == type);
        await Events(actor, "ClienteContextual.Atualizado", graph.Customer.Id);
        await Events(outsider, entry.Action, entry.Resource);
        await using (var db = Fixture.CreateContext())
            await db.Users.Where(x => x.Id == outsider).ExecuteUpdateAsync(set => set.SetProperty(x => x.Nome, "Nome externo sigiloso"));
        observer.Enabled = true;
        var response = await Get(client, Route(1));
        observer.Enabled = false;
        await AssertConflict(response);
        Assert.DoesNotContain("Nome externo sigiloso", await response.Content.ReadAsStringAsync());
        Assert.DoesNotContain(observer.Reads, x => x.Sql.Contains("JOIN \"AspNetUsers\"", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(observer.Reads, x => x.Parameters.Contains(outsider));
    }

    [Theory]
    [InlineData("booking-customer")]
    [InlineData("booking-service")]
    [InlineData("proposal-booking")]
    [InlineData("proposal-customer")]
    [InlineData("review-customer")]
    [InlineData("series-occurrence")]
    [InlineData("job-customer")]
    [InlineData("job-booking")]
    [InlineData("job-proposal")]
    [InlineData("job-series")]
    public async Task CrossOwnerReferencesRejectWholePageEvenWhenOutsideRequestedPage(string corruption)
    {
        await using var api = Api();
        var (client, actor) = await Account(api); using var account = client;
        var (otherClient, outsider) = await Account(api); using var other = otherClient;
        var own = await Seed(actor);
        var foreign = await Seed(outsider);
        var type = corruption.Split('-')[0] switch
        {
            "booking" => "atendimento",
            "proposal" => "proposta",
            "review" => "revisao_cliente",
            "series" => "serie",
            _ => "comunicacao"
        };
        var entry = Allowed(own, actor).First(x => x.Type == type);
        await Events(actor, entry.Action, entry.Resource);
        await Events(actor, "AgendaParticular.PrazoAlterado", actor);
        await using (var db = Fixture.CreateContext())
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            if (corruption == "booking-customer") await CustomerIdentityTestGuards.SetBookingGuardsAsync(db, false);
            if (corruption == "proposal-customer") await CustomerIdentityTestGuards.SetProposalGuardsAsync(db, false);
            if (corruption == "review-customer") await CustomerIdentityTestGuards.SetReviewGuardsAsync(db, false);
            switch (corruption)
            {
                case "booking-customer":
                    await db.ContextBookings.Where(x => x.Id == own.Booking.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.CustomerId, foreign.Customer.Id));
                    break;
                case "booking-service":
                    await db.ContextBookings.Where(x => x.Id == own.Booking.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.ServiceId, foreign.Service.Id));
                    break;
                case "proposal-booking":
                    await db.BookingChangeProposals.Where(x => x.Id == own.Proposal.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.BookingId, foreign.Booking.Id));
                    break;
                case "proposal-customer":
                    await db.BookingChangeProposals.Where(x => x.Id == own.Proposal.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.CustomerId, foreign.Customer.Id));
                    break;
                case "review-customer":
                    var pair = new[] { own.Customer.Id, foreign.Customer.Id }.OrderBy(x => x.ToString("N"), StringComparer.Ordinal).ToArray();
                    await db.CustomerDuplicateReviews.Where(x => x.Id == own.Review.Id).ExecuteUpdateAsync(s =>
                        s.SetProperty(x => x.FirstCustomerId, pair[0]).SetProperty(x => x.SecondCustomerId, pair[1]));
                    break;
                case "series-occurrence":
                    await db.ContextBookings.Where(x => x.Id == foreign.Booking.Id).ExecuteUpdateAsync(s =>
                        s.SetProperty(x => x.SeriesId, own.Booking.SeriesId).SetProperty(x => x.SeriesIndex, 2));
                    break;
                case "job-customer":
                    await db.NotificationJobs.Where(x => x.Id == own.Job.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.CustomerId, foreign.Customer.Id));
                    break;
                case "job-booking":
                    await db.NotificationJobs.Where(x => x.Id == own.Job.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.BookingId, foreign.Booking.Id));
                    break;
                case "job-proposal":
                    await db.NotificationJobs.Where(x => x.Id == own.Job.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.ProposalId, foreign.Proposal.Id));
                    break;
                case "job-series":
                    await db.NotificationJobs.Where(x => x.Id == own.Job.Id).ExecuteUpdateAsync(s =>
                        s.SetProperty(x => x.BookingId, (Guid?)null).SetProperty(x => x.BookingStartsAtUtc, (DateTime?)null)
                            .SetProperty(x => x.SeriesId, foreign.Booking.SeriesId));
                    break;
            }
            await db.AuditEvents.Where(x => x.ResourceId == entry.Resource).ExecuteUpdateAsync(s => s.SetProperty(x => x.OccurredAt, OccurredAt.AddDays(-1)));
            if (corruption == "booking-customer") await CustomerIdentityTestGuards.SetBookingGuardsAsync(db, true);
            if (corruption == "proposal-customer") await CustomerIdentityTestGuards.SetProposalGuardsAsync(db, true);
            if (corruption == "review-customer") await CustomerIdentityTestGuards.SetReviewGuardsAsync(db, true);
            await transaction.CommitAsync();
        }
        await AssertConflict(await Get(client, Route(1)));
    }

    [Theory]
    [InlineData("customer-company")]
    [InlineData("service-company")]
    [InlineData("service-professional")]
    [InlineData("booking-professional")]
    [InlineData("booking-space")]
    [InlineData("proposal-original-professional")]
    [InlineData("review-company")]
    [InlineData("job-company")]
    public async Task CorruptedOwnContextFailsClosedAndSyntheticFixtureConstraintIsRestored(string corruption)
    {
        await using var api = Api();
        var (client, actor) = await Account(api); using var account = client;
        var (otherClient, outsider) = await Account(api); using var other = otherClient;
        var graph = await Seed(actor);
        await using var db = Fixture.CreateContext();
        var company = new Empresa { ProprietarioId = outsider, Nome = "Empresa sintética da injeção" };
        var space = new EspacoEmpresa { Empresa = company, Nome = "Espaço sintético da injeção" };
        db.EspacosEmpresa.Add(space);
        await db.SaveChangesAsync();
        var (table, constraint, kind, column, id, value) = corruption switch
        {
            "customer-company" => ("ClientesContextuais", "CK_ClienteContextual_Dono", "cliente", "CompanyId", graph.Customer.Id, company.Id),
            "service-company" => ("ServicosContextuais", "CK_ServicoContextual_Dono", "servico", "CompanyId", graph.Service.Id, company.Id),
            "service-professional" => ("ServicosContextuais", "CK_ServicoContextual_Profissional", "servico", "ProfessionalOwnerId", graph.Service.Id, outsider),
            "booking-professional" => ("AgendamentosContextuais", "CK_AgendamentoContextual_Espaco", "atendimento", "ProfessionalId", graph.Booking.Id, outsider),
            "booking-space" => ("AgendamentosContextuais", "CK_AgendamentoContextual_Espaco", "atendimento", "SpaceId", graph.Booking.Id, space.Id),
            "proposal-original-professional" => ("PropostasMudancaAtendimento", "CK_PropostaAtendimento_Origem", "proposta", "OriginalProfessionalId", graph.Proposal.Id, outsider),
            "review-company" => ("RevisoesClientesSemelhantes", "CK_RevisaoClientes_Dono", "revisao_cliente", "CompanyId", graph.Review.Id, company.Id),
            _ => ("NotificationJobs", "CK_NotificationJob_Owner", "comunicacao", "CompanyId", graph.Job.Id, company.Id)
        };
        var entry = Allowed(graph, actor).First(x => x.Type == kind);
        await Events(actor, entry.Action, entry.Resource);
        var quotedTable = QuoteIdentifier(table);
        var quotedConstraint = QuoteIdentifier(constraint);
        var quotedColumn = QuoteIdentifier(column);
        await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync();
        string definition;
        await using (var command = new NpgsqlCommand("SELECT pg_get_constraintdef(oid) FROM pg_constraint WHERE conname = @name", connection))
        {
            command.Parameters.AddWithValue("name", constraint);
            definition = (string)(await command.ExecuteScalarAsync())!;
        }
        await using (var drop = new NpgsqlCommand($"ALTER TABLE {quotedTable} DROP CONSTRAINT {quotedConstraint}", connection))
            await drop.ExecuteNonQueryAsync();
        var extraGuards = corruption switch
        {
            "customer-company" => new[] { ("ClientesContextuais", "TR_CustomerIdentity_ContextImmutable") },
            "review-company" => new[]
            {
                ("RevisoesClientesSemelhantes", "TR_CustomerDuplicateReview_Immutable"),
                ("RevisoesClientesSemelhantes", "CT_RevisoesClientesSemelhantes_IdentityMembers")
            },
            _ => Array.Empty<(string, string)>()
        };
        foreach (var (guardTable, guard) in extraGuards)
        {
            await using var disable = new NpgsqlCommand($"ALTER TABLE {QuoteIdentifier(guardTable)} DISABLE TRIGGER {QuoteIdentifier(guard)}", connection);
            await disable.ExecuteNonQueryAsync();
        }
        try
        {
            await using (var command = new NpgsqlCommand($"UPDATE {quotedTable} SET {quotedColumn} = @value WHERE \"Id\" = @id", connection))
            {
                command.Parameters.AddWithValue("value", value);
                command.Parameters.AddWithValue("id", id);
                Assert.Equal(1, await command.ExecuteNonQueryAsync());
            }
            await AssertConflict(await Get(client, Route(1)));
        }
        finally
        {
            await using var restore = new NpgsqlCommand($"UPDATE {quotedTable} SET {quotedColumn} = @value WHERE \"Id\" = @id", connection);
            restore.Parameters.AddWithValue("value", NpgsqlTypes.NpgsqlDbType.Uuid,
                column is "ProfessionalId" or "OriginalProfessionalId" ? (object)actor : DBNull.Value);
            restore.Parameters.AddWithValue("id", id);
            await restore.ExecuteNonQueryAsync();
            foreach (var (guardTable, guard) in extraGuards)
            {
                await using var enable = new NpgsqlCommand($"ALTER TABLE {QuoteIdentifier(guardTable)} ENABLE TRIGGER {QuoteIdentifier(guard)}", connection);
                await enable.ExecuteNonQueryAsync();
            }
            await using var add = new NpgsqlCommand($"ALTER TABLE {quotedTable} ADD CONSTRAINT {quotedConstraint} {definition}", connection);
            await add.ExecuteNonQueryAsync();
        }
        Assert.Single((await Read(client)).Items);
    }

    [Fact]
    public async Task CursorVisitsAllTiedEventsWithoutDuplicatesAndNewInsertAppearsOnRefresh()
    {
        await using var api = Api();
        var (client, actor) = await Account(api); using var account = client;
        var graph = await Seed(actor);
        var events = await Events(actor, "ClienteContextual.Atualizado", graph.Customer.Id, 135);
        var first = (await (await Get(client, Endpoint)).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<Page>())!;
        Assert.Equal(50, first.Items.Count);
        Assert.NotNull(first.NextCursor);
        var newest = (await Events(actor, "ClienteContextual.Criado", graph.Customer.Id))[0];
        await using (var db = Fixture.CreateContext())
            await db.AuditEvents.Where(x => x.Id == newest.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.OccurredAt, OccurredAt.AddHours(1)));
        var observed = first.Items.Select(x => x.Id).ToList();
        var cursors = new HashSet<string>();
        var cursor = first.NextCursor;
        while (cursor is not null)
        {
            Assert.True(cursors.Add(cursor));
            Assert.InRange(cursors.Count, 1, 2);
            var page = await Read(client, cursor: cursor);
            Assert.InRange(page.Items.Count, 1, 50);
            observed.AddRange(page.Items.Select(x => x.Id));
            cursor = page.NextCursor;
        }
        Assert.Equal(events.OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.Id).Select(x => x.Id), observed);
        Assert.Equal(135, observed.Distinct().Count());
        Assert.DoesNotContain(newest.Id, observed);
        Assert.Equal(newest.Id, (await Read(client)).Items[0].Id);
        Assert.Equal(100, (await Read(client, 100)).Items.Count);
        Assert.NotNull((await Read(client, 100)).NextCursor);
        Assert.Single((await Read(client, 1)).Items);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("101")]
    [InlineData("2147483648")]
    [InlineData("not-a-number")]
    public async Task InvalidLimitReturnsBadRequestWithoutPage(string limit)
    {
        await using var api = Api();
        var (client, actor) = await Account(api); using var account = client;
        var graph = await Seed(actor);
        var events = await Events(actor, "ClienteContextual.Criado", graph.Customer.Id);
        var response = await Get(client, Endpoint + $"?limit={limit}");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain(events[0].Id.ToString(), await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task CursorIsBoundToActorVersionScopeAndValidUtcPosition()
    {
        await using var api = Api();
        var (client, actor) = await Account(api); using var account = client;
        var (otherClient, outsider) = await Account(api); using var other = otherClient;
        var graph = await Seed(actor);
        await Events(actor, "ClienteContextual.Criado", graph.Customer.Id, 2);
        var first = await Read(client, 1);
        Assert.NotNull(first.NextCursor);
        Assert.Equal(HttpStatusCode.BadRequest, (await Get(other, Route(1, first.NextCursor))).StatusCode);
        var payloads = new[]
        {
            $"2|personal-operational|{actor:N}|{OccurredAt.Ticks}|{Guid.NewGuid():N}",
            $"1|company-operational|{actor:N}|{OccurredAt.Ticks}|{Guid.NewGuid():N}",
            $"1|personal-operational|{outsider:N}|{OccurredAt.Ticks}|{Guid.NewGuid():N}",
            $"1|personal-operational|{actor:N}|-1|{Guid.NewGuid():N}",
            $"1|personal-operational|{actor:N}|3155378976000000000|{Guid.NewGuid():N}",
            $"1|personal-operational|{actor:N}|{OccurredAt.Ticks}|invalid-id",
            $"1|personal-operational|{actor:N}|{OccurredAt.Ticks}"
        };
        foreach (var invalid in new[] { "not-a-cursor!", "e30", new string('A', 2048) }
            .Concat(payloads.Select(x => WebEncoders.Base64UrlEncode(Encoding.ASCII.GetBytes(x)))))
        {
            var response = await Get(client, Route(1, invalid));
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.DoesNotContain("ClienteContextual.Criado", await response.Content.ReadAsStringAsync());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnonymousInvalidAndRevokedCookieOrBearerCannotRead(bool cookie)
    {
        await using var api = Api();
        using var anonymous = api.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await Get(anonymous, Route())).StatusCode);
        anonymous.DefaultRequestHeaders.Authorization = new("Bearer", "invalid-token");
        Assert.Equal(HttpStatusCode.Unauthorized, (await Get(anonymous, Route())).StatusCode);
        anonymous.DefaultRequestHeaders.Authorization = null;
        anonymous.DefaultRequestHeaders.Add("Cookie", "AgendaSession=invalid-secret");
        Assert.Equal(HttpStatusCode.Unauthorized, (await Get(anonymous, Route())).StatusCode);
        var (client, actor) = await Account(api, true); using var account = client;
        if (cookie) client.DefaultRequestHeaders.Authorization = null;
        var graph = await Seed(actor);
        var events = await Events(actor, "ClienteContextual.Criado", graph.Customer.Id);
        await using (var db = Fixture.CreateContext())
            await db.BrowserSessions.Where(x => x.UserId == actor).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, DateTime.UtcNow));
        var response = await Get(client, Route());
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.DoesNotContain(events[0].Id.ToString(), await response.Content.ReadAsStringAsync());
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
    public async Task FinalFreshConnectionRevalidatesCredentialChangedDuringSnapshot(string mutation, bool cookie)
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        var (client, actor) = await Account(api, true); using var account = client;
        if (cookie) client.DefaultRequestHeaders.Authorization = null;
        var graph = await Seed(actor);
        var events = await Events(actor, "ClienteContextual.Criado", graph.Customer.Id);
        observer.AfterSnapshotCredential = async () =>
        {
            await using var db = Fixture.CreateContext();
            switch (mutation)
            {
                case "session":
                    await db.BrowserSessions.Where(x => x.UserId == actor).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, DateTime.UtcNow));
                    db.BrowserSessions.Add(new BrowserSession
                    {
                        UserId = actor,
                        TokenHash = AccountSecrets.Hash(AccountSecrets.Create())!,
                        SecurityStamp = (await db.Users.SingleAsync(x => x.Id == actor)).SecurityStamp!,
                        ExpiresAt = DateTime.UtcNow.AddHours(1)
                    });
                    await db.SaveChangesAsync();
                    break;
                case "stamp":
                    await db.Users.Where(x => x.Id == actor).ExecuteUpdateAsync(s => s.SetProperty(x => x.SecurityStamp, Guid.NewGuid().ToString("N")));
                    break;
                case "disabled":
                    await db.Users.Where(x => x.Id == actor).ExecuteUpdateAsync(s => s.SetProperty(x => x.AccessEnabled, false));
                    break;
                case "pending":
                    await db.Users.Where(x => x.Id == actor).ExecuteUpdateAsync(s => s.SetProperty(x => x.PendingInvitation, true));
                    break;
                case "manager":
                    await db.Users.Where(x => x.Id == actor).ExecuteUpdateAsync(s => s.SetProperty(x => x.CanManageUsers, true));
                    break;
            }
        };
        observer.Enabled = true;
        var response = await Get(client, Route());
        observer.Enabled = false;
        Assert.True(observer.Invoked);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.DoesNotContain(events[0].Id.ToString(), await response.Content.ReadAsStringAsync());
        AssertFinalFreshCredentialRead(observer);
    }

    [Fact]
    public async Task BearerExpirationDuringSnapshotPreventsDelivery()
    {
        var observer = new SqlObserver();
        var clock = new MutableClock(DateTimeOffset.UtcNow);
        await using var api = Api(observer, clock);
        var (client, actor) = await Account(api); using var account = client;
        var graph = await Seed(actor);
        await Events(actor, "ClienteContextual.Criado", graph.Customer.Id);
        observer.AfterSnapshotEvents = () => { clock.UtcNow = clock.UtcNow.AddDays(1); return Task.CompletedTask; };
        observer.Enabled = true;
        var response = await Get(client, Route());
        observer.Enabled = false;
        Assert.True(observer.Invoked);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        AssertFinalFreshCredentialRead(observer);
    }

    [Fact]
    public async Task RepeatableReadKeepsAuthorEventsAndReferencesCoherentUntilNextPageSnapshot()
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        var (client, actor) = await Account(api); using var account = client;
        var (otherClient, outsider) = await Account(api); using var other = otherClient;
        var own = await Seed(actor);
        var foreign = await Seed(outsider);
        var events = await Events(actor, "AgendamentoContextual.Criado", own.Booking.Id, 2);
        observer.AfterSnapshotCredential = async () =>
        {
            await using var db = Fixture.CreateContext();
            await using var transaction = await db.Database.BeginTransactionAsync();
            await CustomerIdentityTestGuards.SetBookingGuardsAsync(db, false);
            await db.Users.Where(x => x.Id == actor).ExecuteUpdateAsync(s => s.SetProperty(x => x.Nome, "Autor alterado após snapshot"));
            await db.ContextBookings.Where(x => x.Id == own.Booking.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.CustomerId, foreign.Customer.Id));
            db.AuditEvents.Add(new AuditEvent
            {
                ActorId = actor,
                Action = "AgendaParticular.PrazoAlterado",
                ResourceId = actor,
                OccurredAt = OccurredAt.AddHours(1)
            });
            await db.SaveChangesAsync();
            await CustomerIdentityTestGuards.SetBookingGuardsAsync(db, true);
            await transaction.CommitAsync();
        };
        observer.Enabled = true;
        var first = await Read(client, 1);
        observer.Enabled = false;
        Assert.True(observer.Invoked);
        var item = Assert.Single(first.Items);
        Assert.Contains(item.Id, events.Select(x => x.Id));
        Assert.Equal("Conta teste", item.Autor);
        Assert.NotNull(first.NextCursor);
        Assert.NotEmpty(observer.SnapshotModes);
        Assert.All(observer.SnapshotModes, mode =>
        {
            Assert.Equal(IsolationLevel.RepeatableRead, mode.Isolation);
            Assert.Equal("on", mode.ReadOnly);
        });
        AssertFinalFreshCredentialRead(observer);
        await AssertConflict(await Get(client, Route(1, first.NextCursor)));
        await using var after = Fixture.CreateContext();
        Assert.Equal(foreign.Customer.Id, (await after.ContextBookings.SingleAsync(x => x.Id == own.Booking.Id)).CustomerId);
        Assert.Equal("Autor alterado após snapshot", (await after.Users.SingleAsync(x => x.Id == actor)).Nome);
        Assert.Equal(3, await after.AuditEvents.CountAsync());
    }

    [Fact]
    public async Task ReadonlyTransactionSqlAndWholeDatabaseInventoryProveNoMutation()
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        var (client, actor) = await Account(api, true); using var account = client;
        var graph = await Seed(actor);
        foreach (var entry in Allowed(graph, actor)) await Events(actor, entry.Action, entry.Resource);
        var before = await Inventory();
        observer.Enabled = true;
        var response = (await Get(client, Route(2))).EnsureSuccessStatusCode();
        observer.Enabled = false;
        Assert.False(response.Headers.Contains("Set-Cookie"));
        Assert.NotEmpty(observer.Commands);
        Assert.Contains(observer.Commands, sql => sql.Trim().Equals("SET TRANSACTION READ ONLY", StringComparison.OrdinalIgnoreCase));
        Assert.All(observer.Commands, sql => Assert.True(sql.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase) ||
            sql.Trim().Equals("SET TRANSACTION READ ONLY", StringComparison.OrdinalIgnoreCase), sql));
        Assert.DoesNotContain(observer.Commands, sql => sql.Contains("SaveChanges", StringComparison.OrdinalIgnoreCase));
        Assert.NotEmpty(observer.SnapshotModes);
        Assert.All(observer.SnapshotModes, mode =>
        {
            Assert.Equal(IsolationLevel.RepeatableRead, mode.Isolation);
            Assert.Equal("on", mode.ReadOnly);
        });
        AssertFinalFreshCredentialRead(observer);
        Assert.Equal(before, await Inventory());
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
            var quoted = QuoteIdentifier(table);
            await using var command = new NpgsqlCommand($"SELECT md5(COALESCE(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text)::text, '[]')) FROM {quoted} t", connection);
            inventory.Add(new(table, (string)(await command.ExecuteScalarAsync())!));
        }
        return inventory.ToArray();
    }

    private static string QuoteIdentifier(string value) => '"' + value.Replace("\"", "\"\"") + '"';

    private static void AssertFinalFreshCredentialRead(SqlObserver observer)
    {
        var snapshot = observer.Reads.First(x => x.Isolation == IsolationLevel.RepeatableRead);
        var lastSnapshot = observer.Reads.FindLastIndex(x => x.Isolation == IsolationLevel.RepeatableRead);
        var final = Assert.Single(observer.Reads.Skip(lastSnapshot + 1), x => x.Sql.Contains("\"AspNetUsers\""));
        Assert.Null(final.Isolation);
        Assert.NotEqual(snapshot.ContextId, final.ContextId);
    }

    private sealed record Graph(ContextCustomer Customer, ContextCustomer SecondCustomer, ContextService Service,
        ContextBooking Booking, BookingChangeProposal Proposal, CustomerDuplicateReview Review, NotificationJob Job);
    private sealed record Page(string Scope, string TimeZoneId, DateTimeOffset QueriedAtUtc, List<Item> Items, string? NextCursor);
    private sealed record Item(Guid Id, Guid? AutorId, string Autor, string Acao, string RecursoTipo, Guid? RecursoId, DateTime OcorridoEm);
    private sealed record SqlRead(string Sql, Guid ContextId, IsolationLevel? Isolation, IReadOnlyList<object?> Parameters);
    private sealed record SnapshotMode(IsolationLevel Isolation, string ReadOnly);
    private sealed class MutableClock(DateTimeOffset utcNow) : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = utcNow;
        public override DateTimeOffset GetUtcNow() => UtcNow;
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
        public Func<Task>? AfterSnapshotCredential { get; set; }
        public Func<Task>? AfterSnapshotEvents { get; set; }

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            if (!Enabled) return result;
            Commands.Add(command.CommandText);
            Reads.Add(new(command.CommandText, eventData.Context!.ContextId.InstanceId, command.Transaction?.IsolationLevel,
                command.Parameters.Cast<DbParameter>().Select(x => x.Value).ToArray()));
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
                command.CommandText.Contains("\"AspNetUsers\"") && AfterSnapshotCredential is not null &&
                Interlocked.Exchange(ref _invoked, 1) == 0)
                await AfterSnapshotCredential();
            if (Enabled && command.Transaction?.IsolationLevel == IsolationLevel.RepeatableRead &&
                command.CommandText.Contains("\"AuditEvents\"") && AfterSnapshotEvents is not null &&
                Interlocked.Exchange(ref _invoked, 1) == 0)
                await AfterSnapshotEvents();
            return result;
        }
    }
}

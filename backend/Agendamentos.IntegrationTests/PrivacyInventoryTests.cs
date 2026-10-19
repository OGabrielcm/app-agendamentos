using System.Data;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Communications;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class PrivacyInventoryTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private const string AccountRoute = "/api/v2/minha-conta/previa-exclusao";
    private static readonly DateTime CreatedAt = new(2009, 12, 30, 8, 0, 0, DateTimeKind.Utc);
    private static readonly string[] AccountCategories =
    [
        "perfil", "sessoes", "links_acesso", "clientes_particulares", "servicos_particulares",
        "preferencias_particulares", "reservas_particulares", "series_particulares", "propostas_particulares",
        "revisoes_particulares", "comunicacoes_particulares", "capturas_particulares", "empresas_proprias",
        "vinculos", "convites_recebidos", "acordos_vinculo", "pedidos_saida", "servicos_profissionais",
        "reservas_profissionais", "propostas_profissionais", "autoria_clientes_empresa", "autoria_revisoes_empresa",
        "autoria_auditoria_empresa", "autoria_permissoes_empresa", "autoria_saidas_empresa", "referencias_identidade",
        "auditoria_conta", "recebimentos_manuais_f1"
    ];
    private static readonly string[] CompanyCategories =
    [
        "empresa", "espacos", "vinculos", "permissoes", "convites", "acordos_vinculo", "pedidos_saida", "clientes",
        "servicos", "reservas", "series", "propostas", "revisoes", "comunicacoes", "capturas", "auditoria",
        "autores_referenciados", "recebimentos_manuais_f1"
    ];
    private static readonly string[] RequiredBlockers =
    [
        "FINANCEIRO_NAO_INTEGRADO", "POLITICA_RETENCAO_INDEFINIDA", "RESOLUCAO_AGENDA_NAO_INTEGRADA"
    ];

    private static string CompanyRoute(Guid company) => $"/api/v2/empresas/{company}/previa-encerramento-definitivo";

    private TestApi Api(SqlObserver? observer = null) => new(Fixture.ConnectionString, services =>
    {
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

    private async Task<Empresa> Company(Guid owner)
    {
        await using var db = Fixture.CreateContext();
        var company = new Empresa { Nome = "Empresa sintética confidencial", ProprietarioId = owner };
        db.Empresas.Add(company);
        await db.SaveChangesAsync();
        return company;
    }

    private static async Task<ManualBookingReceiptDto> ConfirmF1(ManualReceiptTestData.Actor actor, Guid booking,
        string receiverKind)
    {
        var preview = await ManualReceiptTestData.Preview(actor, booking);
        return await ManualReceiptTestData.Confirm(actor, booking,
            ManualReceiptTestData.Input(preview, actor, receiverKind));
    }

    private async Task CreateF1Receipt(ManualReceiptTestData data, ManualReceiptTestData.Scope scope,
        ManualReceiptTestData.Actor actor, string receiverKind, string time = "10:00", bool createPaidCycle = true)
    {
        if (createPaidCycle)
            await data.Paid(receiverKind == "CompanyCash" ? null : actor.Id,
                receiverKind == "CompanyCash" ? scope.CompanyId : null);
        var booking = await data.Book(scope, time);
        await ConfirmF1(actor, booking, receiverKind);
    }

    private static ContextCustomer Customer(Guid actor, Guid? company = null) => new()
    {
        PersonalOwnerId = company is null ? actor : null,
        CompanyId = company,
        RegisteredById = actor,
        Name = "Contato sintético confidencial",
        Email = "contato-confidencial@example.test",
        Mobile = "11987654321",
        Active = false
    };

    private static ContextService Service(Guid actor, Guid? company = null) => new()
    {
        PersonalOwnerId = company is null ? actor : null,
        CompanyId = company,
        ProfessionalOwnerId = company is null ? null : actor,
        Name = "Serviço sintético confidencial",
        DurationMinutes = 30,
        Price = 80,
        Active = false
    };

    private static ContextBooking Booking(Guid actor, ContextCustomer customer, ContextService service,
        ContextBookingStatus status, int index, Guid? company = null, Guid? space = null, Guid? series = null) => new()
        {
            PersonalOwnerId = company is null ? actor : null,
            CompanyId = company,
            ProfessionalId = actor,
            SpaceId = space,
            Customer = customer,
            Service = service,
            ServiceName = service.Name,
            DurationMinutes = 30,
            Price = service.Price,
            Date = new DateOnly(2010, 1, 1).AddDays(index + (company is null ? 0 : 100)),
            StartTime = new(10, 0),
            EndTime = new(10, 30),
            StartsAtUtc = new DateTime(2010, 1, 1, 10, 0, 0, DateTimeKind.Utc).AddDays(index + (company is null ? 0 : 100)),
            EndsAtUtc = new DateTime(2010, 1, 1, 10, 30, 0, DateTimeKind.Utc).AddDays(index + (company is null ? 0 : 100)),
            CreatedAtUtc = CreatedAt,
            Status = status,
            SeriesId = series,
            SeriesIndex = series is null ? null : index + 1,
            CustomerLinkHash = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N")
        };

    private async Task<ContextSeed> SeedContext(Guid actor, Guid? company = null)
    {
        await using var db = Fixture.CreateContext();
        var customers = Enumerable.Range(0, 4).Select(_ => Customer(actor, company))
            .OrderBy(x => x.Id.ToString("N"), StringComparer.Ordinal).ToArray();
        var service = Service(actor, company);
        var space = company is null ? null : new EspacoEmpresa { EmpresaId = company.Value, Nome = "Espaço confidencial" };
        if (space is not null) db.EspacosEmpresa.Add(space);
        var series = Guid.NewGuid();
        var bookings = Enum.GetValues<ContextBookingStatus>().Select((status, index) =>
            Booking(actor, customers[0], service, status, index, company, space?.Id,
                index < 2 ? series : index == 2 ? Guid.NewGuid() : null)).ToArray();
        db.ContextCustomers.AddRange(customers);
        db.ContextBookings.AddRange(bookings);
        db.BookingChangeProposals.AddRange(Enum.GetValues<BookingProposalStatus>().Select(status =>
            new BookingChangeProposal
            {
                Booking = bookings[0],
                PersonalOwnerId = company is null ? actor : null,
                CompanyId = company,
                Customer = customers[0],
                ProfessionalId = actor,
                OriginalProfessionalId = actor,
                SpaceId = space?.Id,
                OriginalSpaceId = space?.Id,
                OriginalDate = bookings[0].Date,
                OriginalStartTime = bookings[0].StartTime,
                OriginalEndTime = bookings[0].EndTime,
                OriginalStartsAtUtc = bookings[0].StartsAtUtc,
                OriginalEndsAtUtc = bookings[0].EndsAtUtc,
                Date = bookings[0].Date,
                StartTime = new(12, 0),
                EndTime = new(12, 30),
                StartsAtUtc = bookings[0].StartsAtUtc.AddHours(2),
                EndsAtUtc = bookings[0].EndsAtUtc.AddHours(2),
                CreatedAtUtc = CreatedAt,
                ExpiresAtUtc = bookings[0].StartsAtUtc.AddHours(-1),
                DecidedAtUtc = status == BookingProposalStatus.Pending ? null : bookings[0].StartsAtUtc.AddHours(-2),
                Status = status
            }));
        db.CustomerDuplicateReviews.AddRange(new[]
        {
            (Status: CustomerDuplicateReviewStatus.Pending, First: customers[0], Second: customers[1]),
            (Status: CustomerDuplicateReviewStatus.Different, First: customers[1], Second: customers[2]),
            (Status: CustomerDuplicateReviewStatus.Merged, First: customers[2], Second: customers[3])
        }.Select(review =>
            new CustomerDuplicateReview
            {
                PersonalOwnerId = company is null ? actor : null,
                CompanyId = company,
                FirstCustomer = review.First,
                SecondCustomer = review.Second,
                EmailMatches = true,
                MobileMatches = true,
                Status = review.Status,
                CreatedAtUtc = CreatedAt,
                InitialDetectedById = actor,
                DecidedAtUtc = review.Status == CustomerDuplicateReviewStatus.Pending ? null : CreatedAt.AddHours(1),
                DecidedById = review.Status == CustomerDuplicateReviewStatus.Pending ? null : actor,
                SurvivorCustomerId = review.Status == CustomerDuplicateReviewStatus.Merged ? review.First.Id : null,
                NameSourceCustomerId = review.Status == CustomerDuplicateReviewStatus.Merged ? review.First.Id : null,
                EmailSourceCustomerId = review.Status == CustomerDuplicateReviewStatus.Merged ? review.Second.Id : null,
                MobileSourceCustomerId = review.Status == CustomerDuplicateReviewStatus.Merged ? review.First.Id : null,
                ActiveSourceCustomerId = review.Status == CustomerDuplicateReviewStatus.Merged ? review.Second.Id : null
            }));
        var mergedReview = db.CustomerDuplicateReviews.Local.Single(x => x.Status == CustomerDuplicateReviewStatus.Merged);
        db.CustomerIdentityMergeMembers.AddRange(
            new CustomerIdentityMergeMember
            {
                Customer = customers[2],
                Review = mergedReview,
                Role = CustomerIdentityMergeRole.Survivor
            },
            new CustomerIdentityMergeMember
            {
                Customer = customers[3],
                Review = mergedReview,
                Role = CustomerIdentityMergeRole.Source
            });
        foreach (var status in Enum.GetValues<NotificationStatus>())
        {
            var job = new NotificationJob
            {
                Booking = bookings[0],
                Customer = customers[0],
                PersonalOwnerId = company is null ? actor : null,
                CompanyId = company,
                Kind = NotificationKind.Confirmation,
                Status = status,
                RecipientEmail = customers[0].Email,
                Subject = "Assunto confidencial sintético",
                Body = "Corpo confidencial sintético",
                DueAtUtc = CreatedAt,
                NextAttemptAtUtc = CreatedAt,
                BookingStartsAtUtc = bookings[0].StartsAtUtc,
                CreatedAtUtc = CreatedAt,
                CapturedAtUtc = status == NotificationStatus.Captured ? CreatedAt.AddMinutes(1) : null,
                FailureCode = status == NotificationStatus.Failed ? "FALHA_SINTETICA" : null
            };
            db.NotificationJobs.Add(job);
            if (status == NotificationStatus.Captured)
                db.LocalInboxEntries.Add(new LocalInboxEntry { Job = job, CapturedAtUtc = CreatedAt.AddMinutes(1) });
        }
        if (company is null) db.ContextBookingSettings.Add(new ContextBookingSettings { UserId = actor, CancellationNoticeHours = 24 });
        db.AuditEvents.AddRange(Enumerable.Range(0, 2).Select(_ => new AuditEvent
        {
            ActorId = actor,
            EmpresaId = company,
            Action = "Teste.PrivacidadeSintetica",
            Reason = "Motivo confidencial sintético",
            ResourceId = bookings[0].Id,
            OccurredAt = CreatedAt
        }));
        await db.SaveChangesAsync();
        return new(customers, service, bookings, space);
    }

    private async Task<VinculoEmpresa> SeedMembership(Guid company, Guid member, Guid owner,
        PapelVinculo role = PapelVinculo.Profissional)
    {
        await using var db = Fixture.CreateContext();
        var invitations = Enum.GetValues<InvitationStatus>().Select(status => new CompanyInvitation
        {
            CompanyId = company,
            InviteeId = member,
            Role = role,
            Status = status,
            CreatedAtUtc = CreatedAt,
            ExpiresAtUtc = CreatedAt.AddDays(7),
            ResolvedAtUtc = status == InvitationStatus.Pending ? null : CreatedAt.AddDays(1)
        }).ToArray();
        var accepted = invitations.Single(x => x.Status == InvitationStatus.Accepted);
        var superseded = invitations.Single(x => x.Status == InvitationStatus.Superseded);
        var membership = new VinculoEmpresa
        {
            EmpresaId = company,
            UsuarioId = member,
            Papel = role,
            Estado = EstadoVinculo.Ativo,
            AcceptedInvitationId = accepted.Id
        };
        var space = await db.EspacosEmpresa.SingleAsync(x => x.EmpresaId == company);
        db.CompanyInvitations.AddRange(invitations);
        db.VinculosEmpresa.Add(membership);
        db.PermissoesVinculo.Add(new PermissaoVinculo
        {
            Vinculo = membership,
            Funcao = FuncoesEmpresa.AgendaGerir,
            ConcedidaPorId = owner,
            ConcedidaEm = CreatedAt
        });
        foreach (var (invitation, day) in new[] { (accepted, 1), (accepted, 2), (superseded, 3) })
            db.ContractedPeriods.Add(new ContractedPeriod
            {
                Invitation = invitation,
                SpaceId = space.Id,
                DayOfWeek = day,
                StartsAt = new(8, 0),
                EndsAt = new(18, 0)
            });
        db.MembershipExitRequests.AddRange(
            new MembershipExitRequest
            {
                Membership = membership,
                DesiredExitDate = new(2010, 1, 1),
                RequestedAtUtc = CreatedAt,
                Status = MembershipExitStatus.Pending
            },
            new MembershipExitRequest
            {
                Membership = membership,
                DesiredExitDate = new(2009, 12, 31),
                RequestedAtUtc = CreatedAt,
                Status = MembershipExitStatus.Completed,
                DecidedById = owner,
                DecidedAtUtc = CreatedAt.AddHours(1),
                CompletedAtUtc = CreatedAt.AddDays(1)
            });
        await db.SaveChangesAsync();
        return membership;
    }

    private async Task SeedCredentials(Guid actor)
    {
        await using var db = Fixture.CreateContext();
        var stamp = (await db.Users.SingleAsync(x => x.Id == actor)).SecurityStamp!;
        var now = DateTime.UtcNow;
        foreach (var state in new[] { "valid", "expired", "revoked", "stamp" })
            db.BrowserSessions.Add(new BrowserSession
            {
                UserId = actor,
                TokenHash = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"),
                SecurityStamp = state == "stamp" ? "stamp-obsoleto-sintetico" : stamp,
                ExpiresAt = state == "expired" ? now.AddDays(-1) : now.AddDays(1),
                RevokedAt = state == "revoked" ? now : null
            });
        foreach (var state in new[] { "valid", "expired", "used", "stamp" })
            db.AccountLinks.Add(new AccountLink
            {
                UserId = actor,
                TokenHash = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"),
                SecurityStamp = state == "stamp" ? "stamp-obsoleto-sintetico" : stamp,
                Purpose = "activate",
                ExpiresAt = state == "expired" ? now.AddDays(-1) : now.AddDays(1),
                UsedAt = state == "used" ? now : null
            });
        var role = new IdentityRole<Guid> { Id = Guid.NewGuid(), Name = actor.ToString("N"), NormalizedName = actor.ToString("N").ToUpperInvariant() };
        db.Roles.Add(role);
        db.UserClaims.Add(new IdentityUserClaim<Guid> { UserId = actor, ClaimType = "claim-sintetico", ClaimValue = "valor-confidencial" });
        db.UserLogins.Add(new IdentityUserLogin<Guid> { UserId = actor, LoginProvider = "sintetico", ProviderKey = actor.ToString("N"), ProviderDisplayName = "Login confidencial" });
        db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = actor, RoleId = role.Id });
        db.UserTokens.Add(new IdentityUserToken<Guid> { UserId = actor, LoginProvider = "sintetico", Name = "token", Value = "token-confidencial" });
        await db.SaveChangesAsync();
    }

    private static async Task<JsonElement> Read(HttpClient client, string route)
    {
        using var response = (await client.GetAsync(route)).EnsureSuccessStatusCode();
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
        Assert.Null(response.Content.Headers.ContentDisposition);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<JsonElement> Rejection(HttpClient client, string route, HttpStatusCode status)
    {
        using var response = await client.GetAsync(route);
        Assert.Equal(status, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
        var error = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(error.TryGetProperty("counts", out _));
        Assert.False(error.TryGetProperty("references", out _));
        return error;
    }

    private static void Envelope(JsonElement body, Guid subject, bool company)
    {
        Assert.Equal(new[] { "blockers", "canExecute", "counts", "dependencies", "eligibility", "generatedAtUtc",
            "readonly", "references", "schemaVersion", "scope", "subjectId" }, body.EnumerateObject().Select(x => x.Name).Order());
        Assert.Equal(1, body.GetProperty("schemaVersion").GetInt32());
        Assert.Equal(company ? "empresa" : "conta", body.GetProperty("scope").GetString());
        Assert.Equal(subject, body.GetProperty("subjectId").GetGuid());
        Assert.True(body.GetProperty("readonly").GetBoolean());
        Assert.False(body.GetProperty("canExecute").GetBoolean());
        Assert.Equal("indeterminada", body.GetProperty("eligibility").GetString());
        Assert.Equal(TimeSpan.Zero, body.GetProperty("generatedAtUtc").GetDateTimeOffset().Offset);
        Assert.Equal((company ? CompanyCategories : AccountCategories).Order(), body.GetProperty("counts")
            .EnumerateArray().Select(x => x.GetProperty("category").GetString()).Order());
        foreach (var row in body.GetProperty("counts").EnumerateArray())
        {
            Assert.Equal(new[] { "action", "category", "count", "purpose", "scheduledCount" }, row.EnumerateObject().Select(x => x.Name).Order());
            Assert.True(row.GetProperty("count").GetInt64() >= 0);
            Assert.False(string.IsNullOrWhiteSpace(row.GetProperty("purpose").GetString()));
            Assert.Contains(row.GetProperty("action").GetString(),
                new[] { "pendente_politica", "preservacao_minima_a_definir", "resolver_antes", "revogar_na_execucao" });
            var scheduled = row.GetProperty("scheduledCount");
            if (scheduled.ValueKind != JsonValueKind.Null)
                Assert.InRange(scheduled.GetInt64(), 0, row.GetProperty("count").GetInt64());
        }
        var blockers = body.GetProperty("blockers").EnumerateArray().ToArray();
        foreach (var code in RequiredBlockers) Assert.Contains(blockers, x => x.GetProperty("code").GetString() == code);
        foreach (var blocker in blockers)
        {
            Assert.Equal(new[] { "code", "count", "message" }, blocker.EnumerateObject().Select(x => x.Name).Order());
            Assert.False(string.IsNullOrWhiteSpace(blocker.GetProperty("message").GetString()));
            if (blocker.GetProperty("count").ValueKind != JsonValueKind.Null) Assert.True(blocker.GetProperty("count").GetInt64() >= 0);
        }
        var dependencies = body.GetProperty("dependencies").EnumerateArray().ToArray();
        Assert.True(dependencies.Length >= 4);
        Assert.Contains(dependencies, x => x.GetProperty("code").GetString()!.Contains("BACKUP", StringComparison.OrdinalIgnoreCase));
        foreach (var dependency in dependencies)
        {
            Assert.Equal(new[] { "code", "message", "status" }, dependency.EnumerateObject().Select(x => x.Name).Order());
            Assert.Contains(dependency.GetProperty("status").GetString(), new[] { "nao_integrada", "nao_definida" });
            Assert.False(string.IsNullOrWhiteSpace(dependency.GetProperty("message").GetString()));
        }
        foreach (var reference in body.GetProperty("references").EnumerateArray())
        {
            Assert.Equal(new[] { "id", "kind", "status" }, reference.EnumerateObject().Select(x => x.Name).Order());
            Assert.Contains(reference.GetProperty("kind").GetString(), company ? new[] { "empresa" } : new[] { "empresa_propria", "vinculo" });
            Assert.NotEqual(Guid.Empty, reference.GetProperty("id").GetGuid());
            Assert.Contains(reference.GetProperty("status").ValueKind, new[] { JsonValueKind.Null, JsonValueKind.String });
        }
    }

    private static void Count(JsonElement body, string category, long count, long? scheduled = null)
    {
        var row = Assert.Single(body.GetProperty("counts").EnumerateArray(), x => x.GetProperty("category").GetString() == category);
        Assert.Equal(count, row.GetProperty("count").GetInt64());
        if (scheduled is null) Assert.Equal(JsonValueKind.Null, row.GetProperty("scheduledCount").ValueKind);
        else Assert.Equal(scheduled.Value, row.GetProperty("scheduledCount").GetInt64());
    }

    private static void Blocker(JsonElement body, string code, long count) => Assert.Equal(count,
        Assert.Single(body.GetProperty("blockers").EnumerateArray(), x => x.GetProperty("code").GetString() == code).GetProperty("count").GetInt64());

    private static void ContextCounts(JsonElement body, bool company)
    {
        Count(body, company ? "clientes" : "clientes_particulares", 4);
        Count(body, company ? "servicos" : "servicos_particulares", 1);
        Count(body, company ? "reservas" : "reservas_particulares", 4, 1);
        Count(body, company ? "series" : "series_particulares", 2);
        Count(body, company ? "propostas" : "propostas_particulares", 5, 1);
        Count(body, company ? "revisoes" : "revisoes_particulares", 3, 1);
        Count(body, company ? "comunicacoes" : "comunicacoes_particulares", 4, 2);
        Count(body, company ? "capturas" : "capturas_particulares", 1);
    }

    private static void NoPrivatePayload(JsonElement body, params Guid[] forbiddenIds)
    {
        var raw = body.GetRawText();
        foreach (var field in new[] { "passwordHash", "securityStamp", "tokenHash", "customerLinkHash", "recipientEmail",
            "phoneNumber", "accessToken", "contato-confidencial@example.test", "11987654321", "Contato sintético confidencial",
            "Serviço sintético confidencial", "Espaço confidencial", "Empresa sintética confidencial",
            "Assunto confidencial sintético", "Corpo confidencial sintético", "Motivo confidencial sintético",
            "claim-sintetico", "valor-confidencial", "Login confidencial", "token-confidencial" })
            Assert.DoesNotContain(field, raw, StringComparison.OrdinalIgnoreCase);
        foreach (var id in forbiddenIds) Assert.DoesNotContain(id.ToString(), raw, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task EmptyAccountRemainsIndeterminateAndNeverInitializesPreferencesOrDeclaresFinancialSafety()
    {
        await using var api = Api();
        var (client, actor) = await Account(api);
        using var account = client;
        var body = await Read(client, AccountRoute);
        Envelope(body, actor, false);
        foreach (var row in body.GetProperty("counts").EnumerateArray())
            Assert.Equal(row.GetProperty("category").GetString() == "perfil" ? 1L : 0L, row.GetProperty("count").GetInt64());
        Assert.Empty(body.GetProperty("references").EnumerateArray());
        Assert.Equal(RequiredBlockers.Order(), body.GetProperty("blockers").EnumerateArray().Select(x => x.GetProperty("code").GetString()).Order());
        await using var db = Fixture.CreateContext();
        Assert.Empty(await db.ContextBookingSettings.ToListAsync());
        Assert.Empty(await db.AuditEvents.ToListAsync());
    }

    [Fact]
    public async Task AccountCountsPersonalHistoryOwnProfessionalReferencesAndAuthorshipWithoutForeignData()
    {
        await using var api = Api();
        var (client, actor) = await Account(api, true);
        using var account = client;
        var (otherClient, outsider) = await Account(api);
        using var other = otherClient;
        var ownCompany = await Company(actor);
        var foreignCompany = await Company(outsider);
        var personal = await SeedContext(actor);
        var foreignPersonal = await SeedContext(outsider);
        var own = await SeedContext(actor, ownCompany.Id);
        var foreign = await SeedContext(outsider, foreignCompany.Id);
        await SeedMembership(ownCompany.Id, outsider, actor);
        var membership = await SeedMembership(foreignCompany.Id, actor, outsider);
        await SeedCredentials(actor);
        await SeedCredentials(outsider);
        var body = await Read(client, AccountRoute + $"?actor={outsider}&companyId={foreignCompany.Id}");
        Envelope(body, actor, false);
        ContextCounts(body, false);
        Count(body, "perfil", 1);
        Count(body, "sessoes", 5, 2);
        Count(body, "links_acesso", 4, 1);
        Count(body, "preferencias_particulares", 1);
        Count(body, "empresas_proprias", 1);
        Count(body, "vinculos", 1, 1);
        Count(body, "convites_recebidos", 5, 1);
        Count(body, "acordos_vinculo", 3);
        Count(body, "pedidos_saida", 2, 1);
        Count(body, "servicos_profissionais", 1);
        Count(body, "reservas_profissionais", 4, 1);
        Count(body, "propostas_profissionais", 5, 1);
        Count(body, "autoria_clientes_empresa", 4);
        Count(body, "autoria_revisoes_empresa", 3);
        Count(body, "autoria_auditoria_empresa", 2);
        Count(body, "autoria_permissoes_empresa", 1);
        Count(body, "autoria_saidas_empresa", 1);
        Count(body, "referencias_identidade", 4);
        Count(body, "auditoria_conta", 2);
        Blocker(body, "EMPRESAS_PROPRIAS", 1);
        Blocker(body, "VINCULOS_NAO_ENCERRADOS", 1);
        Blocker(body, "ATENDIMENTOS_NAO_RESOLVIDOS", 2);
        Blocker(body, "PROPOSTAS_PENDENTES", 2);
        Blocker(body, "CONVITES_PENDENTES", 1);
        Blocker(body, "SAIDAS_PENDENTES", 1);
        var references = body.GetProperty("references").EnumerateArray().ToArray();
        Assert.Equal(2, references.Length);
        Assert.Equal(ownCompany.Id, Assert.Single(references, x => x.GetProperty("kind").GetString() == "empresa_propria").GetProperty("id").GetGuid());
        var link = Assert.Single(references, x => x.GetProperty("kind").GetString() == "vinculo");
        Assert.Equal(membership.Id, link.GetProperty("id").GetGuid());
        Assert.Equal("Ativo", link.GetProperty("status").GetString());
        NoPrivatePayload(body, outsider, foreignCompany.Id, personal.Customers[0].Id, personal.Bookings[0].Id,
            own.Customers[0].Id, own.Bookings[0].Id, foreignPersonal.Customers[0].Id, foreign.Bookings[0].Id);
    }

    [Fact]
    public async Task CompanyInventoryCoversEveryCategoryAndCountsDistinctAuthorsWithinItsContext()
    {
        await using var api = Api();
        var (client, actor) = await Account(api);
        using var account = client;
        var (otherClient, outsider) = await Account(api);
        using var other = otherClient;
        var company = await Company(actor);
        var foreignCompany = await Company(outsider);
        var own = await SeedContext(actor, company.Id);
        var foreign = await SeedContext(outsider, foreignCompany.Id);
        await SeedContext(actor);
        await SeedMembership(company.Id, outsider, actor);
        await SeedMembership(foreignCompany.Id, actor, outsider);
        var body = await Read(client, CompanyRoute(company.Id));
        Envelope(body, company.Id, true);
        ContextCounts(body, true);
        Count(body, "empresa", 1);
        Count(body, "espacos", 1);
        Count(body, "vinculos", 1, 1);
        Count(body, "permissoes", 1);
        Count(body, "convites", 5, 1);
        Count(body, "acordos_vinculo", 3);
        Count(body, "pedidos_saida", 2, 1);
        Count(body, "auditoria", 2);
        Count(body, "autores_referenciados", 2);
        Blocker(body, "VINCULOS_NAO_ENCERRADOS", 1);
        Blocker(body, "ATENDIMENTOS_NAO_RESOLVIDOS", 1);
        Blocker(body, "PROPOSTAS_PENDENTES", 1);
        Blocker(body, "CONVITES_PENDENTES", 1);
        Blocker(body, "SAIDAS_PENDENTES", 1);
        Assert.Equal(company.Id, Assert.Single(body.GetProperty("references").EnumerateArray()).GetProperty("id").GetGuid());
        NoPrivatePayload(body, actor, outsider, foreignCompany.Id, own.Customers[0].Id, own.Bookings[0].Id, foreign.Bookings[0].Id);
    }

    [Fact]
    public async Task F1ReceiptsUseAccountForeignKeysAndExactCompanyOriginWithoutFinancialDetails()
    {
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api();
        using var personal = await data.Personal(api);
        using var company = await data.Company(api);
        using var otherCompany = await data.Company(api);
        using var attendant = await data.Attendant(api, company);
        await data.Grant(company, attendant, FuncoesEmpresa.FinanceiroPagamentosConfirmar, true);
        await CreateF1Receipt(data, personal, personal.Owner, "Personal");
        await CreateF1Receipt(data, company, company.Owner, "CompanyCash");
        await CreateF1Receipt(data, company, company.Professional, "ProfessionalDirect", "11:00");
        await CreateF1Receipt(data, company, attendant, "CompanyCash", "12:00", createPaidCycle: false);
        await CreateF1Receipt(data, otherCompany, otherCompany.Owner, "CompanyCash");

        var personalAccount = await Read(personal.Owner.Client, AccountRoute);
        var companyOwnerAccount = await Read(company.Owner.Client, AccountRoute);
        var companyProfessionalAccount = await Read(company.Professional.Client, AccountRoute);
        var companyAttendantAccount = await Read(attendant.Client, AccountRoute);
        var companyInventory = await Read(company.Owner.Client, CompanyRoute(company.CompanyId!.Value));
        var otherCompanyInventory = await Read(otherCompany.Owner.Client, CompanyRoute(otherCompany.CompanyId!.Value));
        Envelope(personalAccount, personal.Owner.Id, false);
        Envelope(companyOwnerAccount, company.Owner.Id, false);
        Envelope(companyProfessionalAccount, company.Professional.Id, false);
        Envelope(companyAttendantAccount, attendant.Id, false);
        Envelope(companyInventory, company.CompanyId.Value, true);
        Envelope(otherCompanyInventory, otherCompany.CompanyId.Value, true);
        Count(personalAccount, "recebimentos_manuais_f1", 1);
        Count(companyOwnerAccount, "recebimentos_manuais_f1", 1);
        Count(companyProfessionalAccount, "recebimentos_manuais_f1", 3);
        Count(companyAttendantAccount, "recebimentos_manuais_f1", 1);
        Count(companyInventory, "recebimentos_manuais_f1", 3);
        Count(otherCompanyInventory, "recebimentos_manuais_f1", 1);

        await using var db = Fixture.CreateContext();
        var receipts = (await db.Set<ManualBookingReceipt>().ToArrayAsync()).ToArray();
        Assert.Equal(5, receipts.Length);
        foreach (var body in new[] { personalAccount, companyOwnerAccount, companyProfessionalAccount, companyAttendantAccount, companyInventory, otherCompanyInventory })
            NoReceiptDetails(body, receipts);
    }

    private static void NoReceiptDetails(JsonElement body, IEnumerable<ManualBookingReceipt> receipts)
    {
        var raw = body.GetRawText();
        foreach (var field in new[] { "bookingId", "customerId", "customerName", "serviceId", "serviceName", "receiptId",
            "receiverKind", "receiverUserId", "receiverName", "financialOwnerUserId", "financialTermsVersionId",
            "originalProfessionalId", "actorId", "priceCents", "currency", "snapshotState", "confirmedAtUtc" })
            Assert.DoesNotContain(field, raw, StringComparison.OrdinalIgnoreCase);
        foreach (var receipt in receipts)
        {
            foreach (var value in new[] { receipt.Id.ToString(), receipt.BookingId.ToString(), receipt.CustomerId.ToString(),
                receipt.ServiceId.ToString(), receipt.PriceCents.ToString(), receipt.Currency, receipt.ReceiverKind.ToString(),
                receipt.CustomerName, receipt.ServiceName, receipt.ReceiverName })
                Assert.DoesNotContain(value, raw, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task PersonalReferencesAndAuthorshipDoNotRequireOwnershipOrOpenCompanyData()
    {
        await using var api = Api();
        var (client, actor) = await Account(api);
        using var account = client;
        var (otherClient, outsider) = await Account(api);
        using var other = otherClient;
        var company = await Company(outsider);
        var seed = await SeedContext(outsider, company.Id);
        await SeedMembership(company.Id, outsider, outsider);
        var unavailableAuthor = Guid.NewGuid();
        await using (var db = Fixture.CreateContext())
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            await CustomerIdentityTestGuards.SetReviewGuardsAsync(db, false);
            try
            {
                (await db.ContextCustomers.SingleAsync(x => x.Id == seed.Customers[1].Id)).RegisteredById = actor;
                (await db.ContextServices.SingleAsync()).ProfessionalOwnerId = actor;
                (await db.ContextBookings.SingleAsync(x => x.Status == ContextBookingStatus.Cancelado)).ProfessionalId = actor;
                (await db.BookingChangeProposals.SingleAsync(x => x.Status == BookingProposalStatus.Rejected)).OriginalProfessionalId = actor;
                (await db.CustomerDuplicateReviews.SingleAsync(x => x.Status == CustomerDuplicateReviewStatus.Different)).DecidedById = actor;
                (await db.PermissoesVinculo.SingleAsync()).ConcedidaPorId = actor;
                (await db.MembershipExitRequests.SingleAsync(x => x.Status == MembershipExitStatus.Completed)).DecidedById = actor;
                db.AuditEvents.AddRange(
                    new AuditEvent { EmpresaId = company.Id, ActorId = actor, Action = "Teste.Autoria", OccurredAt = CreatedAt },
                    new AuditEvent { EmpresaId = company.Id, ActorId = unavailableAuthor, Action = "Teste.AutorIndisponivel", OccurredAt = CreatedAt },
                    new AuditEvent { ActorId = outsider, ResourceId = actor, Action = "Teste.ReferenciaConta", OccurredAt = CreatedAt },
                    new AuditEvent { ActorId = actor, ResourceId = outsider, Action = "Teste.AutoriaConta", OccurredAt = CreatedAt });
                await db.SaveChangesAsync();
                await CustomerIdentityTestGuards.SetReviewGuardsAsync(db, true);
                await transaction.CommitAsync();
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }
        var body = await Read(client, AccountRoute);
        Envelope(body, actor, false);
        Count(body, "empresas_proprias", 0);
        Count(body, "vinculos", 0, 0);
        Count(body, "servicos_profissionais", 1);
        Count(body, "reservas_profissionais", 1, 0);
        Count(body, "propostas_profissionais", 1, 0);
        Count(body, "autoria_clientes_empresa", 1);
        Count(body, "autoria_revisoes_empresa", 1);
        Count(body, "autoria_permissoes_empresa", 1);
        Count(body, "autoria_saidas_empresa", 1);
        Count(body, "autoria_auditoria_empresa", 1);
        Count(body, "auditoria_conta", 2);
        Assert.Empty(body.GetProperty("references").EnumerateArray());
        NoPrivatePayload(body, outsider, company.Id, unavailableAuthor, seed.Customers[1].Id, seed.Bookings[0].Id);
        await Rejection(client, CompanyRoute(company.Id), HttpStatusCode.NotFound);
        var companyBody = await Read(otherClient, CompanyRoute(company.Id));
        Envelope(companyBody, company.Id, true);
        Count(companyBody, "autores_referenciados", 3);
    }

    [Fact]
    public async Task MembershipAndExitPendingCountsIncludePendingActiveAndApprovedButExcludeClosedHistory()
    {
        await using var api = Api();
        var (client, actor) = await Account(api);
        using var account = client;
        var (otherClient, outsider) = await Account(api);
        using var other = otherClient;
        await using (var db = Fixture.CreateContext())
        {
            foreach (var state in Enum.GetValues<EstadoVinculo>())
            {
                var membership = new VinculoEmpresa
                {
                    Empresa = new Empresa { Nome = "Empresa sintética histórica", ProprietarioId = outsider },
                    UsuarioId = actor,
                    Papel = PapelVinculo.Profissional,
                    Estado = state
                };
                var status = state switch
                {
                    EstadoVinculo.Pendente => MembershipExitStatus.Pending,
                    EstadoVinculo.Ativo => MembershipExitStatus.Approved,
                    _ => MembershipExitStatus.Completed
                };
                db.MembershipExitRequests.Add(new MembershipExitRequest
                {
                    Membership = membership,
                    DesiredExitDate = new(2010, 1, 1),
                    RequestedAtUtc = CreatedAt,
                    Status = status,
                    DecidedAtUtc = status == MembershipExitStatus.Pending ? null : CreatedAt.AddHours(1),
                    DecidedById = status == MembershipExitStatus.Pending ? null : outsider,
                    CompletedAtUtc = status == MembershipExitStatus.Completed ? CreatedAt.AddDays(1) : null
                });
            }
            await db.SaveChangesAsync();
        }
        var body = await Read(client, AccountRoute);
        Envelope(body, actor, false);
        Count(body, "vinculos", 3, 2);
        Count(body, "pedidos_saida", 3, 2);
        Blocker(body, "VINCULOS_NAO_ENCERRADOS", 2);
        Blocker(body, "SAIDAS_PENDENTES", 2);
        Assert.Equal(Enum.GetNames<EstadoVinculo>().Order(), body.GetProperty("references").EnumerateArray()
            .Select(x => x.GetProperty("status").GetString()).Order());
    }

    [Theory]
    [InlineData(PapelVinculo.Atendente)]
    [InlineData(PapelVinculo.Profissional)]
    public async Task OnlyCurrentOwnerCanReadEvenWithInactiveSubscriptionAndPilot(PapelVinculo role)
    {
        await using var api = Api();
        var (ownerClient, owner) = await Account(api);
        using var ownerAccount = ownerClient;
        var (memberClient, member) = await Account(api);
        using var memberAccount = memberClient;
        var company = await Company(owner);
        await SeedContext(owner, company.Id);
        await SeedMembership(company.Id, member, owner, role);
        var (_, email, password) = await api.AccountAsync();
        await using (var scope = api.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<AccountAdministration>().GrantManagerAsync(email, default);
        using var manager = api.CreateClient();
        manager.DefaultRequestHeaders.Authorization = new("Bearer", await api.LoginAsync(manager, email, password));
        using var anonymous = api.CreateClient();
        await Rejection(anonymous, AccountRoute, HttpStatusCode.Unauthorized);
        await Rejection(anonymous, CompanyRoute(company.Id), HttpStatusCode.Unauthorized);
        await Rejection(memberClient, CompanyRoute(company.Id), HttpStatusCode.NotFound);
        await Rejection(manager, CompanyRoute(company.Id), HttpStatusCode.NotFound);
        await Rejection(ownerClient, CompanyRoute(Guid.NewGuid()), HttpStatusCode.NotFound);
        Envelope(await Read(ownerClient, CompanyRoute(company.Id)), company.Id, true);
        await using var db = Fixture.CreateContext();
        Assert.False((await db.Empresas.SingleAsync()).AssinaturaAtiva);
        Assert.False((await db.Empresas.SingleAsync()).PilotoAtivo);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PreviewUsesReadonlyRepeatableReadAndPreservesEveryPersistedTable(bool companyScope)
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        var (client, actor) = await Account(api, true);
        using var account = client;
        var company = await Company(actor);
        await SeedContext(actor);
        await SeedContext(actor, company.Id);
        await SeedCredentials(actor);
        var before = await DatabaseSnapshot();
        observer.Enabled = true;
        Envelope(await Read(client, companyScope ? CompanyRoute(company.Id) : AccountRoute), companyScope ? company.Id : actor, companyScope);
        observer.Enabled = false;
        Assert.NotEmpty(observer.Commands);
        Assert.All(observer.Commands, sql => Assert.True(sql.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase) ||
            sql.Trim().TrimEnd(';').Equals("SET TRANSACTION READ ONLY", StringComparison.OrdinalIgnoreCase), sql));
        Assert.All(observer.Commands, sql => Assert.DoesNotContain("count(*)::int", sql, StringComparison.OrdinalIgnoreCase));
        Assert.Equal("repeatable read", observer.Isolation);
        Assert.Equal("on", observer.ReadOnly);
        Assert.Equal(before, await DatabaseSnapshot());
    }

    [Fact]
    public async Task F1ReceiptCountsAreReadonlyRepeatableReadAndPreserveEveryPersistedTable()
    {
        var observer = new SqlObserver();
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api(observer);
        using var company = await data.Company(api);
        await CreateF1Receipt(data, company, company.Owner, "CompanyCash");
        var before = await DatabaseSnapshot();
        observer.Enabled = true;
        var account = await Read(company.Owner.Client, AccountRoute);
        var enterprise = await Read(company.Owner.Client, CompanyRoute(company.CompanyId!.Value));
        observer.Enabled = false;
        Envelope(account, company.Owner.Id, false);
        Envelope(enterprise, company.CompanyId.Value, true);
        Count(account, "recebimentos_manuais_f1", 1);
        Count(enterprise, "recebimentos_manuais_f1", 1);
        Assert.All(observer.Commands, sql => Assert.True(sql.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase) ||
            sql.Trim().TrimEnd(';').Equals("SET TRANSACTION READ ONLY", StringComparison.OrdinalIgnoreCase), sql));
        Assert.Contains(observer.Commands, sql => sql.Contains("\"ManualBookingReceipts\"", StringComparison.Ordinal) &&
            sql.Contains("count(", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("repeatable read", observer.Isolation);
        Assert.Equal("on", observer.ReadOnly);
        Assert.Equal(before, await DatabaseSnapshot());
    }

    [Fact]
    public async Task F1ReceiptCountIsWithheldWhenItsCurrentCompanyOwnerSessionIsRevokedDuringSnapshot()
    {
        var observer = new SqlObserver();
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api(observer);
        using var company = await data.Company(api, browser: true);
        await CreateF1Receipt(data, company, company.Owner, "CompanyCash");
        observer.DuringInventory = () => Invalidate(company.Owner.Id, "revoke");
        observer.Enabled = true;
        using var response = await company.Owner.Client.GetAsync(CompanyRoute(company.CompanyId!.Value));
        observer.Enabled = false;
        Assert.True(observer.Invoked);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Contains(response.Headers.Pragma!, x => x.Name.Equals("no-cache", StringComparison.OrdinalIgnoreCase));
        var error = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(error.TryGetProperty("counts", out _));
        Assert.False(error.TryGetProperty("references", out _));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task F1ReceiptInsertedDuringInventoryDoesNotChangeTheEstablishedSnapshot(bool companyScope)
    {
        var observer = new SqlObserver();
        var data = new ManualReceiptTestData(Fixture);
        await using var api = data.Api(observer);
        using var scope = companyScope ? await data.Company(api) : await data.Personal(api);
        var actor = scope.Owner;
        var receiverKind = companyScope ? "CompanyCash" : "Personal";
        await data.Paid(companyScope ? null : actor.Id, scope.CompanyId);
        var firstBooking = await data.Book(scope);
        await ConfirmF1(actor, firstBooking, receiverKind);
        var secondBooking = await data.Book(scope, "11:00");
        observer.DuringInventory = async () =>
        {
            await ConfirmF1(actor, secondBooking, receiverKind);
        };
        observer.Enabled = true;
        var body = await Read(actor.Client, companyScope ? CompanyRoute(scope.CompanyId!.Value) : AccountRoute);
        observer.Enabled = false;
        Assert.True(observer.Invoked);
        Envelope(body, companyScope ? scope.CompanyId!.Value : actor.Id, companyScope);
        Count(body, "recebimentos_manuais_f1", 1);
        await using var db = Fixture.CreateContext();
        var persistedCount = companyScope
            ? await db.Set<ManualBookingReceipt>().CountAsync(x => x.CompanyId == scope.CompanyId)
            : await db.Set<ManualBookingReceipt>().CountAsync(x => x.ActorId == actor.Id);
        Assert.Equal(2, persistedCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConcurrentInsertBetweenCountsDoesNotMixSnapshots(bool companyScope)
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        var (client, actor) = await Account(api);
        using var account = client;
        var company = companyScope ? await Company(actor) : null;
        var seed = await SeedContext(actor, company?.Id);
        observer.DuringInventory = async () =>
        {
            await using var db = Fixture.CreateContext();
            await using var transaction = await db.Database.BeginTransactionAsync();
            var customer = Customer(actor, company?.Id);
            var service = Service(actor, company?.Id);
            db.ContextBookings.Add(Booking(actor, customer, service, ContextBookingStatus.Cancelado, 10, company?.Id, seed.Space?.Id));
            db.AuditEvents.Add(new AuditEvent { ActorId = actor, EmpresaId = company?.Id, Action = "Teste.AposSnapshot", OccurredAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        };
        observer.Enabled = true;
        var body = await Read(client, companyScope ? CompanyRoute(company!.Id) : AccountRoute);
        observer.Enabled = false;
        Assert.True(observer.Invoked);
        ContextCounts(body, companyScope);
        Count(body, companyScope ? "auditoria" : "auditoria_conta", 2);
        await using var after = Fixture.CreateContext();
        Assert.Equal(5, await after.ContextCustomers.CountAsync());
        Assert.Equal(2, await after.ContextServices.CountAsync());
        Assert.Equal(5, await after.ContextBookings.CountAsync());
        Assert.Equal(3, await after.AuditEvents.CountAsync());
    }

    [Theory]
    [InlineData(false, false, "revoke")]
    [InlineData(false, true, "revoke")]
    [InlineData(false, false, "deactivate")]
    [InlineData(false, true, "deactivate")]
    [InlineData(false, false, "stamp")]
    [InlineData(false, true, "stamp")]
    [InlineData(true, false, "revoke")]
    [InlineData(true, true, "revoke")]
    [InlineData(true, false, "deactivate")]
    [InlineData(true, true, "deactivate")]
    [InlineData(true, false, "stamp")]
    [InlineData(true, true, "stamp")]
    public async Task CredentialsInvalidatedDuringSnapshotCannotReceiveEitherPreview(bool companyScope, bool cookie, string mutation)
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        var (client, actor) = await Account(api, true);
        using var account = client;
        if (cookie) client.DefaultRequestHeaders.Authorization = null;
        var company = companyScope ? await Company(actor) : null;
        await SeedContext(actor, company?.Id);
        observer.DuringInventory = () => Invalidate(actor, mutation);
        observer.Enabled = true;
        using var response = await client.GetAsync(companyScope ? CompanyRoute(company!.Id) : AccountRoute);
        observer.Enabled = false;
        Assert.True(observer.Invoked);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
        var error = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(error.TryGetProperty("counts", out _));
        Assert.False(error.TryGetProperty("references", out _));
        Assert.Null(response.Content.Headers.ContentDisposition);
        await Rejection(client, companyScope ? CompanyRoute(company!.Id) : AccountRoute, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task OwnershipTransferredDuringSnapshotIsRecheckedOutsideTheSnapshotBeforeDelivery()
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        var (client, actor) = await Account(api);
        using var account = client;
        var (otherClient, successor) = await Account(api);
        using var other = otherClient;
        var company = await Company(actor);
        await SeedContext(actor, company.Id);
        observer.DuringInventory = async () =>
        {
            await using var db = Fixture.CreateContext();
            await db.Empresas.Where(x => x.Id == company.Id).ExecuteUpdateAsync(set => set.SetProperty(x => x.ProprietarioId, successor));
        };
        observer.Enabled = true;
        using var rejected = await client.GetAsync(CompanyRoute(company.Id));
        observer.Enabled = false;
        Assert.True(observer.Invoked);
        Assert.Equal(HttpStatusCode.NotFound, rejected.StatusCode);
        Assert.True(rejected.Headers.CacheControl!.NoStore);
        Assert.DoesNotContain("counts", await rejected.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        Envelope(await Read(otherClient, CompanyRoute(company.Id)), company.Id, true);
        await Rejection(client, CompanyRoute(company.Id), HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData(1000, 0)]
    [InlineData(1001, 0)]
    [InlineData(0, 1001)]
    [InlineData(500, 501)]
    public async Task ReferenceLimitAppliesToCombinedReferencesAndRejectsEntireDocument(int owned, int memberships)
    {
        await using var api = Api();
        var (client, actor) = await Account(api);
        using var account = client;
        var (otherClient, outsider) = await Account(api);
        using var other = otherClient;
        await using (var db = Fixture.CreateContext())
        {
            db.Empresas.AddRange(Enumerable.Range(0, owned).Select(_ =>
                new Empresa { Nome = "Empresa sintética de limite", ProprietarioId = actor }));
            db.VinculosEmpresa.AddRange(Enumerable.Range(0, memberships).Select(_ => new VinculoEmpresa
            {
                Empresa = new Empresa { Nome = "Empresa sintética de vínculo", ProprietarioId = outsider },
                UsuarioId = actor,
                Papel = PapelVinculo.Profissional,
                Estado = EstadoVinculo.Encerrado
            }));
            await db.SaveChangesAsync();
        }
        using var response = await client.GetAsync(AccountRoute);
        Assert.True(response.Headers.CacheControl!.NoStore);
        if (owned + memberships == 1000)
        {
            response.EnsureSuccessStatusCode();
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Envelope(body, actor, false);
            Assert.Equal(1000, body.GetProperty("references").GetArrayLength());
        }
        else
        {
            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
            var error = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("PREVIA_LIMITE", error.GetProperty("codigo").GetString());
            Assert.False(error.TryGetProperty("counts", out _));
            Assert.False(error.TryGetProperty("references", out _));
            Assert.False(error.TryGetProperty("canExecute", out _));
        }
        await using var after = Fixture.CreateContext();
        Assert.Equal(owned + memberships, await after.Empresas.CountAsync());
        Assert.Equal(memberships, await after.VinculosEmpresa.CountAsync());
    }

    private async Task Invalidate(Guid actor, string mutation)
    {
        await using var db = Fixture.CreateContext();
        if (mutation == "revoke")
            await db.BrowserSessions.Where(x => x.UserId == actor).ExecuteUpdateAsync(set => set.SetProperty(x => x.RevokedAt, DateTime.UtcNow));
        else if (mutation == "deactivate")
            await db.Users.Where(x => x.Id == actor).ExecuteUpdateAsync(set => set.SetProperty(x => x.AccessEnabled, false));
        else
            await db.Users.Where(x => x.Id == actor).ExecuteUpdateAsync(set => set.SetProperty(x => x.SecurityStamp, Guid.NewGuid().ToString("N")));
    }

    private async Task<string> DatabaseSnapshot()
    {
        await using var db = Fixture.CreateContext();
        var tables = db.Model.GetEntityTypes().Select(x => x.GetTableName()!).Distinct().Order().ToArray();
        await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync();
        var snapshot = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var table in tables)
        {
            var quoted = table.Replace("\"", "\"\"", StringComparison.Ordinal);
            await using var command = new NpgsqlCommand($"SELECT COALESCE(jsonb_agg(row_data ORDER BY row_data::text), '[]'::jsonb)::text FROM (SELECT to_jsonb(t) AS row_data FROM \"{quoted}\" t) rows", connection);
            snapshot.Add(table, (string)(await command.ExecuteScalarAsync())!);
        }
        return JsonSerializer.Serialize(snapshot);
    }

    private sealed record ContextSeed(ContextCustomer[] Customers, ContextService Service,
        ContextBooking[] Bookings, EspacoEmpresa? Space);

    private sealed class ObservedFactory(string connection, SqlObserver observer) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connection).AddInterceptors(observer).Options);
        public Task<AppDbContext> CreateDbContextAsync(CancellationToken ct = default) => Task.FromResult(CreateDbContext());
    }

    private sealed class SqlObserver : DbCommandInterceptor
    {
        private int _invoked;
        private int _checkedTransaction;
        public bool Enabled { get; set; }
        public bool Invoked => _invoked == 1;
        public List<string> Commands { get; } = [];
        public Func<Task>? DuringInventory { get; set; }
        public string? Isolation { get; private set; }
        public string? ReadOnly { get; private set; }

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            if (!Enabled) return result;
            Commands.Add(command.CommandText);
            if (IsInventory(command) && Interlocked.Exchange(ref _checkedTransaction, 1) == 0)
            {
                await using var check = command.Connection!.CreateCommand();
                check.Transaction = command.Transaction;
                check.CommandText = "SELECT current_setting('transaction_isolation') || '|' || current_setting('transaction_read_only')";
                var settings = ((string)(await check.ExecuteScalarAsync(ct))!).Split('|');
                Isolation = settings[0];
                ReadOnly = settings[1];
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
            if (Enabled && DuringInventory is not null && IsInventory(command) && Interlocked.Exchange(ref _invoked, 1) == 0)
                await DuringInventory();
            return result;
        }

        private static bool IsInventory(DbCommand command) => command.CommandText.Contains("\"ClientesContextuais\"", StringComparison.Ordinal) &&
            command.CommandText.Contains("count(", StringComparison.OrdinalIgnoreCase);
    }
}

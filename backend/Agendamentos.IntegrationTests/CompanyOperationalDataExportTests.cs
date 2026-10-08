using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Communications;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class CompanyOperationalDataExportTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private static readonly DateTime CreatedAt = new(2009, 12, 30, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Dictionary<string, string[]> Fields = new(StringComparer.Ordinal)
    {
        ["company"] = ["id", "name", "currentOwnerId"],
        ["settings"] = ["timeZoneId", "spaceLimit", "catalogMode", "allowCustomerOverlap", "cancellationNoticeHours", "pilotActive", "operationEnabled"],
        ["people"] = ["id", "professionalName"],
        ["spaces"] = ["id", "name", "active"],
        ["memberships"] = ["id", "userId", "role", "status", "acceptedInvitationId"],
        ["permissions"] = ["membershipId", "function", "allowed", "grantedById", "grantedAtUtc"],
        ["invitations"] = ["id", "inviteeId", "role", "status", "createdAtUtc", "expiresAtUtc", "resolvedAtUtc", "replacesInvitationId"],
        ["contractedPeriods"] = ["id", "invitationId", "spaceId", "dayOfWeek", "startsAt", "endsAt"],
        ["membershipExits"] = ["id", "membershipId", "desiredExitDate", "status", "requestedAtUtc", "decidedAtUtc", "decidedById", "completedAtUtc"],
        ["customers"] = ["id", "name", "email", "mobile", "active", "registeredById", "identityCustomerId"],
        ["services"] = ["id", "professionalOwnerId", "name", "durationMinutes", "price", "active"],
        ["bookings"] = ["id", "professionalId", "spaceId", "customerId", "serviceId", "serviceName", "durationMinutes", "price", "date", "startTime", "endTime", "startsAtUtc", "endsAtUtc", "status", "createdAtUtc", "cancelledAtUtc", "lateCancellation", "cancelledByCustomer", "allowCustomerOverlap", "seriesId", "seriesIndex"],
        ["series"] = ["id", "bookingIds"],
        ["proposals"] = ["id", "bookingId", "customerId", "professionalId", "spaceId", "originalProfessionalId", "originalSpaceId", "originalDate", "originalStartTime", "originalEndTime", "originalStartsAtUtc", "originalEndsAtUtc", "date", "startTime", "endTime", "startsAtUtc", "endsAtUtc", "status", "createdAtUtc", "expiresAtUtc", "decidedAtUtc"],
        ["customerReviews"] = ["id", "firstCustomerId", "secondCustomerId", "emailMatches", "mobileMatches", "status", "createdAtUtc", "initialDetectedById", "decidedAtUtc", "decidedById", "survivorCustomerId", "nameSourceCustomerId", "emailSourceCustomerId", "mobileSourceCustomerId", "activeSourceCustomerId"],
        ["communications"] = ["id", "bookingId", "seriesId", "proposalId", "customerId", "kind", "status", "dueAtUtc", "nextAttemptAtUtc", "bookingStartsAtUtc", "attemptCount", "manualRetryCount", "createdAtUtc", "capturedAtUtc"],
        ["communicationCaptures"] = ["jobId", "capturedAtUtc"]
    };

    private static string Route(Guid company) => $"/api/v2/empresas/{company}/exportacao-operacional";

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

    private async Task<Empresa> Company(Guid owner, bool pilot = false)
    {
        await using var db = Fixture.CreateContext();
        var company = new Empresa
        {
            Nome = "Empresa sintética operacional",
            ProprietarioId = owner,
            PilotoAtivo = pilot,
            AssinaturaAtiva = false,
            LimiteEspacos = 10,
            ModoCatalogo = ModoCatalogo.PorProfissional,
            AllowCustomerOverlap = true,
            CancellationNoticeHours = 24
        };
        db.Empresas.Add(company);
        await db.SaveChangesAsync();
        return company;
    }

    private static ContextCustomer Customer(Guid owner, Guid? company = null) => new()
    {
        PersonalOwnerId = company is null ? owner : null,
        CompanyId = company,
        RegisteredById = owner,
        Name = "Contato empresarial sintético",
        Email = "contato-empresarial@example.test",
        Mobile = "11987654321",
        Active = false
    };

    private static ContextService Service(Guid owner, Guid? company = null) => new()
    {
        PersonalOwnerId = company is null ? owner : null,
        CompanyId = company,
        ProfessionalOwnerId = company is null ? null : owner,
        Name = "Catálogo atual sintético",
        DurationMinutes = 45,
        Price = 99,
        Active = false
    };

    private static ContextBooking Booking(Guid owner, ContextCustomer customer, ContextService service,
        Guid? company, Guid? space, ContextBookingStatus status, int index, Guid? series = null) => new()
        {
            PersonalOwnerId = company is null ? owner : null,
            CompanyId = company,
            ProfessionalId = owner,
            SpaceId = space,
            Customer = customer,
            IdentityCustomerId = customer.Id,
            Service = service,
            ServiceName = "Snapshot operacional preservado",
            DurationMinutes = 30,
            Price = 70,
            Date = new DateOnly(2010, 1, 1).AddDays(index),
            StartTime = new(10, 0),
            EndTime = new(10, 30),
            StartsAtUtc = new DateTime(2010, 1, 1, 10, 0, 0, DateTimeKind.Utc).AddDays(index),
            EndsAtUtc = new DateTime(2010, 1, 1, 10, 30, 0, DateTimeKind.Utc).AddDays(index),
            CreatedAtUtc = CreatedAt,
            Status = status,
            CancelledAtUtc = status == ContextBookingStatus.Cancelado ? CreatedAt.AddDays(1) : null,
            LateCancellation = status == ContextBookingStatus.Cancelado ? true : null,
            CancelledByCustomer = status == ContextBookingStatus.Cancelado,
            CancellationNote = "NOTA_LIVRE_NAO_EXPORTAVEL",
            AllowCustomerOverlap = true,
            SeriesId = series,
            SeriesIndex = series is null ? null : index + 1,
            CustomerLinkHash = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N")
        };

    private static BookingChangeProposal Proposal(Guid owner, Guid company, ContextBooking booking,
        BookingProposalStatus status) => new()
        {
            CompanyId = company,
            Booking = booking,
            CustomerId = booking.CustomerId,
            IdentityCustomerId = booking.IdentityCustomerId,
            ProfessionalId = owner,
            OriginalProfessionalId = owner,
            SpaceId = booking.SpaceId,
            OriginalSpaceId = booking.SpaceId,
            OriginalDate = booking.Date,
            OriginalStartTime = booking.StartTime,
            OriginalEndTime = booking.EndTime,
            OriginalStartsAtUtc = booking.StartsAtUtc,
            OriginalEndsAtUtc = booking.EndsAtUtc,
            Date = booking.Date,
            StartTime = new(12, 0),
            EndTime = new(12, 30),
            StartsAtUtc = booking.StartsAtUtc.AddHours(2),
            EndsAtUtc = booking.EndsAtUtc.AddHours(2),
            CreatedAtUtc = CreatedAt,
            ExpiresAtUtc = booking.StartsAtUtc.AddHours(-1),
            DecidedAtUtc = status == BookingProposalStatus.Pending ? null : CreatedAt.AddHours(1),
            Status = status
        };

    private static NotificationJob Job(Guid owner, Guid? company, ContextBooking booking,
        NotificationKind kind, NotificationStatus status, BookingChangeProposal? proposal = null) => new()
        {
            PersonalOwnerId = company is null ? owner : null,
            CompanyId = company,
            BookingId = kind == NotificationKind.SeriesConfirmation ? null : booking.Id,
            SeriesId = kind == NotificationKind.SeriesConfirmation ? booking.SeriesId : null,
            BookingStartsAtUtc = kind == NotificationKind.SeriesConfirmation ? null : booking.StartsAtUtc,
            ProposalId = kind == NotificationKind.ChangeProposed ? proposal!.Id : null,
            CustomerId = booking.CustomerId,
            Kind = kind,
            Status = status,
            RecipientEmail = "DESTINATARIO_NAO_EXPORTAVEL@example.test",
            Subject = "ASSUNTO_NAO_EXPORTAVEL",
            Body = "CORPO_NAO_EXPORTAVEL",
            FailureCode = "FALHA_NAO_EXPORTAVEL",
            DueAtUtc = CreatedAt,
            NextAttemptAtUtc = CreatedAt.AddHours(1),
            CreatedAtUtc = CreatedAt,
            CapturedAtUtc = status == NotificationStatus.Captured ? CreatedAt.AddMinutes(1) : null,
            AttemptCount = 2,
            ManualRetryCount = 1
        };

    private async Task<Seed> SeedCompany(Guid owner, Guid company, int dayOffset = 0)
    {
        await using var db = Fixture.CreateContext();
        var space = new EspacoEmpresa { EmpresaId = company, Nome = "Espaço sintético inativo", Ativo = false };
        var customers = Enumerable.Range(0, 3).Select(_ => Customer(owner, company))
            .OrderBy(x => x.Id.ToString("N"), StringComparer.Ordinal).ToArray();
        var service = Service(owner, company);
        var series = Guid.NewGuid();
        var bookings = new[]
        {
            Booking(owner, customers[0], service, company, space.Id, ContextBookingStatus.Cancelado, dayOffset, series),
            Booking(owner, customers[0], service, company, space.Id, ContextBookingStatus.Concluido, dayOffset + 1, series)
        };
        db.EspacosEmpresa.Add(space);
        db.ContextCustomers.AddRange(customers);
        db.ContextBookings.AddRange(bookings);
        await db.SaveChangesAsync();
        var previous = new CompanyInvitation
        {
            CompanyId = company,
            InviteeId = owner,
            Role = PapelVinculo.Profissional,
            Status = InvitationStatus.Superseded,
            CreatedAtUtc = CreatedAt,
            ExpiresAtUtc = CreatedAt.AddDays(7),
            ResolvedAtUtc = CreatedAt.AddDays(1)
        };
        var invitation = new CompanyInvitation
        {
            CompanyId = company,
            InviteeId = owner,
            Role = PapelVinculo.Profissional,
            Status = InvitationStatus.Accepted,
            CreatedAtUtc = CreatedAt.AddDays(1),
            ExpiresAtUtc = CreatedAt.AddDays(8),
            ResolvedAtUtc = CreatedAt.AddDays(2),
            ReplacesInvitationId = previous.Id
        };
        var membership = new VinculoEmpresa
        {
            EmpresaId = company,
            UsuarioId = owner,
            Papel = PapelVinculo.Profissional,
            Estado = EstadoVinculo.Ativo,
            AcceptedInvitationId = invitation.Id
        };
        var period = new ContractedPeriod
        {
            Invitation = invitation,
            SpaceId = space.Id,
            DayOfWeek = 1,
            StartsAt = new(8, 0),
            EndsAt = new(18, 0)
        };
        var exit = new MembershipExitRequest
        {
            Membership = membership,
            DesiredExitDate = new(2010, 1, 1),
            Status = MembershipExitStatus.Completed,
            RequestedAtUtc = CreatedAt,
            DecidedAtUtc = CreatedAt.AddHours(1),
            DecidedById = owner,
            CompletedAtUtc = CreatedAt.AddDays(1)
        };
        var proposal = Proposal(owner, company, bookings[0], BookingProposalStatus.Rejected);
        var review = new CustomerDuplicateReview
        {
            CompanyId = company,
            FirstCustomerId = customers[0].Id,
            SecondCustomerId = customers[1].Id,
            EmailMatches = true,
            MobileMatches = true,
            Status = CustomerDuplicateReviewStatus.Different,
            CreatedAtUtc = CreatedAt,
            InitialDetectedById = owner,
            DecidedAtUtc = CreatedAt.AddHours(1),
            DecidedById = owner
        };
        var job = Job(owner, company, bookings[0], NotificationKind.Confirmation, NotificationStatus.Captured);
        db.CompanyInvitations.AddRange(previous, invitation);
        db.VinculosEmpresa.Add(membership);
        db.PermissoesVinculo.Add(new PermissaoVinculo
        {
            Vinculo = membership,
            Funcao = FuncoesEmpresa.AgendaGerir,
            Permitida = false,
            ConcedidaPorId = owner,
            ConcedidaEm = CreatedAt
        });
        db.ContractedPeriods.Add(period);
        db.MembershipExitRequests.Add(exit);
        db.BookingChangeProposals.Add(proposal);
        db.CustomerDuplicateReviews.Add(review);
        db.NotificationJobs.Add(job);
        db.LocalInboxEntries.Add(new LocalInboxEntry { Job = job, CapturedAtUtc = job.CapturedAtUtc!.Value });
        db.AuditEvents.Add(new AuditEvent
        {
            EmpresaId = company,
            ActorId = owner,
            ResourceId = bookings[0].Id,
            Action = "Teste.AuditoriaExcluida",
            Reason = "AUDITORIA_NAO_EXPORTAVEL",
            OccurredAt = CreatedAt
        });
        await db.SaveChangesAsync();
        return new(company, space, customers, service, bookings, invitation, previous, membership, period, exit, proposal, review, job);
    }

    private async Task<Guid[]> CompleteHistory(TestApi api, Guid owner, Seed seed)
    {
        var members = new List<Guid>();
        foreach (var _ in Enum.GetValues<EstadoVinculo>()) members.Add((await api.AccountAsync()).User.Id);
        var invitedOnly = (await api.AccountAsync()).User.Id;
        await using var db = Fixture.CreateContext();
        db.ContextCustomers.AttachRange(seed.Customers);
        db.ContextServices.Attach(seed.Service);
        db.ContextBookings.AttachRange(seed.Bookings);
        var memberships = Enum.GetValues<EstadoVinculo>().Select((state, index) => new VinculoEmpresa
        {
            EmpresaId = seed.CompanyId,
            UsuarioId = members[index],
            Papel = PapelVinculo.Profissional,
            Estado = state
        }).ToArray();
        db.VinculosEmpresa.AddRange(memberships);
        foreach (var status in new[] { InvitationStatus.Pending, InvitationStatus.Declined, InvitationStatus.Revoked })
            db.CompanyInvitations.Add(new CompanyInvitation
            {
                CompanyId = seed.CompanyId,
                InviteeId = status == InvitationStatus.Pending ? invitedOnly : owner,
                Role = PapelVinculo.Profissional,
                Status = status,
                CreatedAtUtc = CreatedAt,
                ExpiresAtUtc = CreatedAt.AddDays(7),
                ResolvedAtUtc = status == InvitationStatus.Pending ? null : CreatedAt.AddDays(1)
            });
        db.ContractedPeriods.Add(new ContractedPeriod
        {
            InvitationId = seed.PreviousInvitation.Id,
            SpaceId = seed.Space.Id,
            DayOfWeek = 2,
            StartsAt = new(8, 0),
            EndsAt = new(17, 0)
        });
        foreach (var status in new[] { MembershipExitStatus.Pending, MembershipExitStatus.Approved, MembershipExitStatus.Declined })
            db.MembershipExitRequests.Add(new MembershipExitRequest
            {
                MembershipId = status == MembershipExitStatus.Approved ? memberships[1].Id : seed.Membership.Id,
                DesiredExitDate = new(2010, 1, 2),
                Status = status,
                RequestedAtUtc = CreatedAt,
                DecidedAtUtc = status == MembershipExitStatus.Pending ? null : CreatedAt.AddHours(1),
                DecidedById = status == MembershipExitStatus.Pending ? null : owner
            });
        db.ContextBookings.AddRange(
            Booking(owner, seed.Customers[0], seed.Service, seed.CompanyId, seed.Space.Id, ContextBookingStatus.Agendado, 2),
            Booking(owner, seed.Customers[0], seed.Service, seed.CompanyId, seed.Space.Id, ContextBookingStatus.NaoCompareceu, 11_000));
        foreach (var status in Enum.GetValues<BookingProposalStatus>().Where(x => x != BookingProposalStatus.Rejected))
            db.BookingChangeProposals.Add(Proposal(owner, seed.CompanyId, seed.Bookings[0], status));
        db.CustomerDuplicateReviews.Add(new CustomerDuplicateReview
        {
            CompanyId = seed.CompanyId,
            FirstCustomerId = seed.Customers[1].Id,
            SecondCustomerId = seed.Customers[2].Id,
            EmailMatches = true,
            MobileMatches = false,
            Status = CustomerDuplicateReviewStatus.Pending,
            CreatedAtUtc = CreatedAt,
            InitialDetectedById = invitedOnly
        });
        var mergedCustomer = Customer(owner, seed.CompanyId);
        db.ContextCustomers.Add(mergedCustomer);
        var mergedPair = new[] { seed.Customers[0], mergedCustomer }
            .OrderBy(x => x.Id.ToString("N"), StringComparer.Ordinal).ToArray();
        var mergedReview = new CustomerDuplicateReview
        {
            CompanyId = seed.CompanyId,
            FirstCustomerId = mergedPair[0].Id,
            SecondCustomerId = mergedPair[1].Id,
            EmailMatches = true,
            MobileMatches = true,
            Status = CustomerDuplicateReviewStatus.Merged,
            CreatedAtUtc = CreatedAt,
            InitialDetectedById = owner,
            DecidedAtUtc = CreatedAt.AddHours(1),
            DecidedById = owner,
            SurvivorCustomerId = mergedCustomer.Id,
            NameSourceCustomerId = seed.Customers[0].Id,
            EmailSourceCustomerId = mergedCustomer.Id,
            MobileSourceCustomerId = seed.Customers[0].Id,
            ActiveSourceCustomerId = mergedCustomer.Id
        };
        db.CustomerDuplicateReviews.Add(mergedReview);
        db.CustomerIdentityMergeMembers.AddRange(
            new CustomerIdentityMergeMember
            {
                Customer = seed.Customers[0],
                Review = mergedReview,
                Role = CustomerIdentityMergeRole.Source
            },
            new CustomerIdentityMergeMember
            {
                Customer = mergedCustomer,
                Review = mergedReview,
                Role = CustomerIdentityMergeRole.Survivor
            });
        var kinds = Enum.GetValues<NotificationKind>().Where(x => x != NotificationKind.Confirmation).ToArray();
        foreach (var (kind, index) in kinds.Select((kind, index) => (kind, index)))
        {
            var status = Enum.GetValues<NotificationStatus>()[index % 4];
            var job = Job(owner, seed.CompanyId, seed.Bookings[0], kind, status, seed.Proposal);
            db.NotificationJobs.Add(job);
            if (status == NotificationStatus.Captured)
                db.LocalInboxEntries.Add(new LocalInboxEntry { Job = job, CapturedAtUtc = job.CapturedAtUtc!.Value });
        }
        var closedProfessional = memberships.Single(x => x.Estado == EstadoVinculo.Encerrado).UsuarioId;
        (await db.ContextServices.SingleAsync(x => x.Id == seed.Service.Id)).ProfessionalOwnerId = closedProfessional;
        foreach (var booking in await db.ContextBookings.Where(x => x.CompanyId == seed.CompanyId).ToListAsync())
            booking.ProfessionalId = closedProfessional;
        foreach (var proposal in await db.BookingChangeProposals.Where(x => x.CompanyId == seed.CompanyId).ToListAsync())
        {
            proposal.ProfessionalId = closedProfessional;
            proposal.OriginalProfessionalId = closedProfessional;
            if (proposal.CustomerId == seed.Customers[0].Id)
                proposal.IdentityCustomerId = mergedCustomer.Id;
        }
        foreach (var booking in await db.ContextBookings.Where(x => x.CompanyId == seed.CompanyId &&
                     x.CustomerId == seed.Customers[0].Id).ToListAsync())
            booking.IdentityCustomerId = mergedCustomer.Id;
        var user = await db.Users.SingleAsync(x => x.Id == invitedOnly);
        user.PendingInvitation = true;
        user.AccessEnabled = false;
        await db.SaveChangesAsync();
        return members.Append(invitedOnly).ToArray();
    }

    private static void NoCache(HttpResponseMessage response)
    {
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Contains(response.Headers.Pragma, x => x.Name.Equals("no-cache", StringComparison.OrdinalIgnoreCase));
    }

    private static void Properties(JsonElement value, IEnumerable<string> names) =>
        Assert.Equal(names.Order(StringComparer.Ordinal), value.EnumerateObject().Select(x => x.Name).Order(StringComparer.Ordinal));

    private static async Task SetIdentityConsistencyGuardsAsync(AppDbContext db, bool enabled)
    {
        await db.Database.ExecuteSqlRawAsync(enabled
            ? "ALTER TABLE \"AgendamentosContextuais\" ENABLE TRIGGER \"TR_AgendamentosContextuais_HistoricalCustomer\""
            : "ALTER TABLE \"AgendamentosContextuais\" DISABLE TRIGGER \"TR_AgendamentosContextuais_HistoricalCustomer\"");
        await db.Database.ExecuteSqlRawAsync(enabled
            ? "ALTER TABLE \"AgendamentosContextuais\" ENABLE TRIGGER \"CT_AgendamentosContextuais_IdentityProjection\""
            : "ALTER TABLE \"AgendamentosContextuais\" DISABLE TRIGGER \"CT_AgendamentosContextuais_IdentityProjection\"");
        await db.Database.ExecuteSqlRawAsync(enabled
            ? "ALTER TABLE \"PropostasMudancaAtendimento\" ENABLE TRIGGER \"TR_PropostasMudancaAtendimento_HistoricalCustomer\""
            : "ALTER TABLE \"PropostasMudancaAtendimento\" DISABLE TRIGGER \"TR_PropostasMudancaAtendimento_HistoricalCustomer\"");
        await db.Database.ExecuteSqlRawAsync(enabled
            ? "ALTER TABLE \"PropostasMudancaAtendimento\" ENABLE TRIGGER \"CT_PropostasMudancaAtendimento_IdentityProjection\""
            : "ALTER TABLE \"PropostasMudancaAtendimento\" DISABLE TRIGGER \"CT_PropostasMudancaAtendimento_IdentityProjection\"");
        await db.Database.ExecuteSqlRawAsync(enabled
            ? "ALTER TABLE \"RevisoesClientesSemelhantes\" ENABLE TRIGGER \"TR_CustomerDuplicateReview_Immutable\""
            : "ALTER TABLE \"RevisoesClientesSemelhantes\" DISABLE TRIGGER \"TR_CustomerDuplicateReview_Immutable\"");
    }

    private static void Envelope(JsonElement body, Guid company, Guid owner)
    {
        Properties(body, new[] { "schemaVersion", "exportedAtUtc", "scope", "excludedScopes" }.Concat(Fields.Keys));
        Assert.Equal(2, body.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("company-operational-basic", body.GetProperty("scope").GetString());
        Assert.True(body.GetProperty("exportedAtUtc").TryGetDateTimeOffset(out _));
        Assert.Equal(new[] { "financial", "personal-account", "company-audit", "professional-historical-audit" },
            body.GetProperty("excludedScopes").EnumerateArray().Select(x => x.GetString()).ToArray());
        Assert.Equal(company, body.GetProperty("company").GetProperty("id").GetGuid());
        Assert.Equal(owner, body.GetProperty("company").GetProperty("currentOwnerId").GetGuid());
        foreach (var (name, fields) in Fields)
            if (name is "company" or "settings") Properties(body.GetProperty(name), fields);
            else foreach (var row in body.GetProperty(name).EnumerateArray()) Properties(row, fields);
    }

    private static async Task<JsonElement> Read(HttpClient client, Guid company)
    {
        using var response = await client.GetAsync(Route(company));
        response.EnsureSuccessStatusCode();
        NoCache(response);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("dados-operacionais-empresa.json", response.Content.Headers.ContentDisposition!.FileName!.Trim('"'));
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task Rejection(HttpClient client, Guid company, HttpStatusCode status, string? code = null)
    {
        using var response = await client.GetAsync(Route(company));
        Assert.Equal(status, response.StatusCode);
        NoCache(response);
        Assert.Null(response.Content.Headers.ContentDisposition);
        var raw = await response.Content.ReadAsStringAsync();
        foreach (var name in Fields.Keys) Assert.DoesNotContain("\"" + name + "\"", raw, StringComparison.Ordinal);
        if (code is not null)
            Assert.Equal(code, JsonDocument.Parse(raw).RootElement.GetProperty("codigo").GetString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task EmptyInactiveOrPilotCompanyDownloadsExactEnvelopeForCookieAndBearer(bool pilot, bool cookie)
    {
        await using var api = Api();
        var (client, owner) = await Account(api, cookie);
        using var account = client;
        if (cookie) client.DefaultRequestHeaders.Authorization = null;
        var company = await Company(owner, pilot);
        var body = await Read(client, company.Id);
        Envelope(body, company.Id, owner);
        Assert.Equal(company.Nome, body.GetProperty("company").GetProperty("name").GetString());
        var settings = body.GetProperty("settings");
        Assert.Equal("Etc/UTC", settings.GetProperty("timeZoneId").GetString());
        Assert.Equal(10, settings.GetProperty("spaceLimit").GetInt32());
        Assert.Equal("PorProfissional", settings.GetProperty("catalogMode").GetString());
        Assert.True(settings.GetProperty("allowCustomerOverlap").GetBoolean());
        Assert.Equal(24, settings.GetProperty("cancellationNoticeHours").GetInt32());
        Assert.Equal(pilot, settings.GetProperty("pilotActive").GetBoolean());
        Assert.Equal(pilot, settings.GetProperty("operationEnabled").GetBoolean());
        Assert.Equal(owner, Assert.Single(body.GetProperty("people").EnumerateArray()).GetProperty("id").GetGuid());
        foreach (var name in Fields.Keys.Where(x => x is not "company" and not "settings" and not "people"))
            Assert.Empty(body.GetProperty(name).EnumerateArray());
        await using var db = Fixture.CreateContext();
        Assert.False((await db.Empresas.SingleAsync()).AssinaturaAtiva);
        Assert.Empty(await db.VinculosEmpresa.ToListAsync());
    }

    [Fact]
    public async Task EveryStateInactiveReferenceSnapshotAndMetadataExportsWithoutChangingAnyTable()
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        var (client, owner) = await Account(api, true);
        using var account = client;
        var company = await Company(owner);
        var seed = await SeedCompany(owner, company.Id);
        var associated = await CompleteHistory(api, owner, seed);
        await using (var db = Fixture.CreateContext())
        {
            var user = await db.Users.SingleAsync(x => x.Id == owner);
            user.PhoneNumber = "11888880000";
            user.Nome = "Nome profissional do proprietário";
            db.ContextBookingSettings.Add(new ContextBookingSettings { UserId = owner, CancellationNoticeHours = 48 });
            await db.SaveChangesAsync();
        }
        var before = await DatabaseSnapshot();
        observer.Enabled = true;
        var body = await Read(client, company.Id);
        observer.Enabled = false;
        Envelope(body, company.Id, owner);
        Assert.Equal(owner, Assert.Single(body.GetProperty("people").EnumerateArray(), x =>
            x.GetProperty("professionalName").GetString() == "Nome profissional do proprietário").GetProperty("id").GetGuid());
        Assert.Equal(associated.Append(owner).Order(), body.GetProperty("people").EnumerateArray()
            .Select(x => x.GetProperty("id").GetGuid()).Order());
        Assert.False(Assert.Single(body.GetProperty("spaces").EnumerateArray()).GetProperty("active").GetBoolean());
        Assert.All(body.GetProperty("customers").EnumerateArray(), x =>
        {
            Assert.False(x.GetProperty("active").GetBoolean());
            Assert.Equal("contato-empresarial@example.test", x.GetProperty("email").GetString());
            Assert.Equal("11987654321", x.GetProperty("mobile").GetString());
        });
        var mergedReview = Assert.Single(body.GetProperty("customerReviews").EnumerateArray(),
            x => x.GetProperty("status").GetString() == "Merged");
        var survivorId = mergedReview.GetProperty("survivorCustomerId").GetGuid();
        Assert.Contains(new[] { mergedReview.GetProperty("firstCustomerId").GetGuid(),
            mergedReview.GetProperty("secondCustomerId").GetGuid() }, x => x == survivorId);
        foreach (var field in new[] { "nameSourceCustomerId", "emailSourceCustomerId", "mobileSourceCustomerId",
            "activeSourceCustomerId" })
            Assert.Contains(new[] { mergedReview.GetProperty("firstCustomerId").GetGuid(),
                mergedReview.GetProperty("secondCustomerId").GetGuid() },
                x => x == mergedReview.GetProperty(field).GetGuid());
        Assert.All(body.GetProperty("customerReviews").EnumerateArray()
            .Where(x => x.GetProperty("status").GetString() != "Merged"), review =>
        {
            foreach (var field in new[] { "survivorCustomerId", "nameSourceCustomerId", "emailSourceCustomerId",
                "mobileSourceCustomerId", "activeSourceCustomerId" })
                Assert.Equal(JsonValueKind.Null, review.GetProperty(field).ValueKind);
        });
        var sourceCustomer = Assert.Single(body.GetProperty("customers").EnumerateArray(),
            x => x.GetProperty("id").GetGuid() == seed.Customers[0].Id);
        Assert.Equal(survivorId, sourceCustomer.GetProperty("identityCustomerId").GetGuid());
        Assert.Equal(survivorId, Assert.Single(body.GetProperty("customers").EnumerateArray(),
            x => x.GetProperty("id").GetGuid() == survivorId).GetProperty("identityCustomerId").GetGuid());
        var service = Assert.Single(body.GetProperty("services").EnumerateArray());
        Assert.False(service.GetProperty("active").GetBoolean());
        Assert.Equal(99, service.GetProperty("price").GetDecimal());
        States<ContextBookingStatus>(body, "bookings");
        States<BookingProposalStatus>(body, "proposals");
        States<InvitationStatus>(body, "invitations");
        States<MembershipExitStatus>(body, "membershipExits");
        States<CustomerDuplicateReviewStatus>(body, "customerReviews");
        States<NotificationStatus>(body, "communications");
        Assert.Equal(Enum.GetNames<EstadoVinculo>().Order(), body.GetProperty("memberships").EnumerateArray()
            .Select(x => x.GetProperty("status").GetString()).Distinct().Order());
        Assert.Equal(Enum.GetNames<NotificationKind>().Order(), body.GetProperty("communications").EnumerateArray()
            .Select(x => x.GetProperty("kind").GetString()).Order());
        Assert.All(body.GetProperty("bookings").EnumerateArray(), x =>
        {
            Assert.Equal("Snapshot operacional preservado", x.GetProperty("serviceName").GetString());
            Assert.Equal(30, x.GetProperty("durationMinutes").GetInt32());
            Assert.Equal(70, x.GetProperty("price").GetDecimal());
            Assert.Equal(seed.Customers[0].Id, x.GetProperty("customerId").GetGuid());
        });
        Assert.All(body.GetProperty("proposals").EnumerateArray(), x =>
            Assert.Equal(seed.Customers[0].Id, x.GetProperty("customerId").GetGuid()));
        var cancelled = Assert.Single(body.GetProperty("bookings").EnumerateArray(), x => x.GetProperty("status").GetString() == "Cancelado");
        Assert.True(cancelled.GetProperty("lateCancellation").GetBoolean());
        Assert.True(cancelled.GetProperty("cancelledByCustomer").GetBoolean());
        Assert.Contains(body.GetProperty("bookings").EnumerateArray(), x => x.GetProperty("date").GetString()!.StartsWith("2040", StringComparison.Ordinal));
        var series = Assert.Single(body.GetProperty("series").EnumerateArray());
        Assert.Equal(seed.Bookings[0].SeriesId, series.GetProperty("id").GetGuid());
        Assert.Equal(seed.Bookings.Select(x => x.Id).Order(), series.GetProperty("bookingIds").EnumerateArray().Select(x => x.GetGuid()).Order());
        var invitation = Assert.Single(body.GetProperty("invitations").EnumerateArray(), x => x.GetProperty("id").GetGuid() == seed.Invitation.Id);
        Assert.Equal(seed.PreviousInvitation.Id, invitation.GetProperty("replacesInvitationId").GetGuid());
        Assert.Equal(2, body.GetProperty("contractedPeriods").GetArrayLength());
        var permission = Assert.Single(body.GetProperty("permissions").EnumerateArray());
        Assert.Equal(seed.Membership.Id, permission.GetProperty("membershipId").GetGuid());
        Assert.False(permission.GetProperty("allowed").GetBoolean());
        Assert.Equal(owner, permission.GetProperty("grantedById").GetGuid());
        foreach (var capture in body.GetProperty("communicationCaptures").EnumerateArray())
            Assert.Contains(body.GetProperty("communications").EnumerateArray(), x => x.GetProperty("id").GetGuid() == capture.GetProperty("jobId").GetGuid());
        Assert.Equal(3, body.GetProperty("communicationCaptures").GetArrayLength());
        var raw = body.GetRawText();
        foreach (var secret in new[] { "NOTA_LIVRE_NAO_EXPORTAVEL", "DESTINATARIO_NAO_EXPORTAVEL", "ASSUNTO_NAO_EXPORTAVEL", "CORPO_NAO_EXPORTAVEL", "FALHA_NAO_EXPORTAVEL", "AUDITORIA_NAO_EXPORTAVEL", "11888880000", seed.Bookings[0].CustomerLinkHash! })
            Assert.DoesNotContain(secret, raw, StringComparison.OrdinalIgnoreCase);
        await using (var db = Fixture.CreateContext())
            foreach (var user in await db.Users.ToListAsync())
                foreach (var secret in new[] { user.Email!, user.SecurityStamp!, user.PasswordHash! })
                    Assert.DoesNotContain(secret, raw, StringComparison.OrdinalIgnoreCase);
        Assert.NotEmpty(observer.Commands);
        Assert.All(observer.Commands, sql => Assert.True(sql.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase) ||
            sql.Trim().TrimEnd(';').Equals("SET TRANSACTION READ ONLY", StringComparison.OrdinalIgnoreCase), sql));
        Assert.Equal("repeatable read", observer.Isolation);
        Assert.Equal("on", observer.ReadOnly);
        var repeated = await Read(client, company.Id);
        foreach (var name in Fields.Keys) Assert.Equal(body.GetProperty(name).GetRawText(), repeated.GetProperty(name).GetRawText());
        Assert.Equal(before, await DatabaseSnapshot());
    }

    private static void States<T>(JsonElement body, string collection) where T : struct, Enum =>
        Assert.Equal(Enum.GetNames<T>().Order(), body.GetProperty(collection).EnumerateArray()
            .Select(x => x.GetProperty("status").GetString()).Distinct().Order());

    [Theory]
    [InlineData(PapelVinculo.Atendente, EstadoVinculo.Ativo)]
    [InlineData(PapelVinculo.Atendente, EstadoVinculo.Encerrado)]
    [InlineData(PapelVinculo.Profissional, EstadoVinculo.Ativo)]
    [InlineData(PapelVinculo.Profissional, EstadoVinculo.Encerrado)]
    [InlineData(PapelVinculo.Profissional, EstadoVinculo.Pendente)]
    public async Task CurrentOwnershipIsRequiredRegardlessOfMembershipOrDelegatedPermission(PapelVinculo role, EstadoVinculo status)
    {
        await using var api = Api();
        var (ownerClient, owner) = await Account(api);
        using var ownerAccount = ownerClient;
        var (memberClient, member) = await Account(api);
        using var memberAccount = memberClient;
        var company = await Company(owner);
        await using (var db = Fixture.CreateContext())
        {
            var membership = new VinculoEmpresa { EmpresaId = company.Id, UsuarioId = member, Papel = role, Estado = status };
            db.PermissoesVinculo.Add(new PermissaoVinculo
            {
                Vinculo = membership,
                Funcao = FuncoesEmpresa.AgendaGerir,
                Permitida = true,
                ConcedidaPorId = owner,
                ConcedidaEm = CreatedAt
            });
            await db.SaveChangesAsync();
        }
        using var anonymous = api.CreateClient();
        await Rejection(anonymous, company.Id, HttpStatusCode.Unauthorized);
        await Rejection(memberClient, company.Id, HttpStatusCode.NotFound);
        await Rejection(ownerClient, Guid.NewGuid(), HttpStatusCode.NotFound);
        Envelope(await Read(ownerClient, company.Id), company.Id, owner);
        await using (var db = Fixture.CreateContext())
        {
            db.VinculosEmpresa.Add(new VinculoEmpresa
            {
                EmpresaId = company.Id,
                UsuarioId = owner,
                Papel = PapelVinculo.Atendente,
                Estado = EstadoVinculo.Encerrado
            });
            await db.SaveChangesAsync();
            await db.Empresas.Where(x => x.Id == company.Id).ExecuteUpdateAsync(set => set.SetProperty(x => x.ProprietarioId, member));
        }
        await Rejection(ownerClient, company.Id, HttpStatusCode.NotFound);
        Envelope(await Read(memberClient, company.Id), company.Id, member);
    }

    [Fact]
    public async Task RouteValidationErrorsAlsoDisableCaching()
    {
        await using var api = Api();
        var (client, _) = await Account(api);
        using var account = client;
        using var response = await client.GetAsync("/api/v2/empresas/not-a-guid/exportacao-operacional");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        NoCache(response);
        Assert.Null(response.Content.Headers.ContentDisposition);
    }

    [Fact]
    public async Task PersonalAndOtherCompanyCollectionsCannotEnterExportEvenWhenActorOwnsBoth()
    {
        await using var api = Api();
        var (client, owner) = await Account(api);
        using var account = client;
        var company = await Company(owner);
        var own = await SeedCompany(owner, company.Id);
        var otherCompany = await Company(owner);
        var foreign = await SeedCompany(owner, otherCompany.Id, 100);
        ContextBooking personal;
        await using (var db = Fixture.CreateContext())
        {
            var customer = Customer(owner);
            customer.Name = "CONTATO_PARTICULAR_EXCLUIDO";
            customer.Email = "particular-excluido@example.test";
            var service = Service(owner);
            personal = Booking(owner, customer, service, null, null, ContextBookingStatus.Cancelado, 30);
            db.ContextBookings.Add(personal);
            await db.SaveChangesAsync();
            db.NotificationJobs.Add(Job(owner, null, personal, NotificationKind.Cancelled, NotificationStatus.Queued));
            await db.SaveChangesAsync();
        }
        var body = await Read(client, company.Id);
        Envelope(body, company.Id, owner);
        Assert.Equal(own.Bookings.Select(x => x.Id).Order(), body.GetProperty("bookings").EnumerateArray().Select(x => x.GetProperty("id").GetGuid()).Order());
        var raw = body.GetRawText();
        foreach (var id in new[] { foreign.CompanyId, foreign.Space.Id, foreign.Customers[0].Id, foreign.Service.Id,
            foreign.Bookings[0].Id, foreign.Invitation.Id, foreign.Membership.Id, foreign.Period.Id,
            foreign.Exit.Id, foreign.Proposal.Id, foreign.Review.Id, foreign.Job.Id, personal.Id, personal.CustomerId, personal.ServiceId })
            Assert.DoesNotContain(id.ToString(), raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("CONTATO_PARTICULAR_EXCLUIDO", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("particular-excluido@example.test", raw, StringComparison.Ordinal);
        Assert.Equal(own.Customers.Length, body.GetProperty("customers").GetArrayLength());
        Assert.Equal(1, body.GetProperty("communications").GetArrayLength());
        Assert.Equal(1, body.GetProperty("communicationCaptures").GetArrayLength());
    }

    [Theory]
    [InlineData("booking-customer")]
    [InlineData("booking-service")]
    [InlineData("booking-space")]
    [InlineData("booking-professional")]
    [InlineData("service-professional")]
    [InlineData("customer-author")]
    [InlineData("proposal-booking")]
    [InlineData("proposal-customer")]
    [InlineData("proposal-space")]
    [InlineData("proposal-original-space")]
    [InlineData("proposal-professional")]
    [InlineData("proposal-original-professional")]
    [InlineData("review-customer")]
    [InlineData("review-author")]
    [InlineData("review-decider")]
    [InlineData("membership-invitation")]
    [InlineData("membership-invitee")]
    [InlineData("membership-role")]
    [InlineData("invitation-previous")]
    [InlineData("period-space")]
    [InlineData("permission-author")]
    [InlineData("exit-decider")]
    [InlineData("job-booking")]
    [InlineData("job-customer")]
    [InlineData("job-proposal")]
    [InlineData("reverse-booking-customer")]
    [InlineData("reverse-booking-service")]
    [InlineData("reverse-booking-space")]
    [InlineData("reverse-proposal-booking")]
    [InlineData("reverse-period-space")]
    [InlineData("reverse-membership-invitation")]
    [InlineData("reverse-invitation-previous")]
    [InlineData("reverse-job-booking")]
    [InlineData("reverse-job-proposal")]
    public async Task ForeignOrMismatchedReferencesRejectTheWholeDocument(string mutation)
    {
        await using var api = Api();
        var (client, owner) = await Account(api);
        using var account = client;
        var (otherClient, outsider) = await Account(api);
        using var otherAccount = otherClient;
        var company = await Company(owner);
        var own = await SeedCompany(owner, company.Id);
        var foreignCompany = await Company(outsider);
        var foreign = await SeedCompany(outsider, foreignCompany.Id);
        await using (var db = Fixture.CreateContext())
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            await SetIdentityConsistencyGuardsAsync(db, false);
            var booking = await db.ContextBookings.SingleAsync(x => x.Id == own.Bookings[0].Id);
            var proposal = await db.BookingChangeProposals.SingleAsync(x => x.Id == own.Proposal.Id);
            var job = await db.NotificationJobs.SingleAsync(x => x.Id == own.Job.Id);
            switch (mutation)
            {
                case "booking-customer": booking.CustomerId = foreign.Customers[0].Id; break;
                case "booking-service": booking.ServiceId = foreign.Service.Id; break;
                case "booking-space": booking.SpaceId = foreign.Space.Id; break;
                case "booking-professional": booking.ProfessionalId = outsider; break;
                case "service-professional": (await db.ContextServices.SingleAsync(x => x.Id == own.Service.Id)).ProfessionalOwnerId = outsider; break;
                case "customer-author": (await db.ContextCustomers.SingleAsync(x => x.Id == own.Customers[0].Id)).RegisteredById = outsider; break;
                case "proposal-booking": proposal.BookingId = foreign.Bookings[0].Id; break;
                case "proposal-customer": proposal.CustomerId = own.Customers[1].Id; break;
                case "proposal-space": proposal.SpaceId = foreign.Space.Id; break;
                case "proposal-original-space": proposal.OriginalSpaceId = foreign.Space.Id; break;
                case "proposal-professional": proposal.ProfessionalId = outsider; break;
                case "proposal-original-professional": proposal.OriginalProfessionalId = outsider; break;
                case "review-customer":
                    var review = await db.CustomerDuplicateReviews.SingleAsync(x => x.Id == own.Review.Id);
                    var pair = new[] { own.Customers[0].Id, foreign.Customers[0].Id }.OrderBy(x => x.ToString("N"), StringComparer.Ordinal).ToArray();
                    review.FirstCustomerId = pair[0]; review.SecondCustomerId = pair[1]; break;
                case "review-author": (await db.CustomerDuplicateReviews.SingleAsync(x => x.Id == own.Review.Id)).InitialDetectedById = outsider; break;
                case "review-decider": (await db.CustomerDuplicateReviews.SingleAsync(x => x.Id == own.Review.Id)).DecidedById = outsider; break;
                case "membership-invitation": (await db.VinculosEmpresa.SingleAsync(x => x.Id == own.Membership.Id)).AcceptedInvitationId = foreign.Invitation.Id; break;
                case "membership-invitee": (await db.CompanyInvitations.SingleAsync(x => x.Id == own.Invitation.Id)).InviteeId = outsider; break;
                case "membership-role": (await db.CompanyInvitations.SingleAsync(x => x.Id == own.Invitation.Id)).Role = PapelVinculo.Atendente; break;
                case "invitation-previous": (await db.CompanyInvitations.SingleAsync(x => x.Id == own.Invitation.Id)).ReplacesInvitationId = foreign.PreviousInvitation.Id; break;
                case "period-space": (await db.ContractedPeriods.SingleAsync(x => x.Id == own.Period.Id)).SpaceId = foreign.Space.Id; break;
                case "permission-author": (await db.PermissoesVinculo.SingleAsync(x => x.VinculoId == own.Membership.Id)).ConcedidaPorId = outsider; break;
                case "exit-decider": (await db.MembershipExitRequests.SingleAsync(x => x.Id == own.Exit.Id)).DecidedById = outsider; break;
                case "job-booking": job.BookingId = foreign.Bookings[0].Id; break;
                case "job-customer": job.CustomerId = own.Customers[1].Id; break;
                case "job-proposal": job.Kind = NotificationKind.ChangeProposed; job.ProposalId = foreign.Proposal.Id; break;
                case "reverse-booking-customer": (await db.ContextBookings.SingleAsync(x => x.Id == foreign.Bookings[0].Id)).CustomerId = own.Customers[0].Id; break;
                case "reverse-booking-service": (await db.ContextBookings.SingleAsync(x => x.Id == foreign.Bookings[0].Id)).ServiceId = own.Service.Id; break;
                case "reverse-booking-space": (await db.ContextBookings.SingleAsync(x => x.Id == foreign.Bookings[0].Id)).SpaceId = own.Space.Id; break;
                case "reverse-proposal-booking": (await db.BookingChangeProposals.SingleAsync(x => x.Id == foreign.Proposal.Id)).BookingId = own.Bookings[0].Id; break;
                case "reverse-period-space": (await db.ContractedPeriods.SingleAsync(x => x.Id == foreign.Period.Id)).SpaceId = own.Space.Id; break;
                case "reverse-membership-invitation": (await db.VinculosEmpresa.SingleAsync(x => x.Id == foreign.Membership.Id)).AcceptedInvitationId = own.Invitation.Id; break;
                case "reverse-invitation-previous": (await db.CompanyInvitations.SingleAsync(x => x.Id == foreign.Invitation.Id)).ReplacesInvitationId = own.PreviousInvitation.Id; break;
                case "reverse-job-booking": (await db.NotificationJobs.SingleAsync(x => x.Id == foreign.Job.Id)).BookingId = own.Bookings[0].Id; break;
                case "reverse-job-proposal":
                    var foreignJob = await db.NotificationJobs.SingleAsync(x => x.Id == foreign.Job.Id);
                    foreignJob.Kind = NotificationKind.ChangeProposed; foreignJob.ProposalId = own.Proposal.Id; break;
                default: throw new ArgumentOutOfRangeException(nameof(mutation));
            }
            await db.SaveChangesAsync();
            await SetIdentityConsistencyGuardsAsync(db, true);
            await transaction.CommitAsync();
        }
        await Rejection(client, company.Id, HttpStatusCode.Conflict, "EXPORTACAO_DADOS_INCONSISTENTES");
    }

    [Theory]
    [InlineData("booking")]
    [InlineData("proposal")]
    [InlineData("review")]
    [InlineData("job")]
    public async Task ReferencesToTheOwnersPersonalCustomerRemainContamination(string resource)
    {
        await using var api = Api();
        var (client, owner) = await Account(api);
        using var account = client;
        var company = await Company(owner);
        var seed = await SeedCompany(owner, company.Id);
        await using (var db = Fixture.CreateContext())
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            await SetIdentityConsistencyGuardsAsync(db, false);
            var customer = Customer(owner);
            db.ContextCustomers.Add(customer);
            await db.SaveChangesAsync();
            if (resource == "booking") (await db.ContextBookings.SingleAsync(x => x.Id == seed.Bookings[0].Id)).CustomerId = customer.Id;
            else if (resource == "proposal") (await db.BookingChangeProposals.SingleAsync(x => x.Id == seed.Proposal.Id)).CustomerId = customer.Id;
            else if (resource == "job") (await db.NotificationJobs.SingleAsync(x => x.Id == seed.Job.Id)).CustomerId = customer.Id;
            else
            {
                var review = await db.CustomerDuplicateReviews.SingleAsync(x => x.Id == seed.Review.Id);
                var pair = new[] { seed.Customers[0].Id, customer.Id }.OrderBy(x => x.ToString("N"), StringComparer.Ordinal).ToArray();
                review.FirstCustomerId = pair[0]; review.SecondCustomerId = pair[1];
            }
            await db.SaveChangesAsync();
            await SetIdentityConsistencyGuardsAsync(db, true);
            await transaction.CommitAsync();
        }
        await Rejection(client, company.Id, HttpStatusCode.Conflict, "EXPORTACAO_DADOS_INCONSISTENTES");
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task SeriesSharedWithForeignBookingOrCommunicationFailClosed(bool personal, bool communicationOnly)
    {
        await using var api = Api();
        var (client, owner) = await Account(api);
        using var account = client;
        var company = await Company(owner);
        var own = await SeedCompany(owner, company.Id);
        var foreignCompany = personal ? null : await Company(owner);
        await using (var db = Fixture.CreateContext())
        {
            var customer = Customer(owner, foreignCompany?.Id);
            var service = Service(owner, foreignCompany?.Id);
            var space = foreignCompany is null ? null : new EspacoEmpresa { EmpresaId = foreignCompany.Id, Nome = "Espaço externo" };
            if (space is not null) db.EspacosEmpresa.Add(space);
            var booking = Booking(owner, customer, service, foreignCompany?.Id, space?.Id,
                ContextBookingStatus.Cancelado, 40, communicationOnly ? Guid.NewGuid() : own.Bookings[0].SeriesId);
            db.ContextBookings.Add(booking);
            await db.SaveChangesAsync();
            if (communicationOnly)
            {
                var job = Job(owner, foreignCompany?.Id, booking, NotificationKind.SeriesConfirmation, NotificationStatus.Captured);
                job.SeriesId = own.Bookings[0].SeriesId;
                db.LocalInboxEntries.Add(new LocalInboxEntry { Job = job, CapturedAtUtc = job.CapturedAtUtc!.Value });
                await db.SaveChangesAsync();
            }
        }
        await Rejection(client, company.Id, HttpStatusCode.Conflict, "EXPORTACAO_DADOS_INCONSISTENTES");
    }

    [Fact]
    public async Task SeriesNotificationRequiresEveryOccurrenceToHaveTheSameCustomer()
    {
        await using var api = Api();
        var (client, owner) = await Account(api);
        using var account = client;
        var company = await Company(owner);
        var seed = await SeedCompany(owner, company.Id);
        await using (var db = Fixture.CreateContext())
        {
            (await db.ContextBookings.SingleAsync(x => x.Id == seed.Bookings[1].Id)).CustomerId = seed.Customers[1].Id;
            db.NotificationJobs.Add(Job(owner, company.Id, seed.Bookings[0], NotificationKind.SeriesConfirmation, NotificationStatus.Queued));
            await db.SaveChangesAsync();
        }
        await Rejection(client, company.Id, HttpStatusCode.Conflict, "EXPORTACAO_DADOS_INCONSISTENTES");
    }

    [Theory]
    [InlineData(10000, false)]
    [InlineData(10001, false)]
    [InlineData(10000, true)]
    public async Task CollectionBoundaryAndUtf8ByteLimitNeverTruncateTheExport(int count, bool byteLimit)
    {
        await using var api = Api();
        var (client, owner) = await Account(api);
        using var account = client;
        var company = await Company(owner);
        var name = byteLimit ? new string('é', 150) : "Cliente de limite";
        var email = byteLimit ? new string('é', 235) + "@example.test" : "limite@example.test";
        await using var db = Fixture.CreateContext();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "ClientesContextuais" ("Id","CompanyId","RegisteredById","Name","Email","Mobile","Active")
            SELECT gen_random_uuid(), {company.Id}, {owner}, {name}, {email}, '11999999999', true
            FROM generate_series(1, {count})
            """);
        if (count == 10000 && !byteLimit)
        {
            var body = await Read(client, company.Id);
            Envelope(body, company.Id, owner);
            Assert.Equal(count, body.GetProperty("customers").GetArrayLength());
        }
        else await Rejection(client, company.Id, HttpStatusCode.RequestEntityTooLarge, "EXPORTACAO_LIMITE");
        Assert.Equal(count, await db.ContextCustomers.CountAsync());
    }

    [Fact]
    public async Task SnapshotIsCoherentWhenCustomerAndServiceChangeAndBookingIsInsertedConcurrently()
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        var (client, owner) = await Account(api);
        using var account = client;
        var company = await Company(owner);
        var seed = await SeedCompany(owner, company.Id);
        observer.DuringCustomers = async () =>
        {
            await using var db = Fixture.CreateContext();
            await using var transaction = await db.Database.BeginTransactionAsync();
            var customer = await db.ContextCustomers.SingleAsync(x => x.Id == seed.Customers[0].Id);
            var service = await db.ContextServices.SingleAsync(x => x.Id == seed.Service.Id);
            customer.Name = "Nome modificado depois do snapshot";
            service.Price = 999;
            db.ContextBookings.Add(Booking(owner, customer, service, company.Id, seed.Space.Id, ContextBookingStatus.Cancelado, 50));
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        };
        observer.Enabled = true;
        var body = await Read(client, company.Id);
        observer.Enabled = false;
        Assert.True(observer.Invoked);
        Envelope(body, company.Id, owner);
        Assert.Equal("Contato empresarial sintético", Assert.Single(body.GetProperty("customers").EnumerateArray(),
            x => x.GetProperty("id").GetGuid() == seed.Customers[0].Id).GetProperty("name").GetString());
        Assert.Equal(99, Assert.Single(body.GetProperty("services").EnumerateArray()).GetProperty("price").GetDecimal());
        Assert.Equal(2, body.GetProperty("bookings").GetArrayLength());
        await using var after = Fixture.CreateContext();
        Assert.Equal(999, (await after.ContextServices.SingleAsync()).Price);
        Assert.Equal(3, await after.ContextBookings.CountAsync());
        Assert.Equal("Nome modificado depois do snapshot", (await after.ContextCustomers.SingleAsync(x => x.Id == seed.Customers[0].Id)).Name);
    }

    [Fact]
    public async Task OwnershipTransferredDuringSnapshotPreventsDeliveryToFormerOwner()
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        var (client, owner) = await Account(api);
        using var account = client;
        var (otherClient, successor) = await Account(api);
        using var otherAccount = otherClient;
        var company = await Company(owner);
        await SeedCompany(owner, company.Id);
        observer.DuringCustomers = async () =>
        {
            await using var db = Fixture.CreateContext();
            await db.Empresas.Where(x => x.Id == company.Id).ExecuteUpdateAsync(set => set.SetProperty(x => x.ProprietarioId, successor));
        };
        observer.Enabled = true;
        await Rejection(client, company.Id, HttpStatusCode.NotFound);
        observer.Enabled = false;
        Assert.True(observer.Invoked);
        await Rejection(client, company.Id, HttpStatusCode.NotFound);
        Envelope(await Read(otherClient, company.Id), company.Id, successor);
    }

    [Theory]
    [InlineData(false, "revoke")]
    [InlineData(true, "revoke")]
    [InlineData(false, "deactivate")]
    [InlineData(true, "deactivate")]
    [InlineData(false, "stamp")]
    [InlineData(true, "stamp")]
    [InlineData(false, "pending")]
    [InlineData(true, "pending")]
    [InlineData(false, "manager")]
    [InlineData(true, "manager")]
    public async Task CookieOrBearerInvalidatedDuringSnapshotCannotReceiveAttachment(bool cookie, string mutation)
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        var (client, owner) = await Account(api, true);
        using var account = client;
        if (cookie) client.DefaultRequestHeaders.Authorization = null;
        var company = await Company(owner);
        await SeedCompany(owner, company.Id);
        observer.DuringCustomers = () => Invalidate(owner, mutation);
        observer.Enabled = true;
        await Rejection(client, company.Id, HttpStatusCode.Unauthorized);
        observer.Enabled = false;
        Assert.True(observer.Invoked);
        if (cookie && mutation == "manager") Envelope(await Read(client, company.Id), company.Id, owner);
        else await Rejection(client, company.Id, HttpStatusCode.Unauthorized);
    }

    private async Task Invalidate(Guid actor, string mutation)
    {
        await using var db = Fixture.CreateContext();
        if (mutation == "revoke")
            await db.BrowserSessions.Where(x => x.UserId == actor).ExecuteUpdateAsync(set => set.SetProperty(x => x.RevokedAt, DateTime.UtcNow));
        else if (mutation == "deactivate")
            await db.Users.Where(x => x.Id == actor).ExecuteUpdateAsync(set => set.SetProperty(x => x.AccessEnabled, false));
        else if (mutation == "pending")
            await db.Users.Where(x => x.Id == actor).ExecuteUpdateAsync(set => set.SetProperty(x => x.PendingInvitation, true));
        else if (mutation == "manager")
            await db.Users.Where(x => x.Id == actor).ExecuteUpdateAsync(set => set.SetProperty(x => x.CanManageUsers, true));
        else await db.Users.Where(x => x.Id == actor).ExecuteUpdateAsync(set => set.SetProperty(x => x.SecurityStamp, Guid.NewGuid().ToString("N")));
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

    private sealed record Seed(Guid CompanyId, EspacoEmpresa Space, ContextCustomer[] Customers,
        ContextService Service, ContextBooking[] Bookings, CompanyInvitation Invitation,
        CompanyInvitation PreviousInvitation, VinculoEmpresa Membership, ContractedPeriod Period,
        MembershipExitRequest Exit, BookingChangeProposal Proposal, CustomerDuplicateReview Review, NotificationJob Job);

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
        public Func<Task>? DuringCustomers { get; set; }
        public string? Isolation { get; private set; }
        public string? ReadOnly { get; private set; }

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            if (!Enabled) return result;
            Commands.Add(command.CommandText);
            if (IsCustomers(command) && Interlocked.Exchange(ref _checkedTransaction, 1) == 0)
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
            if (Enabled && DuringCustomers is not null && IsCustomers(command) && Interlocked.Exchange(ref _invoked, 1) == 0)
                await DuringCustomers();
            return result;
        }

        private static bool IsCustomers(DbCommand command) => command.CommandText.Contains("\"ClientesContextuais\"", StringComparison.Ordinal);
    }
}

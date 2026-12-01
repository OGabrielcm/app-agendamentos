using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Agendamentos.IntegrationTests;

public sealed class PersonalDataExportTests(PostgresFixture fixture) : DatabaseTest(fixture), IClassFixture<PostgresFixture>
{
    private const string Route = "/api/v2/minha-conta/exportacao";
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

    private async Task<ContextBooking> Seed(Guid actor, DateOnly? date = null)
    {
        var day = date ?? new DateOnly(2010, 1, 1);
        await using var db = Fixture.CreateContext();
        var customer = new ContextCustomer
        {
            PersonalOwnerId = actor,
            RegisteredById = actor,
            Name = "Cliente particular",
            Email = "cliente@example.test",
            Mobile = "11999999999",
            Active = false
        };
        var service = new ContextService { PersonalOwnerId = actor, Name = "Catálogo atual", DurationMinutes = 45, Price = 99, Active = false };
        var booking = new ContextBooking
        {
            PersonalOwnerId = actor,
            ProfessionalId = actor,
            Customer = customer,
            IdentityCustomerId = customer.Id,
            Service = service,
            ServiceName = "Snapshot combinado",
            DurationMinutes = 30,
            Price = 70,
            Date = day,
            StartTime = new(10, 0),
            EndTime = new(10, 30),
            StartsAtUtc = day.ToDateTime(new(10, 0), DateTimeKind.Utc),
            EndsAtUtc = day.ToDateTime(new(10, 30), DateTimeKind.Utc),
            CreatedAtUtc = day.AddDays(-2).ToDateTime(new(8, 0), DateTimeKind.Utc),
            Status = ContextBookingStatus.Cancelado,
            CancelledByCustomer = true,
            LateCancellation = true,
            CancelledAtUtc = day.ToDateTime(new(9, 0), DateTimeKind.Utc),
            CancellationNote = "Nota particular do cancelamento",
            AllowCustomerOverlap = true,
            SeriesId = Guid.NewGuid(),
            SeriesIndex = 1,
            CustomerLinkHash = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N")
        };
        db.ContextBookings.Add(booking);
        await db.SaveChangesAsync();
        return booking;
    }

    private async Task SeedProposals(ContextBooking booking)
    {
        await using var db = Fixture.CreateContext();
        foreach (var status in Enum.GetValues<BookingProposalStatus>())
            db.BookingChangeProposals.Add(new BookingChangeProposal
            {
                BookingId = booking.Id,
                PersonalOwnerId = booking.PersonalOwnerId,
                ProfessionalId = booking.ProfessionalId,
                OriginalProfessionalId = booking.ProfessionalId,
                CustomerId = booking.CustomerId,
                IdentityCustomerId = booking.IdentityCustomerId,
                OriginalDate = booking.Date,
                OriginalStartTime = booking.StartTime,
                OriginalEndTime = booking.EndTime,
                OriginalStartsAtUtc = booking.StartsAtUtc,
                OriginalEndsAtUtc = booking.EndsAtUtc,
                Date = booking.Date,
                StartTime = new(12, 0),
                EndTime = new(12, 30),
                StartsAtUtc = booking.Date.ToDateTime(new(12, 0), DateTimeKind.Utc),
                EndsAtUtc = booking.Date.ToDateTime(new(12, 30), DateTimeKind.Utc),
                CreatedAtUtc = booking.CreatedAtUtc,
                ExpiresAtUtc = booking.StartsAtUtc.AddHours(-1),
                DecidedAtUtc = status == BookingProposalStatus.Pending ? null : booking.StartsAtUtc.AddHours(-2),
                Status = status
            });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task EmptyFreeAccountDownloadsVersionedJsonAndDefaultSettings()
    {
        await using var api = Api();
        var (client, actor) = await Account(api);
        using var account = client;
        var response = await client.GetAsync(Route);
        response.EnsureSuccessStatusCode();
        Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal("dados-pessoais-agenda.json", response.Content.Headers.ContentDisposition.FileName!.Trim('"'));
        Assert.True(response.Headers.CacheControl!.NoStore);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(4, body.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("personal-basic", body.GetProperty("scope").GetString());
        Assert.Equal(actor, body.GetProperty("profile").GetProperty("id").GetGuid());
        Assert.False(body.GetProperty("profile").GetProperty("emailConfirmed").GetBoolean());
        Assert.False(body.GetProperty("profile").TryGetProperty("phoneNumber", out _));
        Assert.Equal(12, body.GetProperty("settings").GetProperty("cancellationNoticeHours").GetInt32());
        Assert.True(body.GetProperty("settings").GetProperty("usesDefaultNoticeHours").GetBoolean());
        Assert.Equal("Etc/UTC", body.GetProperty("settings").GetProperty("timeZoneId").GetString());
        foreach (var name in new[] { "customers", "services", "bookings", "proposals", "customerReviews", "expenses", "receipts" }) Assert.Empty(body.GetProperty(name).EnumerateArray());
        await using var db = Fixture.CreateContext();
        Assert.Empty(await db.Empresas.ToListAsync());
        Assert.Empty(await db.ContextBookingSettings.ToListAsync());
    }

    [Fact]
    public async Task FullHistoryInactiveCatalogAndEveryProposalStateExportWithoutSecretsOrWrites()
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        var (client, actor) = await Account(api);
        using var account = client;
        var booking = await Seed(actor);
        await SeedProposals(booking);
        await using var before = Fixture.CreateContext();
        var user = await before.Users.SingleAsync(x => x.Id == actor);
        user.PhoneNumber = "11888888888";
        before.ContextBookingSettings.Add(new ContextBookingSettings { UserId = actor, CancellationNoticeHours = 24 });
        await before.SaveChangesAsync();
        var audits = await before.AuditEvents.CountAsync();
        observer.Enabled = true;
        var response = await client.GetAsync(Route);
        response.EnsureSuccessStatusCode();
        observer.Enabled = false;
        var raw = await response.Content.ReadAsStringAsync();
        var body = JsonDocument.Parse(raw).RootElement;
        Assert.Equal("11888888888", body.GetProperty("profile").GetProperty("phoneNumber").GetString());
        Assert.Equal(24, body.GetProperty("settings").GetProperty("cancellationNoticeHours").GetInt32());
        Assert.False(body.GetProperty("settings").GetProperty("usesDefaultNoticeHours").GetBoolean());
        Assert.False(Assert.Single(body.GetProperty("customers").EnumerateArray()).GetProperty("active").GetBoolean());
        Assert.False(Assert.Single(body.GetProperty("services").EnumerateArray()).GetProperty("active").GetBoolean());
        var exported = Assert.Single(body.GetProperty("bookings").EnumerateArray());
        Assert.Equal("2010-01-01", exported.GetProperty("date").GetString());
        Assert.Equal("Cancelado", exported.GetProperty("status").GetString());
        Assert.Equal("Snapshot combinado", exported.GetProperty("serviceName").GetString());
        Assert.Equal(70, exported.GetProperty("price").GetDecimal());
        Assert.Equal(30, exported.GetProperty("durationMinutes").GetInt32());
        Assert.Equal("Nota particular do cancelamento", exported.GetProperty("cancellationNote").GetString());
        Assert.Equal(booking.SeriesId, exported.GetProperty("seriesId").GetGuid());
        Assert.Equal(5, body.GetProperty("proposals").GetArrayLength());
        Assert.Equal(Enum.GetNames<BookingProposalStatus>().Order(), body.GetProperty("proposals").EnumerateArray()
            .Select(x => x.GetProperty("status").GetString()).Order());
        foreach (var secret in new[] { "passwordHash", "securityStamp", "concurrencyStamp", "tokenHash", "customerLinkHash",
            "browserSessions", "accountLinks", "auditEvents", "companyId", "professionalId", "accessToken", "\"sid\"", user.SecurityStamp!, user.PasswordHash!, booking.CustomerLinkHash! })
            Assert.DoesNotContain(secret, raw, StringComparison.OrdinalIgnoreCase);
        Assert.NotEmpty(observer.Commands);
        Assert.All(observer.Commands, sql => Assert.StartsWith("SELECT", sql.TrimStart(), StringComparison.OrdinalIgnoreCase));
        await using var after = Fixture.CreateContext();
        Assert.Equal(audits, await after.AuditEvents.CountAsync());
        Assert.Equal(booking.CustomerLinkHash, (await after.ContextBookings.SingleAsync()).CustomerLinkHash);
        Assert.Equal(5, await after.BookingChangeProposals.CountAsync());
        Assert.Single(await after.ContextCustomers.ToListAsync());
    }

    private async Task<CustomerDuplicateReview> SeedReview(Guid actor, bool different = false,
        Guid? companyId = null, bool merged = false, Guid? sourceCustomerId = null)
    {
        await using var db = Fixture.CreateContext();
        var first = sourceCustomerId is Guid sourceId
            ? await db.ContextCustomers.SingleAsync(x => x.Id == sourceId)
            : new ContextCustomer
            {
                PersonalOwnerId = companyId is null ? actor : null,
                CompanyId = companyId,
                RegisteredById = actor,
                Name = "Primeiro contato",
                Email = "coincidente@example.test",
                Mobile = "11999999999",
                Active = false
            };
        var second = new ContextCustomer
        {
            PersonalOwnerId = first.PersonalOwnerId,
            CompanyId = companyId,
            RegisteredById = actor,
            Name = "Segundo contato",
            Email = first.Email,
            Mobile = first.Mobile
        };
        if (merged && sourceCustomerId is not null)
        {
            second.Email = "other-merged@example.test";
            second.Mobile = "11911111111";
        }
        if (string.CompareOrdinal(first.Id.ToString("N"), second.Id.ToString("N")) > 0)
            (first, second) = (second, first);
        var source = sourceCustomerId is Guid mergedSourceId
            ? first.Id == mergedSourceId ? first : second
            : second;
        var survivor = ReferenceEquals(source, first) ? second : first;
        var created = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var review = new CustomerDuplicateReview
        {
            PersonalOwnerId = first.PersonalOwnerId,
            CompanyId = companyId,
            FirstCustomer = first,
            SecondCustomer = second,
            EmailMatches = true,
            MobileMatches = true,
            CreatedAtUtc = created,
            InitialDetectedById = actor,
            Status = merged ? CustomerDuplicateReviewStatus.Merged :
                different ? CustomerDuplicateReviewStatus.Different : CustomerDuplicateReviewStatus.Pending,
            DecidedAtUtc = different || merged ? created.AddHours(1) : null,
            DecidedById = different || merged ? actor : null,
            SurvivorCustomerId = merged ? survivor.Id : null,
            NameSourceCustomerId = merged ? source.Id : null,
            EmailSourceCustomerId = merged ? survivor.Id : null,
            MobileSourceCustomerId = merged ? source.Id : null,
            ActiveSourceCustomerId = merged ? survivor.Id : null
        };
        db.CustomerDuplicateReviews.Add(review);
        if (merged)
            db.CustomerIdentityMergeMembers.AddRange(
                new CustomerIdentityMergeMember
                {
                    Customer = survivor,
                    Review = review,
                    Role = CustomerIdentityMergeRole.Survivor
                },
                new CustomerIdentityMergeMember
                {
                    Customer = source,
                    Review = review,
                    Role = CustomerIdentityMergeRole.Source
                });
        if (merged && sourceCustomerId is not null)
        {
            foreach (var booking in await db.ContextBookings.Where(x => x.CustomerId == sourceCustomerId).ToListAsync())
                booking.IdentityCustomerId = survivor.Id;
            foreach (var proposal in await db.BookingChangeProposals.Where(x => x.CustomerId == sourceCustomerId).ToListAsync())
                proposal.IdentityCustomerId = survivor.Id;
        }
        await db.SaveChangesAsync();
        return review;
    }

    private static async Task SetIdentityProjectionGuardsAsync(AppDbContext db, bool enabled)
    {
        await CustomerIdentityTestGuards.SetBookingGuardsAsync(db, enabled);
        await CustomerIdentityTestGuards.SetProposalGuardsAsync(db, enabled);
    }

    [Fact]
    public async Task ReviewExportIncludesOwnHistoryAndInactiveReferencesWithoutCompanyOrOtherOwnerData()
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        var (client, actor) = await Account(api);
        using var account = client;
        var (otherClient, outsider) = await Account(api);
        using var other = otherClient;
        var pending = await SeedReview(actor);
        var different = await SeedReview(actor, true);
        var historicalBooking = await Seed(actor);
        await SeedProposals(historicalBooking);
        var sourceCustomerId = historicalBooking.CustomerId;
        var merged = await SeedReview(actor, merged: true, sourceCustomerId: sourceCustomerId);
        var foreign = await SeedReview(outsider);
        await using var db = Fixture.CreateContext();
        var storedBooking = await db.ContextBookings.SingleAsync(x => x.Id == historicalBooking.Id);
        Assert.Equal(sourceCustomerId, storedBooking.CustomerId);
        Assert.Equal(merged.SurvivorCustomerId, storedBooking.IdentityCustomerId);
        var company = new Empresa { Nome = "Empresa excluída", ProprietarioId = actor };
        db.Empresas.Add(company);
        await db.SaveChangesAsync();
        var enterprise = await SeedReview(actor, companyId: company.Id);
        var audits = await db.AuditEvents.CountAsync();
        observer.Enabled = true;
        var response = await client.GetAsync(Route);
        response.EnsureSuccessStatusCode();
        observer.Enabled = false;
        var raw = await response.Content.ReadAsStringAsync();
        var body = JsonDocument.Parse(raw).RootElement;
        var reviews = body.GetProperty("customerReviews").EnumerateArray().ToArray();
        Assert.Equal(4, body.GetProperty("schemaVersion").GetInt32());
        Assert.Equal(3, reviews.Length);
        var ownPending = Assert.Single(reviews, x => x.GetProperty("id").GetGuid() == pending.Id);
        Assert.Equal(pending.FirstCustomerId, ownPending.GetProperty("firstCustomerId").GetGuid());
        Assert.Equal(pending.SecondCustomerId, ownPending.GetProperty("secondCustomerId").GetGuid());
        Assert.Equal("Pending", ownPending.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, ownPending.GetProperty("decidedAtUtc").ValueKind);
        var ownDifferent = Assert.Single(reviews, x => x.GetProperty("id").GetGuid() == different.Id);
        Assert.Equal("Different", ownDifferent.GetProperty("status").GetString());
        var ownMerged = Assert.Single(reviews, x => x.GetProperty("id").GetGuid() == merged.Id);
        Assert.Equal("Merged", ownMerged.GetProperty("status").GetString());
        Assert.Equal(merged.SurvivorCustomerId, ownMerged.GetProperty("survivorCustomerId").GetGuid());
        Assert.Equal(merged.NameSourceCustomerId, ownMerged.GetProperty("nameSourceCustomerId").GetGuid());
        Assert.Equal(merged.EmailSourceCustomerId, ownMerged.GetProperty("emailSourceCustomerId").GetGuid());
        Assert.Equal(merged.MobileSourceCustomerId, ownMerged.GetProperty("mobileSourceCustomerId").GetGuid());
        Assert.Equal(merged.ActiveSourceCustomerId, ownMerged.GetProperty("activeSourceCustomerId").GetGuid());
        foreach (var review in new[] { ownPending, ownDifferent })
            foreach (var field in new[] { "survivorCustomerId", "nameSourceCustomerId", "emailSourceCustomerId",
                "mobileSourceCustomerId", "activeSourceCustomerId" })
                Assert.Equal(JsonValueKind.Null, review.GetProperty(field).ValueKind);
        Assert.Equal(merged.SurvivorCustomerId, Assert.Single(body.GetProperty("customers").EnumerateArray(),
            x => x.GetProperty("id").GetGuid() == sourceCustomerId).GetProperty("identityCustomerId").GetGuid());
        Assert.Equal(merged.SurvivorCustomerId, Assert.Single(body.GetProperty("customers").EnumerateArray(),
            x => x.GetProperty("id").GetGuid() == merged.SurvivorCustomerId).GetProperty("identityCustomerId").GetGuid());
        Assert.Equal(sourceCustomerId, Assert.Single(body.GetProperty("bookings").EnumerateArray())
            .GetProperty("customerId").GetGuid());
        Assert.All(body.GetProperty("proposals").EnumerateArray(), x =>
            Assert.Equal(sourceCustomerId, x.GetProperty("customerId").GetGuid()));
        foreach (var excluded in new[] { foreign.Id.ToString(), foreign.FirstCustomerId.ToString(),
            foreign.SecondCustomerId.ToString(), enterprise.Id.ToString(), company.Id.ToString(), outsider.ToString(),
            "initialDetectedById", "decidedById", "fingerprint" }) Assert.DoesNotContain(excluded, raw);
        Assert.Contains(body.GetProperty("customers").EnumerateArray(), x => !x.GetProperty("active").GetBoolean());
        Assert.DoesNotContain(observer.Commands, x => x.Contains("INSERT", StringComparison.OrdinalIgnoreCase) ||
            x.Contains("UPDATE", StringComparison.OrdinalIgnoreCase) || x.Contains("DELETE", StringComparison.OrdinalIgnoreCase));
        await using var check = Fixture.CreateContext();
        Assert.Equal(5, await check.CustomerDuplicateReviews.CountAsync());
        Assert.Equal(audits, await check.AuditEvents.CountAsync());
    }

    [Fact]
    public async Task ReviewWithForeignCustomerReferenceFailsClosedWithoutAttachment()
    {
        await using var api = Api();
        var (client, actor) = await Account(api);
        using var account = client;
        var (otherClient, outsider) = await Account(api);
        using var other = otherClient;
        var own = await SeedReview(actor);
        var foreign = await SeedReview(outsider);
        await using var db = Fixture.CreateContext();
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            await CustomerIdentityTestGuards.SetReviewGuardsAsync(db, false);
            var review = await db.CustomerDuplicateReviews.SingleAsync(x => x.Id == own.Id);
            var ids = new[] { review.FirstCustomerId, foreign.FirstCustomerId }
                .OrderBy(x => x.ToString("N"), StringComparer.Ordinal).ToArray();
            review.FirstCustomerId = ids[0];
            review.SecondCustomerId = ids[1];
            await db.SaveChangesAsync();
            await CustomerIdentityTestGuards.SetReviewGuardsAsync(db, true);
            await transaction.CommitAsync();
        }
        var response = await client.GetAsync(Route);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Null(response.Content.Headers.ContentDisposition);
        Assert.Equal("EXPORTACAO_DADOS_INCONSISTENTES", (await response.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("codigo").GetString());
    }

    [Fact]
    public async Task OtherActorAndCompanyRecordsNeverEnterPersonalExport()
    {
        await using var api = Api();
        var (client, actor) = await Account(api);
        using var account = client;
        var (otherClient, outsider) = await Account(api);
        using var other = otherClient;
        var own = await Seed(actor);
        var otherBooking = await Seed(outsider);
        await using var db = Fixture.CreateContext();
        var company = new Empresa { Nome = "Empresa fora da exportação", ProprietarioId = actor };
        var space = new EspacoEmpresa { Empresa = company, Nome = "Espaço empresarial" };
        var customer = new ContextCustomer
        {
            Company = company,
            RegisteredById = actor,
            Name = "Cliente empresarial secreto",
            Email = "empresa@example.test",
            Mobile = "11777777777"
        };
        var service = new ContextService { Company = company, Name = "Serviço empresarial", DurationMinutes = 30, Price = 120 };
        db.ContextBookings.Add(new ContextBooking
        {
            Company = company,
            Space = space,
            ProfessionalId = actor,
            Customer = customer,
            Service = service,
            ServiceName = service.Name,
            DurationMinutes = 30,
            Price = 120,
            Date = own.Date,
            StartTime = new(14, 0),
            EndTime = new(14, 30),
            StartsAtUtc = own.StartsAtUtc.AddHours(4),
            EndsAtUtc = own.EndsAtUtc.AddHours(4),
            CreatedAtUtc = own.CreatedAtUtc,
            Status = ContextBookingStatus.Cancelado
        });
        await db.SaveChangesAsync();
        var response = await client.GetAsync(Route + $"?actor={outsider}&companyId={company.Id}");
        response.EnsureSuccessStatusCode();
        var raw = await response.Content.ReadAsStringAsync();
        var body = JsonDocument.Parse(raw).RootElement;
        Assert.Equal(own.Id, Assert.Single(body.GetProperty("bookings").EnumerateArray()).GetProperty("id").GetGuid());
        foreach (var foreign in new[] { outsider.ToString(), otherBooking.Id.ToString(), otherBooking.CustomerId.ToString(),
            company.Id.ToString(), customer.Id.ToString(), "Cliente empresarial secreto", "empresa@example.test" }) Assert.DoesNotContain(foreign, raw);
    }

    [Theory]
    [InlineData("customer")]
    [InlineData("service")]
    [InlineData("proposal")]
    public async Task ContaminatedForeignResourceFailsClosedWithoutAttachment(string resource)
    {
        await using var api = Api();
        var (client, actor) = await Account(api);
        using var account = client;
        var (otherClient, outsider) = await Account(api);
        using var other = otherClient;
        var own = await Seed(actor);
        var foreign = await Seed(outsider);
        if (resource == "proposal") await SeedProposals(own);
        await using var db = Fixture.CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync();
        await SetIdentityProjectionGuardsAsync(db, false);
        if (resource == "proposal")
        {
            var proposal = await db.BookingChangeProposals.OrderBy(x => x.Id).FirstAsync();
            proposal.BookingId = foreign.Id;
        }
        else
        {
            var booking = await db.ContextBookings.SingleAsync(x => x.Id == own.Id);
            if (resource == "customer") booking.CustomerId = foreign.CustomerId;
            else booking.ServiceId = foreign.ServiceId;
        }
        await db.SaveChangesAsync();
        await SetIdentityProjectionGuardsAsync(db, true);
        await transaction.CommitAsync();
        var response = await client.GetAsync(Route);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Null(response.Content.Headers.ContentDisposition);
        Assert.Equal("EXPORTACAO_DADOS_INCONSISTENTES", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CollectionOrJsonLimitRejectsEntireExport(bool byteLimit)
    {
        await using var api = Api();
        var (client, actor) = await Account(api);
        using var account = client;
        await using var db = Fixture.CreateContext();
        var count = byteLimit ? 10000 : 10001;
        var name = byteLimit ? new string('é', 150) : "Cliente sintético";
        var email = byteLimit ? new string('é', 235) + "@example.test" : "cliente@example.test";
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "ClientesContextuais" ("Id","PersonalOwnerId","RegisteredById","Name","Email","Mobile","Active")
            SELECT gen_random_uuid(), {actor}, {actor}, {name}, {email}, '11999999999', true
            FROM generate_series(1, {count})
            """);
        var response = await client.GetAsync(Route);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Null(response.Content.Headers.ContentDisposition);
        Assert.Equal("EXPORTACAO_LIMITE", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());
        Assert.Equal(count, await db.ContextCustomers.CountAsync());
    }

    [Fact]
    public async Task AnonymousAndRevokedCredentialsAreUnauthorized()
    {
        await using var api = Api();
        using var anonymous = api.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Route)).StatusCode);
        var (client, actor) = await Account(api, true);
        using var account = client;
        await using var db = Fixture.CreateContext();
        await db.BrowserSessions.Where(x => x.UserId == actor).ExecuteUpdateAsync(set => set.SetProperty(x => x.RevokedAt, DateTime.UtcNow));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Route)).StatusCode);
        client.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Route)).StatusCode);
    }

    [Theory]
    [InlineData("anonymous")]
    [InlineData("revoked")]
    [InlineData("snapshot")]
    public async Task UnauthorizedExportResponsesPreventStorage(string state)
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        using var anonymous = api.CreateClient();
        var client = anonymous;
        if (state != "anonymous")
        {
            var (account, actor) = await Account(api, true);
            client = account;
            if (state == "revoked")
            {
                await using var db = Fixture.CreateContext();
                await db.BrowserSessions.Where(x => x.UserId == actor).ExecuteUpdateAsync(set => set.SetProperty(x => x.RevokedAt, DateTime.UtcNow));
            }
            else
            {
                await Seed(actor);
                observer.DuringCustomers = async () =>
                {
                    await using var db = Fixture.CreateContext();
                    await db.BrowserSessions.Where(x => x.UserId == actor).ExecuteUpdateAsync(set => set.SetProperty(x => x.RevokedAt, DateTime.UtcNow));
                };
                observer.Enabled = true;
            }
        }
        var response = await client.GetAsync(Route);
        if (client != anonymous) client.Dispose();
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Contains(response.Headers.Pragma, x => x.Name == "no-cache");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CredentialRevokedDuringSnapshotPreventsDelivery(bool cookie)
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        var (client, actor) = await Account(api, true);
        using var account = client;
        if (cookie) client.DefaultRequestHeaders.Authorization = null;
        await Seed(actor);
        observer.DuringCustomers = async () =>
        {
            await using var db = Fixture.CreateContext();
            await db.BrowserSessions.Where(x => x.UserId == actor).ExecuteUpdateAsync(set => set.SetProperty(x => x.RevokedAt, DateTime.UtcNow));
        };
        observer.Enabled = true;
        var response = await client.GetAsync(Route);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(observer.Invoked);
        Assert.Null(response.Content.Headers.ContentDisposition);
    }

    [Fact]
    public async Task SnapshotKeepsCustomerAndServiceConsistentDuringConcurrentMutation()
    {
        var observer = new SqlObserver();
        await using var api = Api(observer);
        var (client, actor) = await Account(api);
        using var account = client;
        var booking = await Seed(actor);
        observer.DuringCustomers = async () =>
        {
            await using var db = Fixture.CreateContext();
            await using var transaction = await db.Database.BeginTransactionAsync();
            (await db.ContextCustomers.SingleAsync(x => x.Id == booking.CustomerId)).Name = "Nome alterado depois do snapshot";
            (await db.ContextServices.SingleAsync(x => x.Id == booking.ServiceId)).Price = 999;
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        };
        observer.Enabled = true;
        var response = await client.GetAsync(Route);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(observer.Invoked);
        Assert.Equal("Cliente particular", Assert.Single(body.GetProperty("customers").EnumerateArray()).GetProperty("name").GetString());
        Assert.Equal(99, Assert.Single(body.GetProperty("services").EnumerateArray()).GetProperty("price").GetDecimal());
        await using var check = Fixture.CreateContext();
        Assert.Equal(999, (await check.ContextServices.SingleAsync()).Price);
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
        public Func<Task>? DuringCustomers { get; set; }
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            if (Enabled) Commands.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
        {
            if (Enabled) Commands.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }
        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command,
            CommandExecutedEventData eventData, DbDataReader result, CancellationToken ct = default)
        {
            if (Enabled && DuringCustomers is not null && command.CommandText.Contains("\"ClientesContextuais\"") &&
                command.CommandText.Contains("\"Active\"") && Interlocked.Exchange(ref _invoked, 1) == 0)
                await DuringCustomers();
            return result;
        }
    }
}

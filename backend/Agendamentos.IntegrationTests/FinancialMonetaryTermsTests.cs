using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Finance;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agendamentos.IntegrationTests;

public sealed class FinancialMonetaryTermsTests(PostgresFixture fixture) : DatabaseTest(fixture),
    IClassFixture<PostgresFixture>
{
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

    private sealed record MonetaryCase(long? RentCents, string? RentPeriod,
        decimal? CommissionPercent, string? CommissionBasis, string SettlementPeriod);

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
        var response = await owner.PostAsJsonAsync("/api/v2/empresas", new { nome = "Condições monetárias QA" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var company = (await response.Content.ReadFromJsonAsync<EmpresaDto>())!;
        await using (var db = Fixture.CreateContext())
        {
            var row = await db.Empresas.SingleAsync(x => x.Id == company.Id);
            row.PilotoAtivo = true;
            await db.SaveChangesAsync();
        }
        var spaceResponse = await owner.PostAsJsonAsync($"/api/v2/empresas/{company.Id}/espacos",
            new { nome = "Sala monetária" });
        Assert.Equal(HttpStatusCode.Created, spaceResponse.StatusCode);
        var space = (await spaceResponse.Content.ReadFromJsonAsync<EspacoDto>())!;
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

    private static async Task<FinancialTermsDto> Propose(Actors actors, DateOnly date,
        MonetaryCase? monetaryTerms, bool approval = true)
    {
        var response = await actors.Owner.PostAsJsonAsync(actors.Path,
            new { effectiveFrom = date, requiresAbsenceApproval = approval, monetaryTerms });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<FinancialTermsDto>())!;
    }

    private static async Task<FinancialTermsDto> Accept(Actors actors, Guid id)
    {
        var response = await actors.Professional.PostAsync($"{actors.Path}/{id}/aceitar", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<FinancialTermsDto>())!;
    }

    private async Task<(int Versions, int Notices, int Audits)> Counts()
    {
        await using var db = Fixture.CreateContext();
        return (await db.Set<FinancialTermsVersion>().CountAsync(),
            await db.Set<FinancialTermsNotice>().CountAsync(),
            await db.AuditEvents.CountAsync(x => x.Action.StartsWith("TermosFinanceiros.")));
    }

    private static void AssertMonetary(FinancialTermsDto version, MonetaryCase expected)
    {
        Assert.Equal("Known", version.MonetaryTermsState);
        var actual = Assert.IsType<FinancialMonetaryTermsDto>(version.MonetaryTerms);
        Assert.Equal("BRL", actual.Currency);
        Assert.Equal(expected.RentCents, actual.RentCents);
        Assert.Equal(expected.RentPeriod, actual.RentPeriod);
        Assert.Equal(expected.CommissionPercent, actual.CommissionPercent);
        Assert.Equal(expected.CommissionBasis, actual.CommissionBasis);
        Assert.Equal(expected.SettlementPeriod, actual.SettlementPeriod);
    }

    private static async Task AssertRequiredConflict(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("TERMOS_MONETARIOS_OBRIGATORIOS", (await response.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("codigo").GetString());
    }

    [Fact]
    public async Task CompleteZeroMaximumAndSinglePairTermsPersistExactlyAndRemainImmutable()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var actors = await Setup(api);
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        MonetaryCase[] cases =
        [
            new(12345, "Weekly", 12.3456m, "Concluded", "Monthly"),
            new(0, "Fortnightly", 0m, "Received", "Weekly"),
            new(999999999999, "Monthly", 100m, "Concluded", "Fortnightly"),
            new(null, null, 0.0001m, "Received", "Monthly"),
            new(1, "Monthly", null, null, "Weekly")
        ];
        var ids = new List<Guid>();
        for (var index = 0; index < cases.Length; index++)
        {
            var proposed = await Propose(actors, date.AddDays(index), cases[index]);
            Assert.Equal("Pending", proposed.Status);
            AssertMonetary(proposed, cases[index]);
            var accepted = await Accept(actors, proposed.Id);
            Assert.Equal("Accepted", accepted.Status);
            AssertMonetary(accepted, cases[index]);
            var effective = (await actors.Professional.GetFromJsonAsync<FinancialTermsDto>(
                $"{actors.Path}/vigente?date={date.AddDays(index):yyyy-MM-dd}"))!;
            Assert.Equal(proposed.Id, effective.Id);
            AssertMonetary(effective, cases[index]);
            ids.Add(proposed.Id);
            await using var db = Fixture.CreateContext();
            var stored = await db.Set<FinancialTermsVersion>().SingleAsync(x => x.Id == proposed.Id);
            Assert.Equal("BRL", stored.Currency);
            Assert.Equal(cases[index].RentCents, stored.RentCents);
            Assert.Equal(cases[index].RentPeriod, stored.RentPeriod?.ToString());
            Assert.Equal(cases[index].CommissionPercent, stored.CommissionPercent);
            Assert.Equal(cases[index].CommissionBasis, stored.CommissionBasis?.ToString());
            Assert.Equal(cases[index].SettlementPeriod, stored.SettlementPeriod?.ToString());
        }
        var mutations = new Dictionary<string, object>
        {
            [nameof(FinancialTermsVersion.Currency)] = "USD",
            [nameof(FinancialTermsVersion.RentCents)] = 12346L,
            [nameof(FinancialTermsVersion.RentPeriod)] = FinancialPeriod.Monthly,
            [nameof(FinancialTermsVersion.CommissionPercent)] = 12.3455m,
            [nameof(FinancialTermsVersion.CommissionBasis)] = FinancialCommissionBasis.Received,
            [nameof(FinancialTermsVersion.SettlementPeriod)] = FinancialPeriod.Weekly
        };
        foreach (var mutation in mutations)
        {
            await using var db = Fixture.CreateContext();
            var stored = await db.Set<FinancialTermsVersion>().SingleAsync(x => x.Id == ids[0]);
            db.Entry(stored).Property(mutation.Key).CurrentValue = mutation.Value;
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        }
        AssertMonetary((await actors.Professional.GetFromJsonAsync<FinancialTermsDto>(
            $"{actors.Path}/vigente?date={date:yyyy-MM-dd}"))!, cases[0]);
        Assert.Equal((5, 10, 10), await Counts());
        var memberNotices = (await actors.Professional.GetFromJsonAsync<FinancialTermsNoticeDto[]>(
            "/api/v2/financeiro/avisos"))!;
        var ownerNotices = (await actors.Owner.GetFromJsonAsync<FinancialTermsNoticeDto[]>(
            "/api/v2/financeiro/avisos"))!;
        Assert.Equal(5, memberNotices.Length);
        Assert.All(memberNotices, x => Assert.Equal("Proposed", x.Kind));
        Assert.Equal(5, ownerNotices.Length);
        Assert.All(ownerNotices, x => Assert.Equal("Accepted", x.Kind));
    }

    [Fact]
    public async Task InvalidValuesPairsPrecisionAndEnumsAreRejectedAtomicallyByApiAndPostgres()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var actors = await Setup(api);
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        object[] invalid =
        [
            new { rentCents = -1L, rentPeriod = "Monthly", settlementPeriod = "Monthly" },
            new { rentCents = 1000000000000L, rentPeriod = "Monthly", settlementPeriod = "Monthly" },
            new { rentCents = 1.5m, rentPeriod = "Monthly", settlementPeriod = "Monthly" },
            new { rentCents = 1L, settlementPeriod = "Monthly" },
            new { rentPeriod = "Monthly", settlementPeriod = "Monthly" },
            new { commissionPercent = 1m, settlementPeriod = "Monthly" },
            new { commissionBasis = "Concluded", settlementPeriod = "Monthly" },
            new { rentCents = 1L, rentPeriod = "Monthly" },
            new { settlementPeriod = "Monthly" },
            new { commissionPercent = -0.0001m, commissionBasis = "Received", settlementPeriod = "Monthly" },
            new { commissionPercent = 100.0001m, commissionBasis = "Received", settlementPeriod = "Monthly" },
            new { commissionPercent = 12.34567m, commissionBasis = "Received", settlementPeriod = "Monthly" },
            new { rentCents = 1L, rentPeriod = "Yearly", settlementPeriod = "Monthly" },
            new { commissionPercent = 1m, commissionBasis = "Scheduled", settlementPeriod = "Monthly" },
            new { rentCents = 1L, rentPeriod = "Monthly", settlementPeriod = 999 },
            new { rentCents = 1L, rentPeriod = "Monthly", settlementPeriod = "Monthly", currency = "USD" },
            new { }
        ];
        foreach (var monetaryTerms in invalid)
        {
            var response = await actors.Owner.PostAsJsonAsync(actors.Path,
                new { effectiveFrom = date, requiresAbsenceApproval = true, monetaryTerms });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal((0, 0, 0), await Counts());
        }
        Action<FinancialTermsVersion>[] invalidStored =
        [
            x => x.RentCents = -1,
            x => x.RentCents = 1000000000000,
            x => x.RentPeriod = null,
            x => x.CommissionBasis = null,
            x => x.CommissionPercent = -0.0001m,
            x => x.CommissionPercent = 100.0001m,
            x => x.CommissionPercent = 12.34567m,
            x => x.SettlementPeriod = null,
            x => x.RentPeriod = (FinancialPeriod)999,
            x => x.Currency = null
        ];
        foreach (var mutate in invalidStored)
        {
            await using var db = Fixture.CreateContext();
            var version = new FinancialTermsVersion
            {
                MembershipId = actors.MembershipId,
                AgreementInvitationId = actors.AgreementId,
                VersionNumber = 1,
                EffectiveFrom = date,
                RequiresAbsenceApproval = true,
                ProposedById = actors.OwnerId,
                ProposedAtUtc = DateTime.UtcNow,
                Currency = "BRL",
                RentCents = 1,
                RentPeriod = FinancialPeriod.Monthly,
                CommissionPercent = 12.3456m,
                CommissionBasis = FinancialCommissionBasis.Concluded,
                SettlementPeriod = FinancialPeriod.Monthly
            };
            mutate(version);
            db.Set<FinancialTermsVersion>().Add(version);
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Equal(PostgresErrorCodes.CheckViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
            Assert.Equal((0, 0, 0), await Counts());
        }
    }

    [Fact]
    public async Task KnownAgreementBlocksOmittedTermsAndAcceptanceOfLegacyAbsenceOnlyPendingWithoutWrites()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var actors = await Setup(api);
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        var money = new MonetaryCase(12345, "Monthly", 12.3456m, "Concluded", "Monthly");
        var known = await Propose(actors, date, money);
        await Accept(actors, known.Id);
        var baseline = await Counts();
        var omission = await actors.Owner.PostAsJsonAsync(actors.Path,
            new { effectiveFrom = date.AddDays(1), requiresAbsenceApproval = false });
        await AssertRequiredConflict(omission);
        var explicitNull = await actors.Owner.PostAsJsonAsync(actors.Path,
            new { effectiveFrom = date.AddDays(1), requiresAbsenceApproval = false, monetaryTerms = (object?)null });
        await AssertRequiredConflict(explicitNull);
        Assert.Equal(baseline, await Counts());
        Guid legacyId;
        await using (var db = Fixture.CreateContext())
        {
            var legacy = new FinancialTermsVersion
            {
                MembershipId = actors.MembershipId,
                AgreementInvitationId = actors.AgreementId,
                VersionNumber = 2,
                EffectiveFrom = date.AddDays(1),
                RequiresAbsenceApproval = false,
                ProposedById = actors.OwnerId,
                ProposedAtUtc = DateTime.UtcNow
            };
            db.Set<FinancialTermsVersion>().Add(legacy);
            db.Set<FinancialTermsNotice>().Add(new()
            {
                VersionId = legacy.Id,
                Version = legacy,
                RecipientId = actors.ProfessionalId,
                Kind = FinancialTermsNoticeKind.Proposed,
                CreatedAtUtc = legacy.ProposedAtUtc
            });
            await db.SaveChangesAsync();
            legacyId = legacy.Id;
        }
        var beforeAcceptance = await Counts();
        var blocked = await actors.Professional.PostAsync($"{actors.Path}/{legacyId}/aceitar", null);
        await AssertRequiredConflict(blocked);
        Assert.Equal(beforeAcceptance, await Counts());
        await using (var db = Fixture.CreateContext())
        {
            var unchanged = await db.Set<FinancialTermsVersion>().SingleAsync(x => x.Id == legacyId);
            Assert.Equal(FinancialTermsStatus.Pending, unchanged.Status);
            Assert.Null(unchanged.Currency);
            Assert.Null(unchanged.DecidedById);
            Assert.Null(unchanged.DecidedAtUtc);
            Assert.False(await db.Set<FinancialTermsNotice>().AnyAsync(x =>
                x.VersionId == legacyId && x.Kind == FinancialTermsNoticeKind.Accepted));
        }
        var history = (await actors.Professional.GetFromJsonAsync<FinancialTermsDto[]>(actors.Path))!;
        var pending = Assert.Single(history, x => x.Id == legacyId);
        Assert.Equal("Unknown", pending.MonetaryTermsState);
        Assert.Null(pending.MonetaryTerms);
        Assert.False(pending.CanAccept);
        AssertMonetary(Assert.Single(history, x => x.Id == known.Id), money);
        Assert.Equal(HttpStatusCode.OK,
            (await actors.Professional.PostAsync($"{actors.Path}/{legacyId}/recusar", null)).StatusCode);
        var replacement = await Propose(actors, date.AddDays(2), new(1, "Weekly", null, null, "Monthly"), false);
        var accepted = await Accept(actors, replacement.Id);
        AssertMonetary(accepted, new(1, "Weekly", null, null, "Monthly"));
        Assert.False(accepted.RequiresAbsenceApproval);
        Assert.Equal((3, 6, 5), await Counts());
    }

    [Fact]
    public async Task LaterAcceptedUnknownVersionBlocksEarlierMonetaryProposalAndPendingAcceptanceWithoutWrites()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var actors = await Setup(api);
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        var money = new MonetaryCase(12345, "Monthly", 12.3456m, "Concluded", "Monthly");
        var unknown = await Propose(actors, date.AddDays(1), null);
        await Accept(actors, unknown.Id);
        var baseline = await Counts();
        var proposal = await actors.Owner.PostAsJsonAsync(actors.Path,
            new { effectiveFrom = date, requiresAbsenceApproval = false, monetaryTerms = money });
        Assert.Equal(HttpStatusCode.Conflict, proposal.StatusCode);
        Assert.Equal("TERMOS_VIGENCIA_MONETARIA_INCOMPATIVEL",
            (await proposal.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());
        Assert.Equal(baseline, await Counts());
        Guid pendingId;
        await using (var db = Fixture.CreateContext())
        {
            var pending = new FinancialTermsVersion
            {
                MembershipId = actors.MembershipId,
                AgreementInvitationId = actors.AgreementId,
                VersionNumber = 2,
                EffectiveFrom = date,
                RequiresAbsenceApproval = false,
                ProposedById = actors.OwnerId,
                ProposedAtUtc = DateTime.UtcNow,
                Currency = "BRL",
                RentCents = money.RentCents,
                RentPeriod = FinancialPeriod.Monthly,
                CommissionPercent = money.CommissionPercent,
                CommissionBasis = FinancialCommissionBasis.Concluded,
                SettlementPeriod = FinancialPeriod.Monthly
            };
            db.Set<FinancialTermsVersion>().Add(pending);
            db.Set<FinancialTermsNotice>().Add(new()
            {
                VersionId = pending.Id,
                Version = pending,
                RecipientId = actors.ProfessionalId,
                Kind = FinancialTermsNoticeKind.Proposed,
                CreatedAtUtc = pending.ProposedAtUtc
            });
            await db.SaveChangesAsync();
            pendingId = pending.Id;
        }
        var beforeAcceptance = await Counts();
        var acceptance = await actors.Professional.PostAsync($"{actors.Path}/{pendingId}/aceitar", null);
        Assert.Equal(HttpStatusCode.Conflict, acceptance.StatusCode);
        Assert.Equal("TERMOS_VIGENCIA_MONETARIA_INCOMPATIVEL",
            (await acceptance.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());
        Assert.Equal(beforeAcceptance, await Counts());
        await using (var db = Fixture.CreateContext())
        {
            var unchanged = await db.Set<FinancialTermsVersion>().SingleAsync(x => x.Id == pendingId);
            Assert.Equal(FinancialTermsStatus.Pending, unchanged.Status);
            Assert.Null(unchanged.DecidedById);
            Assert.Null(unchanged.DecidedAtUtc);
            Assert.False(await db.Set<FinancialTermsNotice>().AnyAsync(x =>
                x.VersionId == pendingId && x.Kind == FinancialTermsNoticeKind.Accepted));
        }
        var history = (await actors.Professional.GetFromJsonAsync<FinancialTermsDto[]>(actors.Path))!;
        Assert.False(Assert.Single(history, x => x.Id == pendingId).CanAccept);
        var own = Assert.Single((await actors.Professional.GetFromJsonAsync<MyFinancialAgreementDto[]>(
            "/api/v2/financeiro/meus-acordos"))!);
        Assert.False(Assert.Single(own.Versions, x => x.Id == pendingId).CanAccept);
        Assert.Equal(HttpStatusCode.OK,
            (await actors.Professional.PostAsync($"{actors.Path}/{pendingId}/recusar", null)).StatusCode);
        var replacement = await Propose(actors, date.AddDays(2), money);
        AssertMonetary(await Accept(actors, replacement.Id), money);
        var beforeMoney = (await actors.Professional.GetFromJsonAsync<FinancialTermsDto>(
            $"{actors.Path}/vigente?date={date.AddDays(1):yyyy-MM-dd}"))!;
        Assert.Equal(unknown.Id, beforeMoney.Id);
        Assert.Equal("Unknown", beforeMoney.MonetaryTermsState);
        Assert.Null(beforeMoney.MonetaryTerms);
        var afterMoney = (await actors.Professional.GetFromJsonAsync<FinancialTermsDto>(
            $"{actors.Path}/vigente?date={date.AddDays(2):yyyy-MM-dd}"))!;
        Assert.Equal(replacement.Id, afterMoney.Id);
        AssertMonetary(afterMoney, money);
        Assert.Equal((3, 6, 5), await Counts());
    }

    [Fact]
    public async Task ConcurrentMonetaryAcceptanceAndAbsenceOnlyProposalCannotDowngradeKnownAgreement()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var actors = await Setup(api);
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        var money = new MonetaryCase(0, "Monthly", 0m, "Received", "Fortnightly");
        var proposed = await Propose(actors, date, money);
        var responses = await Task.WhenAll(
            actors.Professional.PostAsync($"{actors.Path}/{proposed.Id}/aceitar", null),
            actors.Owner.PostAsJsonAsync(actors.Path,
                new { effectiveFrom = date.AddDays(1), requiresAbsenceApproval = false }));
        Assert.Equal(HttpStatusCode.OK, responses[0].StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, responses[1].StatusCode);
        AssertMonetary((await responses[0].Content.ReadFromJsonAsync<FinancialTermsDto>())!, money);
        Assert.Equal((1, 2, 2), await Counts());
        await using var db = Fixture.CreateContext();
        var stored = Assert.Single(await db.Set<FinancialTermsVersion>().ToListAsync());
        Assert.Equal(FinancialTermsStatus.Accepted, stored.Status);
        Assert.Equal("BRL", stored.Currency);
        Assert.Equal(actors.ProfessionalId, stored.DecidedById);
        var notices = await db.Set<FinancialTermsNotice>().ToListAsync();
        Assert.Single(notices, x => x.Kind == FinancialTermsNoticeKind.Proposed &&
            x.RecipientId == actors.ProfessionalId && x.VersionId == proposed.Id);
        Assert.Single(notices, x => x.Kind == FinancialTermsNoticeKind.Accepted &&
            x.RecipientId == actors.OwnerId && x.VersionId == proposed.Id);
    }

    [Fact]
    public async Task RejoinedRootAllowsUnknownTermsWithoutInheritingMoneyAndPreservesHistoricalDecline()
    {
        await using var api = new TestApi(Fixture.ConnectionString);
        using var actors = await Setup(api);
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        var money = new MonetaryCase(12345, "Monthly", 12.3456m, "Concluded", "Weekly");
        var known = await Propose(actors, date, money);
        await Accept(actors, known.Id);
        var pending = await Propose(actors, date.AddDays(1), new(0, "Weekly", 100m, "Received", "Monthly"));
        await using (var db = Fixture.CreateContext())
        {
            var membership = await db.VinculosEmpresa.SingleAsync(x => x.Id == actors.MembershipId);
            membership.Estado = EstadoVinculo.Encerrado;
            membership.Papel = PapelVinculo.Atendente;
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.NotFound,
            (await actors.Professional.PostAsync($"{actors.Path}/{pending.Id}/aceitar", null)).StatusCode);
        var declineResponse = await actors.Professional.PostAsync($"{actors.Path}/{pending.Id}/recusar", null);
        Assert.Equal(HttpStatusCode.OK, declineResponse.StatusCode);
        var declined = (await declineResponse.Content.ReadFromJsonAsync<FinancialTermsDto>())!;
        Assert.Equal("Declined", declined.Status);
        Assert.False(declined.BelongsToCurrentAgreement);
        AssertMonetary(declined, new(0, "Weekly", 100m, "Received", "Monthly"));
        var former = Assert.Single((await actors.Professional.GetFromJsonAsync<MyFinancialAgreementDto[]>(
            "/api/v2/financeiro/meus-acordos"))!);
        Assert.Equal("Atendente", former.Role);
        Assert.Equal("Encerrado", former.Status);
        Assert.Equal(2, former.Versions.Count);
        var rejoined = await Invite(actors.Owner, actors.Professional, actors.CompanyId,
            actors.Email, actors.SpaceId);
        Assert.NotEqual(actors.AgreementId, rejoined.Id);
        Assert.Equal(HttpStatusCode.NotFound,
            (await actors.Professional.GetAsync($"{actors.Path}/vigente?date={date:yyyy-MM-dd}")).StatusCode);
        var fresh = await Propose(actors, date, null, false);
        Assert.Equal(3, fresh.VersionNumber);
        Assert.Equal(rejoined.Id, fresh.AgreementInvitationId);
        Assert.Equal("Unknown", fresh.MonetaryTermsState);
        Assert.Null(fresh.MonetaryTerms);
        var accepted = await Accept(actors, fresh.Id);
        Assert.Equal("Accepted", accepted.Status);
        Assert.Equal("Unknown", accepted.MonetaryTermsState);
        Assert.Null(accepted.MonetaryTerms);
        var effective = (await actors.Professional.GetFromJsonAsync<FinancialTermsDto>(
            $"{actors.Path}/vigente?date={date:yyyy-MM-dd}"))!;
        Assert.Equal(fresh.Id, effective.Id);
        Assert.Null(effective.MonetaryTerms);
        var history = (await actors.Professional.GetFromJsonAsync<FinancialTermsDto[]>(actors.Path))!;
        Assert.Equal(3, history.Length);
        var historicalKnown = Assert.Single(history, x => x.Id == known.Id);
        Assert.False(historicalKnown.BelongsToCurrentAgreement);
        AssertMonetary(historicalKnown, money);
        var historicalDeclined = Assert.Single(history, x => x.Id == pending.Id);
        Assert.Equal("Declined", historicalDeclined.Status);
        Assert.False(historicalDeclined.BelongsToCurrentAgreement);
        AssertMonetary(historicalDeclined, new(0, "Weekly", 100m, "Received", "Monthly"));
        Assert.Empty((await actors.Owner.GetFromJsonAsync<MyFinancialAgreementDto[]>(
            "/api/v2/financeiro/meus-acordos"))!);
        Assert.Equal((3, 6, 6), await Counts());
        await using var evidence = Fixture.CreateContext();
        var unknown = await evidence.Set<FinancialTermsVersion>().SingleAsync(x => x.Id == fresh.Id);
        Assert.Null(unknown.Currency);
        Assert.Null(unknown.RentCents);
        Assert.Null(unknown.CommissionPercent);
        var refusal = await evidence.Set<FinancialTermsVersion>().SingleAsync(x => x.Id == pending.Id);
        Assert.Equal(FinancialTermsStatus.Declined, refusal.Status);
        Assert.Equal(actors.ProfessionalId, refusal.DecidedById);
        Assert.NotNull(refusal.DecidedAtUtc);
        Assert.Single(await evidence.Set<FinancialTermsNotice>().Where(x => x.VersionId == pending.Id &&
            x.Kind == FinancialTermsNoticeKind.Declined && x.RecipientId == actors.OwnerId).ToListAsync());
    }
}

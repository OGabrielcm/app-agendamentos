using System.Globalization;
using System.Text.Json;
using Agendamentos.Api.Contexts;

namespace Agendamentos.UnitTests;

public sealed class CompanyBookingExceptionDigestTests
{
    private const string CanonicalDigest = "219A94B55A23C74C2E4E66C6DCF0447578224B3618BAB4CB4D5736A55225BD75";

    [Theory]
    [InlineData("pt-BR")]
    [InlineData("en-US")]
    [InlineData("fi-FI")]
    public void ConsentMatchesTheFixedContractVectorRegardlessOfCulture(string culture)
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            Assert.Equal(CanonicalDigest, CompanyBookingExceptionDigests.Facts(Proposal()));
        }
        finally { CultureInfo.CurrentCulture = previous; }
    }

    [Fact]
    public void ConsentUsesTheSpecifiedEncoderWithoutUnicodeNormalization()
    {
        var proposal = Proposal();
        proposal.ServiceName = "Sessão <A>";
        Assert.Equal("F91CD1E6A6D26E7642C2F9AB16A92E46C601FB18A115E353C0D6699E97B7E399",
            CompanyBookingExceptionDigests.Facts(proposal));
        var composed = CompanyBookingExceptionDigests.Facts(proposal);
        proposal.ServiceName = "Sessa\u0303o <A>";
        Assert.NotEqual(composed, CompanyBookingExceptionDigests.Facts(proposal));
    }

    [Theory]
    [InlineData("proposal")]
    [InlineData("company")]
    [InlineData("professional")]
    [InlineData("membership")]
    [InlineData("currentAgreement")]
    [InlineData("rootAgreement")]
    [InlineData("owner")]
    [InlineData("customer")]
    [InlineData("space")]
    [InlineData("service")]
    [InlineData("serviceName")]
    [InlineData("duration")]
    [InlineData("price")]
    [InlineData("date")]
    [InlineData("interval")]
    [InlineData("startTime")]
    [InlineData("endTime")]
    [InlineData("endsAtUtc")]
    [InlineData("zone")]
    [InlineData("financialState")]
    [InlineData("simultaneous")]
    [InlineData("version")]
    public void ChangingAConsentedFactRequiresANewDigest(string fact)
    {
        var proposal = Proposal();
        switch (fact)
        {
            case "proposal": proposal.Id = Guid.NewGuid(); break;
            case "company": proposal.CompanyId = Guid.NewGuid(); break;
            case "professional": proposal.ProfessionalId = Guid.NewGuid(); break;
            case "membership": proposal.MembershipId = Guid.NewGuid(); break;
            case "currentAgreement": proposal.CurrentInvitationId = Guid.NewGuid(); break;
            case "rootAgreement": proposal.RootInvitationId = Guid.NewGuid(); break;
            case "owner": proposal.OwnerIdAtCreation = Guid.NewGuid(); break;
            case "customer": proposal.CustomerId = Guid.NewGuid(); break;
            case "space": proposal.SpaceId = Guid.NewGuid(); break;
            case "service": proposal.ServiceId = Guid.NewGuid(); break;
            case "serviceName": proposal.ServiceName += " updated"; break;
            case "duration": proposal.DurationMinutes++; break;
            case "price": proposal.Price += 0.01m; break;
            case "date": proposal.Date = proposal.Date.AddDays(1); break;
            case "interval": proposal.StartsAtUtc = proposal.StartsAtUtc.AddMinutes(1); break;
            case "startTime": proposal.StartTime = proposal.StartTime.AddMinutes(1); break;
            case "endTime": proposal.EndTime = proposal.EndTime.AddMinutes(1); break;
            case "endsAtUtc": proposal.EndsAtUtc = proposal.EndsAtUtc.AddMinutes(1); break;
            case "zone": proposal.TimeZoneId = "Etc/UTC"; break;
            case "financialState": proposal.FinancialTermsState = "Unknown"; break;
            case "simultaneous": proposal.ConfirmSimultaneous = true; break;
            case "version": proposal.ContractVersion = "m2-write-future"; break;
        }
        Assert.NotEqual(CanonicalDigest, CompanyBookingExceptionDigests.Facts(proposal));
    }

    [Fact]
    public void IdentityProjectionAndTerminalStateDoNotRewriteHistoricalConsent()
    {
        var proposal = Proposal();
        proposal.IdentityCustomerId = Guid.NewGuid();
        proposal.Status = CompanyBookingExceptionStatus.Effective;
        proposal.ProfessionalAcceptedAtUtc = proposal.CreatedAtUtc.AddMinutes(1);
        proposal.OwnerAcceptedAtUtc = proposal.CreatedAtUtc.AddMinutes(2);
        proposal.TerminalAtUtc = proposal.OwnerAcceptedAtUtc;
        proposal.TerminalCausalAtUtc = proposal.OwnerAcceptedAtUtc;
        proposal.BookingId = Guid.NewGuid();
        proposal.FactsDigest = CanonicalDigest;
        Assert.Equal(CanonicalDigest, CompanyBookingExceptionDigests.Facts(proposal));
    }

    [Fact]
    public void PersistedUtcPrecisionMatchesPostgresWithoutRoundingIntoTheNextMicrosecond()
    {
        var proposal = Proposal();
        var persistent = proposal.StartsAtUtc;
        proposal.StartsAtUtc = persistent.AddTicks(9);
        Assert.Equal(persistent, CompanyBookingExceptionDigests.PersistedInstant(proposal.StartsAtUtc));
        Assert.Equal(CanonicalDigest, CompanyBookingExceptionDigests.Facts(proposal));
        proposal.StartsAtUtc = persistent.AddTicks(10);
        Assert.NotEqual(CanonicalDigest, CompanyBookingExceptionDigests.Facts(proposal));
        Assert.Throws<ArgumentException>(() => CompanyBookingExceptionDigests.PersistedInstant(
            DateTime.SpecifyKind(persistent, DateTimeKind.Unspecified)));
    }

    [Theory]
    [InlineData("actorId")]
    [InlineData("ownerId")]
    [InlineData("approvedBy")]
    [InlineData("side")]
    [InlineData("price")]
    [InlineData("durationMinutes")]
    [InlineData("status")]
    [InlineData("bypass")]
    public void WriteInputsRejectAuthorityStateAndMoneyInjectedByTheClient(string property)
    {
        var json = "{\"" + property + "\":true}";
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<CreateCompanyBookingExceptionProposalInput>(json, options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<CompanyBookingExceptionCommandInput>(json, options));
    }

    private static CompanyBookingExceptionProposal Proposal()
    {
        static Guid Id(int number) => Guid.ParseExact(number.ToString("x32", CultureInfo.InvariantCulture), "N");
        var starts = new DateTime(2030, 2, 3, 13, 15, 0, DateTimeKind.Utc).AddTicks(1234560);
        return new()
        {
            Id = Id(1),
            CompanyId = Id(2),
            ProfessionalId = Id(3),
            MembershipId = Id(4),
            CurrentInvitationId = Id(5),
            RootInvitationId = Id(6),
            OwnerIdAtCreation = Id(7),
            CustomerId = Id(8),
            IdentityCustomerId = Id(8),
            SpaceId = Id(9),
            ServiceId = Id(10),
            ServiceName = "Consultation",
            DurationMinutes = 30,
            Price = 70.01m,
            Date = new(2030, 2, 3),
            StartTime = new(10, 15),
            EndTime = new(10, 45),
            TimeZoneId = "America/Fortaleza",
            StartsAtUtc = starts,
            EndsAtUtc = starts.AddMinutes(30),
            FinancialTermsState = "Known",
            PreviewDigest = new('A', 64),
            FactsDigest = string.Empty,
            CreatedById = Id(7),
            CreatedAtUtc = starts.AddDays(-1)
        };
    }
}

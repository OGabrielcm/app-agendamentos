using System.Globalization;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Agendamentos.Api.Contexts;

public static class CompanyBookingExceptionDigests
{
    public const string ContractVersion = "m2-write-v0.4";
    private static readonly JsonWriterOptions WriterOptions = new() { Encoder = JavaScriptEncoder.Default };

    public static string Facts(CompanyBookingExceptionProposal proposal)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
        {
            writer.WriteStartObject();
            writer.WriteString("schema", "m2-facts-v1");
            writer.WriteString("contractVersion", proposal.ContractVersion);
            writer.WriteString("proposalId", proposal.Id.ToString("N"));
            writer.WriteString("companyId", proposal.CompanyId.ToString("N"));
            writer.WriteString("professionalId", proposal.ProfessionalId.ToString("N"));
            writer.WriteString("membershipId", proposal.MembershipId.ToString("N"));
            writer.WriteString("currentInvitationId", proposal.CurrentInvitationId.ToString("N"));
            writer.WriteString("rootInvitationId", proposal.RootInvitationId.ToString("N"));
            writer.WriteString("ownerIdAtCreation", proposal.OwnerIdAtCreation.ToString("N"));
            writer.WriteString("customerId", proposal.CustomerId.ToString("N"));
            writer.WriteString("spaceId", proposal.SpaceId.ToString("N"));
            writer.WriteString("serviceId", proposal.ServiceId.ToString("N"));
            writer.WriteString("serviceName", proposal.ServiceName);
            writer.WriteNumber("durationMinutes", proposal.DurationMinutes);
            writer.WriteString("price", proposal.Price.ToString("F2", CultureInfo.InvariantCulture));
            writer.WriteString("date", proposal.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            writer.WriteString("startTime", proposal.StartTime.ToString("HH:mm", CultureInfo.InvariantCulture));
            writer.WriteString("endTime", proposal.EndTime.ToString("HH:mm", CultureInfo.InvariantCulture));
            writer.WriteString("timeZoneId", proposal.TimeZoneId);
            writer.WriteString("startsAtUtc", Instant(proposal.StartsAtUtc));
            writer.WriteString("endsAtUtc", Instant(proposal.EndsAtUtc));
            writer.WriteString("expiresAtUtc", Instant(proposal.ExpiresAtUtc));
            writer.WriteString("financialTermsState", proposal.FinancialTermsState);
            writer.WriteBoolean("confirmSimultaneous", proposal.ConfirmSimultaneous);
            writer.WriteEndObject();
        }
        return Convert.ToHexString(SHA256.HashData(buffer.ToArray()));
    }

    public static DateTime PersistedInstant(DateTime instant)
    {
        if (instant.Kind != DateTimeKind.Utc) throw new ArgumentException("O instante deve estar em UTC.", nameof(instant));
        return new DateTime(instant.Ticks - instant.Ticks % 10, DateTimeKind.Utc);
    }

    private static string Instant(DateTime instant) => PersistedInstant(instant)
        .ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", CultureInfo.InvariantCulture);
}

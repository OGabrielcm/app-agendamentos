using System.Text.Json.Serialization;
using Agendamentos.Api.Services;

namespace Agendamentos.Api.Finance;

public enum FinancialPeriod { Weekly, Fortnightly, Monthly }
public enum FinancialCommissionBasis { Concluded, Received }

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FinancialMonetaryTermsInput(long? RentCents = null,
    FinancialPeriod? RentPeriod = null, decimal? CommissionPercent = null,
    FinancialCommissionBasis? CommissionBasis = null, FinancialPeriod? SettlementPeriod = null);
public sealed record FinancialMonetaryTermsDto(string Currency, long? RentCents, string? RentPeriod,
    decimal? CommissionPercent, string? CommissionBasis, string SettlementPeriod);

public static class FinancialMonetaryTerms
{
    public const long MaximumCents = 999999999999;
    public const string CheckSql =
        "(\"Currency\" IS NULL AND \"RentCents\" IS NULL AND \"RentPeriod\" IS NULL AND " +
        "\"CommissionPercent\" IS NULL AND \"CommissionBasis\" IS NULL AND \"SettlementPeriod\" IS NULL) OR " +
        "(\"Currency\" IS NOT NULL AND \"Currency\" = 'BRL' AND \"SettlementPeriod\" IS NOT NULL AND " +
        "\"SettlementPeriod\" IN ('Weekly', 'Fortnightly', 'Monthly') AND " +
        "(\"RentCents\" IS NOT NULL OR \"CommissionPercent\" IS NOT NULL) AND " +
        "((\"RentCents\" IS NULL AND \"RentPeriod\" IS NULL) OR " +
        "(\"RentCents\" IS NOT NULL AND \"RentPeriod\" IS NOT NULL AND " +
        "\"RentCents\" BETWEEN 0 AND 999999999999 AND \"RentPeriod\" IN ('Weekly', 'Fortnightly', 'Monthly'))) AND " +
        "((\"CommissionPercent\" IS NULL AND \"CommissionBasis\" IS NULL) OR " +
        "(\"CommissionPercent\" IS NOT NULL AND \"CommissionBasis\" IS NOT NULL AND " +
        "\"CommissionPercent\" BETWEEN 0 AND 100 AND \"CommissionPercent\" = round(\"CommissionPercent\", 4) AND " +
        "\"CommissionBasis\" IN ('Concluded', 'Received'))))";

    public static void Validate(FinancialMonetaryTermsInput? terms)
    {
        if (terms is null) return;
        if (terms.SettlementPeriod is not FinancialPeriod settlement || !Enum.IsDefined(settlement) ||
            terms.RentCents.HasValue != terms.RentPeriod.HasValue ||
            terms.CommissionPercent.HasValue != terms.CommissionBasis.HasValue ||
            terms.RentCents is null && terms.CommissionPercent is null ||
            terms.RentCents is < 0 or > MaximumCents ||
            terms.RentPeriod is FinancialPeriod rent && !Enum.IsDefined(rent) ||
            terms.CommissionPercent is decimal percent &&
                (percent is < 0 or > 100 || decimal.Round(percent, 4) != percent) ||
            terms.CommissionBasis is FinancialCommissionBasis basis && !Enum.IsDefined(basis))
            throw BusinessException.Invalid();
    }

    public static void Apply(FinancialTermsVersion version, FinancialMonetaryTermsInput? terms)
    {
        Validate(terms);
        version.Currency = terms is null ? null : "BRL";
        version.RentCents = terms?.RentCents;
        version.RentPeriod = terms?.RentPeriod;
        version.CommissionPercent = terms?.CommissionPercent;
        version.CommissionBasis = terms?.CommissionBasis;
        version.SettlementPeriod = terms?.SettlementPeriod;
    }

    public static FinancialMonetaryTermsDto? Map(FinancialTermsVersion version) =>
        Map(version.Currency, version.RentCents, version.RentPeriod, version.CommissionPercent,
            version.CommissionBasis, version.SettlementPeriod);

    public static FinancialMonetaryTermsDto? Map(string? currency, long? rentCents,
        FinancialPeriod? rentPeriod, decimal? commissionPercent,
        FinancialCommissionBasis? commissionBasis, FinancialPeriod? settlementPeriod)
    {
        if (currency is null) return null;
        if (currency != "BRL" || settlementPeriod is null)
            throw new BusinessException(409, "TERMOS_MONETARIOS_INCONSISTENTES",
                "As condições monetárias não puderam ser verificadas.");
        Validate(new(rentCents, rentPeriod, commissionPercent, commissionBasis, settlementPeriod));
        return new(currency, rentCents, rentPeriod?.ToString(), commissionPercent,
            commissionBasis?.ToString(), settlementPeriod.Value.ToString());
    }
}

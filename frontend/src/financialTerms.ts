export type FinancialPeriod = "Weekly" | "Fortnightly" | "Monthly";
export type CommissionBasis = "Concluded" | "Received";
export type MonetaryTerms = {
  currency: "BRL";
  rentCents: number | null;
  rentPeriod: FinancialPeriod | null;
  commissionPercent: number | null;
  commissionBasis: CommissionBasis | null;
  settlementPeriod: FinancialPeriod;
};
export const financialPeriodLabels: Record<FinancialPeriod, string> = {
  Weekly: "semanal",
  Fortnightly: "quinzenal",
  Monthly: "mensal",
};
export const maxRentCents = 999_999_999_999;

function decimalUnits(value: string, scale: number, maximum: bigint) {
  const match = new RegExp(`^(\\d+)(?:[.,](\\d{1,${scale}}))?$`).exec(
    value.trim(),
  );
  if (!match || match[1].length > 14) return null;
  const units =
    BigInt(match[1]) * 10n ** BigInt(scale) +
    BigInt((match[2] || "").padEnd(scale, "0"));
  return units <= maximum ? units : null;
}

export function parseBrlCents(value: string): number | null {
  const units = decimalUnits(value, 2, BigInt(maxRentCents));
  return units === null ? null : Number(units);
}

export function parseCommissionPercent(value: string): number | null {
  const units = decimalUnits(value, 4, 1_000_000n);
  if (units === null) return null;
  const whole = units / 10_000n;
  const fraction = String(units % 10_000n).padStart(4, "0");
  return Number(`${whole}.${fraction}`);
}

export function centsInput(cents: number) {
  const units = BigInt(cents);
  return `${units / 100n},${String(units % 100n).padStart(2, "0")}`;
}

export function formatBrlCents(cents: number) {
  const [whole, fraction] = centsInput(cents).split(",");
  return `R$ ${whole.replace(/\B(?=(\d{3})+(?!\d))/g, ".")},${fraction}`;
}

export function formatCommissionPercent(percent: number) {
  return String(percent).replace(".", ",") + "%";
}

export type MonetaryTermsForm = {
  included: boolean;
  rentIncluded: boolean;
  rentAmount: string;
  rentPeriod: FinancialPeriod | "";
  commissionIncluded: boolean;
  commissionPercent: string;
  commissionBasis: CommissionBasis | "";
  settlementPeriod: FinancialPeriod | "";
};
export const emptyMonetaryTermsForm = (): MonetaryTermsForm => ({
  included: false,
  rentIncluded: false,
  rentAmount: "",
  rentPeriod: "",
  commissionIncluded: false,
  commissionPercent: "",
  commissionBasis: "",
  settlementPeriod: "",
});

export function readMonetaryTermsForm(
  form: MonetaryTermsForm,
): Omit<MonetaryTerms, "currency"> | null {
  const rentCents = form.rentIncluded ? parseBrlCents(form.rentAmount) : null;
  const commissionPercent = form.commissionIncluded
    ? parseCommissionPercent(form.commissionPercent)
    : null;
  if (
    (!form.rentIncluded && !form.commissionIncluded) ||
    !form.settlementPeriod ||
    (form.rentIncluded && (rentCents === null || !form.rentPeriod)) ||
    (form.commissionIncluded &&
      (commissionPercent === null || !form.commissionBasis))
  )
    return null;
  return {
    rentCents,
    rentPeriod: form.rentIncluded ? (form.rentPeriod as FinancialPeriod) : null,
    commissionPercent,
    commissionBasis: form.commissionIncluded
      ? (form.commissionBasis as CommissionBasis)
      : null,
    settlementPeriod: form.settlementPeriod,
  };
}

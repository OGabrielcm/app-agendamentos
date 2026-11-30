import { centsLabel } from "../../shared/format";
import { dateLabel } from "../../shared/time";

export type Amount = { cents: number; count: number };
export type Item = {
  bookingId: string;
  date: string;
  startTime: string;
  customerId: string;
  customerName: string;
  customerMobile: string;
  serviceName: string;
  status: "Pago" | "AReceber" | "Agendado" | "Faltou";
  priceCents: number | null;
  paymentMethod: string | null;
  discountCents: number;
  amountCents: number | null;
  paidAtUtc: string | null;
};
export type Summary = {
  from: string;
  to: string;
  received: Amount;
  receivable: Amount;
  scheduled: Amount;
  missed: Amount;
  byMethod: { method: string; cents: number; count: number }[];
  byDay: { date: string; cents: number }[];
  receivables: Item[];
  movements: Item[];
};
export type Receiver = {
  receiverKind: string;
  canConfirm: boolean;
  blockingReasons: string[];
};
export type Preview = {
  customerId: string;
  customerName: string;
  serviceId: string;
  serviceName: string;
  priceCents: number | null;
  receivers: Receiver[];
  blockingReasons: string[];
};

export const methods = [
  { key: "Pix", label: "Pix", color: "#0e8a5f" },
  { key: "Credito", label: "Crédito", color: "#c77a1e" },
  { key: "Debito", label: "Débito", color: "#3d6fcf" },
  { key: "Dinheiro", label: "Dinheiro", color: "#b8487a" },
  { key: "NaoInformado", label: "Não informado", color: "#9aa39d" },
];
export const methodLabel = (key: string | null) =>
  methods.find((item) => item.key === key)?.label ?? "—";
export const statusLabel: Record<Item["status"], string> = {
  Pago: "Pago",
  AReceber: "A receber",
  Agendado: "Agendado",
  Faltou: "Faltou",
};
export const reasonText: Record<string, string> = {
  FINANCEIRO_BLOQUEADO:
    "O Financeiro está bloqueado sem plano pago ou teste vigente.",
  PERSONAL_FINANCIAL_RIGHT_REQUIRED:
    "Registrar pagamento faz parte do plano pago.",
  FINANCIAL_SNAPSHOT_REQUIRED: "Este atendimento não tem preço registrado.",
  ZERO_PRICE_DECISION_PENDING:
    "Atendimento com preço zero não pode ser registrado.",
  BOOKING_NOT_CONCLUDED: "O atendimento ainda não foi concluído.",
};
export const financeShortDay = (date: string) =>
  dateLabel(date, { weekday: "short", day: "numeric", month: "short" });

export function chargeMessage(item: Item, pixKey: string | null) {
  const first = item.customerName.trim().split(/\s+/)[0];
  const amount = centsLabel(item.amountCents ?? 0);
  return pixKey
    ? `Olá, ${first}! Segue a chave Pix para o pagamento de ${item.serviceName} (${financeShortDay(item.date)}): ${pixKey}. Valor: ${amount}. Obrigado!`
    : `Olá, ${first}! Passando para lembrar do pagamento de ${item.serviceName} (${financeShortDay(item.date)}). Valor: ${amount}. Obrigado!`;
}

export async function copyText(text: string) {
  try {
    await navigator.clipboard.writeText(text);
    return true;
  } catch {
    return false;
  }
}

export type ReceiptReceiverKind =
  | "Personal"
  | "ProfessionalDirect"
  | "CompanyCash";

export type ReceiptReceiver = {
  receiverKind: ReceiptReceiverKind;
  receiverUserId: string;
  receiverName: string;
  canConfirm: boolean;
  blockingReasons: string[];
};

export type ManualReceipt = {
  id: string;
  bookingId: string;
  receiverKind: ReceiptReceiverKind;
  receiverUserId: string;
  receiverName: string;
  priceCents: number;
  currency: "BRL";
  confirmedAtUtc: string;
};

export function validManualReceipt(
  value: unknown,
  bookingId: string,
): value is ManualReceipt {
  if (!value || typeof value !== "object") return false;
  const receipt = value as ManualReceipt;
  const uuid =
    /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
  return (
    uuid.test(receipt.id) &&
    receipt.bookingId === bookingId &&
    Object.hasOwn(receiptReceiverLabels, receipt.receiverKind) &&
    uuid.test(receipt.receiverUserId) &&
    typeof receipt.receiverName === "string" &&
    receipt.receiverName.trim().length > 0 &&
    Number.isSafeInteger(receipt.priceCents) &&
    receipt.priceCents > 0 &&
    receipt.priceCents <= 999_999_999_999 &&
    receipt.currency === "BRL" &&
    typeof receipt.confirmedAtUtc === "string" &&
    Number.isFinite(Date.parse(receipt.confirmedAtUtc))
  );
}

export type ReceiptPreview = {
  bookingId: string;
  companyId: string | null;
  personalOwnerId: string | null;
  status: "Pending" | "Confirmed";
  customerId: string;
  customerName: string;
  serviceId: string;
  serviceName: string;
  professionalId: string;
  professionalName: string;
  priceCents: number | null;
  currency: "BRL";
  snapshotState: "Known" | "Unknown" | "Personal" | "LegacyUnknown";
  attributionNeedsReview: boolean;
  receivers: ReceiptReceiver[];
  receipt: ManualReceipt | null;
  blockingReasons: string[];
};

export type ReceiptPage = {
  context: "Personal" | "Company";
  companyId: string | null;
  items: ReceiptPreview[];
  nextCursor: string | null;
};

export type ConfirmReceiptPayload = {
  commandId: string;
  receiverKind: ReceiptReceiverKind;
  receiverUserId: string;
  expectedPriceCents: number;
  expectedCustomerId: string;
  expectedCustomerName: string;
  expectedServiceId: string;
  expectedServiceName: string;
};

export type ReceiptCommand = {
  commandId: string;
  state: "Confirmed" | "NotFound";
  receipt: ManualReceipt | null;
};

export type PendingReceiptCommand = {
  commandId: string;
  bookingId: string;
  contextCompanyId: string | null;
  receiverKind: ReceiptReceiverKind;
  payloadHash: string;
};

export const receiptReceiverLabels: Record<ReceiptReceiverKind, string> = {
  Personal: "Recebimento particular",
  ProfessionalDirect: "Recebimento direto do profissional",
  CompanyCash: "Recebimento no caixa da empresa",
};

const blockingLabels: Record<string, string> = {
  BOOKING_NOT_CONCLUDED: "O atendimento precisa estar concluído.",
  RECEIPT_ALREADY_CONFIRMED: "O recebimento já foi declarado.",
  FINANCIAL_SNAPSHOT_REQUIRED:
    "O preço original não possui uma captura financeira comprovada.",
  FINANCIAL_ATTRIBUTION_REVIEW_REQUIRED:
    "A atribuição financeira após transferência precisa de revisão.",
  ZERO_PRICE_DECISION_PENDING:
    "O tratamento de preço zero aguarda definição; a confirmação está bloqueada.",
  FINANCEIRO_BLOQUEADO:
    "O Financeiro está bloqueado sem plano pago ou teste vigente.",
  PERSONAL_FINANCIAL_RIGHT_REQUIRED:
    "Esta modalidade exige direito vigente ao financeiro particular pago.",
  COMPANY_PAID_CYCLE_REQUIRED:
    "O caixa da empresa exige um ciclo empresarial pago vigente.",
};

export function receiptBlockingLabel(reason: string) {
  return (
    blockingLabels[reason] ||
    "A confirmação está indisponível neste atendimento."
  );
}

export function receiptCommandStorageKey(actorId: string) {
  return `manual-receipt-command:${actorId}`;
}

export function readPendingReceiptCommand(
  key: string,
): PendingReceiptCommand | null {
  const saved = sessionStorage.getItem(key);
  if (!saved) return null;
  const command = JSON.parse(saved) as PendingReceiptCommand;
  const uuid =
    /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
  if (
    !uuid.test(command.commandId) ||
    !uuid.test(command.bookingId) ||
    (command.contextCompanyId !== null &&
      !uuid.test(command.contextCompanyId)) ||
    !Object.hasOwn(receiptReceiverLabels, command.receiverKind) ||
    !/^[0-9a-f]{64}$/.test(command.payloadHash)
  )
    throw new Error("Uma confirmação pendente não pôde ser conferida.");
  return command;
}

export async function receiptPayloadHash(
  bookingId: string,
  payload: ConfirmReceiptPayload,
) {
  const canonical = JSON.stringify([
    bookingId,
    payload.commandId,
    payload.receiverKind,
    payload.receiverUserId,
    payload.expectedPriceCents,
    payload.expectedCustomerId,
    payload.expectedCustomerName,
    payload.expectedServiceId,
    payload.expectedServiceName,
  ]);
  const digest = await crypto.subtle.digest(
    "SHA-256",
    new TextEncoder().encode(canonical),
  );
  return Array.from(new Uint8Array(digest), (byte) =>
    byte.toString(16).padStart(2, "0"),
  ).join("");
}

export function receiptPayload(
  preview: ReceiptPreview,
  receiver: ReceiptReceiver,
  commandId: string,
): ConfirmReceiptPayload | null {
  if (
    preview.priceCents === null ||
    !Number.isSafeInteger(preview.priceCents) ||
    preview.priceCents <= 0 ||
    preview.priceCents > 999_999_999_999
  )
    return null;
  return {
    commandId,
    receiverKind: receiver.receiverKind,
    receiverUserId: receiver.receiverUserId,
    expectedPriceCents: preview.priceCents,
    expectedCustomerId: preview.customerId,
    expectedCustomerName: preview.customerName,
    expectedServiceId: preview.serviceId,
    expectedServiceName: preview.serviceName,
  };
}

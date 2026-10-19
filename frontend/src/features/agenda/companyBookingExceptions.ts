import type { Api } from "../../shared/api";

export type ExceptionProposalStatus =
  | "AwaitingBoth"
  | "AwaitingProfessional"
  | "AwaitingOwner"
  | "Effective"
  | "Declined"
  | "Withdrawn"
  | "Expired"
  | "Invalidated";

export type ExceptionAction =
  | "AcceptProfessional"
  | "AcceptCompany"
  | "Decline"
  | "Withdraw";

export type ExceptionProposal = {
  contractVersion: "m2-write-v0.4";
  id: string;
  companyId: string;
  status: ExceptionProposalStatus;
  effectiveStatus: ExceptionProposalStatus;
  effectiveReason: string | null;
  professionalId: string;
  professionalName: string;
  membershipId: string;
  currentInvitationId: string;
  rootInvitationId: string;
  spaceId: string;
  spaceName: string;
  serviceId: string;
  serviceName: string;
  durationMinutes: number;
  price: number;
  confirmSimultaneous: boolean;
  customerId: string;
  identityCustomerId: string;
  customerName: string;
  date: string;
  startTime: string;
  endTime: string;
  timeZoneId: string;
  startsAtUtc: string;
  endsAtUtc: string;
  expiresAtUtc: string;
  financialTermsState: "Known" | "Unknown";
  factsDigest: string;
  professional: { accepted: boolean; acceptedAtUtc: string | null };
  company: { accepted: boolean; acceptedAtUtc: string | null };
  createdByViewer: boolean;
  createdAtUtc: string;
  terminalAtUtc: string | null;
  bookingId: string | null;
  allowedActions: ExceptionAction[];
  reservationHeld: false;
};

export type ExceptionProposalPage = {
  companyId: string;
  items: ExceptionProposal[];
  nextCursor: string | null;
};

export type ExceptionCommand = {
  commandId: string;
  state: "Applied" | "NotFound";
  kind:
    | "Create"
    | "AcceptProfessional"
    | "AcceptCompany"
    | "Decline"
    | "Withdraw"
    | null;
  proposalId: string | null;
};

export type ExceptionProposalStatusFilter = "pending" | "closed" | null;
export type ExceptionCommandKind = "Create" | ExceptionAction;

export type PendingExceptionCommand = {
  commandId: string;
  companyId: string;
  kind: ExceptionCommandKind;
  proposalId: string | null;
  factsDigest: string | null;
};

const basePath = (companyId: string) =>
  `/api/v2/empresas/${companyId}/agendamentos/excecoes`;
const uuid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const digest = /^[0-9A-F]{64}$/;
const statuses = new Set<ExceptionProposalStatus>([
  "AwaitingBoth",
  "AwaitingProfessional",
  "AwaitingOwner",
  "Effective",
  "Declined",
  "Withdrawn",
  "Expired",
  "Invalidated",
]);
const actions = new Set<ExceptionAction>([
  "AcceptProfessional",
  "AcceptCompany",
  "Decline",
  "Withdraw",
]);
const commandKinds = new Set<ExceptionCommandKind>([
  "Create",
  "AcceptProfessional",
  "AcceptCompany",
  "Decline",
  "Withdraw",
]);
const postJson = (body: unknown): RequestInit => ({
  method: "POST",
  headers: { "Content-Type": "application/json" },
  body: JSON.stringify(body),
});

function record(value: unknown): value is Record<string, unknown> {
  return !!value && typeof value === "object" && !Array.isArray(value);
}

function instant(value: unknown): value is string {
  return typeof value === "string" && Number.isFinite(Date.parse(value));
}

function party(value: unknown): value is ExceptionProposal["professional"] {
  return (
    record(value) &&
    typeof value.accepted === "boolean" &&
    (value.acceptedAtUtc === null || instant(value.acceptedAtUtc))
  );
}

export function isExceptionProposal(
  value: unknown,
  companyId: string,
): value is ExceptionProposal {
  return (
    record(value) &&
    value.contractVersion === "m2-write-v0.4" &&
    value.companyId === companyId &&
    typeof value.id === "string" &&
    uuid.test(value.id) &&
    typeof value.status === "string" &&
    statuses.has(value.status as ExceptionProposalStatus) &&
    typeof value.effectiveStatus === "string" &&
    statuses.has(value.effectiveStatus as ExceptionProposalStatus) &&
    (value.effectiveReason === null ||
      typeof value.effectiveReason === "string") &&
    [
      value.professionalId,
      value.professionalName,
      value.membershipId,
      value.currentInvitationId,
      value.rootInvitationId,
      value.spaceId,
      value.spaceName,
      value.serviceId,
      value.serviceName,
      value.customerId,
      value.identityCustomerId,
      value.customerName,
      value.timeZoneId,
    ].every((field) => typeof field === "string") &&
    Number.isFinite(value.durationMinutes) &&
    Number.isFinite(value.price) &&
    typeof value.confirmSimultaneous === "boolean" &&
    typeof value.date === "string" &&
    /^\d{4}-\d{2}-\d{2}$/.test(value.date) &&
    typeof value.startTime === "string" &&
    typeof value.endTime === "string" &&
    instant(value.startsAtUtc) &&
    instant(value.endsAtUtc) &&
    instant(value.expiresAtUtc) &&
    (value.financialTermsState === "Known" ||
      value.financialTermsState === "Unknown") &&
    typeof value.factsDigest === "string" &&
    digest.test(value.factsDigest) &&
    party(value.professional) &&
    party(value.company) &&
    typeof value.createdByViewer === "boolean" &&
    instant(value.createdAtUtc) &&
    (value.terminalAtUtc === null || instant(value.terminalAtUtc)) &&
    (value.bookingId === null ||
      (typeof value.bookingId === "string" && uuid.test(value.bookingId))) &&
    Array.isArray(value.allowedActions) &&
    value.allowedActions.every(
      (action) =>
        typeof action === "string" && actions.has(action as ExceptionAction),
    ) &&
    new Set(value.allowedActions).size === value.allowedActions.length &&
    value.reservationHeld === false
  );
}

export function parseExceptionProposal(
  value: unknown,
  companyId: string,
): ExceptionProposal {
  if (!isExceptionProposal(value, companyId))
    throw new Error("A proposta recebida não corresponde ao contrato M2.");
  return value;
}

export function parseExceptionProposalPage(
  value: unknown,
  companyId: string,
): ExceptionProposalPage {
  if (
    !record(value) ||
    value.companyId !== companyId ||
    !Array.isArray(value.items) ||
    !(value.nextCursor === null || typeof value.nextCursor === "string") ||
    !value.items.every((item) => isExceptionProposal(item, companyId))
  )
    throw new Error("A lista de propostas não corresponde ao contrato M2.");
  return value as ExceptionProposalPage;
}

export function parseExceptionCommand(
  value: unknown,
  commandId: string,
): ExceptionCommand {
  if (
    !record(value) ||
    value.commandId !== commandId ||
    !(value.state === "Applied" || value.state === "NotFound") ||
    !(
      value.kind === null ||
      commandKinds.has(value.kind as ExceptionCommandKind)
    ) ||
    !(
      value.proposalId === null ||
      (typeof value.proposalId === "string" && uuid.test(value.proposalId))
    ) ||
    (value.state === "Applied" &&
      (value.kind === null || value.proposalId === null)) ||
    (value.state === "NotFound" &&
      (value.kind !== null || value.proposalId !== null))
  )
    throw new Error("O resultado consultado não corresponde ao comando M2.");
  return value as ExceptionCommand;
}

export function exceptionCommandStorageKey(actorId: string, companyId: string) {
  return `m2-exception-command:${actorId}:${companyId}`;
}

export function readPendingExceptionCommand(
  storage: Pick<Storage, "getItem">,
  key: string,
  companyId: string,
): PendingExceptionCommand | null {
  const value = storage.getItem(key);
  if (value === null) return null;
  let parsed: unknown;
  try {
    parsed = JSON.parse(value);
  } catch {
    throw new Error("Um comando M2 pendente não pôde ser conferido.");
  }
  if (
    !record(parsed) ||
    Object.keys(parsed).sort().join(",") !==
      "commandId,companyId,factsDigest,kind,proposalId" ||
    !uuid.test(String(parsed.commandId)) ||
    parsed.companyId !== companyId ||
    !commandKinds.has(parsed.kind as ExceptionCommandKind) ||
    !(
      parsed.proposalId === null ||
      (typeof parsed.proposalId === "string" && uuid.test(parsed.proposalId))
    ) ||
    !(
      parsed.factsDigest === null ||
      (typeof parsed.factsDigest === "string" &&
        digest.test(parsed.factsDigest))
    )
  )
    throw new Error("Um comando M2 pendente não pôde ser conferido.");
  return {
    commandId: parsed.commandId as string,
    companyId: parsed.companyId,
    kind: parsed.kind as ExceptionCommandKind,
    proposalId: parsed.proposalId as string | null,
    factsDigest: parsed.factsDigest as string | null,
  };
}

export function writePendingExceptionCommand(
  storage: Pick<Storage, "setItem">,
  key: string,
  command: PendingExceptionCommand,
) {
  storage.setItem(
    key,
    JSON.stringify({
      commandId: command.commandId,
      companyId: command.companyId,
      kind: command.kind,
      proposalId: command.proposalId,
      factsDigest: command.factsDigest,
    }),
  );
}

export function clearPendingExceptionCommand(
  storage: Pick<Storage, "removeItem">,
  key: string,
) {
  storage.removeItem(key);
}

export function exceptionStatusLabel(status: ExceptionProposalStatus) {
  return {
    AwaitingBoth: "Aguardando os dois aceites",
    AwaitingProfessional: "Aguardando o aceite do profissional",
    AwaitingOwner: "Aguardando o aceite do proprietário da empresa",
    Effective: "Atendimento efetivado",
    Declined: "Recusada",
    Withdrawn: "Desistida",
    Expired: "Expirada",
    Invalidated: "Invalidada",
  }[status];
}

export function exceptionReasonLabel(reason: string | null) {
  return (
    {
      EXPIRADA: "O prazo terminou no início do atendimento.",
      PROPRIETARIO_ALTERADO: "O proprietário atual da empresa mudou.",
      IDENTIDADE_CLIENTE_ALTERADA: "A identidade do cadastro do cliente mudou.",
      ACORDO_ALTERADO: "O acordo de horários foi atualizado.",
      PROFISSIONAL_INDISPONIVEL: "O vínculo profissional não está mais ativo.",
      SAIDA_APROVADA: "A saída do vínculo foi aprovada para esta data.",
    }[reason ?? ""] ?? null
  );
}

export function exceptionActionLabel(action: ExceptionAction) {
  return {
    AcceptProfessional: "Aceitar como profissional",
    AcceptCompany: "Aceitar pela empresa",
    Decline: "Recusar proposta",
    Withdraw: "Desistir da proposta",
  }[action];
}

export async function listExceptionProposals(
  api: Api,
  companyId: string,
  status: ExceptionProposalStatusFilter,
  cursor: string | null,
  signal?: AbortSignal,
) {
  const query = new URLSearchParams({ limit: "50" });
  if (status) query.set("status", status);
  if (cursor) query.set("cursor", cursor);
  const result = await api<unknown>(
    `${basePath(companyId)}/propostas?${query.toString()}`,
    { signal, cache: "no-store" },
  );
  return parseExceptionProposalPage(result, companyId);
}

export async function getExceptionProposal(
  api: Api,
  companyId: string,
  proposalId: string,
  signal?: AbortSignal,
) {
  const result = await api<unknown>(
    `${basePath(companyId)}/propostas/${proposalId}`,
    { signal, cache: "no-store" },
  );
  return parseExceptionProposal(result, companyId);
}

export async function createExceptionProposal(
  api: Api,
  companyId: string,
  payload: {
    commandId: string;
    customerId: string;
    professionalId: string;
    spaceId: string;
    serviceId: string;
    date: string;
    startTime: string;
    previewDigest: string;
    confirmSimultaneous: boolean;
  },
  signal?: AbortSignal,
) {
  const result = await api<unknown>(`${basePath(companyId)}/propostas`, {
    ...postJson(payload),
    signal,
    cache: "no-store",
  });
  return parseExceptionProposal(result, companyId);
}

export async function decideExceptionProposal(
  api: Api,
  companyId: string,
  proposalId: string,
  action: ExceptionAction,
  payload: { commandId: string; factsDigest: string },
  signal?: AbortSignal,
) {
  const route = {
    AcceptProfessional: "aceitar-profissional",
    AcceptCompany: "aceitar-empresa",
    Decline: "recusar",
    Withdraw: "desistir",
  }[action];
  const result = await api<unknown>(
    `${basePath(companyId)}/propostas/${proposalId}/${route}`,
    { ...postJson(payload), signal, cache: "no-store" },
  );
  return parseExceptionProposal(result, companyId);
}

export async function getExceptionCommand(
  api: Api,
  companyId: string,
  commandId: string,
  signal?: AbortSignal,
) {
  const result = await api<unknown>(
    `${basePath(companyId)}/comandos/${commandId}`,
    { signal, cache: "no-store" },
  );
  return parseExceptionCommand(result, commandId);
}

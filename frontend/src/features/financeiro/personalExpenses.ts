import { maxRentCents, parseBrlCents } from "./financialTerms.ts";

export type PersonalExpenseStatus = "Planned" | "Paid";

export type PersonalExpense = {
  id: string;
  amountCents: number;
  currency: "BRL";
  occurrenceDate: string;
  category: string;
  description: string;
  status: PersonalExpenseStatus;
  createdAtUtc: string;
  paidAtUtc: string | null;
  paidOn?: string | null;
};

export type PersonalExpensePage = {
  items: PersonalExpense[];
  nextCursor: string | null;
};

export type PersonalExpenseCommand = {
  commandId: string;
  state: "NotFound" | "Created" | "MarkedPaid";
  expense: PersonalExpense | null;
};

export type CreatePersonalExpensePayload = {
  commandId: string;
  amountCents: number;
  occurrenceDate: string;
  category: string;
  description: string;
  paidOn?: string;
};

export type PendingExpenseCommand = {
  commandId: string;
  kind: "Create" | "MarkPaid";
  expenseId: string | null;
  payloadHash: string;
};

export type ExpenseForm = {
  amount: string;
  occurrenceDate: string;
  category: string;
  description: string;
  paid?: boolean;
  paidOn?: string;
};

const uuid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const control = /\p{Cc}/u;

export const expenseStatusLabels: Record<PersonalExpenseStatus, string> = {
  Planned: "Prevista, ainda não paga",
  Paid: "Paga",
};

function validDate(value: string) {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(value)) return false;
  const parsed = new Date(value + "T00:00:00Z");
  return (
    Number.isFinite(parsed.getTime()) &&
    parsed.toISOString().slice(0, 10) === value &&
    value >= "2000-01-01" &&
    value <= "2099-12-31"
  );
}

function text(value: string, max: number) {
  if (control.test(value)) return null;
  const trimmed = value.trim();
  return trimmed.length > 0 && trimmed.length <= max ? trimmed : null;
}

export function expensePayload(
  form: ExpenseForm,
  commandId: string,
): CreatePersonalExpensePayload | null {
  const amountCents = parseBrlCents(form.amount);
  const category = text(form.category, 60);
  const description = text(form.description, 500);
  if (
    amountCents === null ||
    amountCents < 1 ||
    !validDate(form.occurrenceDate) ||
    category === null ||
    description === null
  )
    return null;
  const paidOn = form.paidOn || form.occurrenceDate;
  if (form.paid && !validDate(paidOn)) return null;
  return {
    commandId,
    amountCents,
    occurrenceDate: form.occurrenceDate,
    category,
    description,
    ...(form.paid ? { paidOn } : {}),
  };
}

export function validPersonalExpense(value: unknown): value is PersonalExpense {
  if (!value || typeof value !== "object") return false;
  const expense = value as PersonalExpense;
  return (
    uuid.test(expense.id) &&
    Number.isSafeInteger(expense.amountCents) &&
    expense.amountCents > 0 &&
    expense.amountCents <= maxRentCents &&
    expense.currency === "BRL" &&
    validDate(expense.occurrenceDate) &&
    typeof expense.category === "string" &&
    expense.category.trim().length > 0 &&
    typeof expense.description === "string" &&
    expense.description.trim().length > 0 &&
    Number.isFinite(Date.parse(expense.createdAtUtc)) &&
    ((expense.status === "Planned" && expense.paidAtUtc === null) ||
      (expense.status === "Paid" &&
        typeof expense.paidAtUtc === "string" &&
        Number.isFinite(Date.parse(expense.paidAtUtc)))) &&
    (expense.paidOn === undefined ||
      (expense.status === "Planned"
        ? expense.paidOn === null
        : typeof expense.paidOn === "string" && validDate(expense.paidOn)))
  );
}

export function sameCreatedExpense(
  expense: PersonalExpense,
  payload: CreatePersonalExpensePayload,
) {
  return (
    expense.amountCents === payload.amountCents &&
    expense.occurrenceDate === payload.occurrenceDate &&
    expense.category === payload.category &&
    expense.description === payload.description &&
    (payload.paidOn === undefined ||
      (expense.status === "Paid" && expense.paidOn === payload.paidOn))
  );
}

export async function expenseCommandHash(
  kind: PendingExpenseCommand["kind"],
  expenseId: string | null,
  payload:
    | CreatePersonalExpensePayload
    | { commandId: string; paidOn?: string },
) {
  const canonical = JSON.stringify([
    ...("amountCents" in payload
      ? [
          kind,
          payload.commandId,
          payload.amountCents,
          payload.occurrenceDate,
          payload.category,
          payload.description,
        ]
      : [kind, payload.commandId, expenseId]),
    ...(payload.paidOn ? [payload.paidOn] : []),
  ]);
  const digest = await crypto.subtle.digest(
    "SHA-256",
    new TextEncoder().encode(canonical),
  );
  return Array.from(new Uint8Array(digest), (byte) =>
    byte.toString(16).padStart(2, "0"),
  ).join("");
}

export function expenseCommandStorageKey(actorId: string) {
  return `personal-expense-command:${actorId}`;
}

export function readPendingExpenseCommand(
  saved: string | null,
): PendingExpenseCommand | null {
  if (!saved) return null;
  const command = JSON.parse(saved) as PendingExpenseCommand;
  if (
    !command ||
    typeof command !== "object" ||
    Object.keys(command).sort().join() !==
      "commandId,expenseId,kind,payloadHash" ||
    !uuid.test(command.commandId) ||
    !(
      (command.kind === "Create" && command.expenseId === null) ||
      (command.kind === "MarkPaid" &&
        typeof command.expenseId === "string" &&
        uuid.test(command.expenseId))
    ) ||
    !/^[0-9a-f]{64}$/.test(command.payloadHash)
  )
    throw new Error("Um registro pendente de despesa não pôde ser conferido.");
  return command;
}

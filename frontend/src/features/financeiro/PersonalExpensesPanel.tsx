import { useEffect, useRef, useState } from "react";
import type { FormEvent } from "react";
import {
  ApiError,
  json,
  message,
  uncertainMessage,
  useQuery,
} from "../../shared/api";
import type { Api } from "../../shared/api";
import { formatBrlCents } from "./financialTerms";
import {
  expenseCommandHash,
  expenseCommandStorageKey,
  expensePayload,
  expenseStatusLabels,
  readPendingExpenseCommand,
  sameCreatedExpense,
  validPersonalExpense,
} from "./personalExpenses";
import type {
  CreatePersonalExpensePayload,
  ExpenseForm,
  PendingExpenseCommand,
  PersonalExpense,
  PersonalExpenseCommand,
  PersonalExpensePage,
} from "./personalExpenses";
import { dateLabel, instantLabel } from "../../shared/time";
import { Confirm, ErrorBox, Modal, Spinner } from "../../shared/components/UI";

type Props = {
  api: Api;
  actorId: string;
  variant?: "full" | "form" | "list";
  items?: PersonalExpense[];
  close?: () => void;
  done?: (notice: string) => void;
  changed?: () => void;
  today?: string;
};
type Rights = { canCreateFinancialEntries: boolean };

const emptyForm = (paid = false): ExpenseForm => ({
  amount: "",
  occurrenceDate: "",
  category: "",
  description: "",
  ...(paid ? { paid: true, paidOn: "" } : {}),
});

const shortDate = (date: string) =>
  dateLabel(date, { day: "numeric", month: "short" });

export default function PersonalExpensesPanel({
  api,
  actorId,
  variant = "full",
  items,
  close,
  done,
  changed,
  today,
}: Props) {
  const storageKey = expenseCommandStorageKey(actorId);
  const [cursor, setCursor] = useState<string | null>(null);
  const rights = useQuery<Rights>(`expense-rights:${actorId}`, (signal) =>
    api("/api/v2/particular/direitos", { signal }),
  );
  const zone = useQuery<{ timeZoneId: string }>("expense-zone", (signal) =>
    api("/api/v2/fuso-horario", { signal }),
  );
  const zoneId =
    typeof zone.data?.timeZoneId === "string" ? zone.data.timeZoneId : "";
  const paidInstant = (value: string) =>
    zoneId ? ` em ${instantLabel(value, zoneId)} (fuso ${zoneId})` : "";
  const page = useQuery<PersonalExpensePage | null>(
    `personal-expenses:${actorId}:${variant}:${cursor || "first"}`,
    async (signal) => {
      if (variant !== "full") return null;
      const result = await api<PersonalExpensePage>(
        `/api/v2/particular/despesas?limit=50${cursor ? `&cursor=${encodeURIComponent(cursor)}` : ""}`,
        { signal },
      );
      if (
        !result ||
        !Array.isArray(result.items) ||
        !result.items.every(validPersonalExpense) ||
        (result.nextCursor !== null && typeof result.nextCursor !== "string")
      )
        throw new Error("As despesas consultadas não puderam ser conferidas.");
      return result;
    },
  );
  const request = useRef<AbortController | null>(null);
  const running = useRef(false);
  const payload = useRef<CreatePersonalExpensePayload | null>(null);
  const [form, setForm] = useState<ExpenseForm>(() =>
    emptyForm(variant === "form"),
  );
  const [paidOn, setPaidOn] = useState(today ?? "");
  const [pending, setPending] = useState<PendingExpenseCommand | null>(null);
  const [retryReady, setRetryReady] = useState(false);
  const [storageBlocked, setStorageBlocked] = useState(false);
  const [confirming, setConfirming] = useState<PersonalExpense | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const canCreate = rights.data?.canCreateFinancialEntries === true;

  function begin() {
    if (running.current) return null;
    request.current?.abort();
    const controller = new AbortController();
    request.current = controller;
    running.current = true;
    setBusy(true);
    setError("");
    setNotice("");
    return controller;
  }

  function finish(controller: AbortController) {
    if (controller.signal.aborted) return;
    running.current = false;
    setBusy(false);
  }

  function save(command: PendingExpenseCommand | null) {
    if (command) sessionStorage.setItem(storageKey, JSON.stringify(command));
    else sessionStorage.removeItem(storageKey);
    setPending(command);
    setRetryReady(false);
  }

  function complete(expense: PersonalExpense, kind: "Create" | "MarkPaid") {
    if (
      !validPersonalExpense(expense) ||
      (kind === "MarkPaid" &&
        (expense.status !== "Paid" || expense.paidAtUtc === null))
    )
      throw new Error("O resultado da despesa não pôde ser conferido.");
    save(null);
    payload.current = null;
    setConfirming(null);
    const text =
      kind === "Create"
        ? expense.status === "Paid" && expense.paidOn
          ? `Despesa registrada como paga: ${formatBrlCents(expense.amountCents)}, paga em ${dateLabel(expense.paidOn)}.`
          : `Despesa registrada: ${formatBrlCents(expense.amountCents)}, ocorrida em ${dateLabel(expense.occurrenceDate)}.`
        : variant === "list" && expense.paidOn
          ? `Despesa marcada como paga em ${dateLabel(expense.paidOn)}.`
          : `Despesa marcada como paga${paidInstant(expense.paidAtUtc!)}.`;
    if (kind === "Create") setForm(emptyForm(variant === "form"));
    page.reload();
    changed?.();
    if (variant === "form" && kind === "Create" && done) done(text);
    else setNotice(text);
  }

  async function reconcile(command: PendingExpenseCommand) {
    const controller = begin();
    if (!controller) return;
    try {
      const current = await api<PersonalExpenseCommand>(
        `/api/v2/particular/despesas/comandos/${command.commandId}`,
        { signal: controller.signal },
      );
      if (controller.signal.aborted) return;
      if (current.commandId !== command.commandId)
        throw new Error("O resultado consultado não corresponde ao registro.");
      if (current.state === "NotFound" && current.expense === null) {
        setRetryReady(true);
        setNotice(
          command.kind === "Create"
            ? "A despesa não foi registrada. Confira os mesmos dados antes de reenviar."
            : "O pagamento não foi registrado. Você pode reenviar a mesma confirmação.",
        );
        return;
      }
      const expected = command.kind === "Create" ? "Created" : "MarkedPaid";
      if (
        current.state !== expected ||
        !current.expense ||
        (command.kind === "MarkPaid" &&
          (current.expense.id !== command.expenseId ||
            current.expense.status !== "Paid")) ||
        (command.kind === "Create" &&
          payload.current !== null &&
          !sameCreatedExpense(current.expense, payload.current))
      )
        throw new Error("O resultado consultado não corresponde ao registro.");
      complete(current.expense, command.kind);
    } catch (cause) {
      if (!controller.signal.aborted) setError(message(cause));
    } finally {
      finish(controller);
    }
  }

  useEffect(() => {
    payload.current = null;
    setRetryReady(false);
    setConfirming(null);
    setError("");
    setNotice("");
    try {
      const saved = readPendingExpenseCommand(
        sessionStorage.getItem(storageKey),
      );
      setPending(saved);
      setStorageBlocked(false);
      if (saved) void reconcile(saved);
    } catch (cause) {
      setStorageBlocked(true);
      setError(message(cause));
    }
    return () => {
      request.current?.abort();
      running.current = false;
    };
  }, [api, storageKey]);

  async function send(
    kind: "Create" | "MarkPaid",
    expenseId: string | null,
    body: CreatePersonalExpensePayload | { commandId: string; paidOn?: string },
  ) {
    const controller = begin();
    if (!controller) return;
    let submitted = false;
    try {
      const hash = await expenseCommandHash(kind, expenseId, body);
      if (controller.signal.aborted) return;
      if (
        pending &&
        (!retryReady ||
          pending.kind !== kind ||
          pending.expenseId !== expenseId ||
          pending.commandId !== body.commandId)
      )
        throw new Error(
          "Há um registro pendente. Confira o resultado antes de continuar.",
        );
      save({ commandId: body.commandId, kind, expenseId, payloadHash: hash });
      submitted = true;
      const expense = await api<PersonalExpense>(
        kind === "Create"
          ? "/api/v2/particular/despesas"
          : `/api/v2/particular/despesas/${expenseId}/marcar-paga`,
        { ...json("POST", body), signal: controller.signal },
      );
      if (controller.signal.aborted) return;
      if (
        kind === "Create"
          ? !sameCreatedExpense(expense, body as CreatePersonalExpensePayload)
          : expense.id !== expenseId ||
            expense.status !== "Paid" ||
            (body.paidOn !== undefined && expense.paidOn !== body.paidOn)
      )
        throw new Error("O resultado não corresponde ao registro enviado.");
      complete(expense, kind);
    } catch (cause) {
      if (controller.signal.aborted) return;
      const uncertain =
        submitted && (!(cause instanceof ApiError) || cause.uncertain);
      const keep =
        uncertain ||
        (cause instanceof ApiError &&
          cause.code === "EXPENSE_CONCURRENCY_RETRY");
      if (submitted && !keep) {
        save(null);
        payload.current = null;
        page.reload();
        rights.reload();
      }
      setError(uncertain ? uncertainMessage : message(cause));
    } finally {
      finish(controller);
    }
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    if (!canCreate || storageBlocked) return;
    if (pending && (pending.kind !== "Create" || !retryReady)) return;
    const current = expensePayload(
      form,
      pending ? pending.commandId : crypto.randomUUID(),
    );
    if (!current) {
      setError(
        form.paid
          ? "Confira o valor positivo em reais, as datas e os textos sem quebras de linha."
          : "Confira o valor positivo em reais, a data de ocorrência e os textos sem quebras de linha.",
      );
      return;
    }
    if (current.paidOn && today && current.paidOn > today) {
      setError("A data do pagamento não pode ser depois de hoje.");
      return;
    }
    payload.current = current;
    void send("Create", null, current);
  }

  function markPaid(expense: PersonalExpense, date?: string) {
    if (pending && (pending.kind !== "MarkPaid" || !retryReady)) return;
    if (date && today && date > today) {
      setError("A data do pagamento não pode ser depois de hoje.");
      return;
    }
    const commandId =
      pending?.kind === "MarkPaid" && pending.expenseId === expense.id
        ? pending.commandId
        : crypto.randomUUID();
    void send("MarkPaid", expense.id, {
      commandId,
      ...(date ? { paidOn: date } : {}),
    });
  }

  const field = (
    name: "amount" | "occurrenceDate" | "category" | "description",
  ) => ({
    value: form[name],
    disabled: busy || !canCreate || storageBlocked,
    onChange: (event: { target: { value: string } }) =>
      setForm((current) => ({ ...current, [name]: event.target.value })),
  });

  const access = rights.loading ? (
    <Spinner label="Consultando direito ao financeiro particular…" />
  ) : rights.error ? (
    <ErrorBox retry={rights.reload}>{rights.error}</ErrorBox>
  ) : !canCreate ? (
    <p className="notice" role="status">
      Registrar novas despesas exige direito vigente ao financeiro particular
      pago. As despesas já registradas continuam visíveis e podem ser marcadas
      como pagas.
    </p>
  ) : null;
  const createForm = (
    <form
      className="form-grid"
      onSubmit={submit}
      aria-label="Nova despesa"
      noValidate
    >
      <label>
        Valor (R$)
        <input inputMode="decimal" placeholder="0,00" {...field("amount")} />
      </label>
      <label>
        Data de ocorrência (quando a despesa aconteceu)
        <input
          type="date"
          min="2000-01-01"
          max="2099-12-31"
          {...field("occurrenceDate")}
        />
      </label>
      <label>
        Categoria
        <input maxLength={60} {...field("category")} />
      </label>
      <label>
        Descrição
        <input maxLength={500} {...field("description")} />
      </label>
      {variant === "form" ? (
        <div className="fin-paid">
          <span id="fin-paid-label">Já foi paga?</span>
          <div
            className="fin-seg"
            role="group"
            aria-labelledby="fin-paid-label"
          >
            {(
              [
                [true, "Sim"],
                [false, "Não"],
              ] as const
            ).map(([value, label]) => (
              <button
                key={label}
                type="button"
                aria-pressed={Boolean(form.paid) === value}
                disabled={busy || !canCreate || storageBlocked}
                onClick={() =>
                  setForm((current) => ({ ...current, paid: value }))
                }
              >
                {label}
              </button>
            ))}
          </div>
          {form.paid ? (
            <label>
              Paga em
              <input
                type="date"
                min="2000-01-01"
                max={today || "2099-12-31"}
                value={form.paidOn || form.occurrenceDate}
                disabled={busy || !canCreate || storageBlocked}
                onChange={(event) =>
                  setForm((current) => ({
                    ...current,
                    paidOn: event.target.value,
                  }))
                }
              />
            </label>
          ) : null}
        </div>
      ) : null}
      <button
        className="button primary"
        type="submit"
        disabled={
          busy ||
          !canCreate ||
          storageBlocked ||
          (Boolean(pending) && (pending?.kind !== "Create" || !retryReady))
        }
      >
        {busy
          ? "Registrando…"
          : pending?.kind === "Create" && retryReady
            ? "Reenviar a mesma despesa"
            : "Registrar despesa"}
      </button>
    </form>
  );
  const status = (
    <>
      {pending ? (
        <div className="notice" role="status">
          <p>
            Um registro de despesa aguarda conferência. Novos envios ficam
            bloqueados até consultar o resultado.
          </p>
          <button
            className="button"
            type="button"
            disabled={busy}
            onClick={() => void reconcile(pending)}
          >
            {busy
              ? "Conferindo resultado…"
              : "Conferir resultado antes de repetir"}
          </button>
        </div>
      ) : null}
      {!confirming ? <ErrorBox>{error}</ErrorBox> : null}
      {notice ? <p role="status">{notice}</p> : null}
    </>
  );
  const blocked = (item: PersonalExpense) =>
    busy ||
    storageBlocked ||
    (Boolean(pending) &&
      !(
        pending?.kind === "MarkPaid" &&
        pending.expenseId === item.id &&
        retryReady
      ));
  const confirmDialog = confirming ? (
    variant === "list" ? (
      <Modal
        title="Marcar despesa como paga"
        close={() => {
          if (busy) return;
          setConfirming(null);
          setError("");
        }}
        busy={busy}
      >
        <div className="modal-body fin-form">
          <p>
            {confirming.category}: {formatBrlCents(confirming.amountCents)},
            ocorrida em {dateLabel(confirming.occurrenceDate)}. Esta ação não
            pode ser desfeita.
          </p>
          <label>
            Paga em
            <input
              type="date"
              min="2000-01-01"
              max={today || "2099-12-31"}
              value={paidOn}
              onChange={(event) => setPaidOn(event.target.value)}
            />
          </label>
          <ErrorBox>{error}</ErrorBox>
        </div>
        <footer className="modal-footer">
          <button
            type="button"
            className="button secondary"
            onClick={() => {
              setConfirming(null);
              setError("");
            }}
            disabled={busy}
          >
            Voltar
          </button>
          <button
            type="button"
            className="button primary"
            onClick={() => markPaid(confirming, paidOn || undefined)}
            disabled={busy || !paidOn}
          >
            {busy ? "Salvando…" : "Confirmar pagamento"}
          </button>
        </footer>
      </Modal>
    ) : (
      <Confirm
        title="Marcar despesa como paga"
        text={`${confirming.category}: ${formatBrlCents(confirming.amountCents)}, ocorrida em ${dateLabel(confirming.occurrenceDate)}. O instante do pagamento será registrado pelo servidor e esta ação não pode ser desfeita.`}
        action="Confirmar pagamento"
        busy={busy}
        error={error}
        close={() => {
          if (busy) return;
          setConfirming(null);
          setError("");
        }}
        confirm={() => markPaid(confirming)}
      />
    )
  ) : null;

  if (variant === "form")
    return (
      <Modal
        side
        title="Registrar despesa"
        close={() => {
          if (!busy) close?.();
        }}
        busy={busy}
      >
        <div className="modal-body fin-form">
          <p className="fin-help">
            {form.paid
              ? "Despesas pagas descontam do balanço na data do pagamento."
              : "Despesas previstas não descontam do balanço. Marque como paga em Movimentações quando pagar."}
          </p>
          {access}
          {createForm}
          {status}
        </div>
      </Modal>
    );

  if (variant === "list")
    return (
      <section className="fin-expenses" aria-label="Despesas particulares">
        {status}
        {items?.length ? (
          items.map((item) => (
            <div className="fin-due" key={item.id}>
              <div>
                <strong>{item.category}</strong>
                <small>
                  {item.description} ·{" "}
                  {dateLabel(item.occurrenceDate, {
                    weekday: "short",
                    day: "numeric",
                    month: "short",
                  })}
                </small>
              </div>
              <span className="fin-amount">
                − {formatBrlCents(item.amountCents)}
              </span>
              <div className="fin-due-actions">
                {item.status === "Paid" ? (
                  <span className="fin-status pago">
                    {item.paidOn ? `Paga em ${shortDate(item.paidOn)}` : "Paga"}
                  </span>
                ) : (
                  <button
                    className="button secondary"
                    type="button"
                    disabled={blocked(item)}
                    onClick={() => {
                      setPaidOn(today ?? "");
                      setConfirming(item);
                    }}
                  >
                    Marcar como paga
                  </button>
                )}
              </div>
            </div>
          ))
        ) : (
          <p className="fin-empty">Nenhuma despesa neste período.</p>
        )}
        {confirmDialog}
      </section>
    );

  return (
    <section className="panel access-panel" aria-label="Despesas particulares">
      <h2>Despesas particulares</h2>
      <p>
        Registre uma despesa única do seu financeiro particular. Somente
        despesas marcadas como pagas reduzem o realizado.
      </p>
      {access}
      {createForm}
      {status}
      {page.loading || zone.loading ? (
        <Spinner label="Consultando despesas…" />
      ) : page.error || zone.error ? (
        <ErrorBox retry={page.error ? page.reload : zone.reload}>
          {page.error || zone.error}
        </ErrorBox>
      ) : page.data ? (
        <>
          {page.data.items.map((item) => (
            <article
              className="invitation-card"
              key={item.id}
              aria-label={`Despesa ${item.category}`}
            >
              <h3>{item.category}</h3>
              <p>{item.description}</p>
              <p>
                {formatBrlCents(item.amountCents)} · ocorrida em{" "}
                {dateLabel(item.occurrenceDate)}
              </p>
              <p>
                Situação: {expenseStatusLabels[item.status]}
                {item.paidAtUtc ? paidInstant(item.paidAtUtc) : ""}.
              </p>
              {item.status === "Planned" ? (
                <button
                  className="button"
                  type="button"
                  disabled={blocked(item)}
                  onClick={() => setConfirming(item)}
                >
                  Marcar como paga
                </button>
              ) : null}
            </article>
          ))}
          {!page.data.items.length ? (
            <p>Nenhuma despesa particular registrada.</p>
          ) : null}
          {page.data.nextCursor ? (
            <button
              className="button"
              type="button"
              disabled={busy}
              onClick={() => setCursor(page.data!.nextCursor)}
            >
              Próxima página de despesas
            </button>
          ) : null}
          {cursor ? (
            <button
              className="button"
              type="button"
              disabled={busy}
              onClick={() => setCursor(null)}
            >
              Primeira página de despesas
            </button>
          ) : null}
        </>
      ) : null}
      {confirmDialog}
    </section>
  );
}

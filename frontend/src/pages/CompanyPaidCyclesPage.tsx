import { useEffect, useRef, useState } from "react";
import type { FormEvent } from "react";
import { ApiError, json, message, uncertainMessage } from "../api";
import type { Api } from "../api";
import { ErrorBox, Modal, Spinner } from "../components/UI";
import {
  activeCycle,
  annullable,
  cycleErrorMessage,
  durationDays,
  formatInZone,
  localToUtc,
  originLabels,
  reasonValue,
  registrationPayload,
  spaceLimits,
  utcToLocalInput,
  validCycle,
  validCycleList,
  validUuid,
} from "../companyPaidCycles";
import type {
  AnnulCyclePayload,
  CompanyPaidCycle,
  CompanyPaidCycleCommand,
  CompanyPaidCycleList,
  RegisterCyclePayload,
} from "../companyPaidCycles";

type Pending =
  | { kind: "register"; companyId: string; payload: RegisterCyclePayload }
  | {
      kind: "annul";
      companyId: string;
      cycle: CompanyPaidCycle;
      payload: AnnulCyclePayload;
    };

type Draft = {
  startMode: "now" | "renewal";
  startsAtUtc: string;
  endLocal: string;
  spaceLimit: number;
  evidence: string;
};

const base = (companyId: string) =>
  `/api/v2/administracao/empresas/${companyId}/ciclos-pagos`;

export default function CompanyPaidCyclesPage({ api }: { api: Api }) {
  const [companyInput, setCompanyInput] = useState("");
  const [companyId, setCompanyId] = useState<string | null>(null);
  const [list, setList] = useState<CompanyPaidCycleList | null>(null);
  const [timeZone, setTimeZone] = useState("Etc/UTC");
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");
  const [draft, setDraft] = useState<Draft | null>(null);
  const [review, setReview] = useState<RegisterCyclePayload | null>(null);
  const [annulling, setAnnulling] = useState<CompanyPaidCycle | null>(null);
  const [pending, setPending] = useState<Pending | null>(null);
  const [uncertain, setUncertain] = useState(false);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState("");
  const [offerCorrect, setOfferCorrect] = useState(false);
  const formRef = useRef<HTMLFormElement>(null);

  useEffect(() => {
    const abort = new AbortController();
    void api<{ timeZoneId: string }>("/api/v2/fuso-horario", {
      signal: abort.signal,
    })
      .then((value) => {
        if (!abort.signal.aborted && typeof value?.timeZoneId === "string")
          setTimeZone(value.timeZoneId);
      })
      .catch(() => {
        /* Sem fuso informado, a página mostra os horários em UTC. */
      });
    return () => abort.abort();
  }, [api]);

  async function load(id: string) {
    const value = await api<CompanyPaidCycleList>(base(id));
    if (!validCycleList(value, id))
      throw new ApiError(
        0,
        "RESPOSTA_INVALIDA",
        "A lista de ciclos não pôde ser conferida.",
      );
    setList(value);
    return value;
  }

  async function consult(event: FormEvent) {
    event.preventDefault();
    if (pending) return;
    const id = companyInput.trim().toLowerCase();
    setError("");
    setNotice("");
    setDraft(null);
    setOfferCorrect(false);
    if (!validUuid(id)) {
      setError("Informe o ID da empresa no formato UUID.");
      return;
    }
    setLoading(true);
    setList(null);
    setCompanyId(id);
    try {
      await load(id);
    } catch (cause) {
      setError(
        cause instanceof ApiError && cause.status === 404
          ? "Empresa não encontrada."
          : cause instanceof ApiError && cause.status === 403
            ? "Somente a gestão de contas pode consultar ciclos pagos."
            : message(cause),
      );
    } finally {
      setLoading(false);
    }
  }

  async function startDraft(mode: Draft["startMode"]) {
    if (!companyId) return;
    setError("");
    setNotice("");
    setBusy(true);
    try {
      const fresh = await load(companyId);
      const active = activeCycle(fresh);
      if (mode === "renewal" && !active) {
        setError("Não há ciclo vigente para renovar.");
        return;
      }
      const startsAtUtc =
        mode === "renewal" && active ? active.endsAtUtc : fresh.evaluatedAtUtc;
      const defaultEnd = new Date(
        Date.parse(startsAtUtc) + 30 * 86_400_000,
      ).toISOString();
      setDraft({
        startMode: mode,
        startsAtUtc,
        endLocal: utcToLocalInput(defaultEnd, timeZone),
        spaceLimit: active?.spaceLimit ?? 10,
        evidence: "",
      });
    } catch (cause) {
      setError(message(cause));
    } finally {
      setBusy(false);
    }
  }

  async function openReview(event: FormEvent) {
    event.preventDefault();
    if (!companyId || !draft || pending) return;
    setError("");
    setBusy(true);
    try {
      const fresh = await load(companyId);
      const active = activeCycle(fresh);
      const startsAtUtc =
        draft.startMode === "renewal"
          ? active?.endsAtUtc
          : fresh.evaluatedAtUtc;
      if (!startsAtUtc) {
        setError("O ciclo vigente mudou. Escolha o início novamente.");
        setDraft(null);
        return;
      }
      const payload = registrationPayload(
        crypto.randomUUID(),
        startsAtUtc,
        localToUtc(draft.endLocal, timeZone),
        draft.spaceLimit,
        draft.evidence.trim(),
      );
      if (!payload) {
        setError(
          "Confira o fim (1 a 366 dias depois do início), a capacidade e a referência do pagamento.",
        );
        return;
      }
      setDraft({ ...draft, startsAtUtc });
      setReview(payload);
    } catch (cause) {
      setError(message(cause));
    } finally {
      setBusy(false);
    }
  }

  async function send(next: Pending) {
    setBusy(true);
    setError("");
    setUncertain(false);
    setPending(next);
    try {
      const result = await api<CompanyPaidCycle>(
        next.kind === "register"
          ? base(next.companyId)
          : `${base(next.companyId)}/${next.cycle.id}/anulacao`,
        json("POST", next.payload),
      );
      if (!validCycle(result))
        throw new ApiError(0, "RESPOSTA_INVALIDA", uncertainMessage);
      finish(next, result);
    } catch (cause) {
      if (cause instanceof ApiError && cause.uncertain) {
        setReview(null);
        setAnnulling(null);
        setUncertain(true);
        setError(uncertainMessage);
      } else {
        setPending(null);
        setError(
          cause instanceof ApiError
            ? cycleErrorMessage(cause.code, cause.message)
            : message(cause),
        );
      }
    } finally {
      setBusy(false);
    }
  }

  function finish(done: Pending, cycle: CompanyPaidCycle) {
    setPending(null);
    setUncertain(false);
    setReview(null);
    setAnnulling(null);
    if (done.kind === "register") {
      setDraft(null);
      setOfferCorrect(false);
      setNotice(
        `Ciclo registrado: ${formatInZone(cycle.startsAtUtc, timeZone)} a ${formatInZone(cycle.endsAtUtc, timeZone)}.`,
      );
    } else {
      setOfferCorrect(true);
      setNotice(
        "Ciclo anulado. O histórico foi mantido; registre o ciclo correto, se houver.",
      );
    }
    if (done.companyId === companyId)
      void load(done.companyId).catch((e) => setError(message(e)));
  }

  async function verify() {
    if (!pending) return;
    setBusy(true);
    try {
      const result = await api<CompanyPaidCycleCommand>(
        `${base(pending.companyId)}/comandos/${pending.payload.commandId}`,
      );
      const expected = pending.kind === "register" ? "Applied" : "Annulled";
      if (
        result.state === expected &&
        result.commandId === pending.payload.commandId &&
        validCycle(result.cycle) &&
        result.cycle.companyId === pending.companyId &&
        (pending.kind === "register" ||
          (result.cycle.id === pending.cycle.id &&
            result.cycle.annulment !== null))
      )
        finish(pending, result.cycle);
      else if (result.state !== "NotFound")
        setError(
          "O registro encontrado não corresponde a este envio. Consulte a lista antes de continuar.",
        );
      else {
        setUncertain(false);
        setError(
          "O envio não foi registrado. Você pode reenviar os mesmos dados com segurança.",
        );
      }
    } catch (cause) {
      setError(message(cause));
    } finally {
      setBusy(false);
    }
  }

  const active = list ? activeCycle(list) : null;
  const endUtc = draft ? localToUtc(draft.endLocal, timeZone) : null;

  return (
    <section className="page paid-cycles-page">
      <header className="page-header">
        <div>
          <h1>Ciclos pagos</h1>
          <p>
            Registro administrativo de pagamentos aprovados fora do sistema. Sem
            preço, cobrança ou provedor.
          </p>
        </div>
      </header>
      <form
        className="panel paid-cycles-search"
        onSubmit={(e) => void consult(e)}
      >
        <label>
          ID da empresa
          <input
            value={companyInput}
            onChange={(e) => setCompanyInput(e.target.value)}
            placeholder="00000000-0000-0000-0000-000000000000"
            autoComplete="off"
            spellCheck={false}
            maxLength={36}
            required
          />
        </label>
        <button
          className="button primary"
          disabled={loading || busy || pending !== null}
        >
          Consultar
        </button>
      </form>
      <ErrorBox>{error}</ErrorBox>
      {pending && uncertain ? (
        <div className="notice paid-cycles-uncertain" role="status">
          <p>
            O resultado do envio não foi confirmado. Nenhum novo envio é
            permitido até a verificação.
          </p>
          <button
            type="button"
            className="button secondary"
            disabled={busy}
            onClick={() => void verify()}
          >
            Verificar registro
          </button>
        </div>
      ) : null}
      {pending && !uncertain && !busy && error ? (
        <div className="notice" role="status">
          <button
            type="button"
            className="button secondary"
            onClick={() => void send(pending)}
          >
            Reenviar os mesmos dados
          </button>
        </div>
      ) : null}
      {notice ? (
        <div className="notice" role="status">
          <p>{notice}</p>
          {offerCorrect ? (
            <button
              type="button"
              className="button secondary"
              disabled={busy || pending !== null}
              onClick={() =>
                void startDraft("now").then(() =>
                  requestAnimationFrame(() =>
                    formRef.current?.scrollIntoView(),
                  ),
                )
              }
            >
              Registrar ciclo correto
            </button>
          ) : null}
        </div>
      ) : null}
      {loading ? <Spinner label="Consultando ciclos…" /> : null}
      {list ? (
        <>
          <div className="panel paid-cycles-company">
            <h2>{list.companyName}</h2>
            <p className="hint">ID {list.companyId}</p>
            <p>
              {active
                ? `Ciclo vigente até ${formatInZone(active.endsAtUtc, timeZone)}, capacidade de ${active.spaceLimit} espaços.`
                : "Sem ciclo pago vigente."}
            </p>
            <p className="hint">
              Consultado em {formatInZone(list.evaluatedAtUtc, timeZone)} (
              {timeZone}). A validação final do horário é do servidor.
            </p>
            <div className="row-actions">
              <button
                type="button"
                className="button primary"
                disabled={busy || pending !== null}
                onClick={() => void startDraft("now")}
              >
                Começar agora
              </button>
              {active ? (
                <button
                  type="button"
                  className="button secondary"
                  disabled={busy || pending !== null}
                  onClick={() => void startDraft("renewal")}
                >
                  Renovar
                </button>
              ) : null}
            </div>
          </div>
          {draft ? (
            <form
              ref={formRef}
              className="panel form-grid paid-cycles-form"
              onSubmit={(e) => void openReview(e)}
            >
              <h2>
                {draft.startMode === "renewal" ? "Renovação" : "Novo ciclo"}
              </h2>
              <label>
                Início
                <input
                  readOnly
                  value={formatInZone(draft.startsAtUtc, timeZone)}
                />
                <small className="hint">UTC {draft.startsAtUtc}</small>
              </label>
              <label>
                Fim ({timeZone})
                <input
                  type="datetime-local"
                  required
                  value={draft.endLocal}
                  onChange={(e) =>
                    setDraft({ ...draft, endLocal: e.target.value })
                  }
                />
                <small className="hint">
                  UTC {endUtc ?? "horário inexistente neste fuso"}
                </small>
              </label>
              <label>
                Capacidade de espaços
                <select
                  value={draft.spaceLimit}
                  onChange={(e) =>
                    setDraft({ ...draft, spaceLimit: Number(e.target.value) })
                  }
                >
                  {spaceLimits.map((value) => (
                    <option key={value} value={value}>
                      {value}
                    </option>
                  ))}
                </select>
              </label>
              <label>
                Referência do pagamento aprovado
                <input
                  required
                  maxLength={150}
                  autoComplete="off"
                  spellCheck={false}
                  value={draft.evidence}
                  onChange={(e) =>
                    setDraft({ ...draft, evidence: e.target.value })
                  }
                />
                <small className="hint">
                  Identificador opaco: letras, números, ponto, hífen ou
                  sublinhado. Sem link, e-mail ou dados do pagador.
                </small>
              </label>
              <div className="row-actions">
                <button
                  type="button"
                  className="button secondary"
                  onClick={() => setDraft(null)}
                  disabled={busy}
                >
                  Cancelar
                </button>
                <button
                  className="button primary"
                  disabled={busy || pending !== null}
                >
                  Revisar registro
                </button>
              </div>
            </form>
          ) : null}
          <div className="panel paid-cycles-list">
            <h2>Histórico de ciclos</h2>
            {list.items.length === 0 ? (
              <p>Nenhum ciclo registrado para esta empresa.</p>
            ) : (
              <div className="catalog-list">
                {list.items.map((cycle) => (
                  <article className="catalog-row" key={cycle.id}>
                    <div className="catalog-info">
                      <h3>
                        {formatInZone(cycle.startsAtUtc, timeZone)} a{" "}
                        {formatInZone(cycle.endsAtUtc, timeZone)}
                      </h3>
                      <p>
                        {cycle.spaceLimit} espaços ·{" "}
                        {originLabels[cycle.origin]}
                        {cycle.id === list.activeCycleId ? " · vigente" : ""}
                      </p>
                      {cycle.annulment ? (
                        <p>
                          Anulado em{" "}
                          {formatInZone(
                            cycle.annulment.annulledAtUtc,
                            timeZone,
                          )}{" "}
                          — {cycle.annulment.reason}
                        </p>
                      ) : null}
                    </div>
                    <span
                      className={`badge ${cycle.annulment ? "cancelado" : "active"}`}
                    >
                      {cycle.annulment ? "Anulado" : "Válido"}
                    </span>
                    {annullable(cycle) ? (
                      <div className="row-actions">
                        <button
                          type="button"
                          className="text-button"
                          disabled={busy || pending !== null}
                          onClick={() => {
                            setError("");
                            setAnnulling(cycle);
                          }}
                        >
                          Anular
                        </button>
                      </div>
                    ) : null}
                  </article>
                ))}
              </div>
            )}
            {list.hasMore ? (
              <p className="hint">Mostrando os 100 ciclos mais recentes.</p>
            ) : null}
          </div>
        </>
      ) : null}
      {review && list ? (
        <ReviewModal
          list={list}
          payload={review}
          timeZone={timeZone}
          busy={busy}
          error={error}
          locked={pending !== null}
          close={() => setReview(null)}
          confirm={() =>
            companyId &&
            void send({ kind: "register", companyId, payload: review })
          }
        />
      ) : null}
      {annulling && list ? (
        <AnnulModal
          cycle={annulling}
          companyName={list.companyName}
          timeZone={timeZone}
          busy={busy}
          error={error}
          locked={pending !== null}
          close={() => setAnnulling(null)}
          confirm={(reason) =>
            companyId &&
            void send({
              kind: "annul",
              companyId,
              cycle: annulling,
              payload: { commandId: crypto.randomUUID(), reason },
            })
          }
        />
      ) : null}
    </section>
  );
}

function ReviewModal({
  list,
  payload,
  timeZone,
  busy,
  error,
  locked,
  close,
  confirm,
}: {
  list: CompanyPaidCycleList;
  payload: RegisterCyclePayload;
  timeZone: string;
  busy: boolean;
  error: string;
  locked: boolean;
  close: () => void;
  confirm: () => void;
}) {
  const [checked, setChecked] = useState(false);
  return (
    <Modal title="Confirmar ciclo pago" close={close} busy={busy}>
      <div className="modal-body">
        <dl className="paid-cycles-summary">
          <div>
            <dt>Empresa</dt>
            <dd>
              {list.companyName} ({list.companyId})
            </dd>
          </div>
          <div>
            <dt>Período ({timeZone})</dt>
            <dd>
              {formatInZone(payload.startsAtUtc, timeZone)} a{" "}
              {formatInZone(payload.endsAtUtc, timeZone)}
            </dd>
          </div>
          <div>
            <dt>Período UTC</dt>
            <dd>
              {payload.startsAtUtc} a {payload.endsAtUtc}
            </dd>
          </div>
          <div>
            <dt>Duração</dt>
            <dd>
              {durationDays(
                payload.startsAtUtc,
                payload.endsAtUtc,
              ).toLocaleString("pt-BR", { maximumFractionDigits: 2 })}{" "}
              dias
            </dd>
          </div>
          <div>
            <dt>Capacidade</dt>
            <dd>{payload.spaceLimit} espaços</dd>
          </div>
          <div>
            <dt>Referência</dt>
            <dd>{payload.evidenceReference}</dd>
          </div>
        </dl>
        <label className="checkbox-row">
          <input
            type="checkbox"
            checked={checked}
            onChange={(e) => setChecked(e.target.checked)}
          />
          Confirmo que o pagamento foi aprovado fora do sistema. Estes dados não
          podem ser editados; um erro se corrige anulando o ciclo com motivo e
          registrando o correto.
        </label>
        <ErrorBox>{error}</ErrorBox>
      </div>
      <footer className="modal-footer">
        <button
          type="button"
          className="button secondary"
          onClick={close}
          disabled={busy}
        >
          Voltar
        </button>
        <button
          type="button"
          className="button primary"
          disabled={!checked || busy || locked}
          onClick={confirm}
        >
          {busy ? "Registrando…" : "Registrar ciclo"}
        </button>
      </footer>
    </Modal>
  );
}

function AnnulModal({
  cycle,
  companyName,
  timeZone,
  busy,
  error,
  locked,
  close,
  confirm,
}: {
  cycle: CompanyPaidCycle;
  companyName: string;
  timeZone: string;
  busy: boolean;
  error: string;
  locked: boolean;
  close: () => void;
  confirm: (reason: string) => void;
}) {
  const [reason, setReason] = useState("");
  const [checked, setChecked] = useState(false);
  const value = reasonValue(reason);
  return (
    <Modal
      title="Anular ciclo pago"
      subtitle={companyName}
      close={close}
      busy={busy}
    >
      <div className="modal-body">
        <p>
          {formatInZone(cycle.startsAtUtc, timeZone)} a{" "}
          {formatInZone(cycle.endsAtUtc, timeZone)} · {cycle.spaceLimit}{" "}
          espaços.
        </p>
        <p>
          A empresa deixa de ter este ciclo a partir de agora; o histórico e os
          fatos já registrados são mantidos. A anulação não pode ser desfeita.
        </p>
        <label>
          Motivo
          <textarea
            value={reason}
            maxLength={500}
            rows={4}
            onChange={(e) => setReason(e.target.value)}
          />
          <small className="hint">
            De 10 a 500 caracteres, sem quebra de linha. Descreva o erro do
            registro sem dados pessoais, bancários, contatos ou links.
          </small>
        </label>
        <label className="checkbox-row">
          <input
            type="checkbox"
            checked={checked}
            onChange={(e) => setChecked(e.target.checked)}
          />
          Confirmo a anulação deste ciclo.
        </label>
        <ErrorBox>{error}</ErrorBox>
      </div>
      <footer className="modal-footer">
        <button
          type="button"
          className="button secondary"
          onClick={close}
          disabled={busy}
        >
          Voltar
        </button>
        <button
          type="button"
          className="button primary"
          disabled={!checked || !value || busy || locked}
          onClick={() => value && confirm(value)}
        >
          {busy ? "Anulando…" : "Anular ciclo"}
        </button>
      </footer>
    </Modal>
  );
}

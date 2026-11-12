import { useCallback, useEffect, useState } from "react";
import type { FormEvent } from "react";
import { ApiError, json, message, uncertainMessage } from "../../shared/api";
import type { Api } from "../../shared/api";
import { ErrorBox, Modal, Spinner } from "../../shared/components/UI";
import {
  cycleErrorMessage,
  formatInZone,
  localToUtc,
  originLabels,
  reasonValue,
  utcToLocalInput,
  validEvidence,
} from "./companyPaidCycles";

export type PersonalPaidCycle = {
  id: string;
  userId: string;
  startsAtUtc: string;
  endsAtUtc: string;
  origin: "ApprovedPayment" | "SyntheticTest";
  recordedAtUtc: string;
  annulment: { annulledAtUtc: string; reason: string } | null;
};

type CycleList = {
  userId: string;
  userName: string;
  email: string | null;
  evaluatedAtUtc: string;
  activeCycleId: string | null;
  items: PersonalPaidCycle[];
  hasMore: boolean;
};

type Command = {
  commandId: string;
  state: "NotFound" | "Applied" | "Annulled";
  cycle: PersonalPaidCycle | null;
};

type Pending =
  | {
      kind: "register";
      body: {
        commandId: string;
        startsAtUtc: string;
        endsAtUtc: string;
        evidenceReference: string;
      };
    }
  | {
      kind: "annul";
      cycle: PersonalPaidCycle;
      body: { commandId: string; reason: string };
    };

export function addCalendarMonth(local: string) {
  const match = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2})$/.exec(local);
  if (!match) return local;
  const [, y, m, d, hh, mm] = match.map(Number);
  const target = new Date(Date.UTC(y, m, 1));
  const last = new Date(
    Date.UTC(target.getUTCFullYear(), target.getUTCMonth() + 1, 0),
  ).getUTCDate();
  const day = Math.min(d, last);
  const pad = (n: number) => String(n).padStart(2, "0");
  return `${target.getUTCFullYear()}-${pad(target.getUTCMonth() + 1)}-${pad(day)}T${pad(hh)}:${pad(mm)}`;
}

function nowIso() {
  return new Date().toISOString().replace(/\.(\d{3})Z$/, ".$1000Z");
}

export default function PersonalPaidCyclesModal({
  api,
  account,
  close,
}: {
  api: Api;
  account: { id: string; nome: string; email: string };
  close: () => void;
}) {
  const base = `/api/v2/administracao/contas/${account.id}/ciclos-pagos`;
  const [timeZone, setTimeZone] = useState("Etc/UTC");
  const [list, setList] = useState<CycleList | null>(null);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [busy, setBusy] = useState(false);
  const [pending, setPending] = useState<Pending | null>(null);
  const [uncertain, setUncertain] = useState(false);
  const [mode, setMode] = useState<"now" | "renewal">("now");
  const [endLocal, setEndLocal] = useState("");
  const [evidence, setEvidence] = useState("");
  const [annulling, setAnnulling] = useState<PersonalPaidCycle | null>(null);
  const [reason, setReason] = useState("");

  const load = useCallback(
    async (zone: string) => {
      const value = await api<CycleList>(base);
      if (value?.userId !== account.id || !Array.isArray(value.items))
        throw new Error("Resposta inesperada ao consultar o plano.");
      setList(value);
      const active = value.items.find((x) => x.id === value.activeCycleId);
      const start = active ? active.endsAtUtc : nowIso();
      setMode(active ? "renewal" : "now");
      setEndLocal(addCalendarMonth(utcToLocalInput(start, zone)));
      return value;
    },
    [api, base, account.id],
  );

  useEffect(() => {
    let zone = "Etc/UTC";
    void api<{ timeZoneId: string }>("/api/v2/fuso-horario")
      .then((value) => {
        if (typeof value?.timeZoneId === "string") zone = value.timeZoneId;
      })
      .catch(() => {})
      .finally(() => {
        setTimeZone(zone);
        void load(zone).catch((e) => setError(message(e)));
      });
  }, [api, load]);

  const active = list?.items.find((x) => x.id === list.activeCycleId) ?? null;

  async function send(next: Pending) {
    setBusy(true);
    setError("");
    setNotice("");
    setPending(next);
    try {
      const path =
        next.kind === "register" ? base : `${base}/${next.cycle.id}/anulacao`;
      await api<PersonalPaidCycle>(path, json("POST", next.body));
      setPending(null);
      setUncertain(false);
      setAnnulling(null);
      setReason("");
      setEvidence("");
      setNotice(
        next.kind === "register"
          ? "Plano pago liberado para esta conta."
          : "Ciclo anulado. O plano volta a seguir os ciclos válidos.",
      );
      await load(timeZone);
    } catch (e) {
      if (e instanceof ApiError && e.uncertain) {
        setUncertain(true);
        setError(uncertainMessage);
      } else {
        setPending(null);
        setError(
          e instanceof ApiError && e.code
            ? cycleErrorMessage(e.code, message(e))
            : message(e),
        );
      }
    } finally {
      setBusy(false);
    }
  }

  async function verify() {
    if (!pending) return;
    setBusy(true);
    try {
      const result = await api<Command>(
        `${base}/comandos/${pending.body.commandId}`,
      );
      if (result.state === "NotFound") {
        setError(
          "O envio anterior não foi registrado. Você pode enviar de novo com segurança.",
        );
      } else {
        setPending(null);
        setAnnulling(null);
        setNotice(
          result.state === "Applied"
            ? "O registro anterior foi aplicado."
            : "A anulação anterior foi aplicada.",
        );
        setError("");
        await load(timeZone);
      }
      setUncertain(false);
    } catch (e) {
      setError(message(e));
    } finally {
      setBusy(false);
    }
  }

  function register(event: FormEvent) {
    event.preventDefault();
    if (busy) return;
    const start = mode === "renewal" && active ? active.endsAtUtc : nowIso();
    const end = localToUtc(endLocal, timeZone);
    const ref = evidence.trim();
    if (!end) return setError("Informe o fim do período.");
    if (!validEvidence(ref))
      return setError(
        "Informe a referência do pagamento: letras, números, ponto, hífen ou sublinhado.",
      );
    const commandId =
      pending?.kind === "register"
        ? pending.body.commandId
        : crypto.randomUUID();
    void send({
      kind: "register",
      body: {
        commandId,
        startsAtUtc: start,
        endsAtUtc: end,
        evidenceReference: ref,
      },
    });
  }

  function annul(event: FormEvent) {
    event.preventDefault();
    if (busy || !annulling) return;
    const value = reasonValue(reason);
    if (!value) return setError("Explique o motivo com 10 a 500 caracteres.");
    const commandId =
      pending?.kind === "annul" ? pending.body.commandId : crypto.randomUUID();
    void send({
      kind: "annul",
      cycle: annulling,
      body: { commandId, reason: value },
    });
  }

  return (
    <Modal
      title={`Plano de ${account.nome}`}
      subtitle={account.email}
      close={close}
      busy={busy}
      wide
    >
      <div className="modal-body form-grid personal-cycles">
        {!list && !error ? <Spinner label="Consultando o plano…" /> : null}
        {list ? (
          <p role="status" className="personal-cycles-state">
            {active
              ? `Plano pago até ${formatInZone(active.endsAtUtc, timeZone)}.`
              : "Plano grátis: nenhum ciclo pago vigente."}
          </p>
        ) : null}
        <ErrorBox>{error}</ErrorBox>
        {notice ? <p className="notice">{notice}</p> : null}
        {uncertain ? (
          <button
            type="button"
            className="button secondary"
            disabled={busy}
            onClick={() => void verify()}
          >
            Conferir o envio anterior
          </button>
        ) : null}
        {list && !annulling ? (
          <form className="form-grid" onSubmit={register}>
            <h3>
              {active ? "Renovar ou registrar pagamento" : "Liberar plano pago"}
            </h3>
            {active ? (
              <fieldset className="choice-row">
                <legend>Início</legend>
                <label>
                  <input
                    type="radio"
                    name="start"
                    checked={mode === "renewal"}
                    onChange={() => {
                      setMode("renewal");
                      setEndLocal(
                        addCalendarMonth(
                          utcToLocalInput(active.endsAtUtc, timeZone),
                        ),
                      );
                    }}
                  />
                  No fim do ciclo atual
                </label>
              </fieldset>
            ) : (
              <p className="hint">Começa agora.</p>
            )}
            <label>
              Fim do período
              <input
                type="datetime-local"
                required
                value={endLocal}
                onChange={(e) => setEndLocal(e.target.value)}
              />
            </label>
            <label>
              Referência do pagamento
              <input
                required
                maxLength={150}
                value={evidence}
                placeholder="Ex.: ID do Pix"
                onChange={(e) => setEvidence(e.target.value)}
              />
            </label>
            <button className="button primary" disabled={busy || uncertain}>
              {busy && pending?.kind === "register"
                ? "Registrando…"
                : active
                  ? "Registrar renovação"
                  : "Liberar plano pago"}
            </button>
          </form>
        ) : null}
        {annulling ? (
          <form className="form-grid" onSubmit={annul}>
            <h3>Anular ciclo</h3>
            <p>
              {formatInZone(annulling.startsAtUtc, timeZone)} até{" "}
              {formatInZone(annulling.endsAtUtc, timeZone)}
            </p>
            <label>
              Motivo
              <textarea
                required
                maxLength={500}
                value={reason}
                onChange={(e) => setReason(e.target.value)}
              />
            </label>
            <div className="row-actions">
              <button
                type="button"
                className="button secondary"
                disabled={busy}
                onClick={() => {
                  setAnnulling(null);
                  setReason("");
                  if (pending?.kind === "annul") setPending(null);
                }}
              >
                Voltar
              </button>
              <button className="button danger" disabled={busy || uncertain}>
                {busy ? "Anulando…" : "Anular ciclo"}
              </button>
            </div>
          </form>
        ) : null}
        {list?.items.length ? (
          <ul className="personal-cycles-list" aria-label="Ciclos registrados">
            {list.items.map((cycle) => (
              <li key={cycle.id}>
                <div>
                  <strong>
                    {formatInZone(cycle.startsAtUtc, timeZone)} até{" "}
                    {formatInZone(cycle.endsAtUtc, timeZone)}
                  </strong>
                  <small>
                    {originLabels[cycle.origin] ?? cycle.origin}
                    {cycle.annulment
                      ? ` · anulado: ${cycle.annulment.reason}`
                      : cycle.id === list.activeCycleId
                        ? " · vigente"
                        : ""}
                  </small>
                </div>
                {cycle.origin === "ApprovedPayment" && !cycle.annulment ? (
                  <button
                    type="button"
                    className="text-button danger-text"
                    disabled={busy || Boolean(annulling)}
                    onClick={() => {
                      setAnnulling(cycle);
                      setError("");
                      setNotice("");
                    }}
                  >
                    Anular
                  </button>
                ) : null}
              </li>
            ))}
          </ul>
        ) : null}
      </div>
    </Modal>
  );
}

import { useEffect, useRef, useState } from "react";
import type { FormEvent } from "react";
import { ApiError, json, message, uncertainMessage } from "../../shared/api";
import type { Api } from "../../shared/api";
import { ErrorBox } from "../../shared/components/UI";
import { dateLabel } from "../../shared/time";

type Occurrence = {
  id: string;
  customerName: string;
  serviceName: string;
  durationMinutes: number;
  price: number;
  date: string;
  startTime: string;
  endTime: string;
  professionalName: string;
  spaceName: string | null;
  pendingProposalCount: number;
};
type Snapshot = {
  anchorId: string;
  seriesId: string;
  timeZoneId: string;
  fingerprint: string;
  occurrences: Occurrence[];
};
type Choice = {
  bookingId: string;
  action: "" | "keep" | "propose";
  date: string;
  startTime: string;
};
type Preview = {
  anchorId: string;
  seriesId: string;
  timeZoneId: string;
  fingerprint: string;
  canCreate: boolean;
  occurrences: {
    original: Occurrence;
    action: "keep" | "propose";
    proposedDate: string | null;
    proposedStartTime: string | null;
    proposedEndTime: string | null;
    expiresAtUtc: string | null;
    problemCode: string | null;
    problem: string | null;
  }[];
};
type Proposal = {
  bookingId: string;
  proposedDate: string;
  proposedStartTime: string;
  proposedEndTime: string;
  expiresAtUtc: string;
  status: string;
};
type Props = {
  api: Api;
  basePath: string;
  bookingId: string;
};
const money = new Intl.NumberFormat("pt-BR", {
  style: "currency",
  currency: "BRL",
});
const time = (value: string) => value.slice(0, 5);
const statusText: Record<string, string> = {
  Pending: "Aguardando resposta do cliente",
  Accepted: "Aceita pelo cliente",
  Rejected: "Recusada pelo cliente",
  Expired: "Prazo encerrado",
  Invalidated: "Interrompida após mudança no atendimento",
};
function original(item: Occurrence) {
  return (
    <p>
      Original: {dateLabel(item.date)} · {time(item.startTime)}–
      {time(item.endTime)} · {item.customerName} · {item.serviceName} ·{" "}
      {item.durationMinutes} min · {money.format(item.price)} ·{" "}
      {item.professionalName}
      {item.spaceName ? ` · ${item.spaceName}` : ""}.
      {item.pendingProposalCount > 0
        ? " Há registro de proposta pendente; a prévia verifica se ainda está válida."
        : ""}
    </p>
  );
}
function deadline(value: string, timeZone: string) {
  return new Intl.DateTimeFormat("pt-BR", {
    timeZone,
    dateStyle: "short",
    timeStyle: "short",
  }).format(new Date(value));
}

function Control({ api, basePath, bookingId }: Props) {
  const endpoint = `${basePath}/${bookingId}/serie/propostas`;
  const request = useRef<AbortController | null>(null);
  const [snapshot, setSnapshot] = useState<Snapshot | null>(null);
  const [choices, setChoices] = useState<Choice[]>([]);
  const [preview, setPreview] = useState<Preview | null>(null);
  const [proposals, setProposals] = useState<Proposal[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [uncertain, setUncertain] = useState(false);
  const [confirmed, setConfirmed] = useState(false);
  const [seriesUnavailable, setSeriesUnavailable] = useState(false);

  useEffect(() => {
    setSnapshot(null);
    setChoices([]);
    setPreview(null);
    setProposals([]);
    setBusy(false);
    setError("");
    setNotice("");
    setUncertain(false);
    setConfirmed(false);
    setSeriesUnavailable(false);
    return () => request.current?.abort();
  }, [api]);

  function begin() {
    request.current?.abort();
    const controller = new AbortController();
    request.current = controller;
    setBusy(true);
    setError("");
    setNotice("");
    return controller;
  }
  async function load() {
    if (busy || uncertain) return;
    const controller = begin();
    setPreview(null);
    setProposals([]);
    setSnapshot(null);
    setChoices([]);
    setSeriesUnavailable(false);
    try {
      const result = await api<Snapshot>(`${endpoint}/ocorrencias`, {
        signal: controller.signal,
      });
      if (controller.signal.aborted) return;
      setSnapshot(result);
      setChoices(
        result.occurrences.map((item) => ({
          bookingId: item.id,
          action: "",
          date: item.date,
          startTime: time(item.startTime),
        })),
      );
      setConfirmed(false);
    } catch (failure) {
      if (!controller.signal.aborted) setError(message(failure));
    } finally {
      if (!controller.signal.aborted) setBusy(false);
    }
  }
  function edit(id: string, changes: Partial<Choice>) {
    setChoices((current) =>
      current.map((item) =>
        item.bookingId === id ? { ...item, ...changes } : item,
      ),
    );
    setPreview(null);
    setProposals([]);
    setError("");
    setNotice("");
  }
  const ready =
    choices.length > 0 &&
    choices.every(
      (item) =>
        item.action === "keep" ||
        (item.action === "propose" && item.date && item.startTime),
    ) &&
    choices.some((item) => item.action === "propose");
  function payload() {
    return choices.map((item) => ({
      bookingId: item.bookingId,
      action: item.action,
      ...(item.action === "propose"
        ? { date: item.date, startTime: item.startTime }
        : {}),
    }));
  }
  function failed(failure: unknown, writing: boolean) {
    setPreview(null);
    if (writing && (!(failure instanceof ApiError) || failure.uncertain)) {
      setUncertain(true);
      setError(uncertainMessage);
    } else {
      setError(
        message(failure) +
          (failure instanceof ApiError && failure.status === 409
            ? " Consulte uma nova prévia antes de criar propostas."
            : ""),
      );
    }
  }
  async function consult(event: FormEvent) {
    event.preventDefault();
    if (!ready || busy || uncertain || confirmed) return;
    const controller = begin();
    setPreview(null);
    try {
      const result = await api<Preview>(`${endpoint}/previa`, {
        ...json("POST", { occurrences: payload() }),
        signal: controller.signal,
      });
      if (!controller.signal.aborted) setPreview(result);
    } catch (failure) {
      if (!controller.signal.aborted) failed(failure, false);
    } finally {
      if (!controller.signal.aborted) setBusy(false);
    }
  }
  async function confirm() {
    if (!preview?.canCreate || busy || uncertain || confirmed) return;
    const controller = begin();
    try {
      const result = await api<{ proposals: Proposal[]; keptIds: string[] }>(
        endpoint,
        {
          ...json("POST", {
            occurrences: payload(),
            fingerprint: preview.fingerprint,
          }),
          signal: controller.signal,
        },
      );
      if (controller.signal.aborted) return;
      setPreview(null);
      setProposals(result.proposals);
      setConfirmed(true);
      setNotice(
        "Propostas criadas. Cada cliente decide cada atendimento separadamente; os horários originais permanecem confirmados.",
      );
    } catch (failure) {
      if (!controller.signal.aborted) failed(failure, true);
    } finally {
      if (!controller.signal.aborted) setBusy(false);
    }
  }
  async function review() {
    if (busy || !snapshot) return;
    const controller = begin();
    setPreview(null);
    try {
      let current: Snapshot | null = null;
      try {
        current = await api<Snapshot>(`${endpoint}/ocorrencias`, {
          signal: controller.signal,
        });
      } catch (failure) {
        if (!(failure instanceof ApiError) || failure.status !== 409)
          throw failure;
      }
      const ids = Array.from(
        new Set([
          ...snapshot.occurrences.map((item) => item.id),
          ...(current?.occurrences.map((item) => item.id) ?? []),
        ]),
      );
      const results = await Promise.all(
        ids.map((id) =>
          api<{ proposal: Proposal | null }>(`${basePath}/${id}/propostas`, {
            signal: controller.signal,
          }),
        ),
      );
      if (controller.signal.aborted) return;
      if (current) setSnapshot(current);
      setProposals(
        results.flatMap((item) => (item.proposal ? [item.proposal] : [])),
      );
      setUncertain(false);
      setConfirmed(true);
      setSeriesUnavailable(current === null);
      setNotice(
        current
          ? "Situação consultada. Confira as propostas de cada atendimento; nenhum horário original é alterado sem o aceite individual."
          : "Propostas individuais consultadas. A série não está disponível para um novo lote; confira o calendário atualizado. Nenhuma nova proposta foi enviada.",
      );
    } catch (failure) {
      if (!controller.signal.aborted) setError(message(failure));
    } finally {
      if (!controller.signal.aborted) setBusy(false);
    }
  }
  function close() {
    request.current?.abort();
    setSnapshot(null);
    setChoices([]);
    setPreview(null);
    setProposals([]);
    setError("");
    setNotice("");
    setConfirmed(false);
    setSeriesUnavailable(false);
  }

  return (
    <div className="series-cancellation-control">
      {!snapshot ? (
        <button
          type="button"
          className="button secondary"
          disabled={busy || uncertain}
          onClick={() => void load()}
        >
          {busy
            ? "Carregando ocorrências…"
            : "Propor mudanças neste e nos próximos"}
        </button>
      ) : (
        <div
          className="panel"
          role="region"
          aria-label="Ocorrências futuras da série"
        >
          <h3>Revisar {snapshot.occurrences.length} atendimento(s)</h3>
          {seriesUnavailable ? (
            <p>
              Os dados abaixo são da última consulta das ocorrências. Eles não
              confirmam o estado atual dos atendimentos. Esta tela permite
              somente conferir as propostas individuais ou voltar ao calendário.
              Horários no fuso {snapshot.timeZoneId}.
            </p>
          ) : (
            <p>
              Escolha uma ação para cada ocorrência. Os horários originais
              continuam confirmados; cada proposta exige aceite individual do
              cliente. Datas anteriores e atendimentos encerrados permanecem no
              histórico. Horários no fuso {snapshot.timeZoneId}.
            </p>
          )}
          <form
            className="series-builder"
            onSubmit={(event) => void consult(event)}
          >
            {snapshot.occurrences.map((item, index) => {
              const choice = choices.find(
                (selected) => selected.bookingId === item.id,
              );
              return (
                <fieldset
                  key={item.id}
                  disabled={busy || uncertain || confirmed}
                  style={{ minWidth: 0 }}
                >
                  <legend>Ocorrência {index + 1}</legend>
                  {original(item)}
                  <label>
                    Decisão da ocorrência {index + 1}
                    <select
                      required
                      aria-label={`Decisão da ocorrência ${index + 1}`}
                      value={choice?.action || ""}
                      onChange={(event) =>
                        edit(item.id, {
                          action: event.target.value as Choice["action"],
                        })
                      }
                    >
                      <option value="">Escolha uma ação</option>
                      <option value="keep">Manter horário atual</option>
                      <option value="propose">Propor outro horário</option>
                    </select>
                  </label>
                  {choice?.action === "propose" ? (
                    <>
                      <label>
                        Nova data da ocorrência {index + 1}
                        <input
                          type="date"
                          required
                          value={choice.date}
                          onChange={(event) =>
                            edit(item.id, { date: event.target.value })
                          }
                        />
                      </label>
                      <label>
                        Novo início da ocorrência {index + 1}
                        <input
                          type="time"
                          required
                          value={choice.startTime}
                          onChange={(event) =>
                            edit(item.id, { startTime: event.target.value })
                          }
                        />
                      </label>
                    </>
                  ) : null}
                </fieldset>
              );
            })}
            <button
              className="button"
              disabled={!ready || busy || uncertain || confirmed}
            >
              {busy ? "Consultando…" : "Consultar prévia das propostas"}
            </button>
          </form>
          {preview ? (
            <div role="region" aria-label="Prévia das propostas da série">
              <h3>Conferir propostas antes de criar</h3>
              <p>
                Horários no fuso {preview.timeZoneId}. Criar propostas preserva
                os atendimentos originais até cada aceite.
              </p>
              <ul>
                {preview.occurrences.map((item) => (
                  <li key={item.original.id}>
                    {original(item.original)}
                    {item.action === "keep" ? (
                      <p>Manter horário atual.</p>
                    ) : (
                      <>
                        {item.proposedDate &&
                        item.proposedStartTime &&
                        item.proposedEndTime ? (
                          <p>
                            Alternativa: {dateLabel(item.proposedDate)} ·{" "}
                            {time(item.proposedStartTime)}–
                            {time(item.proposedEndTime)}.
                          </p>
                        ) : null}
                        {item.expiresAtUtc ? (
                          <p>
                            Prazo para este cliente decidir:{" "}
                            {deadline(item.expiresAtUtc, preview.timeZoneId)}.
                          </p>
                        ) : null}
                      </>
                    )}
                    {item.problem ? <p role="alert">{item.problem}</p> : null}
                  </li>
                ))}
              </ul>
              {!preview.canCreate ? (
                <p>
                  Resolva os problemas e consulte novamente. Nenhuma proposta
                  foi criada.
                </p>
              ) : (
                <button
                  type="button"
                  className="button"
                  disabled={busy || uncertain || confirmed}
                  onClick={() => void confirm()}
                >
                  {busy ? "Criando propostas…" : "Criar propostas da série"}
                </button>
              )}
            </div>
          ) : null}
          {notice ? <p role="status">{notice}</p> : null}
          {proposals.length > 0 ? (
            <ul aria-label="Propostas consultadas da série">
              {proposals.map((item) => (
                <li key={item.bookingId}>
                  {statusText[item.status] || item.status} ·{" "}
                  {dateLabel(item.proposedDate)} ·{" "}
                  {time(item.proposedStartTime)}–{time(item.proposedEndTime)} ·
                  Prazo: {deadline(item.expiresAtUtc, snapshot.timeZoneId)}.
                </li>
              ))}
            </ul>
          ) : null}
          {uncertain || confirmed ? (
            <button
              type="button"
              className="button secondary"
              disabled={busy}
              onClick={() => void review()}
            >
              Conferir propostas atualizadas
            </button>
          ) : (
            <button
              type="button"
              className="button secondary"
              disabled={busy}
              onClick={() => void load()}
            >
              Atualizar ocorrências
            </button>
          )}
          <button
            type="button"
            className="button secondary"
            disabled={busy || uncertain}
            onClick={close}
          >
            Voltar
          </button>
        </div>
      )}
      {error ? <ErrorBox>{error}</ErrorBox> : null}
    </div>
  );
}

export default function SeriesProposalControl(props: Props) {
  return <Control key={`${props.basePath}:${props.bookingId}`} {...props} />;
}

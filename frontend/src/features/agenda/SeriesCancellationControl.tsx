import { useEffect, useRef, useState } from "react";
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
type Preview = {
  fingerprint: string;
  timeZoneId: string;
  occurrences: Occurrence[];
};
type Props = {
  api: Api;
  basePath: string;
  bookingId: string;
  onChanged: () => void;
};
const money = new Intl.NumberFormat("pt-BR", {
  style: "currency",
  currency: "BRL",
});

function Control({ api, basePath, bookingId, onChanged }: Props) {
  const endpoint = `${basePath}/${bookingId}/serie/cancelamento`;
  const request = useRef<AbortController | null>(null);
  const [preview, setPreview] = useState<Preview | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [uncertain, setUncertain] = useState(false);
  useEffect(() => {
    setPreview(null);
    setBusy(false);
    setError("");
    setUncertain(false);
    return () => request.current?.abort();
  }, [api]);

  async function load() {
    request.current?.abort();
    const controller = new AbortController();
    request.current = controller;
    setBusy(true);
    setError("");
    setPreview(null);
    try {
      const result = await api<Preview>(`${endpoint}/previa`, {
        signal: controller.signal,
      });
      if (!controller.signal.aborted) setPreview(result);
    } catch (failure) {
      if (!controller.signal.aborted) setError(message(failure));
    } finally {
      if (!controller.signal.aborted) setBusy(false);
    }
  }

  async function confirm() {
    if (!preview || busy || uncertain) return;
    const controller = new AbortController();
    request.current = controller;
    setBusy(true);
    setError("");
    try {
      await api(endpoint, {
        ...json("POST", { fingerprint: preview.fingerprint }),
        signal: controller.signal,
      });
      if (!controller.signal.aborted) onChanged();
    } catch (failure) {
      if (controller.signal.aborted) return;
      setPreview(null);
      if (!(failure instanceof ApiError) || failure.uncertain) {
        setUncertain(true);
        setError(uncertainMessage);
      } else setError(message(failure));
    } finally {
      if (!controller.signal.aborted) setBusy(false);
    }
  }

  return (
    <div className="series-cancellation-control">
      {!preview ? (
        <button
          type="button"
          className="button secondary"
          disabled={busy || uncertain}
          onClick={() => void load()}
        >
          {busy ? "Carregando prévia…" : "Cancelar este e os próximos"}
        </button>
      ) : (
        <div
          className="panel"
          role="region"
          aria-label="Prévia do cancelamento da série"
        >
          <h3>Cancelar {preview.occurrences.length} atendimento(s)</h3>
          <p>
            Este atendimento e os próximos agendados serão cancelados.
            Atendimentos anteriores e encerrados permanecem no histórico.
            Horários no fuso {preview.timeZoneId}.
          </p>
          <ul>
            {preview.occurrences.map((item) => (
              <li key={item.id}>
                {dateLabel(item.date)} · {item.startTime.slice(0, 5)}–
                {item.endTime.slice(0, 5)} · {item.customerName} ·{" "}
                {item.serviceName} · {item.durationMinutes} min ·{" "}
                {money.format(item.price)} · {item.professionalName}
                {item.spaceName ? ` · ${item.spaceName}` : ""}
                {item.pendingProposalCount > 0
                  ? " · A proposta pendente será interrompida."
                  : ""}
              </li>
            ))}
          </ul>
          <button
            type="button"
            className="button"
            disabled={busy}
            onClick={() => void confirm()}
          >
            {busy ? "Cancelando…" : "Confirmar cancelamento da série"}
          </button>
          <button
            type="button"
            className="button secondary"
            disabled={busy}
            onClick={() => setPreview(null)}
          >
            Voltar
          </button>
        </div>
      )}
      {error ? <ErrorBox>{error}</ErrorBox> : null}
      {uncertain ? (
        <button type="button" className="button secondary" onClick={onChanged}>
          Conferir calendário atualizado
        </button>
      ) : null}
    </div>
  );
}

export default function SeriesCancellationControl(props: Props) {
  // Uma navegação ou troca de sessão descarta a prévia e aborta respostas antigas.
  return <Control key={`${props.basePath}:${props.bookingId}`} {...props} />;
}

import { useEffect, useRef, useState } from "react";
import { json, message, useQuery } from "../api";
import type { Api } from "../api";
import { dateLabel } from "../time";
import { ErrorBox } from "./UI";

export type AssistantDraft = {
  clienteId: string | null;
  servicoId: string | null;
  prestadorId: string | null;
  data: string | null;
  periodo: string | null;
};
type Result = {
  rascunho: AssistantDraft;
  avisos: string[];
  horarios: { horaInicio: string; horaFim: string }[];
  fusoHorario: string;
};

export default function BookingAssistant({
  api,
  apply,
}: {
  api: Api;
  apply: (draft: AssistantDraft) => void;
}) {
  const status = useQuery<{ disponivel: boolean; modo: string }>(
    "assistant-status",
    (signal) => api("/api/assistente/status", { signal }),
  );
  const [text, setText] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [result, setResult] = useState<Result | null>(null);
  const request = useRef<AbortController | null>(null);
  useEffect(() => () => request.current?.abort(), []);

  async function interpret() {
    if (busy || text.trim().length < 3) return;
    const abort = new AbortController();
    request.current = abort;
    setBusy(true);
    setError("");
    setResult(null);
    try {
      const response = await api<Result>("/api/assistente/interpretar", {
        ...json("POST", { pedido: text.trim() }),
        signal: abort.signal,
      });
      if (
        !response?.rascunho ||
        !Array.isArray(response.avisos) ||
        !Array.isArray(response.horarios)
      )
        throw new Error(
          "Não foi possível interpretar o pedido. Continue pelo formulário.",
        );
      if (!abort.signal.aborted) setResult(response);
    } catch (e) {
      if (!abort.signal.aborted) setError(message(e));
    } finally {
      if (!abort.signal.aborted) setBusy(false);
    }
  }

  if (status.loading || status.error || !status.data?.disponivel) return null;
  return (
    <details className="booking-assistant">
      <summary>Agendar com ajuda da IA</summary>
      <div className="assistant-content">
        <p>
          Descreva um atendimento. A IA local ajuda a preencher; você revisa e
          confirma.
        </p>
        <label htmlFor="assistant-request">O que você quer agendar?</label>
        <textarea
          id="assistant-request"
          rows={3}
          maxLength={800}
          value={text}
          disabled={busy}
          placeholder="Ex.: corte amanhã à tarde com João para Maria"
          onChange={(e) => {
            setText(e.target.value);
            setResult(null);
            setError("");
          }}
        />
        <div className="assistant-actions">
          <small>{text.length}/800 caracteres · Processamento local</small>
          <button
            type="button"
            className="button secondary"
            disabled={busy || text.trim().length < 3}
            onClick={interpret}
          >
            {busy ? "Interpretando pedido…" : "Buscar sugestões"}
          </button>
        </div>
        <div aria-live="polite" aria-busy={busy}>
          {busy ? (
            <p>
              A primeira consulta pode levar um pouco mais de tempo para
              carregar o modelo.
            </p>
          ) : null}
          <ErrorBox>{error}</ErrorBox>
          {result ? (
            <div className="assistant-result">
              {result.rascunho.data ? (
                <p>
                  <strong>{dateLabel(result.rascunho.data)}</strong>
                </p>
              ) : null}
              {result.horarios.length ? (
                <p>
                  Horários livres consultados:{" "}
                  {result.horarios
                    .map((slot) => `${slot.horaInicio}–${slot.horaFim}`)
                    .join(", ")}
                  .
                </p>
              ) : null}
              <ul>
                {result.avisos.map((notice) => (
                  <li key={notice}>{notice}</li>
                ))}
              </ul>
              {result.rascunho.clienteId ||
              result.rascunho.servicoId ||
              result.rascunho.data ? (
                <button
                  type="button"
                  className="button secondary"
                  onClick={() => {
                    apply(result.rascunho);
                    setResult(null);
                  }}
                >
                  Preencher formulário para revisão
                </button>
              ) : null}
            </div>
          ) : null}
        </div>
      </div>
    </details>
  );
}

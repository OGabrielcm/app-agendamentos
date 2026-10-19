import { useEffect, useRef, useState } from "react";
import type { Api } from "../../shared/api";
import { json, message } from "../../shared/api";
import { dateLabel } from "../../shared/time";
import { ErrorBox } from "../../shared/components/UI";

type Result = {
  timeZoneId: string;
  queriedAt: string;
  lines: { reference: string; text: string }[];
};

export default function AgendaAssistant({
  api,
  from,
  to,
}: {
  api: Api;
  from: string;
  to: string;
}) {
  const [intent, setIntent] = useState("ResumoAgenda");
  const [start, setStart] = useState("");
  const [end, setEnd] = useState("");
  const [minutes, setMinutes] = useState("30");
  const [result, setResult] = useState<Result>();
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const abort = useRef<AbortController | null>(null);
  useEffect(() => {
    abort.current?.abort();
    setResult(undefined);
    setError("");
    setBusy(false);
    return () => abort.current?.abort();
  }, [api, from, to, intent, start, end, minutes]);

  async function query(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    abort.current?.abort();
    const request = new AbortController();
    abort.current = request;
    setBusy(true);
    setError("");
    setResult(undefined);
    try {
      const response = await api<Result>("/api/v2/assistente/minha-agenda", {
        ...json("POST", {
          intent,
          from,
          to,
          ...(intent === "PeriodosLivres"
            ? {
                windowStart: start,
                windowEnd: end,
                minimumMinutes: Number(minutes),
              }
            : {}),
        }),
        signal: request.signal,
      });
      if (!request.signal.aborted) setResult(response);
    } catch (failure) {
      if (!request.signal.aborted) setError(message(failure));
    } finally {
      if (!request.signal.aborted) setBusy(false);
    }
  }

  return (
    <section className="panel" aria-label="Assistente local da agenda">
      <h2>Assistente local da agenda</h2>
      <p>
        Consulte um resumo dos seus atendimentos ou lacunas para sua atuação
        particular de {dateLabel(from)} a {dateLabel(to)}. A consulta não altera
        atendimentos.
      </p>
      <form onSubmit={query}>
        <div className="context-calendar-toolbar">
          <label>
            Consulta da IA
            <select
              value={intent}
              onChange={(event) => setIntent(event.target.value)}
            >
              <option value="ResumoAgenda">Resumo da minha agenda</option>
              <option value="PeriodosLivres">
                Lacunas para atuação particular
              </option>
            </select>
          </label>
          {intent === "PeriodosLivres" ? (
            <>
              <label>
                Início da janela diária
                <input
                  type="time"
                  required
                  step="60"
                  value={start}
                  onChange={(event) => setStart(event.target.value)}
                />
              </label>
              <label>
                Fim da janela diária
                <input
                  type="time"
                  required
                  step="60"
                  value={end}
                  onChange={(event) => setEnd(event.target.value)}
                />
              </label>
              <label>
                Duração mínima em minutos
                <input
                  type="number"
                  required
                  min="1"
                  max="1439"
                  value={minutes}
                  onChange={(event) => setMinutes(event.target.value)}
                />
              </label>
            </>
          ) : null}
          <button className="button" type="submit" disabled={busy}>
            {busy ? "Consultando IA local…" : "Consultar IA local"}
          </button>
        </div>
      </form>
      <p>
        A IA precisa estar disponível nesta instalação. As lacunas consideram
        bloqueios e propostas temporárias; a marcação continua sujeita às
        validações da agenda.
      </p>
      {error ? <ErrorBox>{error}</ErrorBox> : null}
      {result ? (
        <div role="status" aria-live="polite">
          <p>
            Consulta em{" "}
            {new Date(result.queriedAt).toLocaleString("pt-BR", {
              timeZone: result.timeZoneId,
            })}{" "}
            ({result.timeZoneId}). Atualize se a agenda mudar.
          </p>
          <ul>
            {result.lines.map((line) => (
              <li key={line.reference}>{line.text}</li>
            ))}
          </ul>
        </div>
      ) : null}
    </section>
  );
}

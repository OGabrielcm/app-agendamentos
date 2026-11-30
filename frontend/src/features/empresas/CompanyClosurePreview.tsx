import { useEffect, useRef, useState } from "react";
import type { FormEvent } from "react";
import type { Api } from "../../shared/api";
import { message } from "../../shared/api";
import { ErrorBox } from "../../shared/components/UI";
import { dateLabel, clock, instantLabel } from "../../shared/time";
import { reais } from "../../shared/format";

type Booking = {
  id: string;
  customerName: string;
  serviceName: string;
  durationMinutes: number;
  price: number;
  date: string;
  startTime: string;
  endTime: string;
  professionalName: string;
  spaceName: string;
  seriesId: string | null;
  seriesIndex: number | null;
  hasStarted: boolean;
};
type Proposal = {
  id: string;
  bookingId: string;
  customerName: string;
  originalDate: string;
  originalStartTime: string;
  proposedDate: string;
  proposedStartTime: string;
  proposedEndTime: string;
  professionalName: string;
  spaceName: string;
  expiresAtUtc: string;
};
type Preview = {
  companyName: string;
  date: string;
  timeZoneId: string;
  queriedAtUtc: string;
  bookings: Booking[];
  bookingProposals: Proposal[];
  incomingProposals: Proposal[];
};
function proposals(items: Proposal[]) {
  return (
    <ul>
      {items.map((item) => (
        <li key={item.id}>
          {item.customerName}: {dateLabel(item.originalDate)} às{" "}
          {clock(item.originalStartTime)} → {dateLabel(item.proposedDate)},{" "}
          {clock(item.proposedStartTime)}–{clock(item.proposedEndTime)} ·{" "}
          {item.professionalName} · {item.spaceName}
        </li>
      ))}
    </ul>
  );
}
function Panel({ api, companyId }: { api: Api; companyId: string }) {
  const [date, setDate] = useState("");
  const [preview, setPreview] = useState<Preview | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const request = useRef<AbortController | null>(null);
  useEffect(() => {
    setPreview(null);
    setBusy(false);
    setError("");
    return () => request.current?.abort();
  }, [api]);
  function changeDate(value: string) {
    request.current?.abort();
    setDate(value);
    setPreview(null);
    setBusy(false);
    setError("");
  }
  async function consult(event: FormEvent) {
    event.preventDefault();
    if (!date || busy) return;
    request.current?.abort();
    const controller = new AbortController();
    request.current = controller;
    setBusy(true);
    setError("");
    setPreview(null);
    try {
      const result = await api<Preview>(
        `/api/v2/empresas/${companyId}/fechamentos/previa?date=${date}`,
        { signal: controller.signal },
      );
      if (!controller.signal.aborted) setPreview(result);
    } catch (failure) {
      if (!controller.signal.aborted) setError(message(failure));
    } finally {
      if (!controller.signal.aborted) setBusy(false);
    }
  }
  return (
    <section
      className="panel access-panel company-closure-preview"
      aria-label="Prévia de fechamento de uma data"
    >
      <h2>Consultar impacto de uma data</h2>
      <p>
        Confira os atendimentos e propostas antes de planejar um fechamento.
        Esta consulta não fecha a data, cancela atendimentos ou envia avisos.
      </p>
      <form className="form-grid" onSubmit={(event) => void consult(event)}>
        <label>
          Data para consultar fechamento
          <input
            type="date"
            required
            value={date}
            onChange={(event) => changeDate(event.target.value)}
          />
        </label>
        <button className="button" disabled={busy || !date}>
          {busy ? "Consultando…" : "Consultar prévia da data"}
        </button>
      </form>
      {error ? <ErrorBox>{error}</ErrorBox> : null}
      {preview ? (
        <div role="region" aria-label="Impacto da data consultada">
          <p>
            {preview.companyName} · {dateLabel(preview.date)} · Fuso{" "}
            {preview.timeZoneId}. Consulta em{" "}
            {instantLabel(preview.queriedAtUtc, preview.timeZoneId)}. Atualize a
            consulta se a agenda mudar.
          </p>
          <h3>Atendimentos agendados: {preview.bookings.length}</h3>
          {preview.bookings.length ? (
            <ul>
              {preview.bookings.map((item) => (
                <li key={item.id}>
                  {clock(item.startTime)}–{clock(item.endTime)} ·{" "}
                  {item.customerName} · {item.serviceName} ·{" "}
                  {item.durationMinutes} min · {reais(item.price)} ·{" "}
                  {item.professionalName} · {item.spaceName}
                  {item.seriesId
                    ? ` · Ocorrência ${item.seriesIndex} de uma série`
                    : ""}
                  {item.hasStarted ? " · Já iniciado; permanece agendado." : ""}
                </li>
              ))}
            </ul>
          ) : (
            <p>Nenhum atendimento agendado nesta data.</p>
          )}
          <h3>
            Propostas dos atendimentos da data:{" "}
            {preview.bookingProposals.length}
          </h3>
          {preview.bookingProposals.length ? (
            proposals(preview.bookingProposals)
          ) : (
            <p>Nenhuma proposta vigente desses atendimentos.</p>
          )}
          <h3>
            Propostas entrando nesta data: {preview.incomingProposals.length}
          </h3>
          <p>
            Os atendimentos de origem permanecem na data atual até o aceite do
            cliente.
          </p>
          {preview.incomingProposals.length ? (
            proposals(preview.incomingProposals)
          ) : (
            <p>Nenhuma proposta vigente entrando nesta data.</p>
          )}
        </div>
      ) : null}
    </section>
  );
}
export default function CompanyClosurePreview(props: {
  api: Api;
  companyId: string;
}) {
  return <Panel key={props.companyId} {...props} />;
}

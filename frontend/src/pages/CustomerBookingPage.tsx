import { useState } from "react";
import {
  ApiError,
  json,
  makeApi,
  message,
  uncertainMessage,
  useQuery,
} from "../api";
import { Brand, ErrorBox, Spinner } from "../components/UI";
import { dateLabel } from "../time";

type Booking = {
  customerName: string;
  serviceName: string;
  professionalName: string;
  companyName: string | null;
  date: string;
  startTime: string;
  endTime: string;
  status: string;
  canCancel: boolean;
  lateIfCancelledNow: boolean;
  lateCancellation: boolean | null;
};

const publicApi = makeApi(null);

export default function CustomerBookingPage({ token }: { token: string }) {
  const [confirming, setConfirming] = useState(false);
  const [note, setNote] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [unknown, setUnknown] = useState(false);
  const booking = useQuery<Booking>(`customer-booking:${token}`, (signal) =>
    publicApi("/api/v2/cliente/atendimento/consultar", {
      ...json("POST", { token }),
      signal,
    }),
  );

  async function cancel() {
    if (busy || unknown || !booking.data?.canCancel) return;
    setBusy(true);
    setError("");
    try {
      await publicApi(
        "/api/v2/cliente/atendimento/cancelar",
        json("POST", { token, note }),
      );
      setConfirming(false);
      booking.reload();
    } catch (cause) {
      const uncertain = cause instanceof ApiError && cause.uncertain;
      setUnknown(uncertain);
      setError(uncertain ? uncertainMessage : message(cause));
      if (uncertain) booking.reload();
    } finally {
      setBusy(false);
    }
  }

  return (
    <main className="access-page">
      <section className="panel access-panel">
        <Brand />
        <h1>Seu atendimento</h1>
        {booking.loading ? <Spinner /> : null}
        <ErrorBox retry={booking.reload}>{booking.error}</ErrorBox>
        {booking.data ? (
          <div>
            <p>
              <strong>{booking.data.customerName}</strong> ·{" "}
              {booking.data.serviceName}
            </p>
            <p>
              {dateLabel(booking.data.date)} às{" "}
              {booking.data.startTime.slice(0, 5)}
              {" – "}
              {booking.data.endTime.slice(0, 5)}
            </p>
            <p>
              Com {booking.data.professionalName}
              {booking.data.companyName ? ` · ${booking.data.companyName}` : ""}
            </p>
            <p role="status">
              Situação:{" "}
              {booking.data.status === "Cancelado"
                ? "cancelado"
                : booking.data.status === "Agendado"
                  ? "agendado"
                  : booking.data.status.toLowerCase()}
              .
            </p>
            {booking.data.canCancel && !confirming ? (
              <button
                className="button"
                type="button"
                onClick={() => setConfirming(true)}
              >
                Cancelar atendimento
              </button>
            ) : null}
            {booking.data.canCancel && confirming ? (
              <div>
                <p>
                  {booking.data.lateIfCancelledNow
                    ? "Este cancelamento será registrado como tardio. O horário será liberado."
                    : "O horário será liberado após a confirmação."}
                </p>
                <label>
                  Mensagem para o profissional (opcional)
                  <textarea
                    value={note}
                    maxLength={500}
                    onChange={(event) => setNote(event.target.value)}
                  />
                </label>
                <button
                  className="button primary"
                  type="button"
                  disabled={busy || unknown}
                  onClick={() => void cancel()}
                >
                  {busy ? "Cancelando…" : "Confirmar cancelamento"}
                </button>{" "}
                <button
                  className="button"
                  type="button"
                  disabled={busy}
                  onClick={() => setConfirming(false)}
                >
                  Voltar
                </button>
              </div>
            ) : null}
            <ErrorBox>{error}</ErrorBox>
            {unknown ? (
              <button
                className="button"
                type="button"
                onClick={() => {
                  booking.reload();
                  setUnknown(false);
                  setError("");
                }}
              >
                Já conferi a situação
              </button>
            ) : null}
          </div>
        ) : null}
      </section>
    </main>
  );
}

import { useState } from "react";
import {
  ApiError,
  json,
  makeApi,
  message,
  uncertainMessage,
  useQuery,
} from "../../shared/api";
import { Brand, ErrorBox, Spinner } from "../../shared/components/UI";
import { dateLabel } from "../../shared/time";

type Booking = {
  customerName: string;
  serviceName: string;
  professionalName: string;
  companyName: string | null;
  spaceName: string | null;
  date: string;
  startTime: string;
  endTime: string;
  status: string;
  canCancel: boolean;
  lateIfCancelledNow: boolean;
  lateCancellation: boolean | null;
  proposal: {
    date: string;
    startTime: string;
    endTime: string;
    expiresAtUtc: string;
    professionalName: string;
    spaceName: string | null;
  } | null;
};

const publicApi = makeApi(null);

export default function CustomerBookingPage({ token }: { token: string }) {
  const [confirming, setConfirming] = useState(false);
  const [note, setNote] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [unknown, setUnknown] = useState(false);
  const [confirmingProposal, setConfirmingProposal] = useState<
    "accept" | "reject" | null
  >(null);
  const [accepted, setAccepted] = useState<Booking["proposal"]>(null);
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

  async function decideProposal(accept: boolean) {
    if (busy || unknown || !booking.data?.proposal) return;
    setBusy(true);
    setError("");
    try {
      await publicApi(
        `/api/v2/cliente/atendimento/proposta/${accept ? "aceitar" : "recusar"}`,
        json("POST", { token }),
      );
      if (accept) setAccepted(booking.data.proposal);
      else booking.reload();
      setConfirmingProposal(null);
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
        {accepted ? (
          <div role="status">
            <h2>Novo horário aceito</h2>
            <p>
              {dateLabel(accepted.date)} às {accepted.startTime.slice(0, 5)}
              {" – "}
              {accepted.endTime.slice(0, 5)}.
            </p>
            <p>
              Com {accepted.professionalName}
              {accepted.spaceName ? ` · ${accepted.spaceName}` : ""}.
            </p>
            <p>
              O link anterior foi encerrado. Peça um novo link à equipe para
              consultar o atendimento depois.
            </p>
          </div>
        ) : booking.data ? (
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
              {booking.data.spaceName ? ` · ${booking.data.spaceName}` : ""}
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
            {booking.data.proposal ? (
              <section
                className="panel access-panel"
                aria-label="Proposta de novo horário"
              >
                <h2>Proposta de novo horário</h2>
                <p>
                  A equipe propôs {dateLabel(booking.data.proposal.date)} às{" "}
                  {booking.data.proposal.startTime.slice(0, 5)}
                  {" – "}
                  {booking.data.proposal.endTime.slice(0, 5)}.
                </p>
                <p>
                  Com {booking.data.proposal.professionalName}
                  {booking.data.proposal.spaceName
                    ? ` · ${booking.data.proposal.spaceName}`
                    : ""}
                  .
                </p>
                <p>
                  Seu horário atual continua válido até você aceitar a mudança.
                </p>
                <p className="hint">
                  Responda até{" "}
                  {new Date(booking.data.proposal.expiresAtUtc).toLocaleString(
                    "pt-BR",
                  )}
                  {" (horário deste dispositivo)."}
                </p>
                {confirmingProposal ? (
                  <div>
                    <p>
                      {confirmingProposal === "accept"
                        ? "Confirma a troca para o novo horário? O link atual deixará de funcionar."
                        : "Confirma a recusa? Seu horário original permanecerá agendado."}
                    </p>
                    <button
                      className="button primary"
                      type="button"
                      disabled={busy || unknown}
                      onClick={() =>
                        void decideProposal(confirmingProposal === "accept")
                      }
                    >
                      {busy
                        ? "Registrando…"
                        : confirmingProposal === "accept"
                          ? "Confirmar novo horário"
                          : "Confirmar recusa"}
                    </button>{" "}
                    <button
                      className="button"
                      type="button"
                      disabled={busy}
                      onClick={() => setConfirmingProposal(null)}
                    >
                      Voltar
                    </button>
                  </div>
                ) : (
                  <div className="form-actions">
                    <button
                      className="button primary"
                      type="button"
                      onClick={() => setConfirmingProposal("accept")}
                    >
                      Aceitar novo horário
                    </button>
                    <button
                      className="button"
                      type="button"
                      onClick={() => setConfirmingProposal("reject")}
                    >
                      Recusar proposta
                    </button>
                  </div>
                )}
              </section>
            ) : null}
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

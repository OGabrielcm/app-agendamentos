import { useState } from "react";
import type { Api } from "../api";
import { ApiError, json, message, uncertainMessage } from "../api";
import { ErrorBox } from "./UI";

type Outcome = "concluir" | "nao-compareceu";

export default function PersonalBookingOutcome({
  api,
  bookingId,
  onChanged,
}: {
  api: Api;
  bookingId: string;
  onChanged: () => void;
}) {
  const [pending, setPending] = useState<Outcome | null>(null);
  const [busy, setBusy] = useState(false);
  const [unknown, setUnknown] = useState(false);
  const [saved, setSaved] = useState(false);
  const [error, setError] = useState("");

  async function confirm() {
    if (!pending || busy || unknown || saved) return;
    setBusy(true);
    setError("");
    try {
      await api(
        `/api/v2/particular/agendamentos/${bookingId}/${pending}`,
        json("PUT"),
      );
      setSaved(true);
      setPending(null);
      onChanged();
    } catch (cause) {
      const uncertain = cause instanceof ApiError && cause.uncertain;
      setUnknown(uncertain);
      setError(uncertain ? uncertainMessage : message(cause));
      if (uncertain) onChanged();
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="context-calendar-outcome">
      {saved ? (
        <span role="status">Resultado registrado. Atualizando…</span>
      ) : null}
      {!saved && !pending ? (
        <>
          <button
            className="button"
            type="button"
            onClick={() => setPending("concluir")}
          >
            Concluir
          </button>
          <button
            className="button"
            type="button"
            onClick={() => setPending("nao-compareceu")}
          >
            Cliente não compareceu
          </button>
        </>
      ) : null}
      {pending ? (
        <div>
          <p>
            {pending === "concluir"
              ? "Confirmar que o atendimento foi realizado? O pagamento é registrado separadamente."
              : "Confirmar que o cliente não compareceu? Esse horário continua contando no limite mensal."}
          </p>
          <button
            className="button primary"
            type="button"
            disabled={busy || unknown}
            onClick={() => void confirm()}
          >
            {busy ? "Registrando…" : "Confirmar resultado"}
          </button>{" "}
          <button
            className="button"
            type="button"
            disabled={busy}
            onClick={() => {
              setPending(null);
              setError("");
            }}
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
            onChanged();
            setUnknown(false);
            setError("");
          }}
        >
          Já conferi a agenda
        </button>
      ) : null}
    </div>
  );
}

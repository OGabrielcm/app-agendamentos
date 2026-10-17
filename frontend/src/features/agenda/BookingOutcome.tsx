import { useState } from "react";
import type { Api } from "../../shared/api";
import { ApiError, json, message, uncertainMessage } from "../../shared/api";
import { ErrorBox } from "../../shared/components/UI";

type Outcome = "concluir" | "nao-compareceu";

export default function BookingOutcome({
  api,
  basePath,
  bookingId,
  personal,
  onChanged,
}: {
  api: Api;
  basePath: string;
  bookingId: string;
  personal: boolean;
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
      await api(`${basePath}/${bookingId}/${pending}`, json("PUT"));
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
              : personal
                ? "Confirmar que o cliente não compareceu? Esse horário continua contando no limite mensal."
                : "Confirmar que o cliente não compareceu? Nenhum pagamento será registrado automaticamente."}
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

import { useState } from "react";
import type { Api } from "../../shared/api";
import { json, message } from "../../shared/api";
import { ErrorBox } from "../../shared/components/UI";

type IssuedLink = { token: string; customerName: string; mobile: string };

export default function CustomerBookingShare({
  api,
  basePath,
  bookingId,
}: {
  api: Api;
  basePath: string;
  bookingId: string;
}) {
  const [issued, setIssued] = useState<IssuedLink | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [copied, setCopied] = useState(false);
  const link = issued
    ? `${window.location.origin}${window.location.pathname}#/atendimento/${issued.token}`
    : "";
  const digits = issued?.mobile.replace(/\D/g, "") ?? "";
  const mobile =
    digits.length === 10 || digits.length === 11 ? `55${digits}` : digits;
  const whatsapp = issued
    ? `https://wa.me/${mobile}?text=${encodeURIComponent(`Olá, ${issued.customerName}! Aqui está o link do seu atendimento para consultar os dados ou cancelar, se precisar: ${link}`)}`
    : "";

  async function generate() {
    setBusy(true);
    setError("");
    setCopied(false);
    try {
      const result = await api<IssuedLink>(
        `${basePath}/${bookingId}/link-cliente`,
        json("POST"),
      );
      setIssued(result);
    } catch (cause) {
      setError(message(cause));
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="context-calendar-share">
      <button
        className="button"
        type="button"
        disabled={busy}
        onClick={() => void generate()}
      >
        {busy
          ? "Gerando…"
          : issued
            ? "Gerar outro link"
            : "Link para o cliente"}
      </button>
      {issued ? (
        <div>
          <p>
            Compartilhe com {issued.customerName}. Outro link invalida este.
          </p>
          <input aria-label="Link do atendimento" readOnly value={link} />
          <button
            className="button"
            type="button"
            onClick={() =>
              void navigator.clipboard
                .writeText(link)
                .then(() => setCopied(true))
                .catch(() =>
                  setError("Não foi possível copiar. Selecione o link acima."),
                )
            }
          >
            Copiar link
          </button>{" "}
          {mobile ? (
            <a
              className="button"
              href={whatsapp}
              target="_blank"
              rel="noreferrer"
            >
              Abrir WhatsApp
            </a>
          ) : null}
          {copied ? <span role="status">Link copiado.</span> : null}
          <p>
            O envio pelo WhatsApp é manual. Abrir a conversa não confirma o
            envio.
          </p>
        </div>
      ) : null}
      <ErrorBox>{error}</ErrorBox>
    </div>
  );
}

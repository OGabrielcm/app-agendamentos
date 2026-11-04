import { useEffect, useState } from "react";
import type { FormEvent } from "react";
import type { Api } from "../../shared/api";
import {
  ApiError,
  json,
  message,
  uncertainMessage,
  useQuery,
} from "../../shared/api";
import { ErrorBox, Spinner } from "../../shared/components/UI";

export const pixKeyPath = "/api/v2/financeiro/chave-pix";

export function pixKeyProblem(key: string) {
  const numbers = key.replace(/\D/g, "");
  const onlyDigits = /^[\d.\-/()\s+]+$/.test(key);
  if (/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(key)) return "";
  if (
    /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(key)
  )
    return "";
  if (onlyDigits && [10, 11, 12, 13, 14].includes(numbers.length)) return "";
  return "Use um CPF, CNPJ, e-mail, celular com DDD ou chave aleatória.";
}

export default function PixKeySettings({ api }: { api: Api }) {
  const stored = useQuery<{ pixKey: string | null }>("pix-key", (signal) =>
    api(pixKeyPath, { signal }),
  );
  const [value, setValue] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  useEffect(() => {
    if (stored.data) setValue(stored.data.pixKey ?? "");
  }, [stored.data]);

  async function save(event: FormEvent) {
    event.preventDefault();
    const key = value.trim();
    setNotice("");
    if (!key && !stored.data?.pixKey) {
      setError("Digite sua chave Pix para salvar.");
      return;
    }
    if (key.length > 77) {
      setError("A chave Pix pode ter até 77 caracteres.");
      return;
    }
    const invalid = key ? pixKeyProblem(key) : "";
    if (invalid) {
      setError(invalid);
      return;
    }
    setBusy(true);
    setError("");
    setNotice("");
    try {
      await api(pixKeyPath, json("PUT", { pixKey: key || null }));
      setValue(key);
      setNotice(key ? "Chave Pix salva." : "Chave Pix removida.");
      stored.reload();
    } catch (cause) {
      setError(
        cause instanceof ApiError && cause.uncertain
          ? uncertainMessage
          : message(cause),
      );
      stored.reload();
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="panel access-panel">
      <h2>Chave Pix</h2>
      <p>
        Aparece no registro de pagamento e na mensagem de cobrança que você
        envia ao cliente.
      </p>
      {stored.loading ? <Spinner /> : null}
      {stored.error ? (
        <ErrorBox retry={stored.reload}>{stored.error}</ErrorBox>
      ) : null}
      <form className="form-grid" onSubmit={(event) => void save(event)}>
        <label>
          Chave Pix
          <input
            maxLength={77}
            autoComplete="off"
            placeholder="CPF, e-mail, celular ou chave aleatória"
            value={value}
            onChange={(event) => setValue(event.target.value)}
          />
        </label>
        <button className="button primary" disabled={busy || stored.loading}>
          {busy ? "Salvando…" : "Salvar chave Pix"}
        </button>
      </form>
      <ErrorBox>{error}</ErrorBox>
      {notice ? <p role="status">{notice}</p> : null}
    </div>
  );
}

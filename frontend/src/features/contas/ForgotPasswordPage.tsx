import { useState } from "react";
import type { FormEvent } from "react";
import { ApiError, json, makeApi } from "../../shared/api";
import { ErrorBox } from "../../shared/components/UI";

const api = makeApi(null);
const genericResponse =
  "Se houver uma conta com e-mail confirmado, enviaremos um link em alguns minutos. Ele vale 30 minutos. Contas que entraram por convite e não confirmaram o e-mail recuperam o acesso com o responsável.";

export default function ForgotPasswordPage({
  onLogin,
}: {
  onLogin: () => void;
}) {
  const [email, setEmail] = useState("");
  const [busy, setBusy] = useState(false);
  const [submitted, setSubmitted] = useState(false);
  const [error, setError] = useState("");

  async function submit(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError("");
    try {
      await api(
        "/api/acesso/recuperar-senha",
        json("POST", { email: email.trim() }),
      );
      setSubmitted(true);
    } catch (cause) {
      setError(
        cause instanceof ApiError && cause.status === 429
          ? "Muitas tentativas. Tente de novo em alguns minutos."
          : cause instanceof Error
            ? cause.message
            : "Não foi possível concluir a solicitação.",
      );
    } finally {
      setBusy(false);
    }
  }

  return (
    <main className="access-page">
      <section className="panel access-panel">
        <h1>Esqueci minha senha</h1>
        {submitted ? (
          <p role="status">{genericResponse}</p>
        ) : (
          <form onSubmit={(event) => void submit(event)} className="form-grid">
            <ErrorBox>{error}</ErrorBox>
            <label>
              E-mail
              <input
                type="email"
                autoComplete="email"
                required
                maxLength={256}
                value={email}
                onChange={(event) => setEmail(event.target.value)}
                placeholder="seu@email.com"
              />
            </label>
            <button className="button primary" disabled={busy}>
              {busy ? "Enviando…" : "Enviar link"}
            </button>
          </form>
        )}
        <button
          className="text-button"
          type="button"
          onClick={onLogin}
          disabled={busy}
        >
          Voltar para entrar
        </button>
      </section>
    </main>
  );
}

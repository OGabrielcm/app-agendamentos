import { useState } from "react";
import type { FormEvent } from "react";
import { ApiError, json, makeApi, message } from "../../shared/api";
import { Brand, ErrorBox } from "../../shared/components/UI";
const api = makeApi(null);
export default function AccountAccessPage({
  onLogin,
}: {
  onLogin: () => void;
}) {
  const [token] = useState(
    () =>
      new URLSearchParams(window.location.hash.split("?")[1] || "").get(
        "token",
      ) || "",
  );
  const [companyInvitation] = useState(
    () =>
      new URLSearchParams(window.location.hash.split("?")[1] || "").get(
        "source",
      ) === "company",
  );
  const [password, setPassword] = useState("");
  const [repeat, setRepeat] = useState("");
  const [busy, setBusy] = useState(false);
  const [done, setDone] = useState(false);
  const [unknown, setUnknown] = useState(false);
  const [error, setError] = useState("");
  async function submit(event: FormEvent) {
    event.preventDefault();
    if (password !== repeat) {
      setError("As senhas precisam ser iguais.");
      return;
    }
    setBusy(true);
    setError("");
    try {
      await api(
        "/api/acesso/definir-senha",
        json("POST", { token, senha: password }),
      );
      setPassword("");
      setRepeat("");
      setDone(true);
      window.history.replaceState(null, "", "#/ativar");
    } catch (e) {
      const uncertain = e instanceof ApiError && e.uncertain;
      setUnknown(uncertain);
      setError(
        uncertain
          ? "Não foi possível confirmar o resultado. Tente entrar com a senha escolhida antes de solicitar outro link."
          : message(e),
      );
    } finally {
      setBusy(false);
    }
  }
  return (
    <main className="access-page">
      <div className="access-brand">
        <Brand />
      </div>
      <section className="panel access-panel">
        <h1>{done ? "Sua senha está pronta" : "Defina sua senha"}</h1>
        <p>
          {done
            ? "Entre com seu e-mail e a senha que acabou de escolher."
            : "Use ao menos 12 caracteres, com maiúscula, minúscula, número e símbolo."}
        </p>
        {done && companyInvitation ? (
          <p>
            Depois de entrar, abra Empresas → Convites recebidos para aceitar ou
            recusar a proposta.
          </p>
        ) : null}
        <ErrorBox>{error}</ErrorBox>
        {!done && !unknown && token ? (
          <form onSubmit={submit} className="form-grid">
            <label>
              Nova senha
              <input
                type="password"
                autoComplete="new-password"
                required
                minLength={12}
                maxLength={1024}
                value={password}
                onChange={(e) => setPassword(e.target.value)}
              />
            </label>
            <label>
              Repita a senha
              <input
                type="password"
                autoComplete="new-password"
                required
                minLength={12}
                maxLength={1024}
                value={repeat}
                onChange={(e) => setRepeat(e.target.value)}
              />
            </label>
            <button className="button primary" disabled={busy}>
              {busy ? "Definindo senha…" : "Definir senha"}
            </button>
          </form>
        ) : null}
        {!token && !done ? (
          <p>
            O link está incompleto. Solicite um novo ao responsável pela equipe.
          </p>
        ) : null}
        <button
          className="text-button"
          disabled={busy}
          onClick={async () => {
            try {
              await api("/api/auth/logout", json("POST"));
              onLogin();
            } catch (e) {
              setError(message(e));
            }
          }}
        >
          Ir para o login
        </button>
      </section>
    </main>
  );
}

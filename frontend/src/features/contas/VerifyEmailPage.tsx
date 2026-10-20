import { useEffect, useRef, useState } from "react";
import { json, makeApi } from "../../shared/api";
import { parseAuthRoute } from "./authRoute";

const api = makeApi(null);
const invalidLink =
  "Este link não é válido ou já expirou. Solicite um novo link ao responsável pela sua conta.";

export default function VerifyEmailPage({ onLogin }: { onLogin: () => void }) {
  const [result, setResult] = useState<"loading" | "verified" | "invalid">(
    "loading",
  );
  const started = useRef(false);

  useEffect(() => {
    if (started.current) return;
    started.current = true;
    const token = parseAuthRoute(window.location.hash).token;
    if (!token) {
      setResult("invalid");
      return;
    }
    void api("/api/acesso/verificar-email", json("POST", { token }))
      .then(() => {
        const current = parseAuthRoute(window.location.hash);
        if (current.path === "verificar-email" && current.token === token)
          window.history.replaceState(null, "", "#/verificar-email");
        setResult("verified");
      })
      .catch(() => setResult("invalid"));
  }, []);

  return (
    <main className="access-page">
      <section className="panel access-panel">
        <h1>Verificar e-mail</h1>
        {result === "loading" ? (
          <p role="status">Conferindo o link…</p>
        ) : result === "verified" ? (
          <p role="status">E-mail confirmado.</p>
        ) : (
          <p role="alert">{invalidLink}</p>
        )}
        {result !== "loading" ? (
          <button className="text-button" type="button" onClick={onLogin}>
            Ir para entrar
          </button>
        ) : null}
      </section>
    </main>
  );
}

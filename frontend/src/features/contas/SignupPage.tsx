import { useEffect, useState } from "react";
import type { FormEvent } from "react";
import { ApiError, json, makeApi } from "../../shared/api";
import { ErrorBox, Spinner } from "../../shared/components/UI";
import { PasswordChecklist, passwordProblem } from "./PasswordRules";

type SignupConfiguration = {
  nomeApp: string;
  aceiteVersao: string;
  avisoPrivacidadeUrl: string;
  termosUrl: string;
};

const api = makeApi(null);
const genericResponse =
  "Se esse e-mail puder ser usado, enviaremos um link de confirmação em alguns minutos. Abra o link e digite a senha que você criou. Ele vale 24 horas.";

function validConfiguration(value: SignupConfiguration) {
  return Boolean(
    value?.nomeApp &&
      value.aceiteVersao &&
      value.avisoPrivacidadeUrl &&
      value.termosUrl,
  );
}

export default function SignupPage({ onLogin }: { onLogin: () => void }) {
  const [configuration, setConfiguration] =
    useState<SignupConfiguration | null>(null);
  const [loadError, setLoadError] = useState("");
  const [name, setName] = useState("");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [repeat, setRepeat] = useState("");
  const [accepted, setAccepted] = useState(false);
  const [busy, setBusy] = useState(false);
  const [submitted, setSubmitted] = useState(false);
  const [error, setError] = useState("");

  useEffect(() => {
    const abort = new AbortController();
    void api<SignupConfiguration>("/api/acesso/cadastro/configuracao", {
      signal: abort.signal,
    })
      .then((value) => {
        if (!validConfiguration(value))
          throw new Error("Não foi possível carregar os dados do cadastro.");
        if (!abort.signal.aborted) setConfiguration(value);
      })
      .catch((cause) => {
        if (!abort.signal.aborted)
          setLoadError(
            cause instanceof Error
              ? cause.message
              : "Não foi possível carregar os dados do cadastro.",
          );
      });
    return () => abort.abort();
  }, []);

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!configuration || !accepted) return;
    if (name.trim().length < 2) {
      setError("Informe um nome com pelo menos 2 caracteres.");
      return;
    }
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email.trim())) {
      setError("Informe um e-mail válido, como seu@email.com.");
      return;
    }
    const problem = passwordProblem(password, repeat);
    if (problem) {
      setError(problem);
      return;
    }
    setBusy(true);
    setError("");
    try {
      await api(
        "/api/acesso/cadastro",
        json("POST", {
          nome: name.trim(),
          email: email.trim(),
          senha: password,
          aceiteVersao: configuration.aceiteVersao,
        }),
      );
      setPassword("");
      setRepeat("");
      setSubmitted(true);
    } catch (cause) {
      if (
        cause instanceof ApiError &&
        cause.status === 409 &&
        cause.code === "AVISO_DESATUALIZADO"
      ) {
        setAccepted(false);
        try {
          const current = await api<SignupConfiguration>(
            "/api/acesso/cadastro/configuracao",
          );
          if (!validConfiguration(current))
            throw new Error("Não foi possível carregar os dados do cadastro.");
          setConfiguration(current);
          setError(
            "O aviso de privacidade e os termos foram atualizados. Revise os textos e aceite a versão atual.",
          );
        } catch {
          setError(
            "Os textos foram atualizados. Reabra o cadastro para carregar a versão atual.",
          );
        }
        return;
      }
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
        {configuration ? (
          <h1>{configuration.nomeApp}</h1>
        ) : (
          <h1>Criar conta</h1>
        )}
        {loadError ? <ErrorBox>{loadError}</ErrorBox> : null}
        {!configuration && !loadError ? (
          <Spinner label="Carregando os dados do cadastro…" />
        ) : null}
        {configuration && submitted ? (
          <p role="status">{genericResponse}</p>
        ) : null}
        {configuration && !submitted ? (
          <>
            <p>Crie sua conta.</p>
            <ErrorBox>{error}</ErrorBox>
            <form
              onSubmit={(event) => void submit(event)}
              className="form-grid"
              noValidate
            >
              <label>
                Nome
                <input
                  type="text"
                  autoComplete="name"
                  maxLength={120}
                  value={name}
                  onChange={(event) => setName(event.target.value)}
                />
              </label>
              <label>
                E-mail
                <input
                  type="email"
                  autoComplete="email"
                  maxLength={256}
                  value={email}
                  onChange={(event) => setEmail(event.target.value)}
                  placeholder="seu@email.com"
                />
              </label>
              <label>
                Senha
                <input
                  type="password"
                  autoComplete="new-password"
                  maxLength={1024}
                  value={password}
                  onChange={(event) => setPassword(event.target.value)}
                />
              </label>
              <label>
                Repita a senha
                <input
                  type="password"
                  autoComplete="new-password"
                  maxLength={1024}
                  value={repeat}
                  onChange={(event) => setRepeat(event.target.value)}
                />
              </label>
              <PasswordChecklist password={password} repeat={repeat} />
              <label className="checkbox-row">
                <input
                  type="checkbox"
                  checked={accepted}
                  onChange={(event) => setAccepted(event.target.checked)}
                />
                <span>
                  Li e aceito o{" "}
                  <a
                    href={configuration.avisoPrivacidadeUrl}
                    target="_blank"
                    rel="noreferrer"
                  >
                    aviso de privacidade
                  </a>{" "}
                  e os{" "}
                  <a
                    href={configuration.termosUrl}
                    target="_blank"
                    rel="noreferrer"
                  >
                    termos de uso
                  </a>
                  .
                </span>
              </label>
              <button className="button primary" disabled={busy || !accepted}>
                {busy ? "Enviando…" : "Criar conta"}
              </button>
            </form>
          </>
        ) : null}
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

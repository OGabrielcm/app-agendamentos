import { useEffect, useState } from "react";
import type { FormEvent } from "react";
import { ApiError, json, makeApi, message } from "../../shared/api";
import { Brand, ErrorBox } from "../../shared/components/UI";
import { parseAuthRoute } from "./authRoute";
import { PasswordChecklist, passwordProblem } from "./PasswordRules";
const api = makeApi(null);
type SignupConfiguration = {
  aceiteVersao: string;
  avisoPrivacidadeUrl: string;
  termosUrl: string;
  nomeApp: string;
};
type SignupConfirmation = SignupConfiguration & {
  nome: string;
  senhaDefinida?: boolean;
};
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
  const [signupSource] = useState(
    () => parseAuthRoute(window.location.hash).source === "signup",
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
  const [signupConfirmation, setSignupConfirmation] =
    useState<SignupConfirmation | null>(null);
  const [signupLoading, setSignupLoading] = useState(false);
  const [signupLookupError, setSignupLookupError] = useState("");
  const [signupName, setSignupName] = useState("");
  const [signupAccepted, setSignupAccepted] = useState(false);
  useEffect(() => {
    if (!signupSource || !token) return;
    const abort = new AbortController();
    setSignupLoading(true);
    void api<SignupConfirmation>(
      "/api/acesso/cadastro/consultar",
      json("POST", { token }),
    )
      .then((value) => {
        if (
          !value?.nome ||
          !value.aceiteVersao ||
          !value.avisoPrivacidadeUrl ||
          !value.termosUrl ||
          !value.nomeApp
        )
          throw new Error("Este link não é válido ou já expirou.");
        if (!abort.signal.aborted) {
          setSignupConfirmation(value);
          setSignupName(value.nome);
        }
      })
      .catch((cause) => {
        if (!abort.signal.aborted) setSignupLookupError(message(cause));
      })
      .finally(() => {
        if (!abort.signal.aborted) setSignupLoading(false);
      });
    return () => abort.abort();
  }, [signupSource, token]);
  const confirmOnly = Boolean(
    signupSource && signupConfirmation?.senhaDefinida,
  );
  async function submit(event: FormEvent) {
    event.preventDefault();
    if (confirmOnly) {
      if (!password) {
        setError("Digite a senha que você criou no cadastro.");
        return;
      }
    } else {
      const problem = passwordProblem(password, repeat);
      if (problem) {
        setError(problem);
        return;
      }
    }
    if (
      signupSource &&
      (!signupConfirmation || (!confirmOnly && !signupAccepted))
    )
      return;
    if (signupSource && signupName.trim().length < 2) {
      setError("Informe um nome com pelo menos 2 caracteres.");
      return;
    }
    setBusy(true);
    setError("");
    try {
      await api(
        "/api/acesso/definir-senha",
        json(
          "POST",
          signupSource
            ? {
                token,
                senha: password,
                nome: confirmOnly
                  ? signupConfirmation?.nome
                  : signupName.trim(),
                aceiteVersao: signupConfirmation?.aceiteVersao,
              }
            : { token, senha: password },
        ),
      );
      setPassword("");
      setRepeat("");
      setDone(true);
      window.history.replaceState(null, "", "#/ativar");
    } catch (e) {
      if (
        signupSource &&
        e instanceof ApiError &&
        e.status === 409 &&
        e.code === "AVISO_DESATUALIZADO"
      ) {
        setSignupAccepted(false);
        try {
          const current = await api<SignupConfiguration>(
            "/api/acesso/cadastro/configuracao",
          );
          if (
            !current?.aceiteVersao ||
            !current.avisoPrivacidadeUrl ||
            !current.termosUrl ||
            !current.nomeApp
          )
            throw new Error("Não foi possível carregar os textos atuais.");
          setSignupConfirmation((previous) =>
            previous
              ? {
                  ...previous,
                  aceiteVersao: current.aceiteVersao,
                  avisoPrivacidadeUrl: current.avisoPrivacidadeUrl,
                  termosUrl: current.termosUrl,
                  nomeApp: current.nomeApp,
                }
              : previous,
          );
          setError(
            "O aviso de privacidade e os termos foram atualizados. Revise os textos e aceite a versão atual.",
          );
        } catch {
          setSignupConfirmation(null);
          setSignupLookupError(
            "Os textos foram atualizados. Reabra este link para carregar a versão atual.",
          );
          setError("");
        }
        setBusy(false);
        return;
      }
      if (e instanceof ApiError && e.code === "SENHA_NAO_CONFERE") {
        setPassword("");
        setError(
          "Essa não é a senha criada no cadastro. Confira e tente de novo, ou faça um novo cadastro para escolher outra senha.",
        );
        setBusy(false);
        return;
      }
      if (signupSource && e instanceof ApiError && e.code === "LINK_INVALIDO") {
        setSignupConfirmation(null);
        setSignupLookupError(message(e));
        setError("");
        setBusy(false);
        return;
      }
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
      {!signupSource ? (
        <div className="access-brand">
          <Brand />
        </div>
      ) : null}
      <section className="panel access-panel">
        <h1>
          {done
            ? signupSource
              ? "E-mail confirmado"
              : "Sua senha está pronta"
            : confirmOnly
              ? "Confirme seu e-mail"
              : signupSource
                ? signupConfirmation?.nomeApp || "Defina sua senha"
                : "Defina sua senha"}
        </h1>
        {!signupSource || signupConfirmation || done ? (
          <p>
            {done
              ? signupSource
                ? "Sua conta está ativa. Entre com seu e-mail e a senha que você criou."
                : "Entre com seu e-mail e a senha que acabou de escolher."
              : confirmOnly
                ? "Para ativar sua conta, digite a senha que você criou no cadastro."
                : "Crie uma senha seguindo as regras abaixo."}
          </p>
        ) : null}
        {done && companyInvitation ? (
          <p>
            Depois de entrar, abra Empresas → Convites recebidos para aceitar ou
            recusar a proposta.
          </p>
        ) : null}
        <ErrorBox>{error}</ErrorBox>
        {signupSource && signupLoading ? (
          <p role="status">Conferindo o link de cadastro…</p>
        ) : null}
        {signupSource && !signupLoading && !signupConfirmation ? (
          <p role="alert">
            {signupLookupError ||
              "Este link não é válido ou já expirou. Solicite um novo link de cadastro."}
          </p>
        ) : null}
        {!done && !unknown && token && (!signupSource || signupConfirmation) ? (
          <form onSubmit={submit} className="form-grid" noValidate>
            {signupSource && !confirmOnly ? (
              <>
                <p>
                  Confira seu nome. Ele pode ter sido digitado por outra pessoa.
                </p>
                <label>
                  Nome
                  <input
                    type="text"
                    autoComplete="name"
                    maxLength={120}
                    value={signupName}
                    onChange={(event) => setSignupName(event.target.value)}
                  />
                </label>
                <label className="checkbox-row">
                  <input
                    type="checkbox"
                    checked={signupAccepted}
                    onChange={(event) =>
                      setSignupAccepted(event.target.checked)
                    }
                  />
                  <span>
                    Li e aceito o{" "}
                    <a
                      href={signupConfirmation?.avisoPrivacidadeUrl}
                      target="_blank"
                      rel="noreferrer"
                    >
                      aviso de privacidade
                    </a>{" "}
                    e os{" "}
                    <a
                      href={signupConfirmation?.termosUrl}
                      target="_blank"
                      rel="noreferrer"
                    >
                      termos de uso
                    </a>
                    .
                  </span>
                </label>
              </>
            ) : null}
            {confirmOnly ? (
              <label>
                Senha criada no cadastro
                <input
                  type="password"
                  autoComplete="current-password"
                  maxLength={1024}
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
                />
              </label>
            ) : (
              <>
                <label>
                  Nova senha
                  <input
                    type="password"
                    autoComplete="new-password"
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
                    maxLength={1024}
                    value={repeat}
                    onChange={(e) => setRepeat(e.target.value)}
                  />
                </label>
                <PasswordChecklist password={password} repeat={repeat} />
              </>
            )}
            <button
              className="button primary"
              disabled={
                busy || (signupSource && !confirmOnly && !signupAccepted)
              }
            >
              {busy
                ? confirmOnly
                  ? "Confirmando…"
                  : "Definindo senha…"
                : confirmOnly
                  ? "Confirmar e-mail"
                  : "Definir senha"}
            </button>
          </form>
        ) : null}
        {!token && !done && !signupSource ? (
          <p>
            O link está incompleto. Solicite um novo ao responsável pela equipe.
          </p>
        ) : null}
        <button
          className="text-button"
          disabled={busy}
          onClick={async () => {
            if (signupSource) {
              onLogin();
              return;
            }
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

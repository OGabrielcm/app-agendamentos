import { useId, useState } from "react";
import type { FormEvent } from "react";
import { ApiError, json, message } from "../../shared/api";
import type { Api } from "../../shared/api";
import { ErrorBox, Icon } from "../../shared/components/UI";

const rules: [string, (value: string) => boolean][] = [
  ["Ao menos 12 caracteres", (value) => value.length >= 12],
  ["Uma letra maiúscula", (value) => /\p{Lu}/u.test(value)],
  ["Uma letra minúscula", (value) => /\p{Ll}/u.test(value)],
  ["Um número", (value) => /\p{Nd}/u.test(value)],
  ["Um símbolo, como ! @ # ou -", (value) => /[^\p{L}\p{N}]/u.test(value)],
];

function SecretField({
  label,
  value,
  change,
  autoComplete,
  autoFocus,
}: {
  label: string;
  value: string;
  change: (value: string) => void;
  autoComplete: string;
  autoFocus?: boolean;
}) {
  const id = useId();
  const [shown, setShown] = useState(false);
  return (
    <div className="pw-field">
      <label htmlFor={id}>{label}</label>
      <div className="pw-input">
        <input
          id={id}
          required
          type={shown ? "text" : "password"}
          autoComplete={autoComplete}
          autoFocus={autoFocus}
          maxLength={1024}
          value={value}
          onChange={(e) => change(e.target.value)}
        />
        <button
          type="button"
          className="pw-eye"
          aria-label={
            shown
              ? `Ocultar ${label.toLowerCase()}`
              : `Mostrar ${label.toLowerCase()}`
          }
          aria-pressed={shown}
          onClick={() => setShown(!shown)}
        >
          <Icon name={shown ? "eyeOff" : "eye"} size={18} />
        </button>
      </div>
    </div>
  );
}

export default function PasswordChange({
  api,
  logout,
}: {
  api: Api;
  logout: () => Promise<void>;
}) {
  const [open, setOpen] = useState(false);
  const [current, setCurrent] = useState("");
  const [password, setPassword] = useState("");
  const [repeat, setRepeat] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [unknown, setUnknown] = useState(false);
  const passed = rules.map(([, test]) => test(password));

  function close() {
    setOpen(false);
    setCurrent("");
    setPassword("");
    setRepeat("");
    setError("");
  }

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!current) {
      setError("Informe a senha atual.");
      return;
    }
    if (passed.includes(false)) {
      setError("A nova senha ainda não cumpre todos os requisitos.");
      return;
    }
    if (password !== repeat) {
      setError("As senhas precisam ser iguais.");
      return;
    }
    setBusy(true);
    setError("");
    try {
      await api(
        "/api/acesso/senha",
        json("PUT", { senhaAtual: current, novaSenha: password }),
      );
      setCurrent("");
      setPassword("");
      setRepeat("");
      await logout();
    } catch (e) {
      const uncertain = e instanceof ApiError && e.uncertain;
      setUnknown(uncertain);
      setError(
        uncertain
          ? "Não conseguimos confirmar a troca. Tente entrar com a nova senha antes de repetir."
          : message(e),
      );
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="panel access-panel">
      <div className="pw-head">
        <span className="pw-lock" aria-hidden="true">
          <Icon name="lock" size={18} />
        </span>
        <h2>Senha</h2>
        {open ? null : (
          <button
            type="button"
            className="button secondary"
            onClick={() => setOpen(true)}
          >
            Alterar senha
          </button>
        )}
      </div>
      {open ? (
        <form className="pw-form" onSubmit={submit} noValidate>
          <SecretField
            label="Senha atual"
            value={current}
            change={setCurrent}
            autoComplete="current-password"
            autoFocus
          />
          <SecretField
            label="Nova senha"
            value={password}
            change={setPassword}
            autoComplete="new-password"
          />
          <ul className="pw-rules" aria-label="Requisitos da nova senha">
            {rules.map(([label], index) => (
              <li key={label} className={passed[index] ? "ok" : ""}>
                <Icon name={passed[index] ? "check" : "circle"} size={16} />
                {label}
                <span className="sr-only">
                  {passed[index] ? " (cumprido)" : " (pendente)"}
                </span>
              </li>
            ))}
          </ul>
          <SecretField
            label="Repita a nova senha"
            value={repeat}
            change={setRepeat}
            autoComplete="new-password"
          />
          <p className="pw-warning">
            Ao salvar, todas as sessões são encerradas, inclusive esta, e você
            entra de novo com a nova senha.
          </p>
          <ErrorBox>{error}</ErrorBox>
          {unknown ? (
            <button
              type="button"
              className="text-button"
              onClick={() => window.location.reload()}
            >
              Conferir meu acesso
            </button>
          ) : null}
          <div className="pw-actions">
            <button className="button primary" disabled={busy || unknown}>
              {busy ? "Salvando…" : "Salvar nova senha"}
            </button>
            <button
              type="button"
              className="button secondary"
              disabled={busy}
              onClick={close}
            >
              Cancelar
            </button>
          </div>
        </form>
      ) : null}
    </div>
  );
}

import { useState } from "react";
import type { FormEvent } from "react";
import { ApiError, json, message } from "../../shared/api";
import type { Api } from "../../shared/api";
import type { User } from "../../shared/types";
import { ErrorBox } from "../../shared/components/UI";
import PersonalDataExport from "../privacidade/PersonalDataExport";
import PrivacyInventoryPreview from "../privacidade/PrivacyInventoryPreview";
import PersonalAudit from "../privacidade/PersonalAudit";
import ProfessionalPrivacyData from "../privacidade/ProfessionalPrivacyData";
import PixKeySettings from "../financeiro/PixKeySettings";
import WorkingHoursSettings from "../agenda/WorkingHoursSettings";
import { professionalMode } from "../../shared/mode";
export default function MyAccountPage({
  api,
  user,
  logout,
}: {
  api: Api;
  user: User;
  logout: () => Promise<void>;
}) {
  const [current, setCurrent] = useState("");
  const [password, setPassword] = useState("");
  const [repeat, setRepeat] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [unknown, setUnknown] = useState(false);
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
    <section className="page">
      <header className="page-header">
        <div>
          <h1>Minha conta</h1>
          <p>
            {user.nome} ·{" "}
            {user.gerenciaContas ? "Gestão de contas" : "Conta ativa"}
          </p>
        </div>
      </header>
      <div className="panel access-panel">
        <h2>Alterar senha</h2>
        <p>
          Após a alteração, entre novamente. Os acessos anteriores serão
          encerrados.
        </p>
        <form className="form-grid" onSubmit={submit}>
          <label>
            Senha atual
            <input
              required
              type="password"
              autoComplete="current-password"
              maxLength={1024}
              value={current}
              onChange={(e) => setCurrent(e.target.value)}
            />
          </label>
          <label>
            Nova senha
            <input
              required
              type="password"
              autoComplete="new-password"
              minLength={12}
              maxLength={1024}
              value={password}
              onChange={(e) => setPassword(e.target.value)}
            />
          </label>
          <label>
            Repita a nova senha
            <input
              required
              type="password"
              autoComplete="new-password"
              minLength={12}
              maxLength={1024}
              value={repeat}
              onChange={(e) => setRepeat(e.target.value)}
            />
          </label>
          <p>
            Use ao menos 12 caracteres, maiúscula, minúscula, número e símbolo.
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
          <button className="button primary" disabled={busy || unknown}>
            {busy ? "Alterando…" : "Alterar senha e entrar novamente"}
          </button>
        </form>
      </div>
      {professionalMode ? <WorkingHoursSettings api={api} /> : null}
      {professionalMode ? <PixKeySettings api={api} /> : null}
      {professionalMode ? (
        <ProfessionalPrivacyData api={api} userId={user.id} />
      ) : (
        <>
          <PersonalDataExport key={`export-${user.id}`} api={api} />
          <PrivacyInventoryPreview
            api={api}
            scope="conta"
            subjectId={user.id}
          />
          <PersonalAudit key={`audit-${user.id}`} api={api} />
        </>
      )}
    </section>
  );
}

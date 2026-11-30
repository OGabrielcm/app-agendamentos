import { useEffect, useState } from "react";
import type { Api } from "../../shared/api";
import { failureMessage, useQuery } from "../../shared/api";
import { ErrorBox, Icon } from "../../shared/components/UI";
import type { User } from "../../shared/types";
import PasswordChange from "./PasswordChange";
import PixKeySettings from "../financeiro/PixKeySettings";
import ProfessionalPrivacyData from "../privacidade/ProfessionalPrivacyData";
import { HoursTab, PlanCard, ProfileTab, ThemeSettings } from "./AccountTabs";
import { initials, profilePath } from "./accountModel";
import type { Profile, Rights } from "./accountModel";

type Tab = "perfil" | "horario" | "pagamentos" | "seguranca";
const tabs: { id: Tab; label: string }[] = [
  { id: "perfil", label: "Perfil" },
  { id: "horario", label: "Horário" },
  { id: "pagamentos", label: "Pagamentos" },
  { id: "seguranca", label: "Segurança e dados" },
];

function tabFromHash(): Tab {
  const match = /[?&]aba=([a-z]+)/.exec(window.location.hash);
  return tabs.some((item) => item.id === match?.[1])
    ? (match![1] as Tab)
    : "perfil";
}

export default function ProfessionalAccountPage({
  api,
  user,
  logout,
  renamed,
}: {
  api: Api;
  user: User;
  logout: () => Promise<void>;
  renamed: (name: string, profession: string | null) => void;
}) {
  const [tab, setTab] = useState<Tab>(() => tabFromHash());
  const [leaving, setLeaving] = useState(false);
  const [error, setError] = useState("");
  const rights = useQuery<Rights>("account-rights", (signal) =>
    api("/api/v2/particular/direitos", { signal }),
  );
  const profile = useQuery<Profile>("account-header", (signal) =>
    api(profilePath, { signal }),
  );
  useEffect(() => {
    const sync = () => setTab(tabFromHash());
    window.addEventListener("hashchange", sync);
    return () => window.removeEventListener("hashchange", sync);
  }, []);
  const choose = (next: Tab) => {
    setTab(next);
    window.history.replaceState(
      null,
      "",
      next === "perfil" ? "#/conta" : `#/conta?aba=${next}`,
    );
  };
  const plan = rights.data
    ? rights.data.state === "Paid"
      ? "Plano pago"
      : rights.data.state === "Expired"
        ? "Plano vencido"
        : "Plano gratuito"
    : "";

  return (
    <section className="page acc-page">
      <header className="acc-top">
        <span className="acc-avatar" aria-hidden="true">
          {initials(user.nome)}
        </span>
        <div>
          <h1>Minha conta</h1>
          <p>
            {user.nome}
            {profile.data?.profession ? ` · ${profile.data.profession}` : ""}
          </p>
        </div>
        {plan ? (
          <span
            className={`acc-plan ${rights.data?.state === "Paid" ? "paid" : ""}`}
          >
            {plan}
          </span>
        ) : null}
      </header>
      {user.gerenciaContas ? (
        <nav className="acc-admin" aria-labelledby="acc-admin-title">
          <h2 id="acc-admin-title">Administração</h2>
          <a href="#/contas">
            <span className="acc-admin-icon" aria-hidden="true">
              <Icon name="users" size={18} />
            </span>
            <span>
              <strong>Contas do Atendaly</strong>
              <small>Todas as contas, planos e exclusões</small>
            </span>
            <Icon name="arrow" size={18} />
          </a>
          <a href="#/operacao">
            <span className="acc-admin-icon" aria-hidden="true">
              <Icon name="clock" size={18} />
            </span>
            <span>
              <strong>Operação</strong>
              <small>Backups, verificações e histórico de alterações</small>
            </span>
            <Icon name="arrow" size={18} />
          </a>
        </nav>
      ) : null}
      <div className="pro-tabs" role="tablist" aria-label="Minha conta">
        {tabs.map((item) => (
          <button
            key={item.id}
            type="button"
            role="tab"
            id={`acc-tab-${item.id}`}
            aria-controls={`acc-panel-${item.id}`}
            aria-selected={tab === item.id}
            onClick={() => choose(item.id)}
          >
            {item.id === "seguranca" ? (
              <>
                Segurança<span className="acc-tab-extra"> e dados</span>
              </>
            ) : (
              item.label
            )}
          </button>
        ))}
      </div>
      <div
        role="tabpanel"
        id={`acc-panel-${tab}`}
        aria-labelledby={`acc-tab-${tab}`}
        className="acc-stack"
      >
        {tab === "perfil" ? (
          <>
            <ProfileTab
              api={api}
              saved={(next) => {
                renamed(next.nome, next.profession);
                profile.reload();
              }}
            />
            <ThemeSettings />
          </>
        ) : null}
        {tab === "horario" ? <HoursTab api={api} /> : null}
        {tab === "pagamentos" ? (
          <>
            {rights.error ? (
              <ErrorBox retry={rights.reload}>{rights.error}</ErrorBox>
            ) : null}
            <PlanCard api={api} rights={rights.data} />
            <PixKeySettings api={api} />
          </>
        ) : null}
        {tab === "seguranca" ? (
          <>
            <div className="panel access-panel">
              <div className="acc-head">
                <p>Sessão neste aparelho</p>
                <button
                  className="button secondary"
                  type="button"
                  disabled={leaving}
                  onClick={() => {
                    setLeaving(true);
                    setError("");
                    logout().catch((cause) => {
                      setError(failureMessage(cause));
                      setLeaving(false);
                    });
                  }}
                >
                  {leaving ? "Saindo…" : "Sair"}
                </button>
              </div>
              <ErrorBox>{error}</ErrorBox>
            </div>
            <PasswordChange api={api} logout={logout} />
            <ProfessionalPrivacyData api={api} userId={user.id} />
          </>
        ) : null}
      </div>
    </section>
  );
}

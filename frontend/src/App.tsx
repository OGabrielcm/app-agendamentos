import { useCallback, useEffect, useMemo, useState } from "react";
import type { FormEvent } from "react";
import { makeApi, json, message, useQuery } from "./api";
import type { Agenda, Booking, Session } from "./types";
import { today } from "./time";
import { Brand, ErrorBox, Icon, Spinner } from "./components/UI";
import AgendaPage from "./pages/AgendaPage";
import CatalogPage from "./pages/CatalogPage";
import AvailabilityPage from "./pages/AvailabilityPage";
const navigation = [
  { id: "agenda", label: "Agenda", icon: "calendar" },
  { id: "clientes", label: "Clientes", icon: "users" },
  { id: "prestadores", label: "Prestadores", icon: "work" },
  { id: "servicos", label: "Serviços", icon: "service" },
  { id: "disponibilidade", label: "Disponibilidade", icon: "clock" },
] as const;
export default function App() {
  const [session, setSession] = useState<Session | null>(null);
  const [reason, setReason] = useState("");
  const expire = useCallback(() => {
    setSession(null);
    setReason("Sua sessão expirou. Entre novamente para continuar.");
  }, []);
  useEffect(() => {
    if (!session) return;
    const timer = setTimeout(
      expire,
      Math.max(0, Date.parse(session.expiresAt) - Date.now()),
    );
    return () => clearTimeout(timer);
  }, [session, expire]);
  if (!session)
    return (
      <Login
        reason={reason}
        loggedIn={(value) => {
          setReason("");
          setSession(value);
        }}
      />
    );
  return (
    <Workspace
      key={session.accessToken}
      session={session}
      expire={expire}
      logout={() => {
        setSession(null);
        setReason("Você saiu com segurança.");
      }}
    />
  );
}
function Login({
  reason,
  loggedIn,
}: {
  reason: string;
  loggedIn: (session: Session) => void;
}) {
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  async function submit(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError("");
    try {
      const result = await makeApi(null)<Session>(
        "/api/auth/login",
        json("POST", { email: email.trim(), senha: password }),
      );
      if (
        !result?.accessToken ||
        !["Atendente", "Prestador"].includes(result.usuario?.papel) ||
        !Number.isFinite(Date.parse(result.expiresAt))
      )
        throw new Error("Não foi possível iniciar a sessão.");
      setPassword("");
      loggedIn(result);
    } catch (e) {
      setError(message(e));
    } finally {
      setBusy(false);
    }
  }
  return (
    <main className="login-page">
      <section className="login-story">
        <Brand />
        <div className="story-copy">
          <span className="eyebrow">MAIS CLAREZA. MENOS CORRERIA.</span>
          <h1>
            Seu tempo,
            <br />
            bem cuidado.
          </h1>
          <p>
            Uma agenda simples para organizar os atendimentos e deixar espaço
            para o que importa: as pessoas.
          </p>
        </div>
        <div className="calendar-art" aria-hidden="true">
          <div className="art-top">
            <span>Uma semana de possibilidades</span>
            <span>↗</span>
          </div>
          <div className="art-days">
            {["S", "T", "Q", "Q", "S"].map((x, i) => (
              <span key={i}>{x}</span>
            ))}
          </div>
          <div className="art-grid">
            {Array.from({ length: 15 }, (_, i) => (
              <span
                key={i}
                className={[1, 4, 7, 8, 12].includes(i) ? "marked" : ""}
              >
                {i === 7 ? "✓" : ""}
              </span>
            ))}
          </div>
          <div className="art-tag">
            <Icon name="check" size={15} />
            Tudo no seu tempo.
          </div>
        </div>
        <footer>Agenda · Gestão de atendimentos</footer>
      </section>
      <section className="login-form-side">
        <div className="mobile-brand">
          <Brand />
        </div>
        <div className="login-form">
          <span className="eyebrow">BEM-VINDO DE VOLTA</span>
          <h2>
            Vamos organizar
            <br />o seu dia?
          </h2>
          <p>Entre com sua conta da equipe.</p>
          {reason ? (
            <div className="notice" role="status">
              {reason}
            </div>
          ) : null}
          <form onSubmit={(e) => void submit(e)}>
            <ErrorBox>{error}</ErrorBox>
            <label>
              E-mail
              <input
                type="email"
                autoComplete="username"
                required
                maxLength={256}
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                placeholder="seu@email.com"
              />
            </label>
            <label>
              Senha
              <input
                type="password"
                autoComplete="current-password"
                required
                maxLength={1024}
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                placeholder="Sua senha"
              />
            </label>
            <button className="button primary" disabled={busy}>
              {busy ? "Entrando…" : "Entrar na agenda"}
              <Icon name="arrow" size={17} />
            </button>
          </form>
          <p className="login-help">
            Precisa de acesso ou esqueceu a senha?
            <br />
            Fale com o responsável pela sua conta.
          </p>
        </div>
        <p className="login-footnote">
          Acesso exclusivo para a equipe de atendimento.
        </p>
      </section>
    </main>
  );
}
function Workspace({
  session,
  expire,
  logout,
}: {
  session: Session;
  expire: () => void;
  logout: () => void;
}) {
  const api = useMemo(
    () => makeApi(session.accessToken, expire),
    [session.accessToken, expire],
  );
  const [route, setRoute] = useState(
    window.location.hash.replace("#/", "") || "agenda",
  );
  const [toast, setToast] = useState("");
  const [cancelled, setCancelled] = useState<Booking[]>([]);
  useEffect(() => {
    const listener = () =>
      setRoute(window.location.hash.replace("#/", "") || "agenda");
    window.addEventListener("hashchange", listener);
    return () => window.removeEventListener("hashchange", listener);
  }, []);
  useEffect(() => {
    if (!toast) return;
    const timer = setTimeout(() => setToast(""), 5000);
    return () => clearTimeout(timer);
  }, [toast]);
  const office = useQuery<Agenda>("office", async (signal) => {
    const preliminary = await api<Agenda>(
      `/api/agendamentos?data=${new Date().toISOString().slice(0, 10)}`,
      { signal },
    );
    const day = today(preliminary.fusoHorario);
    return preliminary.data === day
      ? preliminary
      : api(`/api/agendamentos?data=${day}`, { signal });
  });
  const active =
    session.usuario.papel === "Prestador"
      ? "agenda"
      : navigation.some((x) => x.id === route)
        ? route
        : "agenda";
  function receiveCancelled(items: Booking[]) {
    setCancelled((previous) =>
      items.length
        ? Array.from(
            new Map([...previous, ...items].map((x) => [x.id, x])).values(),
          )
        : [],
    );
  }
  return (
    <div className="app-shell">
      <a
        className="skip-link"
        href="#main-content"
        onClick={(event) => {
          event.preventDefault();
          document.getElementById("main-content")?.focus();
        }}
      >
        Ir para o conteúdo
      </a>
      <aside className="sidebar">
        <Brand />
        <p className="nav-label">ESPAÇO DE TRABALHO</p>
        <nav aria-label="Navegação principal">
          {navigation
            .filter(
              (x) => session.usuario.papel === "Atendente" || x.id === "agenda",
            )
            .map((item) => (
              <a
                key={item.id}
                className={
                  active === item.id ? "nav-link selected" : "nav-link"
                }
                href={`#/${item.id}`}
                aria-current={active === item.id ? "page" : undefined}
              >
                <Icon name={item.icon} />
                {session.usuario.papel === "Prestador"
                  ? "Minha agenda"
                  : item.label}
                {item.id === "disponibilidade" && cancelled.length ? (
                  <span className="nav-count">{cancelled.length}</span>
                ) : null}
              </a>
            ))}
        </nav>
        <div className="sidebar-caption">
          <span>
            Um atendimento
            <br />
            de cada vez.
          </span>
          <div className="caption-line" />
        </div>
        <div className="user-card">
          <span className="avatar">
            {session.usuario.nome.slice(0, 1).toUpperCase()}
          </span>
          <div>
            <strong>{session.usuario.nome}</strong>
            <small>{session.usuario.papel}</small>
          </div>
          <button
            className="icon-button"
            aria-label="Sair"
            title="Sair"
            onClick={logout}
          >
            <Icon name="exit" />
          </button>
        </div>
      </aside>
      <div className="main-area">
        <header className="topbar">
          <span>
            <span className="status-dot" />
            Organização que acompanha você
          </span>
          <span className="topbar-account">
            {session.usuario.papel === "Atendente"
              ? "Painel de atendimento"
              : "Área do prestador"}
          </span>
        </header>
        <main id="main-content" tabIndex={-1}>
          {office.loading ? (
            <Spinner label="Preparando sua agenda…" />
          ) : office.error ? (
            <div className="page">
              <ErrorBox retry={office.reload}>{office.error}</ErrorBox>
            </div>
          ) : office.data ? (
            <>
              {active === "agenda" ? (
                <AgendaPage
                  api={api}
                  zone={office.data.fusoHorario}
                  user={session.usuario}
                  notify={setToast}
                />
              ) : active === "disponibilidade" ? (
                <AvailabilityPage
                  api={api}
                  notify={setToast}
                  cancelled={cancelled}
                  onCancelled={receiveCancelled}
                />
              ) : (
                <CatalogPage
                  key={active}
                  kind={active as "clientes" | "prestadores" | "servicos"}
                  api={api}
                  notify={setToast}
                />
              )}
            </>
          ) : null}
        </main>
        <footer className="app-footer">
          <span>Agenda · cada atendimento no seu lugar.</span>
          <span>Sua sessão é encerrada ao recarregar a página.</span>
        </footer>
      </div>
      {toast ? (
        <div className="toast" role="status">
          <Icon name="check" />
          {toast}
          <button
            className="icon-button"
            aria-label="Fechar notificação"
            onClick={() => setToast("")}
          >
            <Icon name="close" size={16} />
          </button>
        </div>
      ) : null}
    </div>
  );
}

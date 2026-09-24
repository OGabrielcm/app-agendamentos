import OperationsPage from "./pages/OperationsPage";
import AccountAccessPage from "./pages/AccountAccessPage";
import AccountsPage from "./pages/AccountsPage";
import MyAccountPage from "./pages/MyAccountPage";
import CompaniesPage from "./pages/CompaniesPage";
import ContextWorkspacePage from "./pages/ContextWorkspacePage";
import ContextCalendarPage from "./pages/ContextCalendarPage";
import CustomerBookingPage from "./pages/CustomerBookingPage";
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
  { id: "contas", label: "Contas da equipe", icon: "users" },
  { id: "conta", label: "Minha conta", icon: "users" },
  { id: "empresas", label: "Empresas", icon: "work" },
  { id: "atuacao", label: "Atuação v2", icon: "users" },
  { id: "agenda-v2", label: "Calendário v2", icon: "calendar" },
  { id: "operacao", label: "Operação", icon: "clock" },
] as const;
const publicApi = makeApi(null);
function validSession(value: Session) {
  return (
    typeof value?.accessToken === "string" &&
    value.accessToken.length > 0 &&
    ["Atendente", "Prestador"].includes(value.usuario?.papel) &&
    Number.isFinite(Date.parse(value.expiresAt))
  );
}
export default function App() {
  const [session, setSession] = useState<Session | null>(null);
  const [reason, setReason] = useState("");
  const [restoring, setRestoring] = useState(true);
  const [hash, setHash] = useState(window.location.hash);
  useEffect(() => {
    const changed = () => setHash(window.location.hash);
    window.addEventListener("hashchange", changed);
    return () => window.removeEventListener("hashchange", changed);
  }, []);
  useEffect(() => {
    if (
      window.location.hash.startsWith("#/ativar") ||
      window.location.hash.startsWith("#/atendimento/")
    ) {
      setRestoring(false);
      return;
    }
    const abort = new AbortController();
    void publicApi<Session>("/api/auth/session", { signal: abort.signal })
      .then((value) => {
        if (!abort.signal.aborted && validSession(value)) setSession(value);
      })
      .catch(() => {
        /* Sem sessão válida, o formulário de login é o próximo passo. */
      })
      .finally(() => {
        if (!abort.signal.aborted) setRestoring(false);
      });
    return () => abort.abort();
  }, []);
  const expire = useCallback(() => {
    setSession(null);
    setReason("Sua sessão expirou. Entre novamente para continuar.");
    void publicApi("/api/auth/logout", json("POST")).catch(() => {
      /* A API continua validando expiração e revogação. */
    });
  }, []);
  useEffect(() => {
    if (!session) return;
    const timer = setTimeout(
      expire,
      Math.max(0, Date.parse(session.expiresAt) - Date.now()),
    );
    return () => clearTimeout(timer);
  }, [session, expire]);
  if (hash.startsWith("#/atendimento/"))
    return <CustomerBookingPage token={hash.slice("#/atendimento/".length)} />;
  if (hash.startsWith("#/ativar"))
    return (
      <AccountAccessPage
        onLogin={() => {
          setSession(null);
          setRestoring(false);
          setReason("Entre com seu e-mail e a senha escolhida.");
          window.history.replaceState(null, "", "#/login");
          setHash("#/login");
        }}
      />
    );
  if (restoring)
    return (
      <main className="access-page">
        <Spinner label="Conferindo seu acesso…" />
      </main>
    );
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
      logout={async () => {
        await publicApi("/api/auth/logout", json("POST"));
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
      if (!validSession(result))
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
  logout: () => Promise<void>;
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
  const v2Route = ["empresas", "atuacao", "agenda-v2"].includes(route);
  const office = useQuery<Agenda>(`office:${v2Route}`, async (signal) => {
    if (v2Route) return { data: "", fusoHorario: "Etc/UTC", agendamentos: [] };
    const preliminary = await api<Agenda>(
      `/api/agendamentos?data=${new Date().toISOString().slice(0, 10)}`,
      { signal },
    );
    const day = today(preliminary.fusoHorario);
    return preliminary.data === day
      ? preliminary
      : api(`/api/agendamentos?data=${day}`, { signal });
  });
  const visibleNavigation = navigation.filter(
    (item) =>
      item.id === "conta" ||
      item.id === "empresas" ||
      item.id === "atuacao" ||
      item.id === "agenda-v2" ||
      (item.id === "contas" || item.id === "operacao"
        ? session.usuario.gerenciaContas === true
        : session.usuario.papel === "Atendente" || item.id === "agenda"),
  );
  const active = visibleNavigation.some((item) => item.id === route)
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
          {visibleNavigation.map((item) => (
            <a
              key={item.id}
              className={active === item.id ? "nav-link selected" : "nav-link"}
              href={`#/${item.id}`}
              aria-current={active === item.id ? "page" : undefined}
            >
              <Icon name={item.icon} />
              {session.usuario.papel === "Prestador" && item.id === "agenda"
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
            onClick={() =>
              void logout().catch((error) => setToast(message(error)))
            }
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
              {active === "operacao" ? (
                <OperationsPage api={api} />
              ) : active === "contas" ? (
                <AccountsPage api={api} />
              ) : active === "conta" ? (
                <MyAccountPage
                  api={api}
                  user={session.usuario}
                  logout={logout}
                />
              ) : active === "empresas" ? (
                <CompaniesPage api={api} />
              ) : active === "atuacao" ? (
                <ContextWorkspacePage api={api} />
              ) : active === "agenda-v2" ? (
                <ContextCalendarPage api={api} />
              ) : active === "agenda" ? (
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
          <span>Sua sessão dura até quatro horas. Use Sair para encerrar.</span>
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

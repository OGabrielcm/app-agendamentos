import OperationsPage from "../features/admin/OperationsPage";
import AccountAccessPage from "../features/contas/AccountAccessPage";
import CompanyOnboardingPage from "../features/empresas/CompanyOnboardingPage";
import AccountsPage from "../features/admin/AccountsPage";
import MyAccountPage from "../features/contas/MyAccountPage";
import CompaniesPage from "../features/empresas/CompaniesPage";
import ContextWorkspacePage from "../features/clientes/ContextWorkspacePage";
import ProfessionalClientsPage from "../features/clientes/ProfessionalClientsPage";
import ContextCalendarPage from "../features/agenda/ContextCalendarPage";
import ProfessionalAgendaPage from "../features/agenda/ProfessionalAgendaPage";
import CustomerBookingPage from "../features/clientes/CustomerBookingPage";
import CommunicationPage from "../features/comunicacao/CommunicationPage";
import FinancePlansPage from "../features/financeiro/FinancePlansPage";
import ProfessionalFinancePage from "../features/financeiro/ProfessionalFinancePage";
import CompanyPaidCyclesPage from "../features/admin/CompanyPaidCyclesPage";
import SignupPage from "../features/contas/SignupPage";
import ForgotPasswordPage from "../features/contas/ForgotPasswordPage";
import VerifyEmailPage from "../features/contas/VerifyEmailPage";
import { parseAuthRoute } from "../features/contas/authRoute";
import { useAuthResources } from "../features/contas/useAuthResources";
import LandingPage from "../features/publico/LandingPage";
import {
  AssistantLauncher,
  AssistantPage,
  AssistantProvider,
} from "../features/assistente/AssistantChat";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import type { FormEvent } from "react";
import { makeApi, json, message } from "../shared/api";
import type { Session } from "../shared/types";
import { Brand, ErrorBox, Icon, Spinner } from "../shared/components/UI";
import { professionalMode } from "../shared/mode";
const navigation = [
  { id: "agenda", label: "Agenda", icon: "calendar" },
  { id: "atuacao", label: "Atuação", icon: "users" },
  { id: "servicos", label: "Serviços", icon: "service" },
  { id: "empresas", label: "Empresas", icon: "work" },
  { id: "comunicacao", label: "Comunicação", icon: "clock" },
  { id: "financeiro", label: "Planos e financeiro", icon: "work" },
  { id: "assistente", label: "Assistente", icon: "chat" },
  { id: "contas", label: "Contas do Atendaly", icon: "users" },
  { id: "ciclos-pagos", label: "Ciclos pagos", icon: "work" },
  { id: "conta", label: "Minha conta", icon: "users" },
  { id: "operacao", label: "Operação", icon: "clock" },
] as const;
const adminRoutes = new Set<string>(["contas", "operacao", "ciclos-pagos"]);
const bottomNavHidden = new Set<string>(["assistente", ...adminRoutes]);
const professionalHidden = new Set<string>([
  "empresas",
  "comunicacao",
  "ciclos-pagos",
]);
function currentRoute() {
  const route = window.location.hash.replace("#/", "").split("?")[0];
  return route === "agenda-v2" ? "agenda" : route || "agenda";
}
const publicApi = makeApi(null);
function isNewAuthRoute(hash: string) {
  const { path, source } = parseAuthRoute(hash);
  return (
    path === "cadastro" ||
    path === "esqueci-senha" ||
    path === "verificar-email" ||
    (path === "ativar" && source === "signup")
  );
}
function validSession(value: Session) {
  return (
    typeof value?.accessToken === "string" &&
    value.accessToken.length > 0 &&
    typeof value.usuario?.id === "string" &&
    typeof value.usuario?.nome === "string" &&
    Number.isFinite(Date.parse(value.expiresAt))
  );
}
export default function App() {
  const [session, setSession] = useState<Session | null>(null);
  const loggingOut = useRef(false);
  const [reason, setReason] = useState("");
  const [restoring, setRestoring] = useState(true);
  const [hash, setHash] = useState(window.location.hash);
  const [authRouteRevision, setAuthRouteRevision] = useState(0);
  const authRoute = parseAuthRoute(hash);
  const authResources = useAuthResources(
    isNewAuthRoute(hash),
    authRouteRevision,
  );
  const leaveLoginRoute = useCallback(() => {
    if (parseAuthRoute(window.location.hash).path === "login") {
      window.history.replaceState(null, "", "#/agenda");
      setHash("#/agenda");
    }
  }, []);
  useEffect(() => {
    const changed = () => {
      setHash(window.location.hash);
      setAuthRouteRevision((value) => value + 1);
    };
    window.addEventListener("hashchange", changed);
    return () => window.removeEventListener("hashchange", changed);
  }, []);
  useEffect(() => {
    if (
      isNewAuthRoute(window.location.hash) ||
      window.location.hash.startsWith("#/ativar") ||
      window.location.hash.startsWith("#/convite-empresa") ||
      window.location.hash.startsWith("#/atendimento/")
    ) {
      setRestoring(false);
      return;
    }
    const abort = new AbortController();
    void publicApi<Session>("/api/auth/session", { signal: abort.signal })
      .then((value) => {
        if (!abort.signal.aborted && validSession(value)) {
          leaveLoginRoute();
          setSession(value);
        }
      })
      .catch(() => {
        /* Sem sessão válida, o formulário de login é o próximo passo. */
      })
      .finally(() => {
        if (!abort.signal.aborted) setRestoring(false);
      });
    return () => abort.abort();
  }, [leaveLoginRoute]);
  const expire = useCallback(() => {
    if (loggingOut.current) return;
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
  if (hash.startsWith("#/inicio")) return <LandingPage />;
  if (hash.startsWith("#/atendimento/"))
    return <CustomerBookingPage token={hash.slice("#/atendimento/".length)} />;
  if (hash.startsWith("#/convite-empresa")) return <CompanyOnboardingPage />;
  if (
    hash.startsWith("#/ativar") &&
    !(authRoute.path === "ativar" && authRoute.source === "signup")
  )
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
  if (isNewAuthRoute(hash)) {
    if (authResources.loading)
      return (
        <main className="access-page">
          <Spinner label="Conferindo os recursos de acesso…" />
        </main>
      );
    const signupRoute =
      authRoute.path === "cadastro" ||
      (authRoute.path === "ativar" && authRoute.source === "signup");
    const enabled =
      authResources.available &&
      (signupRoute ? authResources.cadastro : authResources.recuperacaoSenha);
    if (enabled) {
      const onLogin = () => {
        setSession(null);
        setRestoring(false);
        setReason("");
        window.history.replaceState(null, "", "#/login");
        setHash("#/login");
      };
      if (authRoute.path === "cadastro")
        return <SignupPage key={authRouteRevision} onLogin={onLogin} />;
      if (authRoute.path === "esqueci-senha")
        return <ForgotPasswordPage key={authRouteRevision} onLogin={onLogin} />;
      if (authRoute.path === "verificar-email")
        return <VerifyEmailPage key={authRouteRevision} onLogin={onLogin} />;
      return (
        <AccountAccessPage
          key={authRouteRevision}
          onLogin={() => {
            setSession(null);
            setRestoring(false);
            setReason("Entre com seu e-mail e a senha escolhida.");
            window.history.replaceState(null, "", "#/login");
            setHash("#/login");
          }}
        />
      );
    }
    return (
      <Login
        reason={reason}
        loggedIn={(value) => {
          loggingOut.current = false;
          setReason("");
          setSession(value);
          window.history.replaceState(null, "", "#/agenda");
          setHash("#/agenda");
        }}
      />
    );
  }
  if (restoring)
    return (
      <main className="access-page">
        <Spinner label="Conferindo seu acesso…" />
      </main>
    );
  if (!session && professionalMode && !reason && /^#?\/?$/.test(hash))
    return <LandingPage />;
  if (!session)
    return (
      <Login
        reason={reason}
        loggedIn={(value) => {
          loggingOut.current = false;
          setReason("");
          leaveLoginRoute();
          setSession(value);
        }}
      />
    );
  return (
    <Workspace
      key={session.accessToken}
      session={session}
      expire={expire}
      renamed={(nome) =>
        setSession((current) =>
          current
            ? { ...current, usuario: { ...current.usuario, nome } }
            : current,
        )
      }
      logout={async () => {
        loggingOut.current = true;
        try {
          await publicApi("/api/auth/logout", json("POST"));
          setSession(null);
          setReason("Você saiu com segurança.");
        } catch (error) {
          loggingOut.current = false;
          throw error;
        }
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
  const resources = useAuthResources(true, 0);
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
        <footer>Atendaly · Gestão de atendimentos</footer>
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
          <p>Entre com sua conta.</p>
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
            {resources.recuperacaoSenha ? (
              <a className="login-forgot" href="#/esqueci-senha">
                Esqueci minha senha
              </a>
            ) : null}
            <button className="button primary" disabled={busy}>
              {busy ? "Entrando…" : "Entrar na agenda"}
              <Icon name="arrow" size={17} />
            </button>
          </form>
          {resources.cadastro ? (
            <p className="login-signup">
              Não tem conta? <a href="#/cadastro">Criar conta</a>
            </p>
          ) : null}
          {resources.recuperacaoSenha ? (
            <p className="login-help">
              Entrou por convite e ainda não confirmou seu e-mail?
              <br />
              Fale com o responsável pela sua conta.
            </p>
          ) : (
            <p className="login-help">
              Precisa de acesso ou esqueceu a senha?
              <br />
              Fale com o responsável pela sua conta.
            </p>
          )}
        </div>
        <p className="login-footnote">
          {professionalMode
            ? "Atendaly · cada atendimento no seu lugar."
            : "Sua agenda particular e suas empresas em uma conta."}
        </p>
      </section>
    </main>
  );
}
function Workspace({
  session,
  expire,
  logout,
  renamed,
}: {
  session: Session;
  expire: () => void;
  logout: () => Promise<void>;
  renamed: (name: string) => void;
}) {
  const api = useMemo(
    () => makeApi(session.accessToken, expire),
    [session.accessToken, expire],
  );
  const [route, setRoute] = useState(() => currentRoute());
  const [toast, setToast] = useState("");
  const [profession, setProfession] = useState<string | null>(null);
  useEffect(() => {
    if (!professionalMode) return;
    const abort = new AbortController();
    void api<{ profession: string | null }>("/api/v2/minha-conta/perfil", {
      signal: abort.signal,
    })
      .then((value) => setProfession(value.profession))
      .catch(() => {});
    return () => abort.abort();
  }, [api]);
  useEffect(() => {
    const listener = () => setRoute(currentRoute());
    window.addEventListener("hashchange", listener);
    return () => window.removeEventListener("hashchange", listener);
  }, []);
  useEffect(() => {
    if (!toast) return;
    const timer = setTimeout(() => setToast(""), 5000);
    return () => clearTimeout(timer);
  }, [toast]);
  const visibleNavigation = navigation
    .filter(
      (item) =>
        (item.id !== "contas" &&
          item.id !== "operacao" &&
          item.id !== "ciclos-pagos") ||
        session.usuario.gerenciaContas === true,
    )
    .filter((item) =>
      professionalMode
        ? !professionalHidden.has(item.id)
        : item.id !== "servicos" && item.id !== "assistente",
    )
    .map((item) =>
      professionalMode && item.id === "atuacao"
        ? { ...item, label: "Clientes" }
        : professionalMode && item.id === "financeiro"
          ? { ...item, label: "Financeiro" }
          : item,
    );
  const active = visibleNavigation.some((item) => item.id === route)
    ? route
    : "agenda";
  // Telas de administração ficam dentro de Conta no celular, para o menu de baixo ter os mesmos 5 itens de todos.
  const bottomNavActive = adminRoutes.has(active) ? "conta" : active;
  return (
    <AssistantProvider api={api}>
      <div
        className={professionalMode ? "app-shell professional" : "app-shell"}
      >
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
                className={
                  active === item.id ? "nav-link selected" : "nav-link"
                }
                href={`#/${item.id}`}
                aria-current={active === item.id ? "page" : undefined}
              >
                <Icon name={item.icon} />
                {item.label}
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
              <small>
                {session.usuario.gerenciaContas
                  ? "Administrador"
                  : professionalMode
                    ? profession || "Profissional"
                    : "Minha atuação"}
              </small>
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
          {professionalMode ? null : (
            <header className="topbar">
              <span>
                <span className="status-dot" />
                Organização que acompanha você
              </span>
              <span className="topbar-account">
                Atuação particular e empresas
              </span>
            </header>
          )}
          <main id="main-content" tabIndex={-1}>
            {active === "ciclos-pagos" ? null : active === "assistente" ? (
              <AssistantPage />
            ) : active === "operacao" ? (
              <OperationsPage api={api} />
            ) : active === "comunicacao" ? (
              <CommunicationPage api={api} />
            ) : active === "financeiro" ? (
              professionalMode ? (
                <ProfessionalFinancePage
                  api={api}
                  actorId={session.usuario.id}
                />
              ) : (
                <FinancePlansPage api={api} actorId={session.usuario.id} />
              )
            ) : active === "contas" ? (
              <AccountsPage api={api} />
            ) : active === "conta" ? (
              <MyAccountPage
                api={api}
                user={session.usuario}
                logout={logout}
                renamed={(name, next) => {
                  renamed(name);
                  setProfession(next);
                }}
              />
            ) : active === "empresas" ? (
              <CompaniesPage api={api} userId={session.usuario.id} />
            ) : active === "servicos" ? (
              <ProfessionalClientsPage
                key="servicos"
                api={api}
                section="servicos"
              />
            ) : active === "atuacao" ? (
              professionalMode ? (
                <ProfessionalClientsPage
                  key="clientes"
                  api={api}
                  section="clientes"
                />
              ) : (
                <ContextWorkspacePage api={api} />
              )
            ) : professionalMode ? (
              <ProfessionalAgendaPage api={api} />
            ) : (
              <ContextCalendarPage api={api} actorId={session.usuario.id} />
            )}
            {session.usuario.gerenciaContas === true && !professionalMode ? (
              <div hidden={active !== "ciclos-pagos"}>
                <CompanyPaidCyclesPage api={api} />
              </div>
            ) : null}
          </main>
          {professionalMode ? null : (
            <footer className="app-footer">
              <span>Atendaly · cada atendimento no seu lugar.</span>
              <span>
                Sua sessão dura até quatro horas. Use Sair para encerrar.
              </span>
            </footer>
          )}
        </div>
        {professionalMode && active !== "assistente" ? (
          <AssistantLauncher />
        ) : null}
        {professionalMode ? (
          <nav className="bottom-nav" aria-label="Navegação no celular">
            {visibleNavigation
              .filter((item) => !bottomNavHidden.has(item.id))
              .map((item) => (
                <a
                  key={item.id}
                  className={
                    bottomNavActive === item.id ? "selected" : undefined
                  }
                  href={`#/${item.id}`}
                  aria-current={
                    active === item.id
                      ? "page"
                      : bottomNavActive === item.id
                        ? "true"
                        : undefined
                  }
                >
                  <Icon name={item.icon} />
                  {item.id === "atuacao"
                    ? "Clientes"
                    : item.id === "conta"
                      ? "Conta"
                      : item.label}
                </a>
              ))}
          </nav>
        ) : null}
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
    </AssistantProvider>
  );
}

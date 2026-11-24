import { useEffect, useState } from "react";
import { SubscribeOffer } from "../financeiro/subscribe";
import type { FormEvent } from "react";
import type { Api } from "../../shared/api";
import {
  ApiError,
  json,
  message,
  uncertainMessage,
  useQuery,
} from "../../shared/api";
import { ErrorBox, Icon, Modal, Spinner } from "../../shared/components/UI";
import {
  formatPhone,
  phoneDigits,
  phoneError,
  phonePlaceholder,
  validPhone,
} from "../../shared/phone";
import { dateLabel, today } from "../../shared/time";
import type { User } from "../../shared/types";
import { modes, useTheme, visuals } from "../../shared/theme";
import PasswordChange from "./PasswordChange";
import PixKeySettings from "../financeiro/PixKeySettings";
import WorkingHoursSettings from "../agenda/WorkingHoursSettings";
import ProfessionalPrivacyData from "../privacidade/ProfessionalPrivacyData";
import type { WorkingHours } from "../agenda/agendaModel";
import {
  bookingsPath,
  monthRange,
  workingHoursPath,
} from "../agenda/agendaModel";

type Tab = "perfil" | "horario" | "pagamentos" | "seguranca";
type Profile = {
  nome: string;
  email: string;
  whatsApp: string | null;
  profession: string | null;
};
type Rights = {
  state: "Paid" | "Free" | "Expired";
  paidCycle: { endsAtUtc: string } | null;
  monthlyBookingLimit: number | null;
};

const profilePath = "/api/v2/minha-conta/perfil";
const tabs: { id: Tab; label: string }[] = [
  { id: "perfil", label: "Perfil" },
  { id: "horario", label: "Horário" },
  { id: "pagamentos", label: "Pagamentos" },
  { id: "seguranca", label: "Segurança e dados" },
];
const professions = [
  "Cabeleireira",
  "Barbeiro",
  "Manicure",
  "Esteticista",
  "Maquiadora",
  "Diarista",
  "Cuidador(a) de idosos",
  "Personal trainer",
  "Fisioterapeuta",
  "Psicóloga",
  "Professor particular",
  "Motorista particular",
  "Boleira",
  "Fotógrafo",
];
const dayNames = [
  "Domingo",
  "Segunda",
  "Terça",
  "Quarta",
  "Quinta",
  "Sexta",
  "Sábado",
];
const order = [1, 2, 3, 4, 5, 6, 0];
const failure = (cause: unknown) =>
  cause instanceof ApiError && cause.uncertain
    ? uncertainMessage
    : message(cause);

function tabFromHash(): Tab {
  const match = /[?&]aba=([a-z]+)/.exec(window.location.hash);
  return tabs.some((item) => item.id === match?.[1])
    ? (match![1] as Tab)
    : "perfil";
}

function initials(name: string) {
  return name
    .trim()
    .split(/\s+/)
    .slice(0, 2)
    .map((part) => part[0]?.toUpperCase() ?? "")
    .join("");
}

function ProfileTab({
  api,
  saved,
}: {
  api: Api;
  saved: (profile: Profile) => void;
}) {
  const stored = useQuery<Profile>("professional-profile", (signal) =>
    api(profilePath, { signal }),
  );
  const [name, setName] = useState("");
  const [whatsApp, setWhatsApp] = useState("");
  const [profession, setProfession] = useState("");
  const [changes, setChanges] = useState<[string, string][] | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [badPhone, setBadPhone] = useState(false);
  const [notice, setNotice] = useState("");
  useEffect(() => {
    if (!stored.data) return;
    setName(stored.data.nome);
    setWhatsApp(formatPhone(stored.data.whatsApp ?? ""));
    setProfession(stored.data.profession ?? "");
  }, [stored.data]);
  const digits = phoneDigits(whatsApp);
  const storedDigits = phoneDigits(stored.data?.whatsApp ?? "");

  function review(event: FormEvent) {
    event.preventDefault();
    setError("");
    setNotice("");
    const phoneProblem = Boolean(digits) && !validPhone(whatsApp);
    setBadPhone(phoneProblem);
    if (!name.trim()) return setError("Informe seu nome.");
    if (phoneProblem) return;
    const before = stored.data;
    const list: [string, string][] = [];
    if (name.trim() !== before?.nome) list.push(["Nome", name.trim()]);
    if (digits !== storedDigits)
      list.push(["WhatsApp", digits ? formatPhone(digits) : "Sem WhatsApp"]);
    if (profession.trim() !== (before?.profession ?? ""))
      list.push(["O que você faz", profession.trim() || "Sem profissão"]);
    if (!list.length) return setNotice("Nada mudou desde o último salvamento.");
    setChanges(list);
  }

  async function save() {
    setBusy(true);
    setError("");
    try {
      const result = await api<Profile>(
        profilePath,
        json("PUT", {
          nome: name,
          whatsApp: digits || null,
          profession: profession.trim(),
        }),
      );
      saved(result);
      setChanges(null);
      setNotice("Perfil salvo.");
      stored.reload();
    } catch (cause) {
      setError(failure(cause));
      setChanges(null);
    } finally {
      setBusy(false);
    }
  }

  if (stored.loading) return <Spinner />;
  if (stored.error)
    return <ErrorBox retry={stored.reload}>{stored.error}</ErrorBox>;
  return (
    <form
      className="panel access-panel acc-form"
      onSubmit={(event) => review(event)}
      noValidate
    >
      <p>Aparece no topo do app e para os seus clientes.</p>
      <div className="acc-fields">
        <label>
          Nome
          <input
            maxLength={150}
            autoComplete="name"
            value={name}
            onChange={(event) => setName(event.target.value)}
          />
        </label>
        <label>
          E-mail de acesso
          <input value={stored.data?.email ?? ""} disabled />
        </label>
        <label>
          WhatsApp
          <input
            inputMode="numeric"
            autoComplete="tel-national"
            placeholder={phonePlaceholder}
            aria-invalid={badPhone}
            value={whatsApp}
            onChange={(event) => setWhatsApp(formatPhone(event.target.value))}
          />
          {badPhone ? <span className="pro-error">{phoneError}</span> : null}
        </label>
        <label>
          O que você faz
          <input
            maxLength={60}
            autoComplete="off"
            list="acc-professions"
            placeholder="Comece a digitar ou escreva a sua"
            value={profession}
            onChange={(event) => setProfession(event.target.value)}
          />
          <datalist id="acc-professions">
            {professions.map((item) => (
              <option key={item} value={item} />
            ))}
          </datalist>
        </label>
      </div>
      <ErrorBox>{error}</ErrorBox>
      {notice ? <p role="status">{notice}</p> : null}
      <div className="acc-actions">
        <button className="button primary" disabled={busy}>
          Salvar perfil
        </button>
      </div>
      {changes ? (
        <Modal
          title="Salvar alterações?"
          close={() => setChanges(null)}
          busy={busy}
        >
          <div className="modal-body">
            <dl className="acc-changes">
              {changes.map(([label, value]) => (
                <div key={label}>
                  <dt>{label}</dt>
                  <dd>{value}</dd>
                </div>
              ))}
            </dl>
            <ErrorBox>{error}</ErrorBox>
          </div>
          <footer className="modal-footer">
            <button
              type="button"
              className="button secondary"
              onClick={() => setChanges(null)}
              disabled={busy}
            >
              Voltar
            </button>
            <button
              type="button"
              className="button primary"
              onClick={() => void save()}
              disabled={busy}
            >
              {busy ? "Salvando…" : "Salvar"}
            </button>
          </footer>
        </Modal>
      ) : null}
    </form>
  );
}

function ThemeSettings() {
  const { visual, mode, chooseVisual, chooseMode } = useTheme();
  return (
    <section className="panel access-panel" aria-labelledby="acc-theme">
      <div className="acc-head">
        <div>
          <h2 id="acc-theme">Aparência</h2>
          <p>Vale só neste aparelho.</p>
        </div>
      </div>
      <div className="acc-appearance">
        <span id="acc-theme-visual">Tema</span>
        <div
          className="fin-seg"
          role="group"
          aria-labelledby="acc-theme-visual"
        >
          {visuals.map(([id, label]) => (
            <button
              key={id}
              type="button"
              aria-pressed={visual === id}
              onClick={() => chooseVisual(id)}
            >
              {label}
            </button>
          ))}
        </div>
        <span id="acc-theme-mode">Modo</span>
        <div className="fin-seg" role="group" aria-labelledby="acc-theme-mode">
          {modes.map(([id, label]) => (
            <button
              key={id}
              type="button"
              aria-pressed={mode === id}
              onClick={() => chooseMode(id)}
            >
              {label}
            </button>
          ))}
        </div>
      </div>
    </section>
  );
}

function HoursTab({ api }: { api: Api }) {
  const [editing, setEditing] = useState(false);
  const hours = useQuery<WorkingHours>(`account-hours:${editing}`, (signal) =>
    api(workingHoursPath, { signal }),
  );
  if (editing)
    return (
      <div className="acc-stack">
        <WorkingHoursSettings api={api} />
        <div className="acc-actions">
          <button
            className="button secondary"
            type="button"
            onClick={() => setEditing(false)}
          >
            Voltar ao resumo
          </button>
        </div>
      </div>
    );
  const rows = order.map((day) => {
    const intervals =
      hours.data?.days.find((item) => item.dayOfWeek === day)?.intervals ?? [];
    return {
      day,
      text: intervals.length
        ? intervals
            .map(
              (item) =>
                `${item.startTime.slice(0, 5)} – ${item.endTime.slice(0, 5)}`,
            )
            .join(" · ")
        : "Fechado",
    };
  });
  return (
    <div className="panel access-panel">
      <div className="acc-head">
        <p>
          Vale para todas as semanas.
          {hours.data && !hours.data.configured
            ? " Este é o padrão; ajuste ao seu ritmo."
            : ""}
        </p>
        <button
          className="button secondary"
          type="button"
          onClick={() => setEditing(true)}
        >
          Editar
        </button>
      </div>
      {hours.loading ? <Spinner /> : null}
      {hours.error ? (
        <ErrorBox retry={hours.reload}>{hours.error}</ErrorBox>
      ) : null}
      {hours.data ? (
        <dl className="acc-hours">
          {rows.map((row) => (
            <div key={row.day}>
              <dt>{dayNames[row.day]}</dt>
              <dd className={row.text === "Fechado" ? "closed" : ""}>
                {row.text}
              </dd>
            </div>
          ))}
        </dl>
      ) : null}
      <div className="acc-hours-foot">
        <p>Folga ou feriado? Bloqueie só o dia, sem mudar a semana.</p>
        <a className="button secondary" href="#/agenda?bloquear=1">
          Bloquear data específica
        </a>
      </div>
    </div>
  );
}

function PlanCard({ api, rights }: { api: Api; rights?: Rights }) {
  const zone = useQuery<{ timeZoneId: string }>("account-zone", (signal) =>
    api("/api/v2/fuso-horario", { signal }),
  );
  const current = zone.data ? today(zone.data.timeZoneId) : "";
  const range = current ? monthRange(current) : null;
  const bookings = useQuery<{ status: string }[]>(
    `account-month:${range?.from ?? ""}`,
    (signal) =>
      range
        ? api(`${bookingsPath}?from=${range.from}&to=${range.to}`, { signal })
        : Promise.resolve([]),
  );
  if (!rights || !range) return <Spinner />;
  const used = (bookings.data ?? []).filter(
    (item) => item.status !== "Cancelado",
  ).length;
  const limit = rights.monthlyBookingLimit;
  const month = dateLabel(range.from, { month: "long" });
  return (
    <section className="panel access-panel" aria-labelledby="acc-plan">
      <h2 id="acc-plan">Seu plano</h2>
      <div className="acc-tiles">
        <div>
          <span>Plano</span>
          <strong>
            {rights.state === "Paid"
              ? "Pago"
              : rights.state === "Expired"
                ? "Vencido"
                : "Gratuito"}
          </strong>
        </div>
        {rights.paidCycle ? (
          <div>
            <span>Válido até</span>
            <strong>
              {dateLabel(rights.paidCycle.endsAtUtc.slice(0, 10), {
                day: "numeric",
                month: "short",
                year: "numeric",
              })}
            </strong>
          </div>
        ) : null}
        <div>
          <span>Atendimentos em {month}</span>
          <strong>
            {bookings.loading ? "…" : used}
            {limit ? <small> de {limit}</small> : null}
          </strong>
          {limit ? (
            <i className="acc-bar">
              <i
                style={{
                  width: `${Math.min(100, Math.round((used / limit) * 100))}%`,
                }}
              />
            </i>
          ) : null}
        </div>
      </div>
      {rights.state !== "Paid" ? (
        <div className="acc-offer">
          <p>O plano pago, por R$ 50,00 por mês, libera:</p>
          <ul>
            <li>atendimentos sem limite por mês;</li>
            <li>
              o Financeiro, com pagamentos, cobrança pelo WhatsApp e recebido
              por dia.
            </li>
          </ul>
          <SubscribeOffer />
        </div>
      ) : null}
    </section>
  );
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
                      setError(failure(cause));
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

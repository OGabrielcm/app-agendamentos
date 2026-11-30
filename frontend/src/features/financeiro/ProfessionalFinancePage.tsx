import { useEffect, useRef, useState } from "react";
import { SubscribeOffer } from "./subscribe";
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
import { dateLabel, moveDay, officeStamp, today } from "../../shared/time";
import PersonalExpensesPanel from "./PersonalExpensesPanel";
import { pixKeyPath } from "./PixKeySettings";
import type { PersonalExpense, PersonalExpensePage } from "./personalExpenses";

type Amount = { cents: number; count: number };
type Item = {
  bookingId: string;
  date: string;
  startTime: string;
  customerId: string;
  customerName: string;
  customerMobile: string;
  serviceName: string;
  status: "Pago" | "AReceber" | "Agendado" | "Faltou";
  priceCents: number | null;
  paymentMethod: string | null;
  discountCents: number;
  amountCents: number | null;
  paidAtUtc: string | null;
};
type Summary = {
  from: string;
  to: string;
  received: Amount;
  receivable: Amount;
  scheduled: Amount;
  missed: Amount;
  byMethod: { method: string; cents: number; count: number }[];
  byDay: { date: string; cents: number }[];
  receivables: Item[];
  movements: Item[];
};
type Receiver = {
  receiverKind: string;
  canConfirm: boolean;
  blockingReasons: string[];
};
type Preview = {
  customerId: string;
  customerName: string;
  serviceId: string;
  serviceName: string;
  priceCents: number | null;
  receivers: Receiver[];
  blockingReasons: string[];
};
type Period = "hoje" | "semana" | "mes" | "custom";
type Tab = "painel" | "receber" | "movimentacoes";
type Filter = "todos" | Item["status"] | "Despesa";

const tabs: { id: Tab; label: string }[] = [
  { id: "painel", label: "Painel" },
  { id: "receber", label: "A receber" },
  { id: "movimentacoes", label: "Movimentações" },
];
const maxExpensePages = 20;

async function paidExpenses(api: Api, signal: AbortSignal) {
  const items: PersonalExpensePage["items"] = [];
  let cursor: string | null = null;
  for (let page = 0; page < maxExpensePages; page++) {
    const result: PersonalExpensePage = await api(
      `/api/v2/particular/despesas?status=Paid&limit=100${cursor ? `&cursor=${encodeURIComponent(cursor)}` : ""}`,
      { signal },
    );
    items.push(...result.items);
    cursor = result.nextCursor;
    if (!cursor) return items;
  }
  return null;
}

async function periodExpenses(api: Api, from: string, signal: AbortSignal) {
  const items: PersonalExpense[] = [];
  let cursor: string | null = null;
  for (let page = 0; page < maxExpensePages; page++) {
    const result: PersonalExpensePage = await api(
      `/api/v2/particular/despesas?limit=100${cursor ? `&cursor=${encodeURIComponent(cursor)}` : ""}`,
      { signal },
    );
    items.push(...result.items);
    cursor = result.nextCursor;
    const last = result.items[result.items.length - 1];
    if (!cursor || (last && last.occurrenceDate < from)) return items;
  }
  return null;
}

const methods = [
  { key: "Pix", label: "Pix", color: "#0e8a5f" },
  { key: "Credito", label: "Crédito", color: "#c77a1e" },
  { key: "Debito", label: "Débito", color: "#3d6fcf" },
  { key: "Dinheiro", label: "Dinheiro", color: "#b8487a" },
  { key: "NaoInformado", label: "Não informado", color: "#9aa39d" },
];
const methodLabel = (key: string | null) =>
  methods.find((item) => item.key === key)?.label ?? "—";
const statusLabel: Record<Item["status"], string> = {
  Pago: "Pago",
  AReceber: "A receber",
  Agendado: "Agendado",
  Faltou: "Faltou",
};
const reasonText: Record<string, string> = {
  FINANCEIRO_BLOQUEADO:
    "O Financeiro está bloqueado sem plano pago ou teste vigente.",
  PERSONAL_FINANCIAL_RIGHT_REQUIRED:
    "Registrar pagamento faz parte do plano pago.",
  FINANCIAL_SNAPSHOT_REQUIRED: "Este atendimento não tem preço registrado.",
  ZERO_PRICE_DECISION_PENDING:
    "Atendimento com preço zero não pode ser registrado.",
  BOOKING_NOT_CONCLUDED: "O atendimento ainda não foi concluído.",
};
const money = (cents: number) =>
  (cents / 100).toLocaleString("pt-BR", { style: "currency", currency: "BRL" });
const digits = (value: string) => value.replace(/\D/g, "");
const centsInput = (cents: number) =>
  cents
    ? (cents / 100).toLocaleString("pt-BR", { minimumFractionDigits: 2 })
    : "";
const shortDay = (date: string) =>
  dateLabel(date, { weekday: "short", day: "numeric", month: "short" });
const plural = (count: number, one: string, many: string) =>
  `${count} ${count === 1 ? one : many}`;

function tabFromHash(): Tab {
  const match = /[?&]aba=([a-z]+)/.exec(window.location.hash);
  if (match?.[1] === "despesas") return "movimentacoes";
  return tabs.some((item) => item.id === match?.[1])
    ? (match![1] as Tab)
    : "painel";
}

const dayMonth = (date: string) =>
  dateLabel(date, { day: "2-digit", month: "2-digit" });

function periodError(custom: { from: string; to: string }) {
  if (!custom.from || !custom.to) return "Escolha as duas datas.";
  if (custom.from > custom.to)
    return "A data inicial precisa ser antes da data final.";
  if (custom.from < "2000-01-01" || custom.to > "2099-12-31")
    return "Escolha datas entre 2000 e 2099.";
  return "";
}

function range(
  period: Period,
  current: string,
  custom: { from: string; to: string },
) {
  if (period === "custom") return custom;
  if (period === "hoje") return { from: current, to: current };
  if (period === "semana") {
    const from = moveDay(
      current,
      -((new Date(current + "T12:00:00Z").getUTCDay() + 6) % 7),
    );
    return { from, to: moveDay(from, 6) };
  }
  const from = `${current.slice(0, 8)}01`;
  const next = new Date(from + "T12:00:00Z");
  next.setUTCMonth(next.getUTCMonth() + 1);
  return { from, to: moveDay(next.toISOString().slice(0, 10), -1) };
}

function chargeMessage(item: Item, pixKey: string | null) {
  const first = item.customerName.trim().split(/\s+/)[0];
  const amount = money(item.amountCents ?? 0);
  return pixKey
    ? `Olá, ${first}! Segue a chave Pix para o pagamento de ${item.serviceName} (${shortDay(item.date)}): ${pixKey}. Valor: ${amount}. Obrigado!`
    : `Olá, ${first}! Passando para lembrar do pagamento de ${item.serviceName} (${shortDay(item.date)}). Valor: ${amount}. Obrigado!`;
}

function whatsappLink(mobile: string, text: string) {
  const phone = digits(mobile);
  const number =
    phone.length === 10 || phone.length === 11 ? `55${phone}` : phone;
  return `https://wa.me/${number}?text=${encodeURIComponent(text)}`;
}

async function copyText(text: string) {
  try {
    await navigator.clipboard.writeText(text);
    return true;
  } catch {
    return false;
  }
}

export default function ProfessionalFinancePage({
  api,
  actorId,
}: {
  api: Api;
  actorId: string;
}) {
  const zone = useQuery<{ timeZoneId: string }>("finance-zone", (signal) =>
    api("/api/v2/fuso-horario", { signal }),
  );
  const rights = useQuery<{
    state?: string;
    canCreateFinancialEntries: boolean;
    financeTrialEndsAtUtc?: string | null;
  }>("finance-rights", (signal) =>
    api("/api/v2/particular/direitos", { signal }),
  );
  const pix = useQuery<{ pixKey: string | null }>("pix-key", (signal) =>
    api(pixKeyPath, { signal }),
  );
  const zoneId = zone.data?.timeZoneId;
  const current = zoneId ? today(zoneId) : "";
  const [tab, setTab] = useState<Tab>(() => tabFromHash());
  const [period, setPeriod] = useState<Period>("mes");
  const [custom, setCustom] = useState({ from: "", to: "" });
  const customError = period === "custom" ? periodError(custom) : "";
  const { from, to } = current
    ? range(period, current, custom)
    : { from: "", to: "" };
  const summary = useQuery<Summary | null>(
    `finance-summary:${from}:${to}`,
    (signal) =>
      from && !customError
        ? api(`/api/v2/financeiro/resumo?from=${from}&to=${to}`, { signal })
        : Promise.resolve(null),
  );
  const [expenseVersion, setExpenseVersion] = useState(0);
  const showResult =
    rights.data?.canCreateFinancialEntries === true && tab === "painel";
  const expenses = useQuery(
    `finance-paid-expenses:${showResult}:${expenseVersion}`,
    (signal) =>
      showResult ? paidExpenses(api, signal) : Promise.resolve(null),
  );
  const [view, setView] = useState<"todas" | "periodo">("todas");
  const [filter, setFilter] = useState<Filter>(() =>
    /[?&]aba=despesas/.test(window.location.hash) ? "Despesa" : "todos",
  );
  const [registering, setRegistering] = useState(false);
  const listExpenses = tab === "movimentacoes" && Boolean(from);
  const spent = useQuery(
    `finance-period-expenses:${listExpenses}:${from}:${to}:${expenseVersion}`,
    (signal) =>
      listExpenses ? periodExpenses(api, from, signal) : Promise.resolve(null),
  );
  const lastSpent = useRef<{ range: string; items: PersonalExpense[] | null }>({
    range: "",
    items: null,
  });
  if (spent.data !== undefined)
    lastSpent.current = { range: `${from}:${to}`, items: spent.data };
  const spentItems =
    spent.data !== undefined
      ? spent.data
      : lastSpent.current.range === `${from}:${to}`
        ? lastSpent.current.items
        : undefined;
  const lastPayable = useRef<Item[]>([]);
  const [showAll, setShowAll] = useState(false);
  const [paying, setPaying] = useState<string | "next" | null>(null);
  const [detail, setDetail] = useState<string | null>(null);
  const [notice, setNotice] = useState("");
  const pixKey = pix.data?.pixKey ?? null;
  useEffect(() => {
    const match = /[?&]pagar=([0-9a-fA-F-]{36})/.exec(window.location.hash);
    if (!match) return;
    window.history.replaceState(null, "", "#/financeiro");
    setPaying(match[1]);
  }, []);
  useEffect(() => {
    const sync = () => {
      setTab(tabFromHash());
      if (/[?&]aba=despesas/.test(window.location.hash)) setFilter("Despesa");
    };
    window.addEventListener("hashchange", sync);
    return () => window.removeEventListener("hashchange", sync);
  }, []);
  if (zone.loading || rights.loading) return <Spinner />;
  if (zone.error || rights.error)
    return (
      <ErrorBox
        retry={() => {
          zone.reload();
          rights.reload();
        }}
      >
        {zone.error || rights.error}
      </ErrorBox>
    );
  if (!rights.data?.canCreateFinancialEntries)
    return (
      <section className="page fin-page">
        <header className="fin-head">
          <div>
            <h1>Financeiro</h1>
            <p>
              Quanto entrou, quanto falta receber e como seus clientes pagam.
            </p>
          </div>
        </header>
        <div className="panel access-panel fin-offer">
          <h2>
            {rights.data?.state === "Expired"
              ? "Seu plano pago venceu"
              : "O teste grátis do Financeiro terminou"}
          </h2>
          <p>Por R$ 50,00 por mês, você passa a:</p>
          <ul>
            <li>registrar pagamentos com Pix, cartão ou dinheiro;</li>
            <li>ver quem ainda não pagou e cobrar pelo WhatsApp;</li>
            <li>acompanhar o recebido por dia e por forma de pagamento.</li>
          </ul>
          <SubscribeOffer />
          <p>
            Seus dados continuam seus: a exportação fica liberada em{" "}
            <a href="#/conta">Minha conta</a>, na aba Segurança e dados.
          </p>
        </div>
      </section>
    );
  const trialEnds = rights.data?.financeTrialEndsAtUtc;
  const trialDays = trialEnds
    ? Math.max(1, Math.ceil((Date.parse(trialEnds) - Date.now()) / 86400000))
    : null;
  const data = summary.data;
  const monthName = current
    ? dateLabel(current, { month: "long" }).replace(/^./, (c) =>
        c.toUpperCase(),
      )
    : "Mês";
  const periodName =
    period === "hoje"
      ? "hoje"
      : period === "semana"
        ? "nesta semana"
        : period === "mes"
          ? `em ${monthName.toLowerCase()}`
          : from === to
            ? `em ${dayMonth(from)}`
            : `de ${dayMonth(from)} a ${dayMonth(to)}`;
  const stamp = zoneId ? officeStamp(zoneId).slice(0, 16) : "";
  const payable = data
    ? [
        ...data.receivables,
        ...data.movements.filter(
          (item) =>
            item.status === "Agendado" &&
            `${item.date}T${item.startTime}` < stamp,
        ),
      ]
    : [];
  if (data) lastPayable.current = payable;
  const panelItems = data ? payable : lastPayable.current;
  const periodSpent =
    spentItems?.filter(
      (item) => item.occurrenceDate >= from && item.occurrenceDate <= to,
    ) ?? null;
  const counts = {
    todos: 0,
    Pago: 0,
    AReceber: 0,
    Agendado: 0,
    Faltou: 0,
    Despesa: periodSpent?.length ?? 0,
  };
  data?.movements.forEach((item) => {
    counts.todos++;
    counts[item.status]++;
  });
  const shown = (data?.movements ?? []).filter(
    (item) => filter === "todos" || item.status === filter,
  );
  const visible = showAll ? shown : shown.slice(0, 10);
  const due = (data?.receivables ?? []).filter(
    (item) => view === "todas" || (item.date >= from && item.date <= to),
  );
  const selected = data?.movements.find((item) => item.bookingId === detail);
  const paidOut =
    expenses.data && zoneId
      ? expenses.data
          .filter((item) => {
            if (!item.paidAtUtc) return false;
            const day =
              item.paidOn ??
              officeStamp(zoneId, new Date(item.paidAtUtc)).slice(0, 10);
            return day >= from && day <= to;
          })
          .reduce((total, item) => total + item.amountCents, 0)
      : null;
  const result =
    data && paidOut !== null ? data.received.cents - paidOut : null;
  const balance = result ?? data?.received.cents ?? 0;
  const spentShare =
    data && paidOut ? Math.min(paidOut, data.received.cents) : 0;
  const kept = data ? data.received.cents - spentShare : 0;
  const balanceTitle =
    period === "hoje"
      ? "Balanço de hoje"
      : period === "semana"
        ? "Balanço da semana"
        : period === "mes"
          ? `Balanço de ${monthName.toLowerCase()}`
          : from === to
            ? `Balanço de ${dayMonth(from)}`
            : `Balanço de ${dayMonth(from)} a ${dayMonth(to)}`;
  function choose(next: Tab) {
    setTab(next);
    setNotice("");
    window.history.replaceState(
      null,
      "",
      next === "painel" ? "#/financeiro" : `#/financeiro?aba=${next}`,
    );
  }
  function pickPeriod(next: Period) {
    setPeriod(next);
    setShowAll(false);
    if (next === "custom" && !custom.from && current)
      setCustom({ from: `${current.slice(0, 8)}01`, to: current });
  }
  function movementTotal() {
    if (filter === "Despesa") {
      if (!periodSpent) return "";
      const all = periodSpent.reduce((sum, item) => sum + item.amountCents, 0);
      const paid = periodSpent
        .filter((item) => item.status === "Paid")
        .reduce((sum, item) => sum + item.amountCents, 0);
      const count = plural(periodSpent.length, "despesa", "despesas");
      if (!periodSpent.length) return count;
      return `${count} · ${money(all)} · ${
        paid === all
          ? "todas pagas"
          : paid
            ? `${money(paid)} pagas`
            : "nenhuma paga"
      }`;
    }
    if (filter === "todos")
      return plural(shown.length, "registro", "registros");
    const names: Record<Item["status"], [string, string]> = {
      Pago: ["pago", "pagos"],
      AReceber: ["a receber", "a receber"],
      Agendado: ["agendado", "agendados"],
      Faltou: ["falta", "faltas"],
    };
    const total = shown.reduce((sum, item) => sum + (item.amountCents ?? 0), 0);
    return `${plural(shown.length, ...names[filter])} · ${money(total)}`;
  }
  function showExpenses() {
    choose("movimentacoes");
    setFilter("Despesa");
  }
  function pay(id: string | "next") {
    setNotice("");
    setDetail(null);
    setPaying(id);
  }
  function charge(item: Item) {
    window.open(
      whatsappLink(item.customerMobile, chargeMessage(item, pixKey)),
      "_blank",
      "noopener",
    );
    setNotice(
      pixKey
        ? `Abrimos o WhatsApp de ${item.customerName.split(" ")[0]} com a mensagem pronta. Confira e envie.`
        : "Abrimos o WhatsApp com a mensagem pronta. Cadastre sua chave Pix em Minha conta para enviá-la junto.",
    );
  }
  return (
    <section className="page fin-page">
      <header className="fin-head">
        <div>
          <h1>Financeiro</h1>
          <p>Quanto entrou, quanto falta receber e como seus clientes pagam.</p>
        </div>
      </header>
      {trialDays !== null ? (
        <p className="ag-check warn fin-trial" role="status">
          {trialDays <= 1
            ? "Último dia do teste grátis do Financeiro."
            : `Teste grátis do Financeiro: faltam ${trialDays} dias.`}{" "}
          Depois, o Financeiro passa a ser do plano pago.
        </p>
      ) : null}
      <div className="pro-tabs" role="tablist" aria-label="Financeiro">
        {tabs.map((item) => (
          <button
            key={item.id}
            type="button"
            role="tab"
            id={`fin-tab-${item.id}`}
            aria-controls={`fin-panel-${item.id}`}
            aria-selected={tab === item.id}
            onClick={() => choose(item.id)}
          >
            {item.label}
            {item.id === "receber" && data ? (
              <span>{data.receivables.length}</span>
            ) : null}
          </button>
        ))}
      </div>
      <div className="fin-toolbar">
        <div className="fin-seg" role="group" aria-label="Período">
          {(
            [
              ["hoje", "Hoje"],
              ["semana", "Semana"],
              ["mes", monthName],
              ["custom", "Personalizado"],
            ] as const
          ).map(([key, label]) => (
            <button
              key={key}
              type="button"
              aria-pressed={period === key}
              onClick={() => pickPeriod(key)}
            >
              {label}
            </button>
          ))}
        </div>
        {period === "custom" ? (
          <div className="fin-dates">
            <label>
              De
              <input
                type="date"
                value={custom.from}
                max={custom.to || undefined}
                onChange={(event) =>
                  setCustom({ ...custom, from: event.target.value })
                }
              />
            </label>
            <label>
              Até
              <input
                type="date"
                value={custom.to}
                min={custom.from || undefined}
                onChange={(event) =>
                  setCustom({ ...custom, to: event.target.value })
                }
              />
            </label>
          </div>
        ) : null}
        <div className="fin-actions">
          <button
            className="button secondary fin-icon-button fin-expense-button"
            type="button"
            onClick={() => {
              setNotice("");
              setRegistering(true);
            }}
          >
            <Icon name="plus" size={17} />
            Registrar despesa
          </button>
          <button
            className="button primary fin-icon-button"
            type="button"
            disabled={!payable.length}
            onClick={() => pay("next")}
          >
            <Icon name="plus" size={17} />
            Registrar pagamento
          </button>
        </div>
      </div>
      {customError ? (
        <p className="fin-period-error" role="alert">
          {customError}
        </p>
      ) : null}
      {notice ? (
        <p className="fin-notice" role="status">
          {notice}
        </p>
      ) : null}
      {summary.loading && !data && !customError ? <Spinner /> : null}
      {summary.error ? (
        <ErrorBox retry={summary.reload}>{summary.error}</ErrorBox>
      ) : null}
      {data ? (
        <div
          role="tabpanel"
          id={`fin-panel-${tab}`}
          aria-labelledby={`fin-tab-${tab}`}
          className="fin-panel"
        >
          {tab === "painel" ? (
            <>
              <section className="fin-card fin-hero" aria-labelledby="fin-hero">
                <span id="fin-hero">{balanceTitle}</span>
                <strong className={balance < 0 ? "neg" : undefined}>
                  {balance < 0 ? `− ${money(-balance)}` : money(balance)}
                </strong>
                <small>
                  Recebido {money(data.received.cents)} em{" "}
                  {plural(
                    data.received.count,
                    "atendimento pago",
                    "atendimentos pagos",
                  )}
                </small>
                {paidOut ? (
                  <small className="fin-spent">
                    − {money(paidOut)} em despesas pagas ·{" "}
                    <button
                      className="fin-link"
                      type="button"
                      onClick={showExpenses}
                    >
                      Ver despesas
                    </button>
                  </small>
                ) : null}
                <div
                  className="fin-hero-bar"
                  role="img"
                  aria-label={`${paidOut ? `Sobrou ${money(kept)}, despesas pagas ${money(spentShare)}` : `Recebido ${money(data.received.cents)}`}, a receber ${money(data.receivable.cents)}, ainda por vir ${money(data.scheduled.cents)}`}
                >
                  {data.received.cents +
                  data.receivable.cents +
                  data.scheduled.cents ? (
                    <>
                      {kept ? (
                        <span className="rec" style={{ flex: kept }} />
                      ) : null}
                      {spentShare ? (
                        <span className="spent" style={{ flex: spentShare }} />
                      ) : null}
                      {data.receivable.cents ? (
                        <span
                          className="due"
                          style={{ flex: data.receivable.cents }}
                        />
                      ) : null}
                      {data.scheduled.cents ? (
                        <span
                          className="next"
                          style={{ flex: data.scheduled.cents }}
                        />
                      ) : null}
                    </>
                  ) : (
                    <span className="next" style={{ flex: 1 }} />
                  )}
                </div>
                <ul className="fin-hero-legend">
                  {paidOut ? (
                    <>
                      <li>
                        <i className="rec" />
                        <span>Sobrou</span>
                        <strong>{money(kept)}</strong>
                      </li>
                      <li>
                        <i className="spent" />
                        <span>Despesas pagas</span>
                        <strong>− {money(paidOut)}</strong>
                      </li>
                    </>
                  ) : (
                    <li>
                      <i className="rec" />
                      <span>Recebido</span>
                      <strong>{money(data.received.cents)}</strong>
                    </li>
                  )}
                  <li>
                    <i className="due" />
                    <span>A receber</span>
                    <strong>{money(data.receivable.cents)}</strong>
                    {data.receivable.count ? (
                      <button
                        className="fin-link"
                        type="button"
                        onClick={() => choose("receber")}
                      >
                        Ver a lista
                      </button>
                    ) : null}
                  </li>
                  <li>
                    <i className="next" />
                    <span>
                      {period === "hoje" ? "Ainda hoje" : "Ainda por vir"}
                    </span>
                    <strong>{money(data.scheduled.cents)}</strong>
                  </li>
                </ul>
                {data.missed.count ? (
                  <p className="fin-hero-missed">
                    <Icon name="users" size={15} />
                    {plural(data.missed.count, "falta", "faltas")} ·{" "}
                    {money(data.missed.cents)} que deixaram de entrar
                  </p>
                ) : null}
              </section>
              <div className="fin-mid">
                <MethodsCard data={data} />
                <ServicesCard data={data} />
              </div>
            </>
          ) : null}
          {tab === "receber" ? (
            <section className="fin-card" aria-labelledby="fin-due">
              <header>
                <h2 id="fin-due">A receber</h2>
                <div className="fin-seg" role="group" aria-label="Visualização">
                  {(
                    [
                      ["todas", "Todas em aberto"],
                      ["periodo", "Do período"],
                    ] as const
                  ).map(([key, label]) => (
                    <button
                      key={key}
                      type="button"
                      aria-pressed={view === key}
                      onClick={() => setView(key)}
                    >
                      {label}
                    </button>
                  ))}
                </div>
              </header>
              <p className="fin-help">
                {view === "todas"
                  ? "Todos os atendimentos sem pagamento, de qualquer data. Mais antigo primeiro."
                  : `Atendimentos sem pagamento ${periodName}. Mais antigo primeiro.`}
              </p>
              {due.length ? (
                due.map((item) => {
                  const age = current
                    ? Math.round(
                        (Date.parse(current) - Date.parse(item.date)) /
                          86400000,
                      )
                    : 0;
                  return (
                    <div className="fin-due" key={item.bookingId}>
                      <div>
                        <strong>{item.customerName}</strong>
                        <small>
                          {item.serviceName} · {shortDay(item.date)} ·{" "}
                          {age <= 0 ? (
                            "hoje"
                          ) : (
                            <span className="fin-late">
                              há {plural(age, "dia", "dias")}
                            </span>
                          )}
                        </small>
                      </div>
                      <span className="fin-amount">
                        {item.amountCents === null
                          ? "Sem preço"
                          : money(item.amountCents)}
                      </span>
                      <div className="fin-due-actions">
                        <button
                          className="button primary"
                          type="button"
                          onClick={() => pay(item.bookingId)}
                        >
                          Registrar pagamento
                        </button>
                        <button
                          className="button secondary fin-icon-button"
                          type="button"
                          onClick={() => charge(item)}
                        >
                          <Icon name="chat" size={15} />
                          Cobrar no WhatsApp
                        </button>
                      </div>
                    </div>
                  );
                })
              ) : view === "periodo" && data.receivables.length ? (
                <div className="fin-empty">
                  <p>
                    Nada a receber {periodName}. Ainda há{" "}
                    {plural(
                      data.receivables.length,
                      "atendimento",
                      "atendimentos",
                    )}{" "}
                    em aberto em outras datas.
                  </p>
                  <button
                    className="button secondary"
                    type="button"
                    onClick={() => setView("todas")}
                  >
                    Ver todas em aberto
                  </button>
                </div>
              ) : (
                <p className="fin-empty">
                  Tudo recebido. Nenhum atendimento em aberto.
                </p>
              )}
            </section>
          ) : null}
          {tab === "movimentacoes" ? (
            <section className="fin-card" aria-labelledby="fin-mov">
              <header>
                <h2 id="fin-mov">Movimentações</h2>
                <span className="fin-total">{movementTotal()}</span>
              </header>
              <div className="fin-filters">
                {(
                  [
                    ["todos", "Todos"],
                    ["AReceber", "A receber"],
                    ["Pago", "Pagos"],
                    ["Agendado", "Agendados"],
                    ["Faltou", "Faltas"],
                    ["Despesa", "Despesas"],
                  ] as const
                ).map(([key, label]) => (
                  <button
                    key={key}
                    type="button"
                    aria-pressed={filter === key}
                    onClick={() => {
                      setFilter(key);
                      setShowAll(false);
                    }}
                  >
                    {label}{" "}
                    {key === "Despesa" && !periodSpent ? null : (
                      <em>{counts[key]}</em>
                    )}
                  </button>
                ))}
              </div>
              {filter === "Despesa" ? (
                spent.loading && spentItems === undefined ? (
                  <Spinner />
                ) : spent.error ? (
                  <ErrorBox retry={spent.reload}>{spent.error}</ErrorBox>
                ) : periodSpent ? (
                  <>
                    <p className="fin-help">
                      Despesas com data {periodName}. Só as pagas descontam do
                      recebido.
                    </p>
                    <PersonalExpensesPanel
                      key={actorId}
                      api={api}
                      actorId={actorId}
                      variant="list"
                      today={current}
                      items={periodSpent}
                      changed={() => setExpenseVersion((value) => value + 1)}
                    />
                  </>
                ) : (
                  <p className="fin-empty">
                    Há despesas demais para listar neste período.
                  </p>
                )
              ) : !visible.length ? (
                <p className="fin-empty">Nada neste filtro.</p>
              ) : (
                <div className="fin-table-wrap">
                  <table>
                    <thead>
                      <tr>
                        <th>Data</th>
                        <th>Cliente</th>
                        <th>Serviço</th>
                        <th>Forma</th>
                        <th>Status</th>
                        <th className="fin-right">Valor</th>
                      </tr>
                    </thead>
                    <tbody>
                      {visible.map((item) => (
                        <tr key={item.bookingId}>
                          <td className="fin-muted">
                            {shortDay(item.date)}
                            <small>{item.startTime}</small>
                          </td>
                          <td>
                            <button
                              className="fin-row-link"
                              type="button"
                              onClick={() => setDetail(item.bookingId)}
                            >
                              {item.customerName}
                            </button>
                          </td>
                          <td>
                            {item.serviceName}
                            {item.discountCents ? (
                              <small>
                                desconto de {money(item.discountCents)}
                              </small>
                            ) : null}
                          </td>
                          <td>
                            {item.paymentMethod ? (
                              <MethodLabel method={item.paymentMethod} />
                            ) : item.status === "AReceber" ? (
                              <button
                                className="button secondary"
                                type="button"
                                onClick={() => pay(item.bookingId)}
                              >
                                Registrar
                              </button>
                            ) : (
                              <span className="fin-muted">—</span>
                            )}
                          </td>
                          <td>
                            <span
                              className={`fin-status ${item.status.toLowerCase()}`}
                            >
                              {statusLabel[item.status]}
                            </span>
                          </td>
                          <td className="fin-right fin-value">
                            {item.amountCents === null
                              ? "—"
                              : money(item.amountCents)}
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
              {filter !== "Despesa" && shown.length > 10 ? (
                <div className="fin-more">
                  <button
                    className="button secondary"
                    type="button"
                    onClick={() => setShowAll((value) => !value)}
                  >
                    {showAll
                      ? "Mostrar menos"
                      : `Mostrar todos os ${shown.length}`}
                  </button>
                </div>
              ) : null}
            </section>
          ) : null}
        </div>
      ) : null}
      {registering ? (
        <PersonalExpensesPanel
          key={actorId}
          api={api}
          actorId={actorId}
          variant="form"
          today={current}
          close={() => setRegistering(false)}
          changed={() => {
            setExpenseVersion((value) => value + 1);
            expenses.reload();
          }}
          done={(text) => {
            setRegistering(false);
            setNotice(text);
          }}
        />
      ) : null}
      {selected ? (
        <Modal
          side
          title={selected.customerName}
          subtitle={`${shortDay(selected.date)} · ${selected.startTime}`}
          close={() => setDetail(null)}
        >
          <div className="modal-body fin-form">
            <div className="fin-detail-status">
              <span className={`fin-status ${selected.status.toLowerCase()}`}>
                {statusLabel[selected.status]}
              </span>
              {selected.paymentMethod ? (
                <MethodLabel method={selected.paymentMethod} />
              ) : null}
            </div>
            <div className="fin-sum">
              <div>
                <span>{selected.serviceName}</span>
                <span>
                  {selected.priceCents === null
                    ? "Sem preço"
                    : money(selected.priceCents)}
                </span>
              </div>
              {selected.discountCents ? (
                <div>
                  <span>Desconto</span>
                  <span>− {money(selected.discountCents)}</span>
                </div>
              ) : null}
              <div className="fin-total">
                <span>Total</span>
                <span>
                  {selected.amountCents === null
                    ? "—"
                    : money(selected.amountCents)}
                </span>
              </div>
            </div>
            <div className="fin-form-actions">
              {selected.status === "AReceber" ? (
                <button
                  className="button secondary fin-icon-button"
                  type="button"
                  onClick={() => {
                    setDetail(null);
                    charge(selected);
                  }}
                >
                  <Icon name="chat" size={15} />
                  Cobrar no WhatsApp
                </button>
              ) : null}
              {payable.some((item) => item.bookingId === selected.bookingId) ? (
                <button
                  className="button primary"
                  type="button"
                  onClick={() => pay(selected.bookingId)}
                >
                  Registrar pagamento
                </button>
              ) : null}
            </div>
          </div>
        </Modal>
      ) : null}
      {paying &&
      (data || summary.loading) &&
      (paying === "next"
        ? panelItems.length
        : panelItems.some((item) => item.bookingId === paying)) ? (
        <PaymentPanel
          api={api}
          actorId={actorId}
          items={panelItems}
          initialId={paying === "next" ? panelItems[0].bookingId : paying}
          pixKey={pixKey}
          close={() => setPaying(null)}
          done={(text) => {
            setPaying(null);
            setNotice(text);
            summary.reload();
          }}
          failed={summary.reload}
        />
      ) : null}
    </section>
  );
}

function MethodLabel({ method }: { method: string }) {
  return (
    <span className="fin-method">
      <i
        style={{
          background: methods.find((entry) => entry.key === method)?.color,
        }}
      />
      {methodLabel(method)}
    </span>
  );
}

function MethodsCard({ data }: { data: Summary }) {
  const total = data.byMethod.reduce((sum, item) => sum + item.cents, 0);
  const rows = methods
    .map((method) => ({
      ...method,
      cents:
        data.byMethod.find((item) => item.method === method.key)?.cents ?? 0,
    }))
    .filter((row) => row.key !== "NaoInformado" || row.cents > 0);
  return (
    <section className="fin-card" aria-labelledby="fin-methods">
      <header>
        <h2 id="fin-methods">Como seus clientes pagam</h2>
        {total ? <span>{money(total)} recebidos</span> : null}
      </header>
      <div
        className="fin-bar"
        role="img"
        aria-label={rows
          .map((row) => `${row.label} ${money(row.cents)}`)
          .join(", ")}
      >
        {total ? (
          rows
            .filter((row) => row.cents > 0)
            .map((row) => (
              <span
                key={row.key}
                title={`${row.label}: ${money(row.cents)}`}
                style={{ flex: row.cents, background: row.color }}
              />
            ))
        ) : (
          <span style={{ flex: 1, background: "var(--line)" }} />
        )}
      </div>
      <ul className="fin-legend">
        {rows.map((row) => (
          <li key={row.key}>
            <i style={{ background: row.color }} />
            {row.label}
            <strong>{money(row.cents)}</strong>
            <em>{total ? Math.round((row.cents / total) * 100) : 0}%</em>
          </li>
        ))}
      </ul>
    </section>
  );
}

function ServicesCard({ data }: { data: Summary }) {
  const rows = Object.values(
    data.movements
      .filter((item) => item.status === "Pago" && item.amountCents)
      .reduce<Record<string, { name: string; cents: number; count: number }>>(
        (all, item) => {
          const row = (all[item.serviceName] ??= {
            name: item.serviceName,
            cents: 0,
            count: 0,
          });
          row.cents += item.amountCents ?? 0;
          row.count++;
          return all;
        },
        {},
      ),
  ).sort((a, b) => b.cents - a.cents);
  const top = rows[0]?.cents ?? 0;
  return (
    <section className="fin-card" aria-labelledby="fin-services">
      <header>
        <h2 id="fin-services">O que mais rende</h2>
        {rows.length > 5 ? <span>5 de {rows.length} serviços</span> : null}
      </header>
      {rows.length ? (
        <ul className="fin-rank">
          {rows.slice(0, 5).map((row) => (
            <li key={row.name}>
              <div>
                <span>{row.name}</span>
                <strong>
                  {money(row.cents)} · {row.count}x
                </strong>
              </div>
              <i>
                <b style={{ width: `${(row.cents / top) * 100}%` }} />
              </i>
            </li>
          ))}
        </ul>
      ) : (
        <p className="fin-chart-note">Nenhum atendimento pago neste período.</p>
      )}
    </section>
  );
}

function PaymentPanel({
  api,
  actorId,
  items,
  initialId,
  pixKey,
  close,
  done,
  failed,
}: {
  api: Api;
  actorId: string;
  items: Item[];
  initialId: string;
  pixKey: string | null;
  close: () => void;
  done: (text: string) => void;
  failed: () => void;
}) {
  const [bookingId, setBookingId] = useState(initialId);
  const [method, setMethod] = useState("Pix");
  const [discount, setDiscount] = useState(0);
  const [given, setGiven] = useState(0);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [copied, setCopied] = useState("");
  const selected = items.find((entry) => entry.bookingId === bookingId);
  const item = selected ?? items[0];
  const price = item.priceCents ?? 0;
  const total = price - discount;
  const change = given - total;
  useEffect(() => {
    setDiscount(0);
    setGiven(0);
    setError("");
    setCopied("");
  }, [bookingId]);
  useEffect(() => {
    if (!selected) close();
  }, [selected, close]);

  async function confirm(event: FormEvent) {
    event.preventDefault();
    if (item.priceCents === null) {
      setError(reasonText.FINANCIAL_SNAPSHOT_REQUIRED);
      return;
    }
    if (discount >= price) {
      setError("O desconto precisa ser menor que o valor do serviço.");
      return;
    }
    if (method === "Dinheiro" && given > 0 && given < total) {
      setError("O valor recebido em dinheiro é menor que o total.");
      return;
    }
    setBusy(true);
    setError("");
    const commandId = crypto.randomUUID();
    try {
      if (item.status === "Agendado")
        await api(
          `/api/v2/particular/agendamentos/${item.bookingId}/concluir`,
          json("PUT"),
        );
      const preview = await api<Preview>(
        `/api/v2/financeiro/atendimentos/${item.bookingId}/recebimento`,
      );
      const receiver = preview.receivers.find(
        (entry) => entry.receiverKind === "Personal",
      );
      if (!receiver?.canConfirm) {
        const reasons = [
          ...(receiver?.blockingReasons ?? []),
          ...preview.blockingReasons,
        ];
        setError(
          reasons.map((reason) => reasonText[reason] ?? reason).join(" ") ||
            "Não é possível registrar este pagamento agora.",
        );
        failed();
        return;
      }
      if (preview.priceCents !== item.priceCents) {
        setError(
          preview.priceCents === null
            ? reasonText.FINANCIAL_SNAPSHOT_REQUIRED
            : `O valor deste atendimento mudou para ${money(preview.priceCents)}. Confira o total e confirme de novo.`,
        );
        failed();
        return;
      }
      await api(
        `/api/v2/financeiro/atendimentos/${item.bookingId}/recebimento`,
        json("POST", {
          commandId,
          receiverKind: "Personal",
          receiverUserId: actorId,
          expectedPriceCents: preview.priceCents,
          expectedCustomerId: preview.customerId,
          expectedCustomerName: preview.customerName,
          expectedServiceId: preview.serviceId,
          expectedServiceName: preview.serviceName,
          paymentMethod: method,
          discountCents: discount,
        }),
      );
      done(
        `Pagamento de ${item.customerName} registrado: ${money(total)} no ${methodLabel(method)}.`,
      );
    } catch (cause) {
      if (cause instanceof ApiError && cause.uncertain) {
        try {
          const result = await api<{ state: string }>(
            `/api/v2/financeiro/recebimentos/comandos/${commandId}`,
          );
          if (result.state === "Confirmed") {
            done(
              `Pagamento de ${item.customerName} registrado: ${money(total)} no ${methodLabel(method)}.`,
            );
            return;
          }
        } catch {
          /* A consulta do comando também falhou; o aviso abaixo orienta conferir. */
        }
        setError(uncertainMessage);
      } else setError(message(cause));
      failed();
    } finally {
      setBusy(false);
    }
  }

  async function copy(text: string, ok: string) {
    setCopied((await copyText(text)) ? ok : `Não deu para copiar: ${text}`);
  }

  return (
    <Modal side title="Registrar pagamento" close={close} busy={busy}>
      <form
        className="modal-body fin-form"
        noValidate
        onSubmit={(e) => void confirm(e)}
      >
        <label className="fin-field">
          Atendimento
          <select
            value={item.bookingId}
            onChange={(event) => setBookingId(event.target.value)}
          >
            {items.map((entry) => (
              <option key={entry.bookingId} value={entry.bookingId}>
                {entry.customerName} · {entry.serviceName} ·{" "}
                {shortDay(entry.date)}
                {entry.status === "Agendado" ? " · ainda não concluído" : ""}
              </option>
            ))}
          </select>
          <span className="fin-help">
            {item.status === "Agendado"
              ? "Ao confirmar, o atendimento também é marcado como concluído."
              : "Só aparecem atendimentos finalizados sem pagamento."}
          </span>
        </label>
        <fieldset className="fin-field">
          <legend>Forma de pagamento</legend>
          <div className="fin-methods">
            {methods
              .filter((entry) => entry.key !== "NaoInformado")
              .map((entry) => (
                <button
                  key={entry.key}
                  type="button"
                  aria-pressed={method === entry.key}
                  onClick={() => setMethod(entry.key)}
                >
                  <i style={{ background: entry.color }} />
                  {entry.label}
                </button>
              ))}
          </div>
        </fieldset>
        <label className="fin-field">
          Desconto (opcional)
          <span className="fin-money">
            <span aria-hidden="true">R$</span>
            <input
              inputMode="numeric"
              placeholder="0,00"
              value={centsInput(discount)}
              onChange={(event) =>
                setDiscount(Number(digits(event.target.value) || "0"))
              }
            />
          </span>
        </label>
        {method === "Pix" ? (
          <div className="fin-pix">
            {pixKey ? (
              <>
                <span>Envie a chave Pix ao cliente:</span>
                <code>{pixKey}</code>
                <div>
                  <button
                    className="button secondary"
                    type="button"
                    onClick={() => void copy(pixKey, "Chave Pix copiada.")}
                  >
                    Copiar chave
                  </button>
                  <button
                    className="button secondary"
                    type="button"
                    onClick={() =>
                      void copy(
                        chargeMessage({ ...item, amountCents: total }, pixKey),
                        "Mensagem de cobrança copiada.",
                      )
                    }
                  >
                    Copiar mensagem de cobrança
                  </button>
                </div>
              </>
            ) : (
              <span>
                Você ainda não tem chave Pix.{" "}
                <a href="#/conta?aba=pagamentos">Cadastre em Minha conta</a>.
              </span>
            )}
            {copied ? <small role="status">{copied}</small> : null}
          </div>
        ) : null}
        {method === "Dinheiro" ? (
          <label className="fin-field">
            Valor recebido em dinheiro
            <span className="fin-money">
              <span aria-hidden="true">R$</span>
              <input
                inputMode="numeric"
                placeholder="0,00"
                value={centsInput(given)}
                onChange={(event) =>
                  setGiven(Number(digits(event.target.value) || "0"))
                }
              />
            </span>
            {given ? (
              <span className={change >= 0 ? "fin-change" : "fin-change neg"}>
                {change >= 0
                  ? `Troco: ${money(change)}`
                  : `Faltam ${money(-change)}`}
              </span>
            ) : null}
          </label>
        ) : null}
        <div className="fin-sum">
          <div>
            <span>Serviço</span>
            <span>{item.priceCents === null ? "Sem preço" : money(price)}</span>
          </div>
          <div>
            <span>Desconto</span>
            <span>− {money(discount)}</span>
          </div>
          <div className="fin-total">
            <span>Total recebido</span>
            <span>{money(Math.max(total, 0))}</span>
          </div>
        </div>
        <ErrorBox>{error}</ErrorBox>
        <div className="fin-form-actions">
          <button
            className="button secondary"
            type="button"
            onClick={close}
            disabled={busy}
          >
            Cancelar
          </button>
          <button className="button primary" disabled={busy}>
            {busy ? "Registrando…" : "Confirmar pagamento"}
          </button>
        </div>
      </form>
    </Modal>
  );
}

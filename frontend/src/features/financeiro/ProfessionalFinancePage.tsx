import { useEffect, useState } from "react";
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
import { pixKeyPath } from "./PixKeySettings";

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
type Period = "hoje" | "semana" | "mes";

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
  PERSONAL_FINANCIAL_RIGHT_REQUIRED:
    "Registrar pagamento faz parte do plano pago.",
  FINANCIAL_SNAPSHOT_REQUIRED: "Este atendimento não tem preço registrado.",
  ZERO_PRICE_DECISION_PENDING:
    "Atendimento com preço zero não pode ser registrado.",
  BOOKING_NOT_CONCLUDED: "O atendimento ainda não foi concluído.",
};
const money = (cents: number) =>
  (cents / 100).toLocaleString("pt-BR", { style: "currency", currency: "BRL" });
const shortMoney = (cents: number) =>
  cents >= 100000
    ? `R$ ${(cents / 100000).toLocaleString("pt-BR", { maximumFractionDigits: 1 })} mil`
    : `R$ ${Math.round(cents / 100)}`;
const digits = (value: string) => value.replace(/\D/g, "");
const centsInput = (cents: number) =>
  cents
    ? (cents / 100).toLocaleString("pt-BR", { minimumFractionDigits: 2 })
    : "";
const shortDay = (date: string) =>
  dateLabel(date, { weekday: "short", day: "numeric", month: "short" });
const plural = (count: number, one: string, many: string) =>
  `${count} ${count === 1 ? one : many}`;

function range(period: Period, current: string) {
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
  const rights = useQuery<{ canCreateFinancialEntries: boolean }>(
    "finance-rights",
    (signal) => api("/api/v2/particular/direitos", { signal }),
  );
  const pix = useQuery<{ pixKey: string | null }>("pix-key", (signal) =>
    api(pixKeyPath, { signal }),
  );
  const zoneId = zone.data?.timeZoneId;
  const current = zoneId ? today(zoneId) : "";
  const [period, setPeriod] = useState<Period>("mes");
  const { from, to } = current ? range(period, current) : { from: "", to: "" };
  const summary = useQuery<Summary | null>(
    `finance-summary:${from}:${to}`,
    (signal) =>
      from
        ? api(`/api/v2/financeiro/resumo?from=${from}&to=${to}`, { signal })
        : Promise.resolve(null),
  );
  const [filter, setFilter] = useState<"todos" | Item["status"]>("todos");
  const [showAll, setShowAll] = useState(false);
  const [paying, setPaying] = useState<string | "next" | null>(null);
  const [notice, setNotice] = useState("");
  const pixKey = pix.data?.pixKey ?? null;
  useEffect(() => {
    const match = /[?&]pagar=([0-9a-fA-F-]{36})/.exec(window.location.hash);
    if (!match) return;
    window.history.replaceState(null, "", "#/financeiro");
    setPaying(match[1]);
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
          <h2>O Financeiro faz parte do plano pago</h2>
          <p>Por R$ 50,00 por mês, você passa a:</p>
          <ul>
            <li>registrar pagamentos com Pix, cartão ou dinheiro;</li>
            <li>ver quem ainda não pagou e cobrar pelo WhatsApp;</li>
            <li>acompanhar o recebido por dia e por forma de pagamento.</li>
          </ul>
          <p>Para contratar, fale com o administrador da sua conta.</p>
        </div>
      </section>
    );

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
        : `em ${monthName.toLowerCase()}`;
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
  const counts = { todos: 0, Pago: 0, AReceber: 0, Agendado: 0, Faltou: 0 };
  data?.movements.forEach((item) => {
    counts.todos++;
    counts[item.status]++;
  });
  const shown = (data?.movements ?? []).filter(
    (item) => filter === "todos" || item.status === filter,
  );
  const visible = showAll ? shown : shown.slice(0, 10);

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
        <div className="fin-head-actions">
          <div className="fin-seg" role="group" aria-label="Período">
            {(
              [
                ["hoje", "Hoje"],
                ["semana", "Semana"],
                ["mes", monthName],
              ] as const
            ).map(([key, label]) => (
              <button
                key={key}
                type="button"
                aria-pressed={period === key}
                onClick={() => {
                  setPeriod(key);
                  setShowAll(false);
                }}
              >
                {label}
              </button>
            ))}
          </div>
          <button
            className="button primary fin-icon-button"
            type="button"
            disabled={!payable.length}
            onClick={() => {
              setNotice("");
              setPaying("next");
            }}
          >
            <Icon name="plus" size={17} />
            Registrar pagamento
          </button>
        </div>
      </header>
      {notice ? (
        <p className="fin-notice" role="status">
          {notice}
        </p>
      ) : null}
      {summary.loading && !data ? <Spinner /> : null}
      {summary.error ? (
        <ErrorBox retry={summary.reload}>{summary.error}</ErrorBox>
      ) : null}
      {data ? (
        <>
          <div className="fin-tiles">
            <div className="fin-tile">
              <span>Recebido {periodName}</span>
              <strong>{money(data.received.cents)}</strong>
              <small>
                {plural(
                  data.received.count,
                  "atendimento pago",
                  "atendimentos pagos",
                )}
              </small>
            </div>
            <div className="fin-tile alert">
              <span>
                <Icon name="clock" size={14} />A receber
              </span>
              <strong>{money(data.receivable.cents)}</strong>
              <small>
                {plural(data.receivable.count, "atendimento", "atendimentos")}{" "}
                sem pagamento
              </small>
            </div>
            <div className="fin-tile">
              <span>
                Agendado {period === "hoje" ? "para hoje" : periodName}
              </span>
              <strong>{money(data.scheduled.cents)}</strong>
              <small>
                {data.scheduled.count
                  ? `${plural(data.scheduled.count, "horário", "horários")} ainda por vir`
                  : "Nenhum horário por vir"}
              </small>
            </div>
            <div className="fin-tile">
              <span>Faltas {periodName}</span>
              <strong>{money(data.missed.cents)}</strong>
              <small>
                {plural(
                  data.missed.count,
                  "cliente não veio",
                  "clientes não vieram",
                )}
              </small>
            </div>
          </div>
          <div className="fin-mid">
            <section className="fin-card" aria-labelledby="fin-due">
              <header>
                <h2 id="fin-due">A receber</h2>
                {data.receivables.length ? (
                  <span>mais antigo primeiro</span>
                ) : null}
              </header>
              {data.receivables.length ? (
                data.receivables.map((item) => {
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
                          onClick={() => {
                            setNotice("");
                            setPaying(item.bookingId);
                          }}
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
              ) : (
                <p className="fin-empty">
                  Tudo recebido. Nenhum atendimento em aberto.
                </p>
              )}
            </section>
            <div className="fin-stack">
              <MethodsCard data={data} />
              <DaysCard data={data} period={period} current={current} />
            </div>
          </div>
          <section className="fin-card" aria-labelledby="fin-mov">
            <header>
              <h2 id="fin-mov">Movimentações</h2>
              <span>{plural(shown.length, "registro", "registros")}</span>
            </header>
            <div className="fin-filters">
              {(
                [
                  ["todos", "Todos"],
                  ["AReceber", "A receber"],
                  ["Pago", "Pagos"],
                  ["Agendado", "Agendados"],
                  ["Faltou", "Faltas"],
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
                  {label} <em>{counts[key]}</em>
                </button>
              ))}
            </div>
            {!visible.length ? (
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
                        <td>{item.customerName}</td>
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
                            <span className="fin-method">
                              <i
                                style={{
                                  background: methods.find(
                                    (method) =>
                                      method.key === item.paymentMethod,
                                  )?.color,
                                }}
                              />
                              {methodLabel(item.paymentMethod)}
                            </span>
                          ) : item.status === "AReceber" ? (
                            <button
                              className="button secondary"
                              type="button"
                              onClick={() => {
                                setNotice("");
                                setPaying(item.bookingId);
                              }}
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
            {shown.length > 10 ? (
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
        </>
      ) : null}
      {paying &&
      data &&
      (paying === "next"
        ? payable.length
        : payable.some((item) => item.bookingId === paying)) ? (
        <PaymentPanel
          api={api}
          actorId={actorId}
          items={payable}
          initialId={paying === "next" ? payable[0].bookingId : paying}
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

function DaysCard({
  data,
  period,
  current,
}: {
  data: Summary;
  period: Period;
  current: string;
}) {
  const days = data.byDay.filter((day) => day.date <= current);
  const max = Math.max(1, ...days.map((day) => day.cents));
  const step =
    max <= 20000 ? 5000 : max <= 50000 ? 10000 : max <= 200000 ? 50000 : 100000;
  const top = Math.ceil(max / step) * step;
  const ticks = Array.from(
    { length: top / step + 1 },
    (_, index) => index * step,
  );
  return (
    <section className="fin-card" aria-labelledby="fin-days">
      <header>
        <h2 id="fin-days">Recebido por dia</h2>
        {period !== "hoje" && days.length ? (
          <span>
            {shortDay(days[0].date)} a {shortDay(days[days.length - 1].date)}
          </span>
        ) : null}
      </header>
      {period === "hoje" ? (
        <p className="fin-chart-note">
          Escolha Semana ou Mês para ver o recebido dia a dia.
        </p>
      ) : (
        <>
          <div className="fin-chart">
            {ticks.map((tick) => (
              <div
                key={tick}
                className={tick === 0 ? "fin-grid base" : "fin-grid"}
                style={{ bottom: `${(tick / top) * 100}%` }}
              >
                <span>{shortMoney(tick)}</span>
              </div>
            ))}
            <div className="fin-bars">
              {days.map((day) => (
                <div
                  key={day.date}
                  className={day.date === current ? "today" : undefined}
                  tabIndex={0}
                  title={`${shortDay(day.date)}: ${day.cents ? money(day.cents) : "sem recebimento"}`}
                  aria-label={`${shortDay(day.date)}: ${day.cents ? money(day.cents) : "sem recebimento"}`}
                >
                  <i style={{ height: `${(day.cents / top) * 100}%` }} />
                </div>
              ))}
            </div>
          </div>
          <div className="fin-xlabels" aria-hidden="true">
            {days.map((day, index) =>
              period === "semana" ||
              index === 0 ||
              index === days.length - 1 ||
              (Number(day.date.slice(8)) % 5 === 0 &&
                index >= 2 &&
                days.length - 1 - index >= 3) ? (
                <span
                  key={day.date}
                  style={{ left: `${((index + 0.5) / days.length) * 100}%` }}
                >
                  {period === "semana"
                    ? dateLabel(day.date, { weekday: "short" }).replace(".", "")
                    : Number(day.date.slice(8))}
                </span>
              ) : null,
            )}
          </div>
        </>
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
  const item = items.find((entry) => entry.bookingId === bookingId) ?? items[0];
  const price = item.priceCents ?? 0;
  const total = price - discount;
  const change = given - total;
  useEffect(() => {
    setDiscount(0);
    setGiven(0);
    setError("");
    setCopied("");
  }, [bookingId]);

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

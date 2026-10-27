import { useState } from "react";
import type { FormEvent } from "react";
import type { Api } from "../../shared/api";
import {
  ApiError,
  json,
  message,
  uncertainMessage,
  useQuery,
} from "../../shared/api";
import { ErrorBox, Modal } from "../../shared/components/UI";
import { dateLabel } from "../../shared/time";
import BookingChangeProposalControl from "./BookingChangeProposalControl";
import { isQuotaRefusal, quotaReached } from "./QuotaNotice";
import CustomerBookingShare from "../clientes/CustomerBookingShare";
import type {
  Booking,
  Customer,
  Service,
  Span,
  TimeBlock,
  WorkingHours,
} from "./agendaModel";
import {
  blocksPath,
  bookingsPath,
  duration,
  hhmm,
  minutes,
  money,
  openSpans,
  quarterSteps,
  shown,
  shownLabel,
  whatsappLink,
} from "./agendaModel";

export type Draft = {
  date: string;
  time?: string;
  customerId?: string;
  serviceId?: string;
};
type Check = { kind: "ok" | "warn" | "stop"; text: string } | null;

const reasons = ["Almoço", "Pessoal", "Curso", "Folga"];
const shortDay = (date: string) =>
  dateLabel(date, { weekday: "short", day: "numeric", month: "short" }).replace(
    /\./g,
    "",
  );
const failure = (cause: unknown) =>
  cause instanceof ApiError && cause.uncertain
    ? uncertainMessage
    : isQuotaRefusal(cause)
      ? quotaReached()
      : message(cause);
const overlaps = (
  start: number,
  end: number,
  item: { startTime: string; endTime: string },
) => start < minutes(item.endTime) && minutes(item.startTime) < end;

function useDay(api: Api, date: string) {
  return useQuery<{ bookings: Booking[]; blocks: TimeBlock[] }>(
    `agenda-day:${date}`,
    async (signal) => {
      if (!/^\d{4}-\d{2}-\d{2}$/.test(date))
        return { bookings: [], blocks: [] };
      const [bookings, blocks] = await Promise.all([
        api<Booking[]>(`${bookingsPath}?from=${date}&to=${date}`, { signal }),
        api<TimeBlock[]>(`${blocksPath}?from=${date}&to=${date}`, { signal }),
      ]);
      return {
        bookings: bookings.filter((item) => item.status !== "Cancelado"),
        blocks,
      };
    },
  );
}

type Day = { bookings: Booking[]; blocks: TimeBlock[] } | undefined;

const taken = (day: Day, ignore?: string) => [
  ...(day?.bookings ?? []).filter((item) => item.id !== ignore),
  ...(day?.blocks ?? []),
];

function slotState(
  day: Day,
  spans: Span[],
  stamp: string,
  date: string,
  length: number,
  step: string,
  ignore?: string,
) {
  if (!date || `${date}T${step}` <= stamp) return "";
  const start = minutes(step);
  const end = start + length;
  if (taken(day, ignore).some((item) => overlaps(start, end, item)))
    return "busy";
  return spans.some((span) => start >= span.start && end <= span.end)
    ? "free"
    : "";
}

function slotCheck(
  day: Day,
  spans: Span[],
  stamp: string,
  date: string,
  time: string,
  length: number,
  ignore?: string,
  verb = "agendar",
): Check {
  if (!/^\d{2}:\d{2}$/.test(time) || !date) return null;
  const start = minutes(time);
  const end = start + length;
  if (`${date}T${time}` <= stamp)
    return { kind: "stop", text: "Esse horário já passou." };
  if (end >= 1440)
    return {
      kind: "stop",
      text: "O atendimento precisa terminar no mesmo dia.",
    };
  const clashes = [
    ...(day?.bookings ?? [])
      .filter((item) => item.id !== ignore && overlaps(start, end, item))
      .map((item) => `${item.customerName} às ${item.startTime.slice(0, 5)}`),
    ...(day?.blocks ?? [])
      .filter((item) => overlaps(start, end, item))
      .map((item) => `${item.reason} (bloqueio)`),
  ];
  if (clashes.length)
    return { kind: "stop", text: `Conflita com ${clashes.join(" e ")}.` };
  if (!spans.length)
    return {
      kind: "warn",
      text: `Este dia está fechado no seu horário de atendimento. Você pode ${verb} mesmo assim.`,
    };
  if (!spans.some((span) => start >= span.start && end <= span.end)) {
    const within = spans.find(
      (span) => start >= span.start && start < span.end,
    );
    return {
      kind: "warn",
      text: within
        ? `Termina às ${hhmm(end)}, depois do seu horário de atendimento (${hhmm(within.end)}). Você pode ${verb} mesmo assim.`
        : `Fora do seu horário de atendimento. Você pode ${verb} mesmo assim.`,
    };
  }
  return {
    kind: "ok",
    text: `Livre: ${shortDay(date)}, ${time}–${hhmm(end)}`,
  };
}

function TimeOptions({
  ready,
  slot,
}: {
  ready: boolean;
  slot: (step: string) => string;
}) {
  return (
    <>
      <option value="">Escolha o horário</option>
      {quarterSteps.map((step) => {
        const state = ready ? slot(step) : "";
        return (
          <option
            key={step}
            value={step}
            className={state ? `ag-slot-${state}` : undefined}
          >
            {state === "free"
              ? `${step} · livre`
              : state === "busy"
                ? `${step} · ocupado`
                : step}
          </option>
        );
      })}
    </>
  );
}

function CheckBox({ check }: { check: Check }) {
  if (!check) return null;
  return (
    <p className={`ag-check ${check.kind}`} role="status">
      {check.text}
    </p>
  );
}

export function BookingPanel({
  api,
  draft,
  current,
  stamp,
  hours,
  customers,
  services,
  close,
  done,
}: {
  api: Api;
  draft: Draft;
  current: string;
  stamp: string;
  hours?: WorkingHours;
  customers: Customer[];
  services: Service[];
  close: () => void;
  done: (booking: Booking) => void;
}) {
  const [customerId, setCustomerId] = useState(draft.customerId ?? "");
  const [serviceId, setServiceId] = useState(draft.serviceId ?? "");
  const [date, setDate] = useState(draft.date);
  const [time, setTime] = useState(draft.time ?? "");
  const [note, setNote] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const day = useDay(api, date);
  const service = services.find((item) => item.id === serviceId);
  const sorted = [...customers].sort((left, right) =>
    left.name.localeCompare(right.name, "pt-BR"),
  );

  const spans = openSpans(hours, date);
  const slot = (step: string) =>
    slotState(
      day.data,
      spans,
      stamp,
      date,
      service?.durationMinutes ?? 15,
      step,
    );
  const check: Check = service
    ? slotCheck(day.data, spans, stamp, date, time, service.durationMinutes)
    : null;

  async function save(event: FormEvent) {
    event.preventDefault();
    if (!customerId || !serviceId || !time || !date) {
      setError("Escolha o cliente, o serviço, o dia e o horário.");
      return;
    }
    if (check?.kind === "stop") return;
    setBusy(true);
    setError("");
    try {
      const created = await api<Booking>(
        bookingsPath,
        json("POST", {
          customerId,
          serviceId,
          date,
          startTime: time,
          note: note.trim() || undefined,
        }),
      );
      done(created);
    } catch (cause) {
      setError(failure(cause));
      day.reload();
    } finally {
      setBusy(false);
    }
  }

  return (
    <Modal side title="Novo agendamento" close={close} busy={busy}>
      <form
        className="modal-body ag-form"
        onSubmit={(event) => void save(event)}
        noValidate
      >
        <label>
          Cliente
          <select
            value={customerId}
            onChange={(event) => setCustomerId(event.target.value)}
          >
            <option value="">Escolha o cliente</option>
            {sorted.map((item) => (
              <option key={item.id} value={item.id}>
                {item.name}
              </option>
            ))}
          </select>
        </label>
        <a className="ag-link" href="#/atuacao">
          + Cadastrar cliente novo
        </a>
        <label>
          Serviço
          <select
            value={serviceId}
            onChange={(event) => setServiceId(event.target.value)}
          >
            <option value="">Escolha o serviço</option>
            {services.map((item) => (
              <option key={item.id} value={item.id}>
                {item.name} · {duration(item.durationMinutes)} ·{" "}
                {money(item.price)}
              </option>
            ))}
          </select>
        </label>
        <div className="ag-form-row">
          <label>
            Dia
            <input
              type="date"
              min={current}
              value={date}
              onChange={(event) => setDate(event.target.value)}
            />
          </label>
          <label>
            Horário
            <select
              value={time}
              onChange={(event) => setTime(event.target.value)}
            >
              <TimeOptions ready={Boolean(day.data)} slot={slot} />
            </select>
          </label>
        </div>
        <p className="ag-slot-legend">
          <span className="ag-slot-free">Livre</span>
          <span className="ag-slot-busy">Ocupado</span>
          <span>Sem cor: fora do seu horário</span>
        </p>
        <CheckBox check={check} />
        <label>
          Observação <em>(opcional)</em>
          <textarea
            maxLength={500}
            value={note}
            onChange={(event) => setNote(event.target.value)}
          />
        </label>
        {/* Integração WhatsApp: o aviso automático ao cliente entra aqui quando o envio existir. */}
        <p className="ag-help">
          O aviso automático pelo WhatsApp ainda não está ligado. Depois de
          agendar, envie o link do atendimento ao cliente.
        </p>
        <ErrorBox>{error}</ErrorBox>
        <div className="ag-form-actions">
          <button
            className="button secondary"
            type="button"
            onClick={close}
            disabled={busy}
          >
            Cancelar
          </button>
          <button
            className="button primary"
            disabled={busy || check?.kind === "stop"}
          >
            {busy ? "Agendando…" : "Agendar"}
          </button>
        </div>
      </form>
    </Modal>
  );
}

function DirectReschedule({
  api,
  booking,
  customer,
  current,
  stamp,
  hours,
  moved,
  finish,
}: {
  api: Api;
  booking: Booking;
  customer?: Customer;
  current: string;
  stamp: string;
  hours?: WorkingHours;
  moved: (text: string) => void;
  finish: () => void;
}) {
  const [date, setDate] = useState(booking.date);
  const [time, setTime] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [result, setResult] = useState<{ date: string; time: string } | null>(
    null,
  );
  const day = useDay(api, date);
  const spans = openSpans(hours, date);
  const length = booking.durationMinutes;
  const slot = (step: string) =>
    slotState(day.data, spans, stamp, date, length, step, booking.id);
  const check: Check =
    date === booking.date && time === booking.startTime.slice(0, 5)
      ? { kind: "stop", text: "Esse já é o horário atual." }
      : slotCheck(
          day.data,
          spans,
          stamp,
          date,
          time,
          length,
          booking.id,
          "mudar",
        );

  async function save(event: FormEvent) {
    event.preventDefault();
    if (!date || !time) {
      setError("Escolha o novo dia e o horário.");
      return;
    }
    if (check?.kind === "stop") return;
    setBusy(true);
    setError("");
    try {
      await api(
        `${bookingsPath}/${booking.id}/remarcar`,
        json("POST", { date, startTime: time }),
      );
      setResult({ date, time });
      moved(`Horário mudado para ${shortDay(date)} às ${time}.`);
    } catch (cause) {
      setError(failure(cause));
      day.reload();
    } finally {
      setBusy(false);
    }
  }

  if (result) {
    const first = booking.customerName.split(" ")[0];
    const text = `Olá, ${first}! Seu horário de ${booking.serviceName} mudou para ${dateLabel(result.date, { weekday: "long", day: "numeric", month: "long" })}, às ${result.time}. Qualquer dúvida, é só responder.`;
    return (
      <div className="ag-moved" role="status">
        <p>
          Horário mudado para {shortDay(result.date)} às {result.time}. O
          cliente não é avisado automaticamente.
        </p>
        {customer?.mobile ? (
          <a
            className="button primary"
            href={whatsappLink(customer.mobile, text)}
            target="_blank"
            rel="noreferrer"
          >
            Avisar {first} no WhatsApp
          </a>
        ) : (
          <p className="ag-help">
            Cliente sem WhatsApp cadastrado. Mensagem para enviar: {text}
          </p>
        )}
        <button type="button" className="button secondary" onClick={finish}>
          Fechar
        </button>
      </div>
    );
  }

  return (
    <form className="ag-form" onSubmit={(event) => void save(event)} noValidate>
      <div className="ag-form-row">
        <label>
          Novo dia
          <input
            type="date"
            min={current}
            value={date}
            onChange={(event) => setDate(event.target.value)}
          />
        </label>
        <label>
          Novo horário
          <select
            value={time}
            onChange={(event) => setTime(event.target.value)}
          >
            <TimeOptions ready={Boolean(day.data)} slot={slot} />
          </select>
        </label>
      </div>
      <CheckBox check={check} />
      <ErrorBox>{error}</ErrorBox>
      <button
        className="button primary"
        disabled={busy || check?.kind === "stop"}
      >
        {busy ? "Mudando…" : "Mudar horário"}
      </button>
    </form>
  );
}

export function BookingDetail({
  api,
  booking,
  customer,
  current,
  stamp,
  hours,
  close,
  changed,
  bookAgain,
}: {
  api: Api;
  booking: Booking;
  customer?: Customer;
  current: string;
  stamp: string;
  hours?: WorkingHours;
  close: () => void;
  changed: (text: string) => void;
  bookAgain: () => void;
}) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [mode, setMode] = useState<"" | "remarcar" | "cancelar">("");
  const [proposal, setProposal] = useState(false);
  const [pending, setPending] = useState("");
  const leave = () => {
    if (pending) changed(pending);
    close();
  };
  const state = shown(booking);
  const started = `${booking.date}T${booking.startTime.slice(0, 5)}` <= stamp;
  const scheduled = state === "agendado" || state === "confirmado";
  const first = booking.customerName.split(" ")[0];

  async function act(action: string, text: string, leave = false) {
    setBusy(true);
    setError("");
    try {
      await api(`${bookingsPath}/${booking.id}/${action}`, json("PUT"));
      setMode("");
      changed(text);
      if (leave) close();
    } catch (cause) {
      setError(failure(cause));
      changed("");
    } finally {
      setBusy(false);
    }
  }

  const actions: {
    key: string;
    label: string;
    tone: string;
    run: () => void;
  }[] = [];
  if (state === "agendado")
    actions.push({
      key: "confirmar",
      label: "Marcar confirmado",
      tone: "primary",
      run: () => void act("confirmar", "Marcado como confirmado."),
    });
  if (scheduled && booking.date === current)
    actions.push({
      key: "chegou",
      label: "Cliente chegou",
      tone: state === "confirmado" ? "primary" : "secondary",
      run: () => void act("chegou", `${first} em atendimento.`),
    });
  if (state === "chegou" || (scheduled && started))
    actions.push({
      key: "concluir",
      label: "Finalizar atendimento",
      tone: state === "chegou" ? "primary wide" : "secondary",
      run: () =>
        void act(
          "concluir",
          'Atendimento finalizado. Aparece em "A receber" no Financeiro.',
        ),
    });
  if (scheduled && !started)
    actions.push({
      key: "remarcar",
      label: "Remarcar",
      tone: "secondary",
      run: () => setMode("remarcar"),
    });
  if (scheduled && started)
    actions.push({
      key: "faltou",
      label: "Não compareceu",
      tone: "secondary",
      run: () => void act("nao-compareceu", "Marcado como não compareceu."),
    });
  if (scheduled)
    actions.push({
      key: "cancelar",
      label: "Cancelar agendamento",
      tone: "secondary danger-text wide",
      run: () => setMode("cancelar"),
    });
  if (state === "finalizado")
    actions.push({
      key: "pagar",
      label: "Registrar pagamento",
      tone: "primary wide",
      run: () => {
        window.location.hash = `#/financeiro?pagar=${booking.id}`;
      },
    });
  if (state === "faltou")
    actions.push({
      key: "de-novo",
      label: "Agendar de novo",
      tone: "primary wide",
      run: bookAgain,
    });

  return (
    <Modal side title={booking.customerName} close={leave} busy={busy}>
      <div className="modal-body ag-detail">
        <span className={`ag-chip s-${state}`}>{shownLabel[state]}</span>
        <dl className="ag-kv">
          <div>
            <dt>Serviço</dt>
            <dd>{booking.serviceName}</dd>
          </div>
          <div>
            <dt>Dia</dt>
            <dd>{shortDay(booking.date)}</dd>
          </div>
          <div>
            <dt>Horário</dt>
            <dd>
              {booking.startTime.slice(0, 5)}–{booking.endTime.slice(0, 5)}
            </dd>
          </div>
          <div>
            <dt>Valor</dt>
            <dd>{money(booking.price)}</dd>
          </div>
          {customer?.mobile ? (
            <div>
              <dt>WhatsApp</dt>
              <dd>{customer.mobile}</dd>
            </div>
          ) : null}
        </dl>
        {booking.note ? (
          <div className="ag-note">
            <strong>Observação</strong>
            <p>{booking.note}</p>
          </div>
        ) : null}
        <div className="ag-actions">
          {actions.map((item) => (
            <button
              key={item.key}
              type="button"
              className={`button ${item.tone}`}
              disabled={busy}
              aria-pressed={item.key === mode ? true : undefined}
              onClick={item.run}
            >
              {item.label}
            </button>
          ))}
        </div>
        {mode === "cancelar" ? (
          <div className="ag-confirm">
            <p>
              Cancelar o atendimento de {first} libera o horário. O cliente não
              é avisado automaticamente.
            </p>
            <button
              type="button"
              className="button danger"
              disabled={busy}
              onClick={() =>
                void act("cancelar", "Agendamento cancelado.", true)
              }
            >
              Confirmar cancelamento
            </button>
          </div>
        ) : null}
        {mode === "remarcar" ? (
          <div className="ag-reschedule">
            <DirectReschedule
              api={api}
              booking={booking}
              customer={customer}
              current={current}
              stamp={stamp}
              hours={hours}
              moved={setPending}
              finish={leave}
            />
            {pending ? null : (
              <>
                <button
                  type="button"
                  className="ag-link"
                  aria-expanded={proposal}
                  onClick={() => setProposal(!proposal)}
                >
                  Prefere que o cliente aceite antes? Enviar como proposta
                </button>
                {proposal ? (
                  <>
                    <p>
                      Pela proposta, o horário só muda na agenda quando o
                      cliente aceitar pelo link do atendimento.
                    </p>
                    <BookingChangeProposalControl
                      api={api}
                      basePath={bookingsPath}
                      bookingId={booking.id}
                      originalDate={booking.date}
                      originalStartTime={booking.startTime}
                    />
                    <CustomerBookingShare
                      api={api}
                      basePath={bookingsPath}
                      bookingId={booking.id}
                    />
                  </>
                ) : null}
              </>
            )}
          </div>
        ) : null}
        <ErrorBox>{error}</ErrorBox>
        {customer?.mobile ? (
          <a
            className="button secondary ag-whatsapp"
            href={whatsappLink(customer.mobile)}
            target="_blank"
            rel="noreferrer"
          >
            Abrir conversa no WhatsApp
          </a>
        ) : null}
      </div>
    </Modal>
  );
}

export function BlockPanel({
  api,
  initialDate,
  block,
  current,
  isPast,
  close,
  done,
  changed,
}: {
  api: Api;
  initialDate: string;
  block?: TimeBlock;
  current: string;
  isPast: (date: string, time: string) => boolean;
  close: () => void;
  done: (block: TimeBlock) => void;
  changed?: () => void;
}) {
  const [date, setDate] = useState(initialDate);
  const [start, setStart] = useState(block?.startTime.slice(0, 5) ?? "12:00");
  const [end, setEnd] = useState(block?.endTime.slice(0, 5) ?? "13:00");
  const [reason, setReason] = useState(block?.reason ?? reasons[0]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const day = useDay(api, date);
  const check: Check = (() => {
    if (!date || !/^\d{2}:\d{2}$/.test(start) || !/^\d{2}:\d{2}$/.test(end))
      return null;
    if (end <= start)
      return { kind: "stop", text: "O fim precisa ser depois do início." };
    if (!reason.trim())
      return { kind: "stop", text: "Escreva o motivo do bloqueio." };
    if (isPast(date, start))
      return { kind: "stop", text: "Esse horário já passou." };
    const taken = (day.data?.bookings ?? []).filter((item) =>
      overlaps(minutes(start), minutes(end), item),
    );
    if (taken.length)
      return {
        kind: "stop",
        text: `Há atendimentos nesse intervalo: ${taken
          .map(
            (item) => `${item.customerName} às ${item.startTime.slice(0, 5)}`,
          )
          .join(", ")}. Remarque antes de bloquear.`,
      };
    if (
      (day.data?.blocks ?? []).some(
        (item) =>
          item.id !== block?.id && overlaps(minutes(start), minutes(end), item),
      )
    )
      return { kind: "stop", text: "Já existe um bloqueio nesse intervalo." };
    return null;
  })();

  const create = (value: {
    date: string;
    startTime: string;
    endTime: string;
    reason: string;
  }) => api<TimeBlock>(blocksPath, json("POST", value));

  async function replace(old: TimeBlock) {
    const next = {
      date,
      startTime: start,
      endTime: end,
      reason: reason.trim(),
    };
    if (old.date !== date || !overlaps(minutes(start), minutes(end), old)) {
      const created = await create(next);
      try {
        await api(`${blocksPath}/${old.id}`, json("DELETE"));
      } catch {
        changed?.();
        setError(
          "O novo horário foi bloqueado, mas o bloqueio antigo continua. Remova-o pela agenda.",
        );
        return;
      }
      return done(created);
    }
    await api(`${blocksPath}/${old.id}`, json("DELETE"));
    try {
      done(await create(next));
    } catch (cause) {
      try {
        await create({
          date: old.date,
          startTime: old.startTime.slice(0, 5),
          endTime: old.endTime.slice(0, 5),
          reason: old.reason,
        });
        setError(`${failure(cause)} O bloqueio anterior foi mantido.`);
      } catch {
        setError(
          `${failure(cause)} Não foi possível manter o bloqueio anterior (${old.startTime.slice(0, 5)}–${old.endTime.slice(0, 5)}). Bloqueie esse horário de novo.`,
        );
      }
      changed?.();
    }
  }

  async function save(event: FormEvent) {
    event.preventDefault();
    if (!check && date) {
      setBusy(true);
      setError("");
      try {
        if (block) await replace(block);
        else
          done(
            await create({
              date,
              startTime: start,
              endTime: end,
              reason: reason.trim(),
            }),
          );
      } catch (cause) {
        setError(failure(cause));
        day.reload();
      } finally {
        setBusy(false);
      }
    }
  }

  return (
    <Modal
      side
      title={block ? "Editar bloqueio" : "Bloquear horário"}
      close={close}
      busy={busy}
    >
      <form
        className="modal-body ag-form"
        onSubmit={(event) => void save(event)}
        noValidate
      >
        <label>
          Dia
          <input
            type="date"
            min={current}
            value={date}
            onChange={(event) => setDate(event.target.value)}
          />
        </label>
        <div className="ag-form-row">
          <label>
            Início
            <select
              value={start}
              onChange={(event) => setStart(event.target.value)}
            >
              {quarterSteps.map((step) => (
                <option key={step}>{step}</option>
              ))}
            </select>
          </label>
          <label>
            Fim
            <select
              value={end}
              onChange={(event) => setEnd(event.target.value)}
            >
              {quarterSteps.map((step) => (
                <option key={step}>{step}</option>
              ))}
            </select>
          </label>
        </div>
        <label>
          Motivo
          <input
            value={reason}
            maxLength={60}
            placeholder="Ex.: Almoço, consulta médica, viagem"
            onChange={(event) => setReason(event.target.value)}
          />
        </label>
        <div
          className="acc-suggestions"
          role="group"
          aria-label="Sugestões de motivo"
        >
          {reasons.map((item) => (
            <button
              key={item}
              type="button"
              aria-pressed={reason.trim() === item}
              onClick={() => setReason(item)}
            >
              {item}
            </button>
          ))}
        </div>
        <p className="ag-help">
          Ninguém consegue agendar neste horário enquanto o bloqueio existir.
        </p>
        <CheckBox check={check} />
        <ErrorBox>{error}</ErrorBox>
        <div className="ag-form-actions">
          <button
            className="button secondary"
            type="button"
            onClick={close}
            disabled={busy}
          >
            Cancelar
          </button>
          <button className="button primary" disabled={busy || !!check}>
            {busy
              ? block
                ? "Salvando…"
                : "Bloqueando…"
              : block
                ? "Salvar"
                : "Bloquear"}
          </button>
        </div>
      </form>
    </Modal>
  );
}

export function BlockDetail({
  api,
  block,
  close,
  done,
  edit,
}: {
  api: Api;
  block: TimeBlock;
  close: () => void;
  done: () => void;
  edit?: () => void;
}) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  async function remove() {
    setBusy(true);
    setError("");
    try {
      await api(`${blocksPath}/${block.id}`, json("DELETE"));
      done();
    } catch (cause) {
      setError(failure(cause));
    } finally {
      setBusy(false);
    }
  }
  return (
    <Modal side title={block.reason} close={close} busy={busy}>
      <div className="modal-body ag-detail">
        <dl className="ag-kv">
          <div>
            <dt>Dia</dt>
            <dd>{shortDay(block.date)}</dd>
          </div>
          <div>
            <dt>Horário</dt>
            <dd>
              {block.startTime.slice(0, 5)}–{block.endTime.slice(0, 5)}
            </dd>
          </div>
        </dl>
        <p className="ag-help">
          Ninguém consegue agendar neste horário enquanto o bloqueio existir.
        </p>
        <ErrorBox>{error}</ErrorBox>
        {edit ? (
          <button
            type="button"
            className="button secondary"
            disabled={busy}
            onClick={edit}
          >
            Editar bloqueio
          </button>
        ) : null}
        <button
          type="button"
          className="button secondary danger-text"
          disabled={busy}
          onClick={() => void remove()}
        >
          {busy ? "Removendo…" : "Remover bloqueio"}
        </button>
      </div>
    </Modal>
  );
}

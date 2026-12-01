import { useState } from "react";
import type { FormEvent } from "react";
import type { Api } from "../../shared/api";
import { json } from "../../shared/api";
import { ErrorBox, Modal } from "../../shared/components/UI";
import { reais } from "../../shared/format";
import { clock, dateLabel, shortDay } from "../../shared/time";
import BookingChangeProposalControl from "./BookingChangeProposalControl";
import CustomerBookingShare from "../clientes/CustomerBookingShare";
import type { Booking, Customer, Service, WorkingHours } from "./agendaModel";
import {
  bookingsPath,
  duration,
  openSpans,
  shown,
  shownLabel,
  whatsappLink,
} from "./agendaModel";
import { failure, slotCheck, slotState, useDay } from "./slotModel";
import { CheckBox, TimeOptions } from "./SlotControls";
import type { Check } from "./slotModel";

export type Draft = {
  date: string;
  time?: string;
  customerId?: string;
  serviceId?: string;
};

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
                {reais(item.price)}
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
    date === booking.date && time === clock(booking.startTime)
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
  refreshing,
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
  refreshing?: boolean;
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
  const started = `${booking.date}T${clock(booking.startTime)}` <= stamp;
  const scheduled = state === "agendado" || state === "confirmado";
  const live = scheduled && booking.status !== "Cancelado";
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
              {clock(booking.startTime)}–{clock(booking.endTime)}
            </dd>
          </div>
          <div>
            <dt>Valor</dt>
            <dd>{reais(booking.price)}</dd>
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
              disabled={busy || refreshing}
              aria-pressed={item.key === mode ? true : undefined}
              onClick={item.run}
            >
              {item.label}
            </button>
          ))}
        </div>
        {mode === "cancelar" && live ? (
          <div className="ag-confirm">
            <p>
              Cancelar o atendimento de {first} libera o horário. O cliente não
              é avisado automaticamente.
            </p>
            <button
              type="button"
              className="button danger"
              disabled={busy || refreshing}
              onClick={() =>
                void act("cancelar", "Agendamento cancelado.", true)
              }
            >
              Confirmar cancelamento
            </button>
          </div>
        ) : null}
        {mode === "remarcar" && live && !started ? (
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

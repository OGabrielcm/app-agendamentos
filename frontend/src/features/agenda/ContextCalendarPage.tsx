import { useEffect, useRef, useState } from "react";
import type { Api } from "../../shared/api";
import { useQuery } from "../../shared/api";
import { ErrorBox, Modal, Spinner } from "../../shared/components/UI";
import CompanyBookingCreate from "./CompanyBookingCreate";
import CompanyAgreementExceptionPreview from "./CompanyAgreementExceptionPreview";
import PersonalBookingCreate from "./PersonalBookingCreate";
import WeekGrid from "./WeekGrid";
import BookingOutcome from "./BookingOutcome";
import CustomerBookingShare from "../clientes/CustomerBookingShare";
import BookingChangeProposalControl from "./BookingChangeProposalControl";
import SeriesCancellationControl from "./SeriesCancellationControl";
import SeriesProposalControl from "./SeriesProposalControl";
import AgendaAssistant from "./AgendaAssistant";
import BookingFinancialSnapshot from "../financeiro/BookingFinancialSnapshot";
import { dateLabel, moveDay, officeStamp, today } from "../../shared/time";
import { professionalMode } from "../../shared/mode";

type Company = {
  id: string;
  nome: string;
  acesso: string;
  modoCatalogo: string;
  podeGerirAgenda: boolean;
};
type OwnBooking = {
  id: string;
  seriesId?: string | null;
  seriesIndex?: number | null;
  companyId: string | null;
  companyName: string | null;
  customerName: string;
  serviceName: string;
  date: string;
  startTime: string;
  endTime: string;
  status: string;
  cancelledByCustomer: boolean;
  cancellationNote: string | null;
  canReadFinancialSnapshot: boolean;
};
type ContractedBlock = {
  companyId: string;
  companyName: string;
  spaceName: string;
  date: string;
  startTime: string;
  endTime: string;
};
type OwnCalendar = {
  bookings: OwnBooking[];
  contractedBlocks: ContractedBlock[];
};
type CompanyBooking = {
  id: string;
  seriesId?: string | null;
  seriesIndex?: number | null;
  professionalId: string;
  spaceId: string;
  professionalName: string;
  spaceName: string;
  customerName: string;
  serviceName: string;
  date: string;
  startTime: string;
  endTime: string;
  status: string;
  canManage: boolean;
  cancelledByCustomer: boolean;
  cancellationNote: string | null;
  canReadFinancialSnapshot: boolean;
};

const emptyCalendar: OwnCalendar = { bookings: [], contractedBlocks: [] };
const statusText: Record<string, string> = {
  Agendado: "Agendado",
  Concluido: "Concluído",
  Cancelado: "Cancelado",
  NaoCompareceu: "Não compareceu",
};
const dayFormat: Intl.DateTimeFormatOptions = {
  weekday: "long",
  day: "numeric",
  month: "long",
};
const time = (value: string) => value.slice(0, 5);
const bookingBasePath = (
  contextId: string,
  item: OwnBooking | CompanyBooking,
) => {
  if (contextId !== "mine") return `/api/v2/empresas/${contextId}/agendamentos`;
  const companyId = (item as OwnBooking).companyId;
  return companyId
    ? `/api/v2/empresas/${companyId}/agendamentos`
    : "/api/v2/particular/agendamentos";
};

function bookingStart(zoneId: string, shown: string) {
  const current = today(zoneId);
  if (shown > current) return { date: shown };
  const stamp = officeStamp(zoneId);
  const minute =
    Math.ceil(
      (Number(stamp.slice(11, 13)) * 60 + Number(stamp.slice(14, 16)) + 1) / 15,
    ) * 15;
  return {
    date: current,
    time:
      minute < 24 * 60
        ? `${String(Math.floor(minute / 60)).padStart(2, "0")}:${String(minute % 60).padStart(2, "0")}`
        : undefined,
  };
}

export default function ContextCalendarPage({
  api,
  actorId,
}: {
  api: Api;
  actorId: string;
}) {
  const [contextId, setContextId] = useState("mine");
  const [view, setView] = useState<"dia" | "semana">("semana");
  const [date, setDate] = useState(() => new Date().toISOString().slice(0, 10));
  const dateChosen = useRef(false);
  const [professionalId, setProfessionalId] = useState("");
  const [selectedId, setSelectedId] = useState("");
  const [newBooking, setNewBooking] = useState<{
    date: string;
    time?: string;
    customerId?: string;
  } | null>(null);
  const zone = useQuery<{ timeZoneId: string }>("v2-calendar-zone", (signal) =>
    api("/api/v2/fuso-horario", { signal }),
  );
  const zoneId = zone.data?.timeZoneId;
  useEffect(() => {
    if (!professionalMode || !zoneId) return;
    const open = () => {
      const match = /[?&]cliente=([0-9a-fA-F-]{36})/.exec(window.location.hash);
      if (!match) return;
      window.history.replaceState(null, "", "#/agenda");
      setNewBooking({
        ...bookingStart(zoneId, today(zoneId)),
        customerId: match[1],
      });
    };
    open();
    window.addEventListener("hashchange", open);
    return () => window.removeEventListener("hashchange", open);
  }, [zoneId]);
  useEffect(() => {
    if (zoneId)
      setDate((current) => (dateChosen.current ? current : today(zoneId)));
  }, [zoneId]);
  const companies = useQuery<Company[]>("v2-calendar-companies", (signal) =>
    professionalMode
      ? Promise.resolve([])
      : api("/api/v2/empresas", { signal }),
  );
  const weekStart = moveDay(
    date,
    -((new Date(date + "T12:00:00Z").getUTCDay() + 6) % 7),
  );
  const from = view === "semana" ? weekStart : date;
  const to = view === "semana" ? moveDay(weekStart, 6) : date;
  const own = useQuery<OwnCalendar>(
    `v2-own-calendar:${contextId}:${from}:${to}`,
    (signal) =>
      contextId === "mine"
        ? api(`/api/v2/minha-agenda?from=${from}&to=${to}`, { signal })
        : Promise.resolve(emptyCalendar),
  );
  const companyBookings = useQuery<CompanyBooking[]>(
    `v2-company-calendar:${contextId}:${from}:${to}`,
    (signal) =>
      contextId === "mine"
        ? Promise.resolve([])
        : api(
            `/api/v2/empresas/${contextId}/agendamentos?from=${from}&to=${to}`,
            { signal },
          ),
  );
  const selectedCompany = companies.data?.find((item) => item.id === contextId);
  const visible =
    contextId === "mine"
      ? professionalMode
        ? own.data?.bookings.filter((item) => item.companyId === null)
        : own.data?.bookings
      : companyBookings.data;
  const professionals = Array.from(
    new Map(
      (companyBookings.data ?? []).map((item) => [
        item.professionalId,
        item.professionalName,
      ]),
    ),
  ).sort((left, right) => left[1].localeCompare(right[1], "pt-BR"));
  const shown =
    contextId === "mine" || !professionalId
      ? visible
      : companyBookings.data?.filter(
          (item) => item.professionalId === professionalId,
        );
  const days =
    view === "semana"
      ? Array.from({ length: 7 }, (_, index) => moveDay(from, index))
      : [date];
  const loading = contextId === "mine" ? own.loading : companyBookings.loading;
  const error = contextId === "mine" ? own.error : companyBookings.error;
  const reload = contextId === "mine" ? own.reload : companyBookings.reload;

  const renderAppointment = (item: OwnBooking | CompanyBooking) => (
    <article className="context-calendar-appointment" key={item.id}>
      <strong>
        {time(item.startTime)}–{time(item.endTime)}
      </strong>
      <div>
        <h3>{item.customerName}</h3>
        <p>
          {item.serviceName} · {statusText[item.status] ?? item.status}
        </p>
        {professionalMode ? null : (
          <small>
            {contextId === "mine"
              ? ((item as OwnBooking).companyName ?? "Particular")
              : `${(item as CompanyBooking).professionalName} · ${(item as CompanyBooking).spaceName}`}
          </small>
        )}
        {item.cancelledByCustomer ? (
          <p role="status">
            Cancelado pelo cliente
            {item.cancellationNote ? `: ${item.cancellationNote}` : "."}
          </p>
        ) : null}
        {item.canReadFinancialSnapshot && !professionalMode ? (
          <BookingFinancialSnapshot
            key={`snapshot:${contextId}:${item.id}`}
            api={api}
            bookingId={item.id}
          />
        ) : null}
      </div>
      {item.status === "Agendado" &&
      zoneId &&
      `${item.date}T${time(item.startTime)}` >
        officeStamp(zoneId).slice(0, 16) &&
      (contextId === "mine" || (item as CompanyBooking).canManage) ? (
        <>
          {item.seriesId ? (
            <>
              <SeriesCancellationControl
                api={api}
                basePath={bookingBasePath(contextId, item)}
                bookingId={item.id}
                onChanged={reload}
              />
              {professionalMode ? null : (
                <SeriesProposalControl
                  api={api}
                  basePath={bookingBasePath(contextId, item)}
                  bookingId={item.id}
                />
              )}
            </>
          ) : null}
          <CustomerBookingShare
            api={api}
            basePath={bookingBasePath(contextId, item)}
            bookingId={item.id}
          />
          <BookingChangeProposalControl
            api={api}
            basePath={bookingBasePath(contextId, item)}
            bookingId={item.id}
            originalDate={item.date}
            originalStartTime={item.startTime}
            companyId={contextId === "mine" ? undefined : contextId}
            currentProfessionalId={
              contextId === "mine"
                ? undefined
                : (item as CompanyBooking).professionalId
            }
            currentSpaceId={
              contextId === "mine"
                ? undefined
                : (item as CompanyBooking).spaceId
            }
            canTransfer={
              contextId !== "mine" &&
              companies.data?.some(
                (company) =>
                  company.id === contextId && company.podeGerirAgenda,
              ) === true
            }
            catalogMode={
              contextId === "mine"
                ? undefined
                : companies.data?.find((company) => company.id === contextId)
                    ?.modoCatalogo
            }
          />
        </>
      ) : null}
      {contextId === "mine" &&
      item.status === "Agendado" &&
      zoneId &&
      `${item.date}T${time(item.startTime)}` <=
        officeStamp(zoneId).slice(0, 16) ? (
        <BookingOutcome
          api={api}
          basePath={bookingBasePath(contextId, item)}
          bookingId={item.id}
          personal={(item as OwnBooking).companyId === null}
          onChanged={own.reload}
        />
      ) : null}
      {contextId !== "mine" &&
      (item as CompanyBooking).canManage &&
      item.status === "Agendado" &&
      zoneId &&
      `${item.date}T${time(item.startTime)}` <=
        officeStamp(zoneId).slice(0, 16) ? (
        <BookingOutcome
          api={api}
          basePath={bookingBasePath(contextId, item)}
          bookingId={item.id}
          personal={false}
          onChanged={companyBookings.reload}
        />
      ) : null}
    </article>
  );
  return (
    <section className="page">
      <header className="page-header">
        <div>
          {professionalMode ? (
            <>
              <h1>Agenda</h1>
              <p>Seus atendimentos marcados.</p>
            </>
          ) : (
            <>
              <p className="eyebrow">ATUAÇÃO V2</p>
              <h1>Calendário de atendimentos</h1>
              <p>
                Seus compromissos e os horários de cada empresa, no contexto
                certo.
              </p>
            </>
          )}
        </div>
      </header>
      {contextId === "mine" && !professionalMode ? (
        <AgendaAssistant api={api} from={from} to={to} />
      ) : null}
      <div
        className={
          professionalMode
            ? "panel access-panel agenda-week-panel"
            : "panel access-panel"
        }
      >
        {professionalMode ? (
          <div className="agenda-week-toolbar">
            <h2>
              {dateLabel(from, { day: "numeric", month: "short" })} –{" "}
              {dateLabel(to, {
                day: "numeric",
                month: "short",
                year: "numeric",
              })}
            </h2>
            <div className="agenda-week-toolbar-actions">
              <button
                className="button primary"
                type="button"
                disabled={!zoneId}
                onClick={() => {
                  if (zoneId) setNewBooking(bookingStart(zoneId, date));
                }}
              >
                Novo atendimento
              </button>
              <button
                className="button"
                type="button"
                aria-label="Semana anterior"
                onClick={() => {
                  dateChosen.current = true;
                  setDate((current) => moveDay(current, -7));
                }}
              >
                ‹
              </button>
              <button
                className="button"
                type="button"
                onClick={() => {
                  dateChosen.current = true;
                  if (zoneId) setDate(today(zoneId));
                }}
              >
                Hoje
              </button>
              <button
                className="button"
                type="button"
                aria-label="Próxima semana"
                onClick={() => {
                  dateChosen.current = true;
                  setDate((current) => moveDay(current, 7));
                }}
              >
                ›
              </button>
              <button className="button" type="button" onClick={reload}>
                Atualizar
              </button>
            </div>
          </div>
        ) : (
          <>
            <div className="context-calendar-toolbar">
              {professionalMode ? null : (
                <label>
                  Agenda
                  <select
                    value={contextId}
                    onChange={(event) => {
                      setContextId(event.target.value);
                      setProfessionalId("");
                    }}
                  >
                    <option value="mine">
                      Minha agenda · todas as atuações
                    </option>
                    {companies.data?.map((company) => (
                      <option key={company.id} value={company.id}>
                        {company.nome} · empresa
                      </option>
                    ))}
                  </select>
                </label>
              )}
              <div
                className="view-switch"
                role="group"
                aria-label="Período do calendário"
              >
                <button
                  className="button secondary"
                  aria-pressed={view === "dia"}
                  onClick={() => setView("dia")}
                >
                  Dia
                </button>
                <button
                  className="button secondary"
                  aria-pressed={view === "semana"}
                  onClick={() => setView("semana")}
                >
                  Semana
                </button>
              </div>
              <label>
                Data de referência
                <input
                  type="date"
                  value={date}
                  onFocus={() => {
                    dateChosen.current = true;
                  }}
                  onInput={(event) => {
                    if (event.currentTarget.value) {
                      dateChosen.current = true;
                      setDate(event.currentTarget.value);
                    }
                  }}
                  onChange={(event) => {
                    if (event.target.value) {
                      dateChosen.current = true;
                      setDate(event.target.value);
                    }
                  }}
                />
              </label>
              <button className="button" type="button" onClick={reload}>
                Atualizar
              </button>
            </div>
            <div className="context-calendar-navigation">
              <button
                className="button"
                type="button"
                onClick={() => {
                  dateChosen.current = true;
                  setDate(moveDay(date, view === "semana" ? -7 : -1));
                }}
              >
                Anterior
              </button>
              <strong>
                {dateLabel(from)}
                {from === to ? "" : ` a ${dateLabel(to)}`}
              </strong>
              <button
                className="button"
                type="button"
                onClick={() => {
                  dateChosen.current = true;
                  setDate(moveDay(date, view === "semana" ? 7 : 1));
                }}
              >
                Próximo
              </button>
            </div>
          </>
        )}
        {professionalMode ? null : contextId === "mine" ? (
          <p>
            Os períodos reservados nas empresas aparecem mesmo sem cliente
            marcado. Só você vê aqui os seus atendimentos particulares.
          </p>
        ) : (
          <p>
            {selectedCompany?.nome ?? "Empresa selecionada"}: a lista respeita o
            acesso concedido a você nesta empresa.
          </p>
        )}
        {contextId !== "mine" && professionals.length ? (
          <label className="context-calendar-filter">
            Profissional com atendimento no período
            <select
              value={professionalId}
              onChange={(event) => setProfessionalId(event.target.value)}
            >
              <option value="">Todos os visíveis</option>
              {professionals.map(([id, name]) => (
                <option key={id} value={id}>
                  {name}
                </option>
              ))}
            </select>
          </label>
        ) : null}
        {zone.loading || companies.loading ? <Spinner /> : null}
        {zone.error ? (
          <ErrorBox retry={zone.reload}>{zone.error}</ErrorBox>
        ) : null}
        {companies.error ? (
          <ErrorBox retry={companies.reload}>{companies.error}</ErrorBox>
        ) : null}
        {loading ? <Spinner /> : null}
        {error ? <ErrorBox retry={reload}>{error}</ErrorBox> : null}
        {!loading && !error && professionalMode ? (
          <>
            <WeekGrid
              days={days}
              bookings={shown ?? []}
              blocks={own.data?.contractedBlocks ?? []}
              today={zoneId ? today(zoneId) : undefined}
              now={zoneId ? officeStamp(zoneId).slice(11, 16) : undefined}
              selectedId={selectedId}
              onSelect={setSelectedId}
              onSlot={(slotDate, slotTime) =>
                setNewBooking({ date: slotDate, time: slotTime })
              }
            />
            {(() => {
              const selected = (shown ?? []).find(
                (item) => item.id === selectedId,
              );
              return selected ? (
                <div className="agenda-week-detail">
                  <h2>{dateLabel(selected.date, dayFormat)}</h2>
                  {renderAppointment(selected)}
                </div>
              ) : (
                <p className="context-calendar-empty">
                  Clique em um horário vazio para marcar, ou em um atendimento
                  para ver o link do cliente e propor outro horário.
                </p>
              );
            })()}
          </>
        ) : null}
        {!loading && !error && !professionalMode ? (
          <div className="context-calendar-days">
            {days.map((day) => {
              const appointments = (shown ?? []).filter(
                (item) => item.date === day,
              );
              const blocks =
                contextId === "mine"
                  ? (own.data?.contractedBlocks ?? []).filter(
                      (item) => item.date === day,
                    )
                  : [];
              return (
                <section className="context-calendar-day" key={day}>
                  <h2>{dateLabel(day, dayFormat)}</h2>
                  {blocks.map((block, index) => (
                    <div
                      className="context-calendar-block"
                      key={`${block.companyId}:${index}`}
                    >
                      <strong>
                        {time(block.startTime)}–{time(block.endTime)}
                      </strong>
                      <span>
                        {professionalMode
                          ? "Horário indisponível"
                          : `Reservado · ${block.companyName} · ${block.spaceName}`}
                      </span>
                    </div>
                  ))}
                  {appointments.map(renderAppointment)}
                  {!blocks.length && !appointments.length ? (
                    <p className="context-calendar-empty">
                      Sem horários neste dia.
                    </p>
                  ) : null}
                </section>
              );
            })}
          </div>
        ) : null}
      </div>
      {contextId === "mine" && zoneId && !professionalMode ? (
        <PersonalBookingCreate
          api={api}
          initialDate={date < today(zoneId) ? today(zoneId) : date}
          onCreated={(createdDate) => {
            dateChosen.current = true;
            setDate(createdDate);
            own.reload();
          }}
        />
      ) : null}
      {professionalMode && newBooking ? (
        <Modal
          title="Novo atendimento"
          subtitle="Escolha o cliente, o serviço e o horário."
          side
          close={() => setNewBooking(null)}
        >
          <PersonalBookingCreate
            api={api}
            embedded
            initialDate={newBooking.date}
            initialTime={newBooking.time}
            initialCustomerId={newBooking.customerId}
            onCreated={(createdDate) => {
              dateChosen.current = true;
              setDate(createdDate);
              own.reload();
            }}
            onDone={() => setNewBooking(null)}
          />
        </Modal>
      ) : null}
      {contextId !== "mine" && zoneId ? (
        <CompanyAgreementExceptionPreview
          key={`exception:${contextId}`}
          api={api}
          actorId={actorId}
          companyId={contextId}
          companyName={selectedCompany?.nome ?? "Empresa"}
          initialDate={date < today(zoneId) ? today(zoneId) : date}
          zoneId={zoneId}
          onReservationCreated={companyBookings.reload}
        />
      ) : null}
      {contextId !== "mine" && zoneId ? (
        <CompanyBookingCreate
          key={contextId}
          api={api}
          companyId={contextId}
          companyName={selectedCompany?.nome ?? "Empresa"}
          catalogMode={selectedCompany?.modoCatalogo ?? "Centralizado"}
          initialDate={date < today(zoneId) ? today(zoneId) : date}
          zoneId={zoneId}
          onCreated={(createdDate) => {
            dateChosen.current = true;
            setDate(createdDate);
            companyBookings.reload();
          }}
        />
      ) : null}
    </section>
  );
}

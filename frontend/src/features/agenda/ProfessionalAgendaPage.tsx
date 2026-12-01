import { useEffect, useState } from "react";
import type { Api } from "../../shared/api";
import { useQuery } from "../../shared/api";
import { ErrorBox, Spinner } from "../../shared/components/UI";
import { plural, reais } from "../../shared/format";
import {
  clock,
  dateLabel,
  moveDay,
  officeStamp,
  shortDay,
  today,
} from "../../shared/time";
import WeekGrid from "./WeekGrid";
import QuotaNotice from "./QuotaNotice";
import { BookingDetail, BookingPanel } from "./AgendaPanels";
import { BlockDetail, BlockPanel } from "./BlockPanels";
import type { Draft } from "./AgendaPanels";
import type {
  Booking,
  Customer,
  Service,
  TimeBlock,
  WorkingHours,
} from "./agendaModel";
import {
  blocksPath,
  bookingsPath,
  busySpans,
  duration,
  freeSpans,
  hhmm,
  minutes,
  monthRange,
  nextQuarter,
  occupancy,
  openSpans,
  shiftMonth,
  shown,
  shownLabel,
  weekStart,
  workingHoursPath,
} from "./agendaModel";

type View = "dia" | "semana" | "mes";
type MobileView = "lista" | "grade" | "mes";
type Panel =
  | { kind: "new"; draft: Draft }
  | { kind: "booking"; id: string }
  | { kind: "block-new"; date: string }
  | { kind: "block"; id: string }
  | { kind: "block-edit"; block: TimeBlock }
  | null;

const legend = [
  "agendado",
  "confirmado",
  "chegou",
  "finalizado",
  "faltou",
] as const;
const longDay = (date: string) =>
  dateLabel(date, { weekday: "long", day: "numeric", month: "long" }).replace(
    /^./,
    (c) => c.toUpperCase(),
  );
function relativeDay(date: string, current: string) {
  const days = Math.round(
    (Date.parse(date + "T12:00:00Z") - Date.parse(current + "T12:00:00Z")) /
      86400000,
  );
  if (!days) return "hoje";
  if (days === 1) return "amanhã";
  if (days === -1) return "ontem";
  return days > 0 ? `em ${days} dias` : `há ${-days} dias`;
}

function useNarrow() {
  const query = "(max-width: 760px)";
  const [narrow, setNarrow] = useState(() => window.matchMedia(query).matches);
  useEffect(() => {
    const media = window.matchMedia(query);
    const update = () => setNarrow(media.matches);
    media.addEventListener("change", update);
    return () => media.removeEventListener("change", update);
  }, []);
  return narrow;
}

export default function ProfessionalAgendaPage({ api }: { api: Api }) {
  const zone = useQuery<{ timeZoneId: string }>("agenda-zone", (signal) =>
    api("/api/v2/fuso-horario", { signal }),
  );
  const zoneId = zone.data?.timeZoneId;
  const [stamp, setStamp] = useState("");
  useEffect(() => {
    if (!zoneId) return;
    const tick = () => setStamp(officeStamp(zoneId).slice(0, 16));
    tick();
    const timer = window.setInterval(tick, 30000);
    return () => window.clearInterval(timer);
  }, [zoneId]);
  const current = stamp.slice(0, 10);
  const now = stamp.slice(11, 16);
  const narrow = useNarrow();
  const [view, setView] = useState<View>("dia");
  const [mobileView, setMobileView] = useState<MobileView>("lista");
  const [date, setDate] = useState("");
  const [panel, setPanel] = useState<Panel>(null);
  const [notice, setNotice] = useState("");
  useEffect(() => {
    if (current && !date) setDate(current);
  }, [current, date]);
  useEffect(() => {
    if (!notice) return;
    const timer = window.setTimeout(() => setNotice(""), 3500);
    return () => window.clearTimeout(timer);
  }, [notice]);
  useEffect(() => {
    if (!zoneId) return;
    const open = () => {
      if (/[?&]bloquear=1(&|$)/.test(window.location.hash)) {
        window.history.replaceState(null, "", "#/agenda");
        setPanel({ kind: "block-new", date: today(zoneId) });
        return;
      }
      const match = /[?&]cliente=([0-9a-fA-F-]{36})/.exec(window.location.hash);
      if (!match) return;
      window.history.replaceState(null, "", "#/agenda");
      setPanel({
        kind: "new",
        draft: { date: today(zoneId), customerId: match[1] },
      });
    };
    open();
    window.addEventListener("hashchange", open);
    return () => window.removeEventListener("hashchange", open);
  }, [zoneId]);

  const active: View = narrow ? (mobileView === "mes" ? "mes" : "dia") : view;
  const monday = date ? weekStart(date) : "";
  const range = !date
    ? null
    : active === "mes"
      ? monthRange(date)
      : { from: monday, to: moveDay(monday, 6) };
  const key = range ? `${range.from}:${range.to}` : "";
  const hours = useQuery<WorkingHours>("working-hours", (signal) =>
    api(workingHoursPath, { signal }),
  );
  const bookings = useQuery<Booking[]>(`agenda-bookings:${key}`, (signal) =>
    range
      ? api(`${bookingsPath}?from=${range.from}&to=${range.to}`, { signal })
      : Promise.resolve([]),
  );
  const blocks = useQuery<TimeBlock[]>(`agenda-blocks:${key}`, (signal) =>
    range
      ? api(`${blocksPath}?from=${range.from}&to=${range.to}`, { signal })
      : Promise.resolve([]),
  );
  const customers = useQuery<Customer[]>("agenda-customers", (signal) =>
    api("/api/v2/particular/clientes", { signal }),
  );
  const services = useQuery<Service[]>("agenda-services", (signal) =>
    api("/api/v2/particular/servicos", { signal }),
  );
  const [held, setHeld] = useState<{ key: string; booking: Booking } | null>(
    null,
  );
  const reloaded = bookings.data !== undefined || bookings.error !== undefined;
  useEffect(() => {
    if (reloaded) setHeld(null);
  }, [reloaded]);
  const [quotaVersion, setQuotaVersion] = useState(0);
  const reload = () => {
    bookings.reload();
    blocks.reload();
    setQuotaVersion((value) => value + 1);
  };

  if (zone.loading || hours.loading || !date) return <Spinner />;
  if (zone.error || hours.error)
    return (
      <ErrorBox
        retry={() => {
          zone.reload();
          hours.reload();
        }}
      >
        {zone.error || hours.error}
      </ErrorBox>
    );

  const visible = (bookings.data ?? []).filter(
    (item) => item.status !== "Cancelado",
  );
  const blockList = blocks.data ?? [];
  const week = Array.from({ length: 7 }, (_, index) =>
    moveDay(monday, index),
  ).filter(
    (day, index) =>
      index < 6 ||
      openSpans(hours.data, day).length > 0 ||
      visible.some((item) => item.date === day),
  );
  const dayItems = (day: string) => visible.filter((item) => item.date === day);
  const isPast = (day: string, time: string) => `${day}T${time}` <= stamp;
  const open = (draft: Draft) => setPanel({ kind: "new", draft });
  const openAt = (day: string, time?: string) => {
    if (time) return open({ date: day, time });
    const start =
      day === current
        ? nextQuarter(minutes(now) + 1)
        : openSpans(hours.data, day)[0]?.start;
    open({
      date: day < current ? current : day,
      time: start !== undefined && start < 1440 ? hhmm(start) : undefined,
    });
  };
  const step = (delta: number) => {
    if (active === "mes") setDate(shiftMonth(date, delta));
    else setDate(moveDay(date, active === "semana" ? delta * 7 : delta));
  };

  const summary = (() => {
    if (active === "mes") {
      const counted = visible.filter((item) => shown(item) !== "faltou");
      const done = counted.filter((item) => shown(item) === "finalizado");
      const ahead = counted.filter((item) => shown(item) !== "finalizado");
      const end = range!.to;
      const rates: number[] = [];
      for (let day = moveDay(current, 1); day <= end; day = moveDay(day, 1)) {
        if (day < range!.from) continue;
        const rate = occupancy(
          openSpans(hours.data, day),
          busySpans(day, visible, blockList),
        );
        if (rate) rates.push(rate.used / rate.total);
      }
      const average = rates.length
        ? rates.reduce((sum, item) => sum + item, 0) / rates.length
        : 0;
      return [
        [
          `Atendimentos em ${dateLabel(date, { month: "long" })}`,
          String(counted.length),
        ],
        ["Já atendidos", String(done.length)],
        [
          `Previsto até ${dateLabel(end, { day: "numeric", month: "short" }).replace(".", "")}`,
          reais(ahead.reduce((sum, item) => sum + item.price, 0)),
        ],
        [
          "Ocupação dos próximos dias",
          rates.length ? `${Math.round(average * 100)}%` : "—",
        ],
      ];
    }
    const day =
      active === "dia" ? date : week.includes(current) ? current : date;
    const list = dayItems(day).filter((item) => shown(item) !== "faltou");
    const spans = openSpans(hours.data, day);
    const rate = occupancy(spans, busySpans(day, visible, blockList));
    const next =
      day === current
        ? list.find(
            (item) =>
              clock(item.startTime) >= now && shown(item) !== "finalizado",
          )
        : list[0];
    const label = day === current ? "hoje" : shortDay(day);
    return [
      [`Atendimentos ${label}`, String(list.length)],
      [
        `Previsto ${label}`,
        reais(list.reduce((sum, item) => sum + item.price, 0)),
      ],
      ["Horário livre", rate ? duration(rate.total - rate.used) : "Fechado"],
      [
        day === current ? "Próximo" : "Primeiro",
        next
          ? `${clock(next.startTime)} · ${next.customerName} · ${next.serviceName}`
          : "Nenhum",
      ],
    ];
  })();

  const subtitle =
    active === "mes"
      ? dateLabel(date, { month: "long", year: "numeric" }).replace(/^./, (c) =>
          c.toUpperCase(),
        )
      : active === "semana"
        ? `Semana de ${dateLabel(week[0], { day: "numeric", month: "short" })} a ${dateLabel(week[week.length - 1], { day: "numeric", month: "short" })}`.replace(
            /\./g,
            "",
          )
        : `${longDay(date)} · ${relativeDay(date, current)}`;

  const grid = (days: string[]) => (
    <div className="ag-grid-card">
      <WeekGrid
        days={days}
        hours={hours.data}
        bookings={visible}
        blocks={blockList}
        today={current}
        now={now}
        selectedId={panel?.kind === "booking" ? panel.id : ""}
        onBooking={(id) => setPanel({ kind: "booking", id })}
        onBlock={(id) => setPanel({ kind: "block", id })}
        onSlot={(day, time) => openAt(day, time)}
      />
    </div>
  );

  const dayList = () => {
    const items = [
      ...dayItems(date).map((item) => ({
        start: minutes(item.startTime),
        booking: item,
      })),
      ...blockList
        .filter((item) => item.date === date)
        .map((item) => ({ start: minutes(item.startTime), block: item })),
    ];
    const from =
      date < current ? 1440 : date === current ? nextQuarter(minutes(now)) : 0;
    const free = freeSpans(
      openSpans(hours.data, date),
      busySpans(date, visible, blockList),
      from,
    ).map((span) => ({ start: span.start, free: span }));
    const rows = [...items, ...free].sort(
      (left, right) => left.start - right.start,
    );
    const count = dayItems(date).length;
    return (
      <section className="ag-list-card" aria-labelledby="ag-list-title">
        <div className="ag-list-head">
          <h2 id="ag-list-title">Lista do dia</h2>
          <span>
            {shortDay(date)} · {plural(count, "atendimento", "atendimentos")}
          </span>
        </div>
        <div className="ag-list">
          {rows.length ? (
            rows.map((row) => {
              if ("free" in row && row.free)
                return (
                  <button
                    type="button"
                    className="ag-row free"
                    key={`free:${row.start}`}
                    onClick={() => openAt(date, hhmm(row.free.start))}
                  >
                    <span className="ag-row-time">
                      {hhmm(row.free.start)}
                      <small>até {hhmm(row.free.end)}</small>
                    </span>
                    <span>
                      <b>Horário livre</b>
                      <small>{duration(row.free.end - row.free.start)}</small>
                    </span>
                    <span className="ag-chip block">+ Agendar</span>
                  </button>
                );
              if ("block" in row && row.block)
                return (
                  <button
                    type="button"
                    className="ag-row"
                    key={row.block.id}
                    onClick={() =>
                      setPanel({ kind: "block", id: row.block.id })
                    }
                  >
                    <span className="ag-row-time">
                      {clock(row.block.startTime)}
                      <small>{clock(row.block.endTime)}</small>
                    </span>
                    <span>
                      <b>{row.block.reason}</b>
                      <small>Horário bloqueado</small>
                    </span>
                    <span className="ag-chip block">Bloqueado</span>
                  </button>
                );
              const booking = (row as { booking: Booking }).booking;
              const state = shown(booking);
              const live =
                date === current &&
                clock(booking.startTime) <= now &&
                now < clock(booking.endTime);
              return (
                <button
                  type="button"
                  className={`ag-row${live ? " now" : ""}`}
                  key={booking.id}
                  onClick={() => setPanel({ kind: "booking", id: booking.id })}
                >
                  <span className="ag-row-time">
                    {clock(booking.startTime)}
                    <small>{duration(booking.durationMinutes)}</small>
                  </span>
                  <span>
                    <b>{booking.customerName}</b>
                    <small>
                      {booking.serviceName} · {reais(booking.price)}
                    </small>
                  </span>
                  <span className={`ag-chip s-${state}`}>
                    {shownLabel[state]}
                  </span>
                </button>
              );
            })
          ) : (
            <p className="ag-empty">
              {openSpans(hours.data, date).length
                ? "Nada neste dia."
                : "Dia fechado no seu horário de atendimento."}
            </p>
          )}
        </div>
      </section>
    );
  };

  const month = () => {
    const { from, to } = range!;
    const lead = (new Date(from + "T12:00:00Z").getUTCDay() + 6) % 7;
    const cells: (string | null)[] = Array.from({ length: lead }, () => null);
    for (let day = from; day <= to; day = moveDay(day, 1)) cells.push(day);
    while (cells.length % 7) cells.push(null);
    return (
      <section className="ag-month" aria-label={subtitle}>
        <div className="ag-month-head" aria-hidden="true">
          {["seg", "ter", "qua", "qui", "sex", "sáb", "dom"].map((name) => (
            <div key={name}>{name}</div>
          ))}
        </div>
        <div className="ag-month-grid">
          {cells.map((day, index) => {
            if (!day)
              return (
                <div className="ag-month-cell blank" key={`blank:${index}`} />
              );
            const list = dayItems(day);
            const spans = openSpans(hours.data, day);
            const number = Number(day.slice(8));
            if (!spans.length && !list.length)
              return (
                <div className="ag-month-cell closed" key={day}>
                  <span className="ag-month-top">
                    <span className="ag-day-number">{number}</span>
                    <span className="ag-month-count">Fechado</span>
                  </span>
                </div>
              );
            const rate = occupancy(spans, busySpans(day, visible, blockList));
            const percent = rate
              ? Math.round((rate.used / rate.total) * 100)
              : 0;
            return (
              <button
                type="button"
                key={day}
                className={`ag-month-cell${day < current ? " past" : ""}${day === current ? " today" : ""}`}
                aria-label={`${longDay(day)}: ${plural(list.length, "atendimento", "atendimentos")}, ${percent}% ocupado`}
                onClick={() => {
                  setDate(day);
                  setView("dia");
                  setMobileView("lista");
                }}
              >
                <span className="ag-month-top">
                  <span className="ag-day-number">{number}</span>
                  <span className="ag-month-count">
                    {list.length}
                    <span className="ag-month-long"> atend.</span>
                  </span>
                </span>
                <span className="ag-occupancy">
                  <i
                    className={percent >= 80 ? "full" : ""}
                    style={{ width: `${Math.min(100, percent)}%` }}
                  />
                </span>
                <span className="ag-month-items">
                  {list.slice(0, 3).map((item) => (
                    <span
                      key={item.id}
                      className={`ag-month-item s-${shown(item)}`}
                    >
                      {clock(item.startTime)} {item.customerName.split(" ")[0]}
                    </span>
                  ))}
                  {list.length > 3 ? (
                    <span className="ag-month-more">
                      +{list.length - 3} mais
                    </span>
                  ) : null}
                </span>
              </button>
            );
          })}
        </div>
        <div className="ag-month-foot">
          <span>
            <i className="ag-bar" />
            Barra = quanto do dia está ocupado
          </span>
          <span>
            <i className="ag-bar full" />
            80% ou mais
          </span>
          <span className="ag-month-long">
            Clique num dia para abrir a grade e a lista
          </span>
        </div>
      </section>
    );
  };

  const selectedBooking =
    panel?.kind === "booking"
      ? bookings.data
        ? bookings.data.find((item) => item.id === panel.id)
        : !bookings.error && held?.key === key && held.booking.id === panel.id
          ? held.booking
          : undefined
      : undefined;
  const selectedBlock =
    panel?.kind === "block"
      ? blockList.find((item) => item.id === panel.id)
      : undefined;

  return (
    <section className="page ag-page">
      <header className="ag-head">
        <div>
          <h1>Agenda</h1>
          <p>{subtitle}</p>
        </div>
        <div className="ag-tools">
          <div className="ag-nav">
            <button
              type="button"
              aria-label="Anterior"
              onClick={() => step(-1)}
            >
              ‹
            </button>
            <button type="button" onClick={() => setDate(current)}>
              Hoje
            </button>
            <button type="button" aria-label="Próximo" onClick={() => step(1)}>
              ›
            </button>
          </div>
          <div
            className="fin-seg ag-desktop"
            role="group"
            aria-label="Visualização"
          >
            {(["dia", "semana", "mes"] as const).map((item) => (
              <button
                key={item}
                type="button"
                aria-pressed={view === item}
                onClick={() => setView(item)}
              >
                {item === "dia" ? "Dia" : item === "semana" ? "Semana" : "Mês"}
              </button>
            ))}
          </div>
          <button
            className="button secondary"
            type="button"
            onClick={() =>
              setPanel({
                kind: "block-new",
                date: date < current ? current : date,
              })
            }
          >
            Bloquear horário
          </button>
          <button
            className="button primary"
            type="button"
            onClick={() => openAt(date)}
          >
            Novo agendamento
          </button>
        </div>
      </header>

      <QuotaNotice api={api} current={current} version={quotaVersion} />

      <div className="ag-summary">
        {summary.map(([label, value], index) => (
          <div key={label} className={index === 3 ? "next" : ""}>
            <span>{label}</span>
            <b>{value}</b>
          </div>
        ))}
      </div>

      <div className="ag-legend ag-desktop">
        {legend.map((item) => (
          <span key={item}>
            <i className={`s-${item}`} />
            {shownLabel[item]}
          </span>
        ))}
        <span>
          <i className="block" />
          Bloqueado
        </span>
      </div>

      {narrow ? (
        <div className="ag-mobile-row">
          <div
            className="fin-seg ag-mobile-seg"
            role="group"
            aria-label="Visualização no celular"
          >
            {(["lista", "grade", "mes"] as const).map((item) => (
              <button
                key={item}
                type="button"
                aria-pressed={mobileView === item}
                onClick={() => setMobileView(item)}
              >
                {item === "lista"
                  ? "Lista"
                  : item === "grade"
                    ? "Grade"
                    : "Mês"}
              </button>
            ))}
          </div>
          {active === "mes" ? (
            <strong className="ag-month-title">{subtitle}</strong>
          ) : null}
        </div>
      ) : null}

      {bookings.loading || blocks.loading ? <Spinner /> : null}
      {bookings.error || blocks.error ? (
        <ErrorBox retry={reload}>{bookings.error || blocks.error}</ErrorBox>
      ) : null}

      {narrow && active === "dia" ? (
        <div className="ag-strip" role="group" aria-label="Dias da semana">
          {week.map((day) => (
            <button
              key={day}
              type="button"
              aria-pressed={day === date}
              onClick={() => setDate(day)}
            >
              {dateLabel(day, { weekday: "short" }).replace(".", "")}
              <b>{Number(day.slice(8))}</b>
              {day === current ? <i /> : null}
            </button>
          ))}
        </div>
      ) : null}

      {active === "mes" ? (
        month()
      ) : narrow ? (
        mobileView === "lista" ? (
          dayList()
        ) : (
          grid([date])
        )
      ) : active === "semana" ? (
        grid(week)
      ) : (
        <div className="ag-day">
          {grid([date])}
          {dayList()}
        </div>
      )}

      {notice ? (
        <p className="ag-toast" role="status">
          {notice}
        </p>
      ) : null}

      {panel?.kind === "new" ? (
        <BookingPanel
          api={api}
          draft={panel.draft}
          current={current}
          stamp={stamp}
          hours={hours.data}
          customers={(customers.data ?? []).filter((item) => item.active)}
          services={(services.data ?? []).filter((item) => item.active)}
          close={() => setPanel(null)}
          done={(booking) => {
            setPanel(null);
            setDate(booking.date);
            reload();
            setNotice(
              `Agendado: ${booking.customerName}, ${shortDay(booking.date)} às ${clock(booking.startTime)}.`,
            );
          }}
        />
      ) : null}
      {selectedBooking ? (
        <BookingDetail
          api={api}
          booking={selectedBooking}
          hours={hours.data}
          customer={customers.data?.find(
            (item) => item.id === selectedBooking.customerId,
          )}
          current={current}
          stamp={stamp}
          close={() => setPanel(null)}
          refreshing={bookings.data === undefined}
          changed={(text) => {
            setHeld(text === "" ? { key, booking: selectedBooking } : null);
            reload();
            setNotice(text);
          }}
          bookAgain={() =>
            open({
              date: current,
              customerId: selectedBooking.customerId,
              serviceId: selectedBooking.serviceId,
            })
          }
        />
      ) : null}
      {panel?.kind === "block-new" ? (
        <BlockPanel
          api={api}
          initialDate={panel.date}
          current={current}
          isPast={isPast}
          close={() => setPanel(null)}
          done={(block) => {
            setPanel(null);
            setDate(block.date);
            reload();
            setNotice(
              `Horário bloqueado: ${shortDay(block.date)}, ${clock(block.startTime)}–${clock(block.endTime)}.`,
            );
          }}
        />
      ) : null}
      {panel?.kind === "block-edit" ? (
        <BlockPanel
          api={api}
          initialDate={panel.block.date}
          block={panel.block}
          current={current}
          isPast={isPast}
          close={() => setPanel(null)}
          changed={reload}
          done={(block) => {
            setPanel(null);
            setDate(block.date);
            reload();
            setNotice(
              `Bloqueio alterado: ${shortDay(block.date)}, ${clock(block.startTime)}–${clock(block.endTime)}.`,
            );
          }}
        />
      ) : null}
      {selectedBlock ? (
        <BlockDetail
          api={api}
          block={selectedBlock}
          edit={
            isPast(selectedBlock.date, clock(selectedBlock.startTime))
              ? undefined
              : () => setPanel({ kind: "block-edit", block: selectedBlock })
          }
          close={() => setPanel(null)}
          done={() => {
            setPanel(null);
            reload();
            setNotice("Bloqueio removido.");
          }}
        />
      ) : null}
    </section>
  );
}

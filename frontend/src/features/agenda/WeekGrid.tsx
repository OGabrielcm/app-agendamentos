import { dateLabel } from "../../shared/time";
import type { Booking, TimeBlock, WorkingHours } from "./agendaModel";
import { hhmm, minutes, openSpans, shown, shownLabel } from "./agendaModel";

const hourHeight = 64;

export default function WeekGrid({
  days,
  hours,
  bookings,
  blocks,
  today,
  now,
  selectedId,
  onBooking,
  onBlock,
  onSlot,
}: {
  days: string[];
  hours?: WorkingHours;
  bookings: Booking[];
  blocks: TimeBlock[];
  today?: string;
  now?: string;
  selectedId: string;
  onBooking: (id: string) => void;
  onBlock: (id: string) => void;
  onSlot: (date: string, time: string) => void;
}) {
  const open = days.flatMap((day) => openSpans(hours, day));
  const items = [...bookings, ...blocks].filter((item) =>
    days.includes(item.date),
  );
  const startHour = Math.max(
    0,
    Math.min(
      8,
      ...open.map((span) => Math.floor(span.start / 60) - 1),
      ...items.map((item) => Math.floor(minutes(item.startTime) / 60)),
    ),
  );
  const endHour = Math.min(
    24,
    Math.max(
      20,
      ...open.map((span) => Math.ceil(span.end / 60) + 1),
      ...items.map((item) => Math.ceil(minutes(item.endTime) / 60)),
    ),
  );
  const top = (value: number) => ((value - startHour * 60) * hourHeight) / 60;
  const height = (start: number, end: number) =>
    Math.max(((end - start) * hourHeight) / 60 - 2, 18);
  const labels = Array.from(
    { length: endHour - startHour - 1 },
    (_, index) => startHour + index + 1,
  );
  const columns = {
    gridTemplateColumns: `3.5rem repeat(${days.length}, minmax(0, 1fr))`,
  };
  return (
    <div className="agenda-week" role="grid" aria-label="Grade da agenda">
      <div className="agenda-week-head" role="row" style={columns}>
        <span aria-hidden="true" />
        {days.map((day) => (
          <div
            key={day}
            role="columnheader"
            className={`agenda-week-day-head${day === today ? " today" : ""}${today && day < today ? " past" : ""}`}
          >
            <small>
              {dateLabel(day, { weekday: "short" }).replace(".", "")}
            </small>
            <strong>{dateLabel(day, { day: "numeric" })}</strong>
          </div>
        ))}
      </div>
      <div
        className="agenda-week-body"
        style={{ ...columns, height: (endHour - startHour) * hourHeight }}
      >
        <div className="agenda-week-hours" aria-hidden="true">
          {labels.map((hour) => (
            <span key={hour} style={{ top: (hour - startHour) * hourHeight }}>
              {hhmm(hour * 60)}
            </span>
          ))}
        </div>
        {days.map((day) => {
          const spans = openSpans(hours, day);
          let cursor = startHour * 60;
          const closed: { start: number; end: number }[] = [];
          for (const span of spans) {
            if (span.start > cursor)
              closed.push({ start: cursor, end: span.start });
            cursor = Math.max(cursor, span.end);
          }
          if (cursor < endHour * 60)
            closed.push({ start: cursor, end: endHour * 60 });
          return (
            <div
              key={day}
              role="gridcell"
              aria-label={dateLabel(day, {
                weekday: "long",
                day: "numeric",
                month: "long",
              })}
              className={`agenda-week-column${day === today ? " today" : ""}`}
              onClick={(event) => {
                if (event.target !== event.currentTarget) return;
                const slot =
                  startHour * 60 +
                  Math.floor(
                    (event.nativeEvent.offsetY * 60) / hourHeight / 15,
                  ) *
                    15;
                if (
                  today &&
                  now &&
                  `${day}T${hhmm(slot + 15)}` <= `${today}T${now}`
                )
                  return;
                onSlot(day, hhmm(slot));
              }}
            >
              {closed.map((span) => (
                <div
                  key={span.start}
                  className="agenda-week-closed"
                  style={{
                    top: top(span.start),
                    height: top(span.end) - top(span.start),
                  }}
                />
              ))}
              {blocks
                .filter((block) => block.date === day)
                .map((block) => {
                  const start = minutes(block.startTime);
                  const end = minutes(block.endTime);
                  return (
                    <button
                      type="button"
                      key={block.id}
                      className={`agenda-week-block${end - start < 50 ? " compact" : ""}`}
                      style={{ top: top(start), height: height(start, end) }}
                      onClick={() => onBlock(block.id)}
                    >
                      <strong>{block.reason}</strong>
                      <span>
                        {hhmm(start)}–{hhmm(end)}
                      </span>
                    </button>
                  );
                })}
              {bookings
                .filter((booking) => booking.date === day)
                .map((booking) => {
                  const start = minutes(booking.startTime);
                  const end = minutes(booking.endTime);
                  const state = shown(booking);
                  const compact = end - start < 50;
                  return (
                    <button
                      type="button"
                      key={booking.id}
                      className={`agenda-week-booking s-${state}${compact ? " compact" : ""}${booking.id === selectedId ? " selected" : ""}`}
                      aria-label={`${hhmm(start)}, ${booking.customerName}, ${booking.serviceName}, ${shownLabel[state]}`}
                      style={{ top: top(start), height: height(start, end) }}
                      onClick={() => onBooking(booking.id)}
                    >
                      <strong>
                        {compact ? `${hhmm(start)} ` : ""}
                        {booking.customerName}
                      </strong>
                      {compact ? null : (
                        <span>
                          {hhmm(start)}–{hhmm(end)} · {booking.serviceName}
                        </span>
                      )}
                      <small>{shownLabel[state]}</small>
                    </button>
                  );
                })}
              {day === today &&
              now &&
              minutes(now) >= startHour * 60 &&
              minutes(now) <= endHour * 60 ? (
                <>
                  <div
                    className="agenda-week-now"
                    style={{ top: top(minutes(now)) }}
                  />
                  <span
                    className="agenda-week-now-tag"
                    style={{ top: top(minutes(now)) }}
                  >
                    {now}
                  </span>
                </>
              ) : null}
            </div>
          );
        })}
      </div>
    </div>
  );
}

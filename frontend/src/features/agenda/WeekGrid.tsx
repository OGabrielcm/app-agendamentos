import { dateLabel } from "../../shared/time";

export type WeekGridBooking = {
  id: string;
  date: string;
  startTime: string;
  endTime: string;
  customerName: string;
  serviceName: string;
  status: string;
};
export type WeekGridBlock = {
  date: string;
  startTime: string;
  endTime: string;
};

const hourHeight = 48;
const statusText: Record<string, string> = {
  Agendado: "Agendado",
  Concluido: "Concluído",
  Cancelado: "Cancelado",
  NaoCompareceu: "Não compareceu",
};
const minutes = (value: string) =>
  Number(value.slice(0, 2)) * 60 + Number(value.slice(3, 5));
const top = (value: string, startHour: number) =>
  ((minutes(value) - startHour * 60) * hourHeight) / 60;
const span = (start: string, end: string) =>
  Math.max(((minutes(end) - minutes(start)) * hourHeight) / 60, 22);

export default function WeekGrid({
  days,
  bookings,
  blocks,
  today,
  now,
  selectedId,
  onSelect,
  onSlot,
}: {
  days: string[];
  bookings: WeekGridBooking[];
  blocks: WeekGridBlock[];
  today?: string;
  now?: string;
  selectedId: string;
  onSelect: (id: string) => void;
  onSlot?: (date: string, time: string) => void;
}) {
  const times = [...bookings, ...blocks];
  const startHour = Math.min(
    7,
    ...times.map((item) => Math.floor(minutes(item.startTime) / 60)),
  );
  const endHour = Math.max(
    21,
    ...times.map((item) => Math.ceil(minutes(item.endTime) / 60)),
  );
  const hours = Array.from(
    { length: endHour - startHour },
    (_, index) => startHour + index,
  );
  const height = hours.length * hourHeight;
  return (
    <div className="agenda-week" role="grid" aria-label="Agenda da semana">
      <div className="agenda-week-head" role="row">
        <span aria-hidden="true" />
        {days.map((day) => (
          <div
            key={day}
            role="columnheader"
            className={
              day === today
                ? "agenda-week-day-head today"
                : "agenda-week-day-head"
            }
          >
            <small>
              {dateLabel(day, { weekday: "short" }).replace(".", "")}
            </small>
            <strong>{dateLabel(day, { day: "numeric" })}</strong>
          </div>
        ))}
      </div>
      <div className="agenda-week-body" style={{ height }}>
        <div className="agenda-week-hours" aria-hidden="true">
          {hours.map((hour) => (
            <span key={hour} style={{ top: (hour - startHour) * hourHeight }}>
              {String(hour).padStart(2, "0")}:00
            </span>
          ))}
        </div>
        {days.map((day) => (
          <div
            key={day}
            role="gridcell"
            aria-label={dateLabel(day, {
              weekday: "long",
              day: "numeric",
              month: "long",
            })}
            className={
              day === today ? "agenda-week-column today" : "agenda-week-column"
            }
            onClick={(event) => {
              if (!onSlot || event.target !== event.currentTarget) return;
              const slot =
                startHour * 60 +
                Math.floor((event.nativeEvent.offsetY * 60) / hourHeight / 15) *
                  15;
              const time = `${String(Math.floor(slot / 60)).padStart(2, "0")}:${String(slot % 60).padStart(2, "0")}`;
              if (today && now && `${day}T${time}` < `${today}T${now}`) return;
              onSlot(day, time);
            }}
          >
            {blocks
              .filter((block) => block.date === day)
              .map((block, index) => (
                <div
                  key={`block:${index}`}
                  className="agenda-week-unavailable"
                  style={{
                    top: top(block.startTime, startHour),
                    height: span(block.startTime, block.endTime),
                  }}
                >
                  Indisponível
                </div>
              ))}
            {bookings
              .filter((booking) => booking.date === day)
              .map((booking) => {
                const compact =
                  minutes(booking.endTime) - minutes(booking.startTime) < 45;
                const status = statusText[booking.status] ?? booking.status;
                return (
                  <button
                    type="button"
                    key={booking.id}
                    className={`agenda-week-booking status-${booking.status.toLowerCase()}${compact ? " compact" : ""}${booking.id === selectedId ? " selected" : ""}`}
                    aria-pressed={booking.id === selectedId}
                    aria-label={`${booking.startTime.slice(0, 5)}, ${booking.customerName}, ${booking.serviceName}, ${status}`}
                    style={{
                      top: top(booking.startTime, startHour),
                      height: span(booking.startTime, booking.endTime),
                    }}
                    onClick={() => onSelect(booking.id)}
                  >
                    <strong>
                      {booking.startTime.slice(0, 5)} · {booking.customerName}
                      {compact && booking.status !== "Agendado"
                        ? ` · ${status}`
                        : ""}
                    </strong>
                    {compact ? null : (
                      <>
                        <span>{booking.serviceName}</span>
                        <small>{status}</small>
                      </>
                    )}
                  </button>
                );
              })}
            {day === today &&
            now &&
            minutes(now) >= startHour * 60 &&
            minutes(now) <= endHour * 60 ? (
              <div
                className="agenda-week-now"
                style={{ top: top(now, startHour) }}
                aria-label={`Agora, ${now}`}
              />
            ) : null}
          </div>
        ))}
      </div>
    </div>
  );
}

import type { Booking, User } from "../types";
import { dateLabel, moveDay, statusLabel, today } from "../time";
export default function WeekAgenda({
  start,
  bookings,
  user,
  zone,
  detail,
  create,
}: {
  start: string;
  bookings: Booking[];
  user: User;
  zone: string;
  detail: (booking: Booking) => void;
  create: (day: string) => void;
}) {
  return (
    <div className="week-grid" aria-label="Agenda semanal">
      {Array.from({ length: 7 }, (_, index) => moveDay(start, index)).map(
        (day) => {
          const items = bookings.filter((x) => x.data === day);
          return (
            <section
              className={`week-day ${day === today(zone) ? "current-day" : ""}`}
              key={day}
              aria-label={dateLabel(day)}
            >
              <header>
                <h3>
                  {new Date(day + "T12:00:00Z").toLocaleDateString("pt-BR", {
                    weekday: "short",
                    day: "2-digit",
                    month: "2-digit",
                    timeZone: "UTC",
                  })}
                </h3>
                <span>
                  {items.length}{" "}
                  {items.length === 1 ? "atendimento" : "atendimentos"}
                </span>
              </header>
              <div
                className="week-items"
                role="group"
                aria-label={`Atendimentos em ${dateLabel(day)}`}
                tabIndex={items.length > 3 ? 0 : undefined}
              >
                {items.length ? (
                  items.map((item) => (
                    <article className="week-booking" key={item.id}>
                      <strong>
                        {item.horaInicio}–{item.horaFim}
                      </strong>
                      <h4>{item.clienteNome}</h4>
                      <p>{item.servicoNome}</p>
                      <p>{item.prestadorNome || "Sem prestador"}</p>
                      <span className={`badge ${item.status.toLowerCase()}`}>
                        {statusLabel[item.status]}
                      </span>
                      {user.papel === "Atendente" ? (
                        <button
                          className="text-button"
                          aria-label={`Ver agendamento de ${item.clienteNome} em ${day} às ${item.horaInicio}`}
                          onClick={() => detail(item)}
                        >
                          Detalhes
                        </button>
                      ) : null}
                    </article>
                  ))
                ) : (
                  <p className="week-empty">Sem agendamentos.</p>
                )}
              </div>
              {items.length > 3 ? (
                <small className="week-scroll-hint">Role para ver todos.</small>
              ) : null}
              {user.papel === "Atendente" && day >= today(zone) ? (
                <button
                  className="text-button week-create"
                  onClick={() => create(day)}
                  aria-label={`Agendar em ${day}`}
                >
                  Agendar neste dia
                </button>
              ) : null}
            </section>
          );
        },
      )}
    </div>
  );
}

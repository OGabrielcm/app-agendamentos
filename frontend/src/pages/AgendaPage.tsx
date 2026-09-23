import WeekAgenda from "../components/WeekAgenda";
import { useEffect, useState } from "react";
import { ApiError, json, message, uncertainMessage, useQuery } from "../api";
import type { Api } from "../api";
import type { Agenda, Booking, Catalog, User } from "../types";
import { dateLabel, moveDay, officeStamp, statusLabel, today } from "../time";
import { Empty, ErrorBox, Icon, Modal, Spinner } from "../components/UI";
import BookingForm from "../components/BookingForm";
export default function AgendaPage({
  api,
  zone,
  user,
  notify,
}: {
  api: Api;
  zone: string;
  user: User;
  notify: (text: string) => void;
}) {
  const [view, setView] = useState<"dia" | "semana">("dia");
  const [date, setDate] = useState(today(zone));
  const [provider, setProvider] = useState("");
  const [status, setStatus] = useState("todos");
  const [detail, setDetail] = useState<Booking | null>(null);
  const [form, setForm] = useState<Booking | "new" | null>(null);
  const weekStart = moveDay(
    date,
    -((new Date(date + "T12:00:00Z").getUTCDay() + 6) % 7),
  );
  const query = useQuery<Pick<Agenda, "fusoHorario" | "agendamentos">>(
    `agenda:${view}:${date}:${provider}`,
    (signal) =>
      api(
        view === "semana"
          ? `/api/agendamentos/periodo?inicio=${weekStart}&fim=${moveDay(weekStart, 6)}${provider ? `&prestadorId=${provider}` : ""}`
          : `/api/agendamentos?data=${date}${provider ? `&prestadorId=${provider}` : ""}`,
        { signal },
      ),
  );
  useEffect(() => {
    const refresh = () => {
      if (!document.hidden) query.reload();
    };
    window.addEventListener("focus", refresh);
    document.addEventListener("visibilitychange", refresh);
    return () => {
      window.removeEventListener("focus", refresh);
      document.removeEventListener("visibilitychange", refresh);
    };
  }, [query.reload]);
  const providers = useQuery<Catalog[]>("agenda-providers", (signal) =>
    user.papel === "Atendente"
      ? api("/api/prestadores", { signal })
      : Promise.resolve([]),
  );
  const bookings = query.data?.agendamentos || [];
  const shown = bookings.filter(
    (x) => status === "todos" || x.status === status,
  );
  const counts = {
    Agendado: bookings.filter((x) => x.status === "Agendado").length,
    Concluido: bookings.filter((x) => x.status === "Concluido").length,
    Cancelado: bookings.filter((x) => x.status === "Cancelado").length,
  };
  const next = bookings.find(
    (x) =>
      x.status === "Agendado" &&
      `${x.data}T${x.horaInicio}:00` > officeStamp(zone),
  );
  function changed(text: string) {
    setDetail(null);
    setForm(null);
    query.reload();
    notify(text);
  }
  return (
    <section className="page">
      <header className="page-header">
        <div>
          <p className="eyebrow">
            {user.papel === "Atendente"
              ? "SEU DIA, BEM ORGANIZADO"
              : "SEUS ATENDIMENTOS"}
          </p>
          <h1>
            {user.papel === "Atendente"
              ? view === "semana"
                ? "Agenda da semana"
                : "Agenda do dia"
              : "Minha agenda"}
          </h1>
          <p>Um olhar tranquilo sobre cada compromisso.</p>
        </div>
        {user.papel === "Atendente" ? (
          <button className="button primary" onClick={() => setForm("new")}>
            <Icon name="plus" />
            Novo agendamento
          </button>
        ) : (
          <span className="badge neutral">Somente leitura</span>
        )}
      </header>
      <div
        className="view-switch"
        role="group"
        aria-label="Visualização da agenda"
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
      <div className="stats">
        <article>
          <span>Agendados</span>
          <strong>
            {query.loading ? "—" : counts.Agendado.toString().padStart(2, "0")}
          </strong>
          <Icon name="calendar" />
        </article>
        <article>
          <span>Concluídos</span>
          <strong>
            {query.loading ? "—" : counts.Concluido.toString().padStart(2, "0")}
          </strong>
          <Icon name="check" />
        </article>
        <article>
          <span>Cancelados</span>
          <strong>
            {query.loading ? "—" : counts.Cancelado.toString().padStart(2, "0")}
          </strong>
          <Icon name="clock" />
        </article>
        <article className="total">
          <span>{view === "semana" ? "Total da semana" : "Total do dia"}</span>
          <strong>
            {query.loading ? "—" : bookings.length.toString().padStart(2, "0")}
          </strong>
          <Icon name="service" />
        </article>
      </div>
      <div
        className={view === "semana" ? "agenda-grid week-view" : "agenda-grid"}
      >
        <div className="panel agenda-panel">
          <div className="agenda-toolbar">
            <div className="date-navigation">
              <button
                className="icon-button previous"
                aria-label={
                  view === "semana" ? "Semana anterior" : "Dia anterior"
                }
                onClick={() =>
                  setDate(moveDay(date, view === "semana" ? -7 : -1))
                }
              >
                <Icon name="arrow" size={17} />
              </button>
              <label>
                <span className="sr-only">Data da agenda</span>
                <input
                  aria-label="Data da agenda"
                  type="date"
                  value={date}
                  onChange={(e) => {
                    if (e.target.value) setDate(e.target.value);
                  }}
                />
              </label>
              <button
                className="icon-button"
                aria-label={
                  view === "semana" ? "Próxima semana" : "Próximo dia"
                }
                onClick={() =>
                  setDate(moveDay(date, view === "semana" ? 7 : 1))
                }
              >
                <Icon name="arrow" size={17} />
              </button>
              <button
                className="text-button"
                onClick={() => setDate(today(zone))}
              >
                Hoje
              </button>
            </div>
            <button
              className="icon-button"
              aria-label="Atualizar agenda"
              onClick={query.reload}
            >
              <Icon name="clock" />
            </button>
          </div>
          <div className="agenda-filters">
            <h2>
              {view === "semana"
                ? `${dateLabel(weekStart)} a ${dateLabel(moveDay(weekStart, 6))}`
                : dateLabel(date, {
                    weekday: "long",
                    day: "numeric",
                    month: "long",
                  })}
            </h2>
            <div>
              {user.papel === "Atendente" ? (
                <select
                  aria-label="Filtrar por prestador"
                  value={provider}
                  onChange={(e) => setProvider(e.target.value)}
                >
                  <option value="">Todos os prestadores</option>
                  {providers.data?.map((x) => (
                    <option key={x.id} value={x.id}>
                      {x.nome}
                    </option>
                  ))}
                </select>
              ) : null}
              <select
                aria-label="Filtrar por status"
                value={status}
                onChange={(e) => setStatus(e.target.value)}
              >
                <option value="todos">Todos os status</option>
                <option value="Agendado">Agendados</option>
                <option value="Concluido">Concluídos</option>
                <option value="Cancelado">Cancelados</option>
              </select>
            </div>
          </div>
          <ErrorBox retry={providers.reload}>{providers.error}</ErrorBox>
          {query.loading ? (
            <Spinner />
          ) : query.error ? (
            <ErrorBox retry={query.reload}>{query.error}</ErrorBox>
          ) : view === "semana" ? (
            <WeekAgenda
              start={weekStart}
              bookings={shown}
              user={user}
              zone={zone}
              detail={setDetail}
              create={(day) => {
                setDate(day);
                setForm("new");
              }}
            />
          ) : shown.length ? (
            <div className="appointments" aria-label="Lista de agendamentos">
              {shown.map((item) => (
                <article
                  key={item.id}
                  className={`appointment ${item.status.toLowerCase()}`}
                >
                  <div className="appointment-time">
                    <strong>{item.horaInicio}</strong>
                    <span>{item.horaFim}</span>
                  </div>
                  <span className="timeline-dot" />
                  <div className="appointment-content">
                    <h3>{item.clienteNome}</h3>
                    <p>
                      {item.servicoNome}{" "}
                      <span>· {item.prestadorNome || "Sem prestador"}</span>
                    </p>
                  </div>
                  <span className={`badge ${item.status.toLowerCase()}`}>
                    {statusLabel[item.status]}
                  </span>
                  {user.papel === "Atendente" ? (
                    <button
                      className="text-button"
                      aria-label={`Ver detalhes de ${item.clienteNome} às ${item.horaInicio}`}
                      onClick={() => setDetail(item)}
                    >
                      Detalhes
                      <Icon name="arrow" size={15} />
                    </button>
                  ) : null}
                </article>
              ))}
            </div>
          ) : (
            <Empty
              title="Nenhum agendamento neste dia"
              action={
                user.papel === "Atendente" ? (
                  <button
                    className="button secondary"
                    onClick={() => setForm("new")}
                  >
                    <Icon name="plus" />
                    Agendar atendimento
                  </button>
                ) : undefined
              }
            >
              Sua agenda está livre para os próximos encontros.
            </Empty>
          )}
          {!query.loading &&
          bookings.length === 0 &&
          user.papel === "Atendente" ? (
            <details className="setup-guide">
              <summary>Como preparar a agenda</summary>
              <ol>
                <li>
                  <a href="#/prestadores">Cadastre os profissionais</a>, quando
                  o serviço precisar de prestador.
                </li>
                <li>
                  <a href="#/servicos">Cadastre os serviços</a> e a duração de
                  cada atendimento.
                </li>
                <li>
                  <a href="#/disponibilidade">
                    Defina os dias e horários de atendimento
                  </a>
                  .
                </li>
                <li>
                  <a href="#/clientes">Cadastre o cliente</a> e crie o
                  agendamento.
                </li>
              </ol>
            </details>
          ) : null}
          <footer className="list-footer">Horário da unidade · {zone}</footer>
        </div>
        {view === "dia" ? (
          <aside className="day-aside">
            <div className="next-card">
              <span className="eyebrow">PRÓXIMO NA AGENDA</span>
              <span className="next-time">{next?.horaInicio || "— : —"}</span>
              <h3>{next?.clienteNome || "Tempo disponível"}</h3>
              <p>
                {next
                  ? next.servicoNome
                  : "Nenhum próximo atendimento na data selecionada."}
              </p>
              {next?.prestadorNome ? (
                <span className="next-provider">{next.prestadorNome}</span>
              ) : null}
            </div>
            <div className="aside-note">
              <Icon name="check" />
              <h3>Cada horário tem seu espaço.</h3>
              <p>
                A disponibilidade é conferida novamente ao confirmar um
                atendimento.
              </p>
            </div>
          </aside>
        ) : null}
      </div>
      {detail ? (
        <Details
          item={detail}
          api={api}
          zone={zone}
          close={() => {
            setDetail(null);
            query.reload();
          }}
          changed={changed}
          reschedule={() => {
            setForm(detail);
            setDetail(null);
          }}
        />
      ) : null}
      {form ? (
        <BookingForm
          original={form === "new" ? undefined : form}
          date={date}
          zone={zone}
          api={api}
          close={() => {
            setForm(null);
            query.reload();
          }}
          saved={(day) => {
            setDate(day);
            changed(
              form === "new"
                ? "Agendamento confirmado."
                : "Agendamento atualizado.",
            );
          }}
        />
      ) : null}
    </section>
  );
}
function Details({
  item,
  api,
  zone,
  close,
  changed,
  reschedule,
}: {
  item: Booking;
  api: Api;
  zone: string;
  close: () => void;
  changed: (text: string) => void;
  reschedule: () => void;
}) {
  const [confirm, setConfirm] = useState<"cancelar" | "concluir" | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [unknown, setUnknown] = useState(false);
  const [now, setNow] = useState(officeStamp(zone));
  useEffect(() => {
    const id = setInterval(() => setNow(officeStamp(zone)), 1000);
    return () => clearInterval(id);
  }, [zone]);
  async function act() {
    if (!confirm || unknown) return;
    setBusy(true);
    setError("");
    try {
      await api(`/api/agendamentos/${item.id}/${confirm}`, json("PUT"));
      changed(
        confirm === "cancelar"
          ? "Agendamento cancelado."
          : "Atendimento concluído.",
      );
    } catch (e) {
      const uncertain = e instanceof ApiError && e.uncertain;
      setUnknown(uncertain);
      setError(uncertain ? uncertainMessage : message(e));
    } finally {
      setBusy(false);
    }
  }
  return (
    <Modal
      title="Detalhes do agendamento"
      subtitle={dateLabel(item.data)}
      close={close}
      busy={busy}
    >
      <div className="modal-body">
        <span className={`badge ${item.status.toLowerCase()}`}>
          {statusLabel[item.status]}
        </span>
        <h3 className="detail-client">{item.clienteNome}</h3>
        <dl className="detail-list">
          <div>
            <dt>Telefone</dt>
            <dd>{item.clienteTelefone}</dd>
          </div>
          <div>
            <dt>Serviço</dt>
            <dd>{item.servicoNome}</dd>
          </div>
          <div>
            <dt>Prestador</dt>
            <dd>{item.prestadorNome || "Sem prestador"}</dd>
          </div>
          <div>
            <dt>Horário</dt>
            <dd>
              {item.horaInicio} – {item.horaFim}
              <small>{zone}</small>
            </dd>
          </div>
        </dl>
        <ErrorBox>{error}</ErrorBox>
        {confirm ? (
          <div className="notice">
            {confirm === "cancelar"
              ? "Cancelar este agendamento? O horário ficará disponível novamente."
              : "Marcar o atendimento como concluído? Ele não poderá mais ser cancelado ou reagendado."}
          </div>
        ) : null}
      </div>
      <footer className="modal-footer detail-actions">
        {unknown ? (
          <button className="button secondary" onClick={close}>
            Conferir agenda
          </button>
        ) : confirm ? (
          <>
            <button
              className="button secondary"
              disabled={busy}
              onClick={() => setConfirm(null)}
            >
              Voltar
            </button>
            <button
              className={`button ${confirm === "cancelar" ? "danger" : "primary"}`}
              disabled={busy}
              onClick={() => void act()}
            >
              {busy
                ? "Salvando…"
                : confirm === "cancelar"
                  ? "Confirmar cancelamento"
                  : "Confirmar conclusão"}
            </button>
          </>
        ) : item.status === "Agendado" ? (
          <>
            <button
              className="text-button danger-text"
              onClick={() => setConfirm("cancelar")}
            >
              Cancelar agendamento
            </button>
            <button className="button secondary" onClick={reschedule}>
              Reagendar
            </button>
            <button
              className="button primary"
              disabled={now <= `${item.data}T${item.horaFim}:00`}
              onClick={() => setConfirm("concluir")}
            >
              Concluir atendimento
            </button>
          </>
        ) : (
          <button className="button secondary" onClick={close}>
            Voltar para agenda
          </button>
        )}
      </footer>
    </Modal>
  );
}

import { useState } from "react";
import type { FormEvent } from "react";
import { ApiError, json, message, uncertainMessage, useQuery } from "../api";
import type { Api } from "../api";
import { dayNames, days } from "../types";
import type { Booking, Catalog, WindowDay, WindowResult } from "../types";
import { Confirm, ErrorBox, Icon, Spinner } from "../components/UI";
import { dateLabel } from "../time";
export default function AvailabilityPage({
  api,
  notify,
  cancelled,
  onCancelled,
}: {
  api: Api;
  notify: (text: string) => void;
  cancelled: Booking[];
  onCancelled: (bookings: Booking[]) => void;
}) {
  const services = useQuery<Catalog[]>("availability-services", (signal) =>
    api("/api/servicos", { signal }),
  );
  const [service, setService] = useState("");
  return (
    <section className="page">
      <header className="page-header">
        <div>
          <p className="eyebrow">TEMPO BEM DISTRIBUÍDO</p>
          <h1>Disponibilidade</h1>
          <p>Uma janela de atendimento para cada dia da semana.</p>
        </div>
        <span className="header-symbol">
          <Icon name="clock" size={30} />
        </span>
      </header>
      <div className="panel availability-selector">
        <label>
          Serviço
          <select value={service} onChange={(e) => setService(e.target.value)}>
            <option value="">Selecione um serviço</option>
            {services.data?.map((item) => (
              <option key={item.id} value={item.id}>
                {item.nome}
                {item.ativo ? "" : " (inativo)"}
              </option>
            ))}
          </select>
        </label>
        <p>
          A disponibilidade é definida por serviço. Os conflitos de cada
          prestador são verificados ao agendar.
        </p>
      </div>
      <ErrorBox retry={services.reload}>{services.error}</ErrorBox>
      {service ? (
        <Weekly
          key={service}
          id={service}
          api={api}
          notify={notify}
          onCancelled={onCancelled}
        />
      ) : (
        <div className="quiet-note">
          Escolha um serviço para editar sua semana.
        </div>
      )}
      {cancelled.length ? (
        <CancellationList items={cancelled} clear={() => onCancelled([])} />
      ) : null}
    </section>
  );
}
function Weekly({
  id,
  api,
  notify,
  onCancelled,
}: {
  id: string;
  api: Api;
  notify: (text: string) => void;
  onCancelled: (bookings: Booking[]) => void;
}) {
  const query = useQuery<WindowDay[]>(`windows:${id}`, (signal) =>
    api(`/api/servicos/${id}/disponibilidades`, { signal }),
  );
  if (query.loading) return <Spinner />;
  if (query.error)
    return <ErrorBox retry={query.reload}>{query.error}</ErrorBox>;
  return (
    <div className="panel weekly">
      <div className="notice">
        <Icon name="calendar" />
        <p>
          Reduzir ou desativar uma janela cancela os agendamentos futuros
          afetados. Após salvar, confira a lista para contatar os clientes.
        </p>
      </div>
      {[1, 2, 3, 4, 5, 6, 0].map((index) => (
        <DayRow
          key={`${index}:${JSON.stringify(query.data?.find((x) => x.diaSemana === days[index]))}`}
          index={index}
          existing={query.data?.find((x) => x.diaSemana === days[index])}
          service={id}
          api={api}
          refresh={query.reload}
          saved={(list) => {
            query.reload();
            notify("Disponibilidade salva.");
            if (list.length) onCancelled(list);
          }}
        />
      ))}
    </div>
  );
}
function DayRow({
  index,
  existing,
  service,
  api,
  saved,
  refresh,
}: {
  index: number;
  existing?: WindowDay;
  service: string;
  api: Api;
  saved: (list: Booking[]) => void;
  refresh: () => void;
}) {
  const [active, setActive] = useState(existing?.ativo ?? false);
  const [start, setStart] = useState(existing?.horarioAbertura || "08:00");
  const [end, setEnd] = useState(existing?.horarioFechamento || "18:00");
  const [confirm, setConfirm] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [unknown, setUnknown] = useState(false);
  async function save() {
    if (unknown) return;
    setBusy(true);
    setError("");
    try {
      const result = await api<WindowResult>(
        `/api/servicos/${service}/disponibilidades/${days[index]}`,
        json("PUT", {
          horarioAbertura: start,
          horarioFechamento: end,
          ativo: active,
        }),
      );
      setConfirm(false);
      saved(result.agendamentosCancelados);
    } catch (e) {
      const uncertain = e instanceof ApiError && e.uncertain;
      setUnknown(uncertain);
      setError(uncertain ? uncertainMessage : message(e));
    } finally {
      setBusy(false);
    }
  }
  function submit(event: FormEvent) {
    event.preventDefault();
    if (start >= end) {
      setError("A abertura precisa ser anterior ao fechamento.");
      return;
    }
    if (
      existing?.ativo &&
      (!active ||
        start > existing.horarioAbertura ||
        end < existing.horarioFechamento)
    )
      setConfirm(true);
    else void save();
  }
  return (
    <>
      <form className="day-row" onSubmit={submit}>
        <label className="check-label day-name">
          <input
            aria-label={`Ativo ${dayNames[index]}`}
            type="checkbox"
            checked={active}
            onChange={(e) => setActive(e.target.checked)}
          />
          <span>
            {dayNames[index]}
            <small>
              {active ? "Atendimento disponível" : "Sem atendimento"}
            </small>
          </span>
        </label>
        <label>
          Abertura
          <input
            aria-label={`Abertura ${dayNames[index]}`}
            type="time"
            required
            value={start}
            onChange={(e) => setStart(e.target.value)}
          />
        </label>
        <span className="time-divider">até</span>
        <label>
          Fechamento
          <input
            aria-label={`Fechamento ${dayNames[index]}`}
            type="time"
            required
            value={end}
            onChange={(e) => setEnd(e.target.value)}
          />
        </label>
        <button
          className="button secondary"
          aria-label={`Salvar ${dayNames[index]}`}
          disabled={busy || unknown}
        >
          {busy ? "Salvando…" : "Salvar"}
        </button>
        <ErrorBox>{error}</ErrorBox>
        {unknown ? (
          <button type="button" className="text-button" onClick={refresh}>
            Atualizar dados
          </button>
        ) : null}
      </form>
      {confirm ? (
        <Confirm
          title="Alterar a janela de atendimento?"
          text="Os agendamentos futuros que não couberem na nova disponibilidade serão cancelados. Você receberá a lista de clientes para contato."
          action="Confirmar alteração"
          close={() => setConfirm(false)}
          confirm={() => void save()}
          busy={busy}
          disabled={unknown}
          error={error}
        />
      ) : null}
    </>
  );
}
function CancellationList({
  items,
  clear,
}: {
  items: Booking[];
  clear: () => void;
}) {
  function download() {
    const cell = (text: string) =>
      `"${(/^[=+@\-\t\r]/.test(text) ? "'" : "") + text.replace(/"/g, '""')}"`;
    const rows = [
      ["Cliente", "Telefone", "Data", "Início", "Serviço"],
      ...items.map((x) => [
        x.clienteNome,
        x.clienteTelefone,
        x.data,
        x.horaInicio,
        x.servicoNome,
      ]),
    ];
    const url = URL.createObjectURL(
      new Blob(
        ["\uFEFF" + rows.map((row) => row.map(cell).join(";")).join("\r\n")],
        { type: "text/csv;charset=utf-8" },
      ),
    );
    const link = document.createElement("a");
    link.href = url;
    link.download = "agendamentos-cancelados.csv";
    link.click();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }
  return (
    <section
      className="panel cancellation-list"
      aria-label="Agendamentos cancelados"
    >
      <header>
        <div>
          <p className="eyebrow">AÇÃO NECESSÁRIA</p>
          <h2>
            {items.length}{" "}
            {items.length === 1
              ? "agendamento cancelado"
              : "agendamentos cancelados"}
          </h2>
          <p>Entre em contato com os clientes para combinar um novo horário.</p>
        </div>
        <button className="button secondary" onClick={download}>
          Baixar lista
        </button>
      </header>
      {items.map((x) => (
        <article key={x.id}>
          <strong>{x.clienteNome}</strong>
          <span>{x.clienteTelefone}</span>
          <span>
            {dateLabel(x.data, { day: "2-digit", month: "2-digit" })} ·{" "}
            {x.horaInicio}
          </span>
          <span>{x.servicoNome}</span>
        </article>
      ))}
      <button className="text-button" onClick={clear}>
        Concluir revisão da lista
      </button>
    </section>
  );
}

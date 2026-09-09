import { useState } from "react";
import { useQuery } from "../api";
import type { Api } from "../api";
import type { Booking } from "../types";
import { dateLabel, statusLabel } from "../time";
import { ErrorBox, Modal, Spinner } from "./UI";
export default function CustomerHistory({
  api,
  id,
  name,
  close,
}: {
  api: Api;
  id: string;
  name: string;
  close: () => void;
}) {
  const [upcoming, setUpcoming] = useState(true);
  const [page, setPage] = useState(1);
  const query = useQuery<{
    total: number;
    fusoHorario: string;
    agendamentos: Booking[];
  }>(`customer-history:${id}:${upcoming}:${page}`, (signal) =>
    api(
      `/api/clientes/${id}/agendamentos?proximos=${upcoming}&pagina=${page}`,
      { signal },
    ),
  );
  return (
    <Modal
      title={`Atendimentos de ${name}`}
      subtitle="Consulte os próximos atendimentos e o histórico preservado."
      close={close}
      wide
    >
      <div className="history-body">
        <div
          className="view-switch"
          role="group"
          aria-label="Período dos atendimentos"
        >
          <button
            className="button secondary"
            aria-pressed={upcoming}
            onClick={() => {
              setUpcoming(true);
              setPage(1);
            }}
          >
            Próximos e em andamento
          </button>
          <button
            className="button secondary"
            aria-pressed={!upcoming}
            onClick={() => {
              setUpcoming(false);
              setPage(1);
            }}
          >
            Histórico
          </button>
        </div>
        {query.loading ? (
          <Spinner />
        ) : query.error ? (
          <ErrorBox retry={query.reload}>{query.error}</ErrorBox>
        ) : query.data?.agendamentos.length ? (
          <div className="history-list">
            {query.data.agendamentos.map((item) => (
              <article key={item.id} className="history-item">
                <div>
                  <h3>
                    {dateLabel(item.data)} · {item.horaInicio}
                  </h3>
                  <p>
                    {item.servicoNome} · {item.prestadorNome || "Sem prestador"}
                  </p>
                </div>
                <span className={`badge ${item.status.toLowerCase()}`}>
                  {statusLabel[item.status]}
                </span>
              </article>
            ))}
          </div>
        ) : (
          <p>Nenhum atendimento neste período.</p>
        )}
        {!query.loading ? (
          <p className="hint">
            {query.data?.total ?? 0} atendimentos · Página {page} · Horário da
            unidade: {query.data?.fusoHorario}
          </p>
        ) : null}
      </div>
      <footer className="modal-footer">
        <button className="button secondary" onClick={close}>
          Fechar histórico
        </button>
        <div className="row-actions">
          <button
            className="text-button"
            disabled={page === 1 || query.loading}
            onClick={() => setPage((x) => x - 1)}
          >
            Anterior
          </button>
          <button
            className="text-button"
            disabled={query.loading || page * 25 >= (query.data?.total ?? 0)}
            onClick={() => setPage((x) => x + 1)}
          >
            Próxima
          </button>
        </div>
      </footer>
    </Modal>
  );
}

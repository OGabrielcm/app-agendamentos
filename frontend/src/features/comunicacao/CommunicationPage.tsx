import { useState } from "react";
import type { FormEvent } from "react";
import {
  ApiError,
  json,
  message,
  uncertainMessage,
  useQuery,
} from "../../shared/api";
import type { Api } from "../../shared/api";
import { ErrorBox, Modal, Spinner } from "../../shared/components/UI";

type Company = {
  id: string;
  nome: string;
  acesso: string;
  podeGerirAgenda: boolean;
};
type Notification = {
  id: string;
  bookingId: string | null;
  customerName: string;
  recipientEmail: string;
  kind: string;
  status: string;
  dueAtUtc: string;
  capturedAtUtc: string | null;
  attemptCount: number;
  manualRetryCount: number;
  subject: string;
  body: string;
  failureCode: string | null;
  canCorrectRecipient: boolean;
};
type NotificationPage = { items: Notification[]; total: number; page: number };
const states: Record<string, string> = {
  Queued: "Na fila de testes",
  Captured: "Capturado na caixa de testes",
  Failed: "Falha persistente · requer atenção",
  Cancelled: "Interrompido",
};
const kinds: Record<string, string> = {
  Confirmation: "Confirmação",
  SeriesConfirmation: "Confirmação da série",
  Reminder24Hours: "Lembrete 24 horas",
  Reminder1Hour: "Lembrete 1 hora",
  Rescheduled: "Alteração do atendimento",
  ChangeProposed: "Proposta de mudança",
  Cancelled: "Cancelamento",
};
const failure = (cause: unknown) =>
  cause instanceof ApiError && cause.uncertain
    ? uncertainMessage
    : message(cause);

function MessageCard({
  api,
  basePath,
  item,
  reload,
}: {
  api: Api;
  basePath: string;
  item: Notification;
  reload: () => void;
}) {
  const [confirmRetry, setConfirmRetry] = useState(false);
  const [correcting, setCorrecting] = useState(false);
  const [email, setEmail] = useState(item.recipientEmail);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");

  async function retry() {
    setBusy(true);
    setError("");
    try {
      await api(`${basePath}/${item.id}/reenviar`, json("POST"));
      setConfirmRetry(false);
      reload();
    } catch (cause) {
      setError(failure(cause));
    } finally {
      setBusy(false);
    }
  }

  async function correct(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError("");
    try {
      await api(
        `${basePath}/${item.id}/destinatario`,
        json("PUT", { email: email.trim() }),
      );
      setCorrecting(false);
      reload();
    } catch (cause) {
      setError(failure(cause));
    } finally {
      setBusy(false);
    }
  }

  return (
    <article
      className="invitation-card"
      aria-label={`${kinds[item.kind] || item.kind} para ${item.customerName}`}
    >
      <h3>{item.subject}</h3>
      <p>
        {kinds[item.kind] || item.kind} · {states[item.status] || item.status}
      </p>
      <p>
        Para {item.customerName} · {item.recipientEmail}
      </p>
      <p className="hint">
        Previsto para {new Date(item.dueAtUtc).toLocaleString("pt-BR")}
        {item.capturedAtUtc
          ? ` · capturado em ${new Date(item.capturedAtUtc).toLocaleString("pt-BR")}`
          : ""}
        {` · ${item.attemptCount} tentativa(s)`}
      </p>
      <p>{item.body}</p>
      {item.status === "Failed" ? (
        <div className="form-actions">
          <button
            type="button"
            className="button"
            onClick={() => setConfirmRetry(true)}
          >
            Reenviar à caixa de testes
          </button>
          {item.canCorrectRecipient ? (
            <button
              type="button"
              className="button"
              onClick={() => setCorrecting((value) => !value)}
            >
              Corrigir endereço e reenviar
            </button>
          ) : null}
        </div>
      ) : null}
      {correcting ? (
        <form className="form-grid" onSubmit={(event) => void correct(event)}>
          <label>
            Endereço corrigido
            <input
              type="email"
              required
              maxLength={256}
              value={email}
              onChange={(event) => setEmail(event.target.value)}
            />
          </label>
          <p className="hint">
            A correção atualiza o cadastro deste cliente e as mensagens ainda
            não capturadas.
          </p>
          <button className="button primary" disabled={busy || !email.trim()}>
            {busy ? "Corrigindo…" : "Salvar e reenviar"}
          </button>
        </form>
      ) : null}
      {!confirmRetry ? <ErrorBox>{error}</ErrorBox> : null}
      {confirmRetry ? (
        <Modal
          title="Reenviar à caixa de testes"
          busy={busy}
          close={() => setConfirmRetry(false)}
        >
          <div className="modal-body">
            <p>
              A mensagem será colocada novamente na fila local. Nenhum e-mail
              será enviado ao cliente.
            </p>
            <ErrorBox>{error}</ErrorBox>
          </div>
          <footer className="modal-footer">
            <button
              className="button"
              type="button"
              disabled={busy}
              onClick={() => setConfirmRetry(false)}
            >
              Voltar
            </button>
            <button
              className="button primary"
              type="button"
              disabled={busy}
              onClick={() => void retry()}
            >
              {busy ? "Solicitando…" : "Confirmar reenvio"}
            </button>
          </footer>
        </Modal>
      ) : null}
    </article>
  );
}

export default function CommunicationPage({ api }: { api: Api }) {
  const companies = useQuery<Company[]>("communication-companies", (signal) =>
    api("/api/v2/empresas", { signal }),
  );
  const [contextId, setContextId] = useState("mine");
  const [status, setStatus] = useState("");
  const [page, setPage] = useState(1);
  const basePath =
    contextId === "mine"
      ? "/api/v2/particular/comunicacao"
      : `/api/v2/empresas/${contextId}/comunicacao`;
  const records = useQuery<NotificationPage>(
    `communication:${contextId}:${status}:${page}`,
    (signal) =>
      api(`${basePath}?pagina=${page}${status ? `&status=${status}` : ""}`, {
        signal,
      }),
  );

  return (
    <section className="page">
      <header className="page-header">
        <div>
          <h1>Comunicação</h1>
          <p>
            Caixa de testes local. Estas mensagens não foram enviadas por e-mail
            ao cliente.
          </p>
        </div>
      </header>
      <div className="panel access-panel form-grid">
        <label>
          Atuação
          <select
            value={contextId}
            onChange={(event) => {
              setContextId(event.target.value);
              setPage(1);
            }}
          >
            <option value="mine">Minha atuação particular</option>
            {companies.data
              ?.filter((company) => company.podeGerirAgenda)
              .map((company) => (
                <option key={company.id} value={company.id}>
                  {company.nome} · empresa
                </option>
              ))}
          </select>
        </label>
        {companies.error ? (
          <ErrorBox retry={companies.reload}>{companies.error}</ErrorBox>
        ) : null}
        <label>
          Estado
          <select
            value={status}
            onChange={(event) => {
              setStatus(event.target.value);
              setPage(1);
            }}
          >
            <option value="">Todos</option>
            <option value="Queued">Na fila</option>
            <option value="Captured">Caixa de testes</option>
            <option value="Failed">Pendências</option>
            <option value="Cancelled">Interrompidos</option>
          </select>
        </label>
        <button className="button" type="button" onClick={records.reload}>
          Atualizar comunicação
        </button>
      </div>
      <div className="panel access-panel">
        <h2>{status === "Failed" ? "Pendências" : "Mensagens"}</h2>
        {records.loading ? (
          <Spinner />
        ) : records.error ? (
          <ErrorBox retry={records.reload}>{records.error}</ErrorBox>
        ) : records.data?.items.length ? (
          records.data.items.map((item) => (
            <MessageCard
              key={item.id}
              api={api}
              basePath={basePath}
              item={item}
              reload={records.reload}
            />
          ))
        ) : (
          <p>Nenhuma mensagem neste filtro.</p>
        )}
        {records.data && records.data.total > 25 ? (
          <div className="form-actions">
            <button
              className="button"
              type="button"
              disabled={page <= 1}
              onClick={() => setPage((value) => value - 1)}
            >
              Anterior
            </button>
            <span>
              Página {page} de {Math.ceil(records.data.total / 25)}
            </span>
            <button
              className="button"
              type="button"
              disabled={page * 25 >= records.data.total}
              onClick={() => setPage((value) => value + 1)}
            >
              Próxima
            </button>
          </div>
        ) : null}
      </div>
    </section>
  );
}

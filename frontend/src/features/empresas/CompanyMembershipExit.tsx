import { useState, type FormEvent } from "react";
import {
  ApiError,
  json,
  message,
  uncertainMessage,
  useQuery,
} from "../../shared/api";
import type { Api } from "../../shared/api";
import { ErrorBox, Modal, Spinner } from "../../shared/components/UI";

type ExitRequest = {
  id: string;
  professionalName: string;
  desiredExitDate: string;
  status: string;
  requestedAtUtc: string;
  manualSupportAvailable: boolean;
};
type AffectedBooking = {
  id: string;
  date: string;
  startTime: string;
  endTime: string;
  spaceName: string;
  serviceName: string;
};

const states: Record<string, string> = {
  Pending: "Aguardando resposta da empresa",
  Approved: "Saída aprovada; atendimentos em resolução",
  Declined: "Solicitação recusada",
  Completed: "Vínculo encerrado",
};
const dateLabel = (date: string) => date.split("-").reverse().join("/");
const failure = (cause: unknown) =>
  cause instanceof ApiError && cause.uncertain
    ? uncertainMessage
    : message(cause);

function ExitImpact({
  api,
  basePath,
  requestId,
}: {
  api: Api;
  basePath: string;
  requestId: string;
}) {
  const affected = useQuery<AffectedBooking[]>(
    `exit-impact:${requestId}`,
    (signal) =>
      api(`${basePath}/${requestId}/atendimentos-afetados`, { signal }),
  );
  return (
    <div className="invitation-period">
      <p>Atendimentos a resolver a partir da data de saída</p>
      <button className="button" type="button" onClick={affected.reload}>
        Atualizar atendimentos afetados
      </button>
      {affected.loading ? <Spinner /> : null}
      <ErrorBox retry={affected.reload}>{affected.error}</ErrorBox>
      {affected.data?.length === 0 ? (
        <p className="hint">Nenhum atendimento afetado está pendente.</p>
      ) : affected.data?.length ? (
        <>
          <ul>
            {affected.data.map((booking) => (
              <li key={booking.id}>
                {dateLabel(booking.date)} · {booking.startTime.slice(0, 5)}–
                {booking.endTime.slice(0, 5)} · {booking.spaceName} ·{" "}
                {booking.serviceName}
              </li>
            ))}
          </ul>
          <p className="hint">
            Cancele ou proponha uma remarcação/transferência na Agenda. Uma
            proposta pendente ainda não resolve o atendimento original.
            Atendimentos cujo horário já passou exigem registro de conclusão ou
            falta.
          </p>
          <a href="#/agenda">Abrir Agenda</a>
        </>
      ) : null}
    </div>
  );
}

function ExitCard({
  api,
  basePath,
  request,
  owner,
  reload,
}: {
  api: Api;
  basePath: string;
  request: ExitRequest;
  owner: boolean;
  reload: () => void;
}) {
  const [decision, setDecision] = useState<"aprovar" | "recusar" | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [uncertain, setUncertain] = useState(false);
  async function decide() {
    if (!decision) return;
    setBusy(true);
    setError("");
    try {
      await api(`${basePath}/${request.id}/${decision}`, json("POST"));
      setDecision(null);
      reload();
    } catch (cause) {
      setUncertain(cause instanceof ApiError && cause.uncertain);
      setError(failure(cause));
    } finally {
      setBusy(false);
    }
  }
  async function reconcile() {
    try {
      await api<ExitRequest[]>(basePath);
      setUncertain(false);
      setError("");
      setDecision(null);
      reload();
    } catch (cause) {
      setError(failure(cause));
    }
  }
  return (
    <article
      className="invitation-card"
      aria-label={`Saída de ${request.professionalName}`}
    >
      <h3>{request.professionalName}</h3>
      <p>
        Data desejada: {dateLabel(request.desiredExitDate)} ·{" "}
        {states[request.status] || request.status}.
      </p>
      {request.status === "Pending" && request.manualSupportAvailable ? (
        <p className="hint">
          Já se passaram sete dias sem resposta. Solicite análise manual ao
          suporte; o vínculo não será encerrado automaticamente.
        </p>
      ) : null}
      {request.status === "Approved" ? (
        <p className="hint">
          Novas reservas a partir dessa data estão bloqueadas. O vínculo será
          encerrado automaticamente na data aprovada ou depois, quando todos os
          atendimentos afetados estiverem resolvidos.
        </p>
      ) : null}
      {request.status === "Pending" || request.status === "Approved" ? (
        <ExitImpact api={api} basePath={basePath} requestId={request.id} />
      ) : null}
      {owner && request.status === "Pending" ? (
        <div className="form-actions">
          <button
            className="button primary"
            type="button"
            onClick={() => setDecision("aprovar")}
          >
            Aprovar data de saída
          </button>
          <button
            className="button"
            type="button"
            onClick={() => setDecision("recusar")}
          >
            Recusar solicitação
          </button>
        </div>
      ) : null}
      {!decision ? <ErrorBox retry={reload}>{error}</ErrorBox> : null}
      {decision ? (
        <Modal
          title={decision === "aprovar" ? "Aprovar saída" : "Recusar saída"}
          busy={busy}
          close={() => {
            if (!busy) setDecision(null);
          }}
        >
          <div className="modal-body">
            <p>
              {decision === "aprovar"
                ? `Aprovar a data ${dateLabel(request.desiredExitDate)} para ${request.professionalName}? Novas reservas nessa data ou depois serão bloqueadas, mas os atendimentos existentes não serão cancelados automaticamente. Na data aprovada ou depois, o vínculo será encerrado automaticamente quando todos os atendimentos afetados estiverem explicitamente resolvidos, sem nova confirmação.`
                : `Recusar a solicitação de ${request.professionalName}? O acordo atual continuará válido.`}
            </p>
            <ErrorBox>{error}</ErrorBox>
            {uncertain ? (
              <button
                className="button"
                type="button"
                onClick={() => void reconcile()}
              >
                Consultar estado antes de repetir
              </button>
            ) : null}
          </div>
          <footer className="modal-footer">
            <button
              className="button"
              type="button"
              disabled={busy}
              onClick={() => setDecision(null)}
            >
              Voltar
            </button>
            <button
              className="button primary"
              type="button"
              disabled={busy || uncertain}
              onClick={() => void decide()}
            >
              {busy ? "Confirmando…" : "Confirmar"}
            </button>
          </footer>
        </Modal>
      ) : null}
    </article>
  );
}

export default function CompanyMembershipExit({
  api,
  companyId,
  owner,
  canRequest,
}: {
  api: Api;
  companyId: string;
  owner: boolean;
  canRequest: boolean;
}) {
  const basePath = `/api/v2/empresas/${companyId}/saidas-vinculo`;
  const mine = useQuery<ExitRequest[]>(`exit-mine:${companyId}`, (signal) =>
    canRequest ? api(`${basePath}/minhas`, { signal }) : Promise.resolve([]),
  );
  const company = useQuery<ExitRequest[]>(
    `exit-company:${companyId}`,
    (signal) => (owner ? api(basePath, { signal }) : Promise.resolve([])),
  );
  const [desiredExitDate, setDesiredExitDate] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [uncertain, setUncertain] = useState(false);
  const open = mine.data?.some(
    (item) => item.status === "Pending" || item.status === "Approved",
  );
  async function submit(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError("");
    setNotice("");
    try {
      await api(`${basePath}/minha`, json("POST", { desiredExitDate }));
      setDesiredExitDate("");
      setNotice(
        "Solicitação registrada. A empresa precisa responder; o vínculo continua ativo por enquanto.",
      );
      mine.reload();
      company.reload();
    } catch (cause) {
      setUncertain(cause instanceof ApiError && cause.uncertain);
      setError(failure(cause));
      mine.reload();
    } finally {
      setBusy(false);
    }
  }
  async function reconcile() {
    try {
      await api<ExitRequest[]>(`${basePath}/minhas`);
      setUncertain(false);
      setError("");
      mine.reload();
    } catch (cause) {
      setError(failure(cause));
    }
  }
  return (
    <div className="panel access-panel">
      <h2>Saída do vínculo</h2>
      <p>
        Uma saída precisa de data aprovada pela empresa. Atendimentos já
        marcados devem ser resolvidos sem desaparecer da agenda.
      </p>
      {canRequest ? (
        <>
          <h3>Minha solicitação</h3>
          {mine.loading ? <Spinner /> : null}
          <ErrorBox retry={mine.reload}>{mine.error}</ErrorBox>
          {mine.data?.length ? (
            mine.data.map((request) => (
              <ExitCard
                key={request.id}
                api={api}
                basePath={basePath}
                request={request}
                owner={false}
                reload={mine.reload}
              />
            ))
          ) : !mine.loading && !mine.error ? (
            <p className="hint">Nenhuma solicitação de saída.</p>
          ) : null}
          {!open ? (
            <form
              className="form-grid"
              onSubmit={(event) => void submit(event)}
            >
              <label>
                Data desejada para saída
                <input
                  type="date"
                  required
                  value={desiredExitDate}
                  onChange={(event) => setDesiredExitDate(event.target.value)}
                />
              </label>
              <button
                className="button primary"
                disabled={busy || uncertain || !desiredExitDate}
              >
                {busy ? "Solicitando…" : "Solicitar saída"}
              </button>
            </form>
          ) : null}
          <ErrorBox retry={uncertain ? () => void reconcile() : mine.reload}>
            {error}
          </ErrorBox>
          {uncertain ? (
            <p className="hint">
              Consulte a solicitação antes de tentar enviá-la de novo.
            </p>
          ) : null}
          {notice ? <p role="status">{notice}</p> : null}
        </>
      ) : null}
      {owner ? (
        <>
          <h3>Solicitações da equipe</h3>
          <button className="button" type="button" onClick={company.reload}>
            Atualizar solicitações
          </button>
          {company.loading ? <Spinner /> : null}
          <ErrorBox retry={company.reload}>{company.error}</ErrorBox>
          {company.data?.length ? (
            company.data.map((request) => (
              <ExitCard
                key={request.id}
                api={api}
                basePath={basePath}
                request={request}
                owner
                reload={() => {
                  company.reload();
                  mine.reload();
                }}
              />
            ))
          ) : !company.loading && !company.error ? (
            <p className="hint">Nenhuma saída solicitada nesta empresa.</p>
          ) : null}
        </>
      ) : null}
    </div>
  );
}

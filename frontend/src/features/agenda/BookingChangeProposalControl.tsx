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
import { ErrorBox, Spinner } from "../../shared/components/UI";
import { dateLabel } from "../../shared/time";

type Proposal = {
  id: string;
  originalDate: string;
  originalStartTime: string;
  proposedDate: string;
  proposedStartTime: string;
  proposedEndTime: string;
  expiresAtUtc: string;
  status: string;
  professionalId: string;
  spaceId: string | null;
  professionalName: string;
  spaceName: string | null;
};
type Lookup = { proposal: Proposal | null };
type CompanyOptions = {
  professionals: {
    id: string;
    name: string;
    periods: { spaceId: string; spaceName: string }[];
  }[];
};
type Props = {
  api: Api;
  basePath: string;
  bookingId: string;
  originalDate: string;
  originalStartTime: string;
  companyId?: string;
  currentProfessionalId?: string;
  currentSpaceId?: string;
  canTransfer?: boolean;
  catalogMode?: string;
};
const statusText: Record<string, string> = {
  Pending: "Aguardando resposta do cliente",
  Accepted: "Aceita pelo cliente",
  Rejected: "Recusada pelo cliente",
  Expired: "Prazo encerrado",
  Invalidated: "Interrompida após mudança no atendimento",
};

function ProposalPanel({
  api,
  basePath,
  bookingId,
  originalDate,
  originalStartTime,
  companyId,
  currentProfessionalId,
  currentSpaceId,
  canTransfer = false,
  catalogMode,
}: Props) {
  const endpoint = `${basePath}/${bookingId}/propostas`;
  const lookup = useQuery<Lookup>(`proposal:${endpoint}`, (signal) =>
    api(endpoint, { signal }),
  );
  const [open, setOpen] = useState(false);
  const [revoking, setRevoking] = useState(false);
  const [date, setDate] = useState(originalDate);
  const [startTime, setStartTime] = useState(originalStartTime.slice(0, 5));
  const [professionalId, setProfessionalId] = useState(
    currentProfessionalId || "",
  );
  const [spaceId, setSpaceId] = useState(currentSpaceId || "");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [uncertain, setUncertain] = useState(false);
  const proposal = lookup.data?.proposal;
  const options = useQuery<CompanyOptions>(
    `proposal-options:${companyId || "personal"}:${date}`,
    (signal) =>
      canTransfer && companyId
        ? api(
            `/api/v2/empresas/${companyId}/agendamentos/opcoes?date=${date}`,
            {
              signal,
            },
          )
        : Promise.resolve({ professionals: [] }),
  );
  const professionals = options.data?.professionals.filter(
    (item) =>
      catalogMode !== "PorProfissional" || item.id === currentProfessionalId,
  );
  const professional = professionals?.find(
    (item) => item.id === professionalId,
  );
  const spaces = Array.from(
    new Map(
      professional?.periods.map((period) => [period.spaceId, period]) || [],
    ).values(),
  );
  const pending =
    proposal?.status === "Pending" &&
    new Date(proposal.expiresAtUtc).getTime() > Date.now();

  async function create(event: FormEvent) {
    event.preventDefault();
    if (busy || uncertain) return;
    setBusy(true);
    setError("");
    try {
      await api(
        endpoint,
        json("POST", {
          date,
          startTime,
          ...(canTransfer ? { professionalId, spaceId } : {}),
        }),
      );
      setOpen(false);
      lookup.reload();
    } catch (cause) {
      const unknown = cause instanceof ApiError && cause.uncertain;
      setUncertain(unknown);
      setError(unknown ? uncertainMessage : message(cause));
      if (unknown) lookup.reload();
    } finally {
      setBusy(false);
    }
  }

  async function revoke() {
    if (busy || uncertain) return;
    setBusy(true);
    setError("");
    try {
      await api(`${endpoint}/revogar`, json("POST"));
      setRevoking(false);
      lookup.reload();
    } catch (cause) {
      const unknown = cause instanceof ApiError && cause.uncertain;
      setUncertain(unknown);
      setError(unknown ? uncertainMessage : message(cause));
      if (unknown) lookup.reload();
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="booking-change-proposal">
      {lookup.loading ? <Spinner /> : null}
      <ErrorBox retry={lookup.reload}>{lookup.error}</ErrorBox>
      {proposal ? (
        <p role="status">
          Proposta: {statusText[proposal.status] || proposal.status} ·{" "}
          {dateLabel(proposal.proposedDate)} às{" "}
          {proposal.proposedStartTime.slice(0, 5)}.
          {companyId
            ? ` Com ${proposal.professionalName}${proposal.spaceName ? ` · ${proposal.spaceName}` : ""}.`
            : ""}
        </p>
      ) : null}
      {pending ? (
        <div>
          <p className="hint">
            O horário original segue confirmado até o aceite. Compartilhe o link
            individual com o cliente; esta caixa não envia e-mail.
          </p>
          {revoking ? (
            <div>
              <p>
                Revogar libera o horário alternativo e mantém o atendimento
                original.
              </p>
              <ErrorBox>{error}</ErrorBox>
              <button
                className="button primary"
                type="button"
                disabled={busy || uncertain}
                onClick={() => void revoke()}
              >
                {busy ? "Revogando…" : "Confirmar revogação"}
              </button>{" "}
              <button
                className="button"
                type="button"
                disabled={busy}
                onClick={() => setRevoking(false)}
              >
                Voltar
              </button>
            </div>
          ) : (
            <button
              className="button"
              type="button"
              onClick={() => setRevoking(true)}
            >
              Revogar proposta
            </button>
          )}
        </div>
      ) : null}
      {!lookup.loading && !lookup.error && !pending && !open ? (
        <button className="button" type="button" onClick={() => setOpen(true)}>
          Propor outro horário
        </button>
      ) : null}
      {open ? (
        <form className="form-grid" onSubmit={(event) => void create(event)}>
          <p>O horário atual continua válido até a resposta do cliente.</p>
          <label>
            Nova data
            <input
              type="date"
              value={date}
              required
              onChange={(event) => {
                setDate(event.target.value);
                if (canTransfer) {
                  setProfessionalId("");
                  setSpaceId("");
                }
              }}
            />
          </label>
          <label>
            Novo início
            <input
              type="time"
              value={startTime}
              required
              onChange={(event) => setStartTime(event.target.value)}
            />
          </label>
          {canTransfer ? (
            <>
              <ErrorBox retry={options.reload}>{options.error}</ErrorBox>
              {options.loading ? <Spinner /> : null}
              {catalogMode === "PorProfissional" ? (
                <p className="hint">
                  Neste catálogo, a proposta mantém o profissional atual; você
                  pode mudar o espaço ou o horário.
                </p>
              ) : null}
              <label>
                Profissional da alternativa
                <select
                  required
                  value={professionalId}
                  onChange={(event) => {
                    setProfessionalId(event.target.value);
                    setSpaceId("");
                  }}
                >
                  <option value="">Escolha um profissional</option>
                  {professionals?.map((item) => (
                    <option key={item.id} value={item.id}>
                      {item.name}
                    </option>
                  ))}
                </select>
              </label>
              <label>
                Espaço da alternativa
                <select
                  required
                  value={spaceId}
                  disabled={!professionalId}
                  onChange={(event) => setSpaceId(event.target.value)}
                >
                  <option value="">Escolha um espaço</option>
                  {spaces.map((item) => (
                    <option key={item.spaceId} value={item.spaceId}>
                      {item.spaceName}
                    </option>
                  ))}
                </select>
              </label>
            </>
          ) : null}
          <ErrorBox>{error}</ErrorBox>
          <div className="form-actions">
            <button className="button primary" disabled={busy || uncertain}>
              {busy ? "Registrando…" : "Criar proposta"}
            </button>
            <button
              className="button"
              type="button"
              disabled={busy}
              onClick={() => setOpen(false)}
            >
              Voltar
            </button>
          </div>
        </form>
      ) : null}
      {uncertain ? (
        <button
          className="button"
          type="button"
          onClick={() => {
            lookup.reload();
            setUncertain(false);
            setError("");
          }}
        >
          Já conferi a proposta
        </button>
      ) : null}
    </div>
  );
}

export default function BookingChangeProposalControl(props: Props) {
  const [visible, setVisible] = useState(false);
  return (
    <div className="booking-change-proposal">
      <button
        className="button"
        type="button"
        onClick={() => setVisible((current) => !current)}
      >
        {visible ? "Ocultar proposta" : "Proposta de mudança"}
      </button>
      {visible ? <ProposalPanel {...props} /> : null}
    </div>
  );
}

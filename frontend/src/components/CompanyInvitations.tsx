import { useState } from "react";
import type { FormEvent } from "react";
import { ApiError, json, message, uncertainMessage, useQuery } from "../api";
import type { Api } from "../api";
import { ErrorBox, Modal, Spinner } from "./UI";

type Space = { id: string; nome: string; ativo: boolean };
type Period = {
  spaceId: string;
  dayOfWeek: number;
  startsAt: string;
  endsAt: string;
  spaceName?: string;
};
type Invitation = {
  id: string;
  companyName: string;
  inviteeName: string;
  email: string;
  role: string;
  status: string;
  expiresAtUtc: string;
  periods: Period[];
};
const days = [
  "Domingo",
  "Segunda-feira",
  "Terça-feira",
  "Quarta-feira",
  "Quinta-feira",
  "Sexta-feira",
  "Sábado",
];
const statuses: Record<string, string> = {
  Pending: "Aguardando resposta",
  Accepted: "Aceito",
  Declined: "Recusado",
  Revoked: "Revogado",
  Expired: "Expirado",
};
const decisions = {
  aceitar: "Aceitar convite",
  recusar: "Recusar convite",
  revogar: "Revogar convite",
};
type Decision = keyof typeof decisions;
const failure = (cause: unknown) =>
  cause instanceof ApiError && cause.uncertain
    ? uncertainMessage
    : message(cause);

function InvitationCard({
  api,
  invitation,
  owner,
  reload,
  zone,
}: {
  api: Api;
  invitation: Invitation;
  owner: boolean;
  reload: () => void;
  zone?: string;
}) {
  const [decision, setDecision] = useState<Decision | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const status =
    invitation.status === "Pending" &&
    Date.parse(invitation.expiresAtUtc) <= Date.now()
      ? "Expired"
      : invitation.status;
  async function resolve() {
    if (!decision) return;
    setBusy(true);
    setError("");
    try {
      await api(
        `/api/v2/convites-empresa/${invitation.id}/${decision}`,
        json("POST"),
      );
      setDecision(null);
      reload();
    } catch (cause) {
      setError(failure(cause));
      reload();
    } finally {
      setBusy(false);
    }
  }
  const agreement = (
    <>
      <p>
        {invitation.role === "Profissional" ? "Profissional" : "Atendente"} ·{" "}
        {statuses[status] || status}
      </p>
      {invitation.periods.length ? (
        <>
          <p className="hint">Horários no fuso {zone || "da agenda"}:</p>
          <ul>
            {invitation.periods.map((period, index) => (
              <li key={index}>
                {period.spaceName} · {days[period.dayOfWeek]} ·{" "}
                {period.startsAt.slice(0, 5)}–{period.endsAt.slice(0, 5)}
              </li>
            ))}
          </ul>
        </>
      ) : (
        <p>Convite de atendente, sem reserva de espaço.</p>
      )}
      <p className="hint">
        Válido até {new Date(invitation.expiresAtUtc).toLocaleString("pt-BR")}.
      </p>
    </>
  );
  return (
    <article
      className="invitation-card"
      aria-label={`Convite ${owner ? invitation.inviteeName : invitation.companyName}`}
    >
      <h3>{owner ? invitation.inviteeName : invitation.companyName}</h3>
      {owner ? <p>{invitation.email}</p> : null}
      {agreement}
      {status === "Pending" ? (
        <div className="form-actions">
          {(owner ? ["revogar"] : ["aceitar", "recusar"]).map((value) => (
            <button
              className={value === "aceitar" ? "button primary" : "button"}
              key={value}
              type="button"
              onClick={() => {
                setError("");
                setDecision(value as Decision);
              }}
            >
              {decisions[value as Decision]}
            </button>
          ))}
        </div>
      ) : null}
      {!decision ? <ErrorBox>{error}</ErrorBox> : null}
      {decision ? (
        <Modal
          title={decisions[decision]}
          busy={busy}
          close={() => {
            if (!busy) setDecision(null);
          }}
        >
          <div className="modal-body">
            <p>
              Confira o convite de {invitation.companyName} para{" "}
              {invitation.inviteeName}.
            </p>
            {agreement}
            {decision === "aceitar" && invitation.periods.length ? (
              <p>
                Ao aceitar, esses períodos passam a reservar sua atuação na
                empresa. Seus horários serão conferidos novamente.
              </p>
            ) : null}
            <ErrorBox>{error}</ErrorBox>
          </div>
          <footer className="modal-footer">
            <button
              type="button"
              className="button"
              disabled={busy}
              onClick={() => setDecision(null)}
            >
              Voltar
            </button>
            <button
              type="button"
              className="button primary"
              disabled={busy || status !== "Pending"}
              onClick={() => void resolve()}
            >
              {busy
                ? "Confirmando…"
                : "Confirmar " +
                  {
                    aceitar: "aceite",
                    recusar: "recusa",
                    revogar: "revogação",
                  }[decision]}
            </button>
          </footer>
        </Modal>
      ) : null}
    </article>
  );
}

export function ReceivedCompanyInvitations({
  api,
  onAccepted,
  zone,
  revision = 0,
}: {
  api: Api;
  onAccepted: () => void;
  zone?: string;
  revision?: number;
}) {
  const invitations = useQuery<Invitation[]>(
    `received-company-invitations:${revision}`,
    (signal) => api("/api/v2/convites-empresa/meus", { signal }),
  );
  return (
    <div className="panel access-panel">
      <h2>Convites recebidos</h2>
      <p>Confira os horários e o espaço antes de aceitar uma empresa.</p>
      <button className="button" type="button" onClick={invitations.reload}>
        Atualizar convites recebidos
      </button>
      {invitations.loading ? (
        <Spinner />
      ) : invitations.error ? (
        <ErrorBox retry={invitations.reload}>{invitations.error}</ErrorBox>
      ) : invitations.data?.length ? (
        invitations.data.map((invitation) => (
          <InvitationCard
            key={invitation.id}
            api={api}
            invitation={invitation}
            owner={false}
            zone={zone}
            reload={() => {
              invitations.reload();
              onAccepted();
            }}
          />
        ))
      ) : (
        <p>Nenhum convite recebido.</p>
      )}
    </div>
  );
}

export function OwnerCompanyInvitations({
  api,
  companyId,
  spaces,
  zone,
  onOwnProposal,
}: {
  api: Api;
  companyId: string;
  spaces: Space[];
  zone?: string;
  onOwnProposal: () => void;
}) {
  const invitations = useQuery<Invitation[]>(
    `company-invitations:${companyId}`,
    (signal) =>
      api(`/api/v2/convites-empresa/empresa/${companyId}`, { signal }),
  );
  const [email, setEmail] = useState("");
  const [role, setRole] = useState("Profissional");
  const [ownProposal, setOwnProposal] = useState(false);
  const [periods, setPeriods] = useState<Period[]>([
    { spaceId: "", dayOfWeek: 1, startsAt: "08:00", endsAt: "17:00" },
  ]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const activeSpaces = spaces.filter((space) => space.ativo);
  function change(index: number, patch: Partial<Period>) {
    setPeriods((items) =>
      items.map((period, i) =>
        i === index ? { ...period, ...patch } : period,
      ),
    );
  }
  async function submit(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError("");
    setNotice("");
    try {
      const proposedPeriods = periods.map(
        ({ spaceId, dayOfWeek, startsAt, endsAt }) => ({
          spaceId,
          dayOfWeek,
          startsAt,
          endsAt,
        }),
      );
      await api(
        `/api/v2/convites-empresa/empresa/${companyId}${ownProposal ? "/proprio-profissional" : ""}`,
        json(
          "POST",
          ownProposal
            ? { periods: proposedPeriods }
            : {
                email: email.trim(),
                role,
                periods: role === "Profissional" ? proposedPeriods : [],
              },
        ),
      );
      setEmail("");
      setNotice(
        ownProposal
          ? "Proposta criada. Confira e aceite em Convites recebidos antes de atender."
          : "Convite criado. A pessoa pode responder em Empresas → Convites recebidos.",
      );
      invitations.reload();
      if (ownProposal) onOwnProposal();
    } catch (cause) {
      setError(failure(cause));
      invitations.reload();
    } finally {
      setBusy(false);
    }
  }
  return (
    <div className="panel access-panel">
      <h2>Convites da empresa</h2>
      <p>
        A pessoa precisa ter uma conta ativa. O convite vale por sete dias e
        aparece no aplicativo; não há envio automático de e-mail.
      </p>
      <form onSubmit={(event) => void submit(event)} className="form-grid">
        <label className="checkbox-row">
          <input
            type="checkbox"
            checked={ownProposal}
            onChange={(event) => setOwnProposal(event.target.checked)}
          />
          Quero atender nesta empresa como profissional
        </label>
        {ownProposal ? (
          <p>
            Defina seus períodos. A proposta só terá efeito depois do seu aceite
            em Convites recebidos.
          </p>
        ) : (
          <>
            <label>
              E-mail da pessoa
              <input
                type="email"
                maxLength={256}
                required
                value={email}
                onChange={(event) => setEmail(event.target.value)}
              />
            </label>
            <label>
              Função do convite
              <select
                value={role}
                onChange={(event) => setRole(event.target.value)}
              >
                <option value="Profissional">Profissional</option>
                <option value="Atendente">Atendente</option>
              </select>
            </label>
          </>
        )}
        {ownProposal || role === "Profissional" ? (
          <div className="invitation-periods">
            <p className="hint">Horários no fuso {zone || "da agenda"}.</p>
            {periods.map((period, index) => (
              <fieldset className="form-grid invitation-period" key={index}>
                <legend>Período {index + 1}</legend>
                <label>
                  Espaço do período {index + 1}
                  <select
                    required
                    value={period.spaceId}
                    onChange={(event) =>
                      change(index, { spaceId: event.target.value })
                    }
                  >
                    <option value="">Selecione o espaço</option>
                    {activeSpaces.map((space) => (
                      <option key={space.id} value={space.id}>
                        {space.nome}
                      </option>
                    ))}
                  </select>
                </label>
                <label>
                  Dia do período {index + 1}
                  <select
                    value={period.dayOfWeek}
                    onChange={(event) =>
                      change(index, { dayOfWeek: Number(event.target.value) })
                    }
                  >
                    {days.map((day, i) => (
                      <option key={day} value={i}>
                        {day}
                      </option>
                    ))}
                  </select>
                </label>
                <label>
                  Início do período {index + 1}
                  <input
                    type="time"
                    required
                    step="60"
                    value={period.startsAt}
                    onChange={(event) =>
                      change(index, { startsAt: event.target.value })
                    }
                  />
                </label>
                <label>
                  Fim do período {index + 1}
                  <input
                    type="time"
                    required
                    step="60"
                    value={period.endsAt}
                    onChange={(event) =>
                      change(index, { endsAt: event.target.value })
                    }
                  />
                </label>
                {periods.length > 1 ? (
                  <button
                    className="button"
                    type="button"
                    onClick={() =>
                      setPeriods((items) => items.filter((_, i) => i !== index))
                    }
                  >
                    Remover período {index + 1}
                  </button>
                ) : null}
              </fieldset>
            ))}
            <button
              className="button"
              type="button"
              disabled={busy || periods.length >= 70}
              onClick={() =>
                setPeriods((items) => [
                  ...items,
                  {
                    spaceId: "",
                    dayOfWeek: 1,
                    startsAt: "08:00",
                    endsAt: "17:00",
                  },
                ])
              }
            >
              Adicionar período
            </button>
            {!activeSpaces.length ? (
              <p>
                Cadastre um espaço ativo para definir períodos profissionais.
              </p>
            ) : null}
          </div>
        ) : null}
        <ErrorBox>{error}</ErrorBox>
        <button
          className="button primary"
          disabled={
            busy ||
            (!ownProposal && !email.trim()) ||
            ((ownProposal || role === "Profissional") && !activeSpaces.length)
          }
        >
          {busy
            ? "Criando…"
            : ownProposal
              ? "Propor minha atuação"
              : "Criar convite da empresa"}
        </button>
        {notice ? <p role="status">{notice}</p> : null}
      </form>
      <button className="button" type="button" onClick={invitations.reload}>
        Atualizar convites da empresa
      </button>
      {invitations.loading ? (
        <Spinner />
      ) : invitations.error ? (
        <ErrorBox retry={invitations.reload}>{invitations.error}</ErrorBox>
      ) : invitations.data?.length ? (
        invitations.data.map((invitation) => (
          <InvitationCard
            key={invitation.id}
            api={api}
            invitation={invitation}
            owner
            zone={zone}
            reload={invitations.reload}
          />
        ))
      ) : (
        <p>Nenhum convite nesta empresa.</p>
      )}
    </div>
  );
}

import { useRef, useState } from "react";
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
  companyId: string;
  companyName: string;
  inviteeId: string;
  inviteeName: string;
  email: string;
  role: string;
  status: string;
  expiresAtUtc: string;
  periods: Period[];
  inviteeNeedsAccount: boolean;
  replacesInvitationId: string | null;
  previousPeriods: Period[] | null;
};
type AffectedBooking = {
  id: string;
  date: string;
  startTime: string;
  endTime: string;
  spaceName: string;
};
type OnboardingLink = {
  invitation: Invitation;
  token: string;
  expiresAtUtc: string;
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
  Superseded: "Substituído por novo acordo",
};
const decisions = {
  aceitar: "Aceitar convite",
  recusar: "Recusar convite",
  revogar: "Revogar convite",
  renovar: "Gerar novo link",
};
type Decision = keyof typeof decisions;
const failure = (cause: unknown) =>
  cause instanceof ApiError && cause.uncertain
    ? uncertainMessage
    : message(cause);

function AgreementImpact({
  api,
  invitationId,
}: {
  api: Api;
  invitationId: string;
}) {
  const affected = useQuery<AffectedBooking[]>(
    `agreement-impact:${invitationId}`,
    (signal) =>
      api(`/api/v2/convites-empresa/${invitationId}/atendimentos-afetados`, {
        signal,
      }),
  );
  return (
    <div className="invitation-period">
      <p>Atendimentos a resolver antes do aceite</p>
      <button className="button" type="button" onClick={affected.reload}>
        Atualizar atendimentos afetados
      </button>
      {affected.loading ? <Spinner /> : null}
      <ErrorBox retry={affected.reload}>{affected.error}</ErrorBox>
      {affected.data?.length === 0 ? (
        <p className="hint">Nenhum atendimento futuro precisa de resolução.</p>
      ) : affected.data?.length ? (
        <>
          <p className="hint">
            A equipe precisa resolver cada atendimento na Agenda por proposta
            com aceite do cliente ou cancelamento. O acordo atual segue válido
            até lá.
          </p>
          <ul>
            {affected.data.map((booking) => (
              <li key={booking.id}>
                {booking.date.split("-").reverse().join("/")} ·{" "}
                {booking.startTime.slice(0, 5)}–{booking.endTime.slice(0, 5)} ·{" "}
                {booking.spaceName}
              </li>
            ))}
          </ul>
          <a href="#/agenda">Abrir Agenda para resolver</a>
        </>
      ) : null}
    </div>
  );
}

function InvitationCard({
  api,
  invitation,
  owner,
  reload,
  zone,
  onRenew,
  onAmend,
}: {
  api: Api;
  invitation: Invitation;
  owner: boolean;
  reload: () => void;
  zone?: string;
  onRenew?: (id: string) => Promise<void>;
  onAmend?: (invitation: Invitation) => void;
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
      if (decision === "renovar") {
        if (!onRenew) throw new Error("Não foi possível gerar o link.");
        await onRenew(invitation.id);
      } else {
        await api(
          `/api/v2/convites-empresa/${invitation.id}/${decision}`,
          json("POST"),
        );
      }
      setDecision(null);
      reload();
    } catch (cause) {
      setError(failure(cause));
    } finally {
      setBusy(false);
    }
  }
  const agreement = (
    <>
      <p>
        {invitation.replacesInvitationId
          ? "Alteração de horários do acordo"
          : invitation.role === "Profissional"
            ? "Profissional"
            : "Atendente"}{" "}
        · {statuses[status] || status}
      </p>
      {invitation.replacesInvitationId && invitation.previousPeriods?.length ? (
        <>
          <p className="hint">Acordo atual até o aceite:</p>
          <ul>
            {invitation.previousPeriods.map((period, index) => (
              <li key={index}>
                {period.spaceName} · {days[period.dayOfWeek]} ·{" "}
                {period.startsAt.slice(0, 5)}–{period.endsAt.slice(0, 5)}
              </li>
            ))}
          </ul>
        </>
      ) : null}
      {invitation.periods.length ? (
        <>
          <p className="hint">
            {invitation.replacesInvitationId ? "Novos horários" : "Horários"} no
            fuso {zone || "da agenda"}:
          </p>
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
      {status === "Pending" || status === "Expired" ? (
        <p className="hint">
          Válido até {new Date(invitation.expiresAtUtc).toLocaleString("pt-BR")}
          .
        </p>
      ) : null}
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
      {invitation.replacesInvitationId && status === "Pending" ? (
        <AgreementImpact api={api} invitationId={invitation.id} />
      ) : null}
      {owner &&
      status === "Accepted" &&
      invitation.role === "Profissional" &&
      onAmend ? (
        <button
          className="button"
          type="button"
          onClick={() => onAmend(invitation)}
        >
          Propor alteração de horários
        </button>
      ) : null}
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
      {owner &&
      invitation.inviteeNeedsAccount &&
      invitation.status === "Pending" ? (
        <button
          className="button"
          type="button"
          onClick={() => setDecision("renovar")}
        >
          Gerar novo link de cadastro
        </button>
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
            {decision === "aceitar" && invitation.replacesInvitationId ? (
              <p>
                O acordo atual vale até este aceite. Atendimentos futuros que
                não cabem nos novos horários precisam ser resolvidos antes.
              </p>
            ) : decision === "aceitar" && invitation.periods.length ? (
              <p>
                Ao aceitar, esses períodos passam a reservar sua atuação na
                empresa. Seus horários serão conferidos novamente.
              </p>
            ) : null}
            {decision === "renovar" ? (
              <p>
                O link anterior deixará de funcionar. Os espaços e horários
                serão conferidos novamente.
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
              disabled={
                busy || (status !== "Pending" && decision !== "renovar")
              }
              onClick={() => void resolve()}
            >
              {busy
                ? "Confirmando…"
                : "Confirmar " +
                  {
                    aceitar: "aceite",
                    recusar: "recusa",
                    revogar: "revogação",
                    renovar: "novo link",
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
      <p>Confira os convites e as alterações de horários antes de aceitar.</p>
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
  const [inviteeName, setInviteeName] = useState("");
  const [role, setRole] = useState("Profissional");
  const [ownProposal, setOwnProposal] = useState(false);
  const [newAccount, setNewAccount] = useState(false);
  const [amending, setAmending] = useState<Invitation | null>(null);
  const [issuedLink, setIssuedLink] = useState<{
    url: string;
    expires: string;
    email: string;
  } | null>(null);
  const linkInput = useRef<HTMLInputElement>(null);
  const headingRef = useRef<HTMLHeadingElement>(null);
  const [periods, setPeriods] = useState<Period[]>([
    { spaceId: "", dayOfWeek: 1, startsAt: "08:00", endsAt: "17:00" },
  ]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const activeSpaces = spaces.filter((space) => space.ativo);
  const pendingReplacements = new Set(
    invitations.data
      ?.filter(
        (invitation) =>
          invitation.status === "Pending" &&
          invitation.replacesInvitationId &&
          Date.parse(invitation.expiresAtUtc) > Date.now(),
      )
      .map((invitation) => invitation.replacesInvitationId) || [],
  );
  function showLink(result: OnboardingLink) {
    if (
      !/^[a-f0-9]{64}$/i.test(result.token) ||
      !Number.isFinite(Date.parse(result.expiresAtUtc)) ||
      typeof result.invitation?.email !== "string"
    )
      throw new Error(
        "Não foi possível confirmar o link. Atualize os convites e gere outro.",
      );
    setIssuedLink({
      url: `${window.location.origin}/#/convite-empresa?token=${encodeURIComponent(result.token)}`,
      expires: result.expiresAtUtc,
      email: result.invitation.email,
    });
  }

  async function renewLink(invitationId: string) {
    const result = await api<OnboardingLink>(
      `/api/v2/convites-empresa/empresa/${companyId}/${invitationId}/renovar-link`,
      json("POST"),
    );
    showLink(result);
    setNotice("Novo link gerado. Compartilhe apenas com a pessoa convidada.");
  }
  function change(index: number, patch: Partial<Period>) {
    setPeriods((items) =>
      items.map((period, i) =>
        i === index ? { ...period, ...patch } : period,
      ),
    );
  }
  function beginAmend(invitation: Invitation) {
    setAmending(invitation);
    setOwnProposal(false);
    setNewAccount(false);
    setRole("Profissional");
    setPeriods(
      invitation.periods.map(({ spaceId, dayOfWeek, startsAt, endsAt }) => ({
        spaceId,
        dayOfWeek,
        startsAt: startsAt.slice(0, 5),
        endsAt: endsAt.slice(0, 5),
      })),
    );
    setError("");
    setNotice("");
    setIssuedLink(null);
    headingRef.current?.focus();
  }
  async function submit(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError("");
    setNotice("");
    setIssuedLink(null);
    try {
      const proposedPeriods = periods.map(
        ({ spaceId, dayOfWeek, startsAt, endsAt }) => ({
          spaceId,
          dayOfWeek,
          startsAt,
          endsAt,
        }),
      );
      const result = await api<Invitation | OnboardingLink>(
        amending
          ? `/api/v2/convites-empresa/empresa/${companyId}/profissionais/${amending.inviteeId}/alteracao-horarios`
          : `/api/v2/convites-empresa/empresa/${companyId}${ownProposal ? "/proprio-profissional" : newAccount ? "/nova-conta" : ""}`,
        json(
          "POST",
          amending || ownProposal
            ? { periods: proposedPeriods }
            : {
                email: email.trim(),
                ...(newAccount ? { nome: inviteeName.trim() } : {}),
                role,
                periods: role === "Profissional" ? proposedPeriods : [],
              },
        ),
      );
      if (newAccount && !ownProposal && !amending)
        showLink(result as OnboardingLink);
      setEmail("");
      setInviteeName("");
      setAmending(null);
      setPeriods([
        { spaceId: "", dayOfWeek: 1, startsAt: "08:00", endsAt: "17:00" },
      ]);
      setNotice(
        amending
          ? "Alteração proposta. O acordo atual continua válido até o aceite e a resolução dos atendimentos afetados."
          : ownProposal
            ? "Proposta criada. Confira e aceite em Convites recebidos antes de atender."
            : newAccount
              ? "Conta e convite pendentes criados. Compartilhe o link manualmente."
              : "Convite criado. A pessoa pode responder em Empresas → Convites recebidos.",
      );
      invitations.reload();
      if (ownProposal || amending) onOwnProposal();
    } catch (cause) {
      setError(failure(cause));
      invitations.reload();
    } finally {
      setBusy(false);
    }
  }
  return (
    <div className="panel access-panel">
      <h2 ref={headingRef} tabIndex={-1}>
        Convites da empresa
      </h2>
      <p>
        Convites e alterações de horários valem por sete dias. Para quem ainda
        não tem conta, compartilhe o link manualmente; não há envio automático
        de e-mail.
      </p>
      <form onSubmit={(event) => void submit(event)} className="form-grid">
        {amending ? (
          <div className="invitation-card">
            <p>
              Nova escala para <strong>{amending.inviteeName}</strong>. O acordo
              atual permanece até essa pessoa aceitar a alteração.
            </p>
            <button
              className="button"
              type="button"
              disabled={busy}
              onClick={() => {
                setAmending(null);
                setPeriods([
                  {
                    spaceId: "",
                    dayOfWeek: 1,
                    startsAt: "08:00",
                    endsAt: "17:00",
                  },
                ]);
              }}
            >
              Cancelar edição da proposta
            </button>
          </div>
        ) : (
          <label className="checkbox-row">
            <input
              type="checkbox"
              checked={ownProposal}
              onChange={(event) => setOwnProposal(event.target.checked)}
            />
            Quero atender nesta empresa como profissional
          </label>
        )}
        {amending ? (
          <p>
            Edite o conjunto completo de períodos. Atendimentos futuros fora da
            nova escala precisarão de resolução antes do aceite.
          </p>
        ) : ownProposal ? (
          <p>
            Defina seus períodos. A proposta só terá efeito depois do seu aceite
            em Convites recebidos.
          </p>
        ) : (
          <>
            <label className="checkbox-row">
              <input
                type="checkbox"
                checked={newAccount}
                onChange={(event) => setNewAccount(event.target.checked)}
              />
              A pessoa ainda não tem conta
            </label>
            {newAccount ? (
              <label>
                Nome da pessoa convidada
                <input
                  required
                  maxLength={150}
                  value={inviteeName}
                  onChange={(event) => setInviteeName(event.target.value)}
                />
              </label>
            ) : null}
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
        {amending || ownProposal || role === "Profissional" ? (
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
            (!amending && !ownProposal && !email.trim()) ||
            (!amending && !ownProposal && newAccount && !inviteeName.trim()) ||
            ((amending || ownProposal || role === "Profissional") &&
              !activeSpaces.length)
          }
        >
          {busy
            ? "Criando…"
            : amending
              ? "Propor novos horários"
              : ownProposal
                ? "Propor minha atuação"
                : newAccount
                  ? "Criar convite e link"
                  : "Criar convite da empresa"}
        </button>
        {notice ? <p role="status">{notice}</p> : null}
      </form>
      {issuedLink ? (
        <div className="invitation-card" role="status">
          <p>
            Link individual destinado a {issuedLink.email}. Confira o endereço e
            compartilhe somente com a pessoa convidada.
          </p>
          <input
            ref={linkInput}
            aria-label="Link de cadastro empresarial"
            readOnly
            value={issuedLink.url}
          />
          <button
            className="button"
            type="button"
            onClick={() => {
              void navigator.clipboard.writeText(issuedLink.url).catch(() => {
                linkInput.current?.select();
                setError(
                  "Não foi possível copiar automaticamente. Selecione o link e copie manualmente.",
                );
              });
            }}
          >
            Copiar link
          </button>
          <p className="hint">
            Válido até {new Date(issuedLink.expires).toLocaleString("pt-BR")}.
          </p>
        </div>
      ) : null}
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
            onRenew={renewLink}
            onAmend={
              pendingReplacements.has(invitation.id) ? undefined : beginAmend
            }
          />
        ))
      ) : (
        <p>Nenhum convite nesta empresa.</p>
      )}
    </div>
  );
}

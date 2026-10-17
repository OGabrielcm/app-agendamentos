import { useEffect, useRef, useState } from "react";
import type { Api } from "../../shared/api";
import {
  ApiError,
  message,
  uncertainMessage,
  useQuery,
} from "../../shared/api";
import {
  clearPendingExceptionCommand,
  createExceptionProposal,
  decideExceptionProposal,
  exceptionActionLabel,
  exceptionCommandStorageKey,
  exceptionReasonLabel,
  exceptionStatusLabel,
  getExceptionCommand,
  getExceptionProposal,
  listExceptionProposals,
  readPendingExceptionCommand,
  writePendingExceptionCommand,
} from "./companyBookingExceptions";
import type {
  ExceptionAction,
  ExceptionCommandKind,
  ExceptionProposal,
  ExceptionProposalStatusFilter,
  PendingExceptionCommand,
} from "./companyBookingExceptions";
import type { ExceptionPreview } from "./CompanyAgreementExceptionPreview";
import { Confirm, ErrorBox, Spinner } from "../../shared/components/UI";
import { dateLabel } from "../../shared/time";

type Props = {
  api: Api;
  actorId: string;
  companyId: string;
  preview: ExceptionPreview | null;
  customerId: string;
  customerName: string;
  onPendingChange: (pending: boolean) => void;
  onPreviewMustRefresh: () => void;
  onReservationCreated: () => void;
};

type CreatePayload = {
  commandId: string;
  customerId: string;
  professionalId: string;
  spaceId: string;
  serviceId: string;
  date: string;
  startTime: string;
  previewDigest: string;
  confirmSimultaneous: boolean;
};
type DecisionPayload = { commandId: string; factsDigest: string };
type Attempt = {
  metadata: PendingExceptionCommand;
  payload: CreatePayload | DecisionPayload;
  action: ExceptionAction | "Create";
};

const money = new Intl.NumberFormat("pt-BR", {
  style: "currency",
  currency: "BRL",
});
const time = (value: string) => value.slice(0, 5);
const filters: { value: ExceptionProposalStatusFilter; label: string }[] = [
  { value: "pending", label: "Aguardando" },
  { value: "closed", label: "Encerradas" },
  { value: null, label: "Todas" },
];
const commandKind = (
  action: ExceptionAction | "Create",
): ExceptionCommandKind => action;

function at(value: string, zone: string) {
  return new Intl.DateTimeFormat("pt-BR", {
    timeZone: zone,
    dateStyle: "short",
    timeStyle: "short",
  }).format(new Date(value));
}

function ProposalCard({
  proposal,
  busy,
  onAction,
  onRefresh,
}: {
  proposal: ExceptionProposal;
  busy: boolean;
  onAction: (proposal: ExceptionProposal, action: ExceptionAction) => void;
  onRefresh: (proposalId: string) => void;
}) {
  const status = proposal.effectiveStatus;
  const reason = exceptionReasonLabel(proposal.effectiveReason);
  return (
    <article className="exception-proposal-card">
      <header className="exception-proposal-heading">
        <div>
          <h4>
            {dateLabel(proposal.date)} · {time(proposal.startTime)}–
            {time(proposal.endTime)}
          </h4>
          <p>
            {proposal.serviceName} · {proposal.durationMinutes} minutos ·{" "}
            {money.format(proposal.price)}
          </p>
        </div>
        <span
          className={`exception-status exception-status-${status.toLowerCase()}`}
        >
          {exceptionStatusLabel(status)}
        </span>
      </header>
      <p>
        {proposal.customerName} · {proposal.professionalName} ·{" "}
        {proposal.spaceName}
      </p>
      {reason ? <p role="status">{reason}</p> : null}
      <dl className="detail-list exception-detail-list">
        <div>
          <dt>Proposta</dt>
          <dd>
            {proposal.company.accepted
              ? "Aceita pelo proprietário da empresa"
              : "Aguardando o proprietário da empresa"}
            {proposal.company.acceptedAtUtc ? (
              <small>
                {at(proposal.company.acceptedAtUtc, proposal.timeZoneId)}
              </small>
            ) : null}
          </dd>
        </div>
        <div>
          <dt>Profissional</dt>
          <dd>
            {proposal.professional.accepted ? "Aceito" : "Aguardando aceite"}
            {proposal.professional.acceptedAtUtc ? (
              <small>
                {at(proposal.professional.acceptedAtUtc, proposal.timeZoneId)}
              </small>
            ) : null}
          </dd>
        </div>
        <div>
          <dt>Condições financeiras na data</dt>
          <dd>
            {proposal.financialTermsState === "Known"
              ? "Conhecidas"
              : "Desconhecidas"}
            <small>
              Versão e condições financeiras da empresa não são exibidas.
            </small>
          </dd>
        </div>
        <div>
          <dt>Sobreposição do cliente</dt>
          <dd>
            {proposal.confirmSimultaneous
              ? "Consentida na proposta; a configuração atual ainda será verificada"
              : "Não consentida"}
          </dd>
        </div>
        <div>
          <dt>Prazo</dt>
          <dd>
            Vence no início do atendimento,{" "}
            {at(proposal.expiresAtUtc, proposal.timeZoneId)}
          </dd>
        </div>
      </dl>
      <details className="exception-digest">
        <summary>Digest dos fatos consentidos</summary>
        <code>{proposal.factsDigest}</code>
      </details>
      <p className="exception-proposal-note" role="status">
        Esta proposta não reserva nem segura o horário. A agenda será verificada
        novamente quando o segundo lado aceitar.
      </p>
      {proposal.bookingId ? (
        <p role="status">
          Os dois lados aceitaram e o atendimento foi efetivado.
        </p>
      ) : null}
      {proposal.allowedActions.length ? (
        <div className="row-actions exception-proposal-actions">
          {proposal.allowedActions.map((action) => (
            <button
              key={action}
              className={
                action === "Decline" || action === "Withdraw"
                  ? "button secondary"
                  : "button"
              }
              type="button"
              disabled={busy}
              onClick={() => onAction(proposal, action)}
            >
              {exceptionActionLabel(action)}
            </button>
          ))}
        </div>
      ) : null}
      <button
        className="text-button exception-refresh-detail"
        type="button"
        disabled={busy}
        onClick={() => onRefresh(proposal.id)}
      >
        Consultar detalhe atualizado
      </button>
    </article>
  );
}

function Workspace(props: Props) {
  const {
    api,
    actorId,
    companyId,
    preview,
    customerId,
    customerName,
    onPendingChange,
    onPreviewMustRefresh,
    onReservationCreated,
  } = props;
  const storageKey = exceptionCommandStorageKey(actorId, companyId);
  const [filter, setFilter] =
    useState<ExceptionProposalStatusFilter>("pending");
  const [cursor, setCursor] = useState<string | null>(null);
  const [items, setItems] = useState<ExceptionProposal[]>([]);
  const [confirmSimultaneous, setConfirmSimultaneous] = useState(false);
  const [pending, setPending] = useState<PendingExceptionCommand | null>(null);
  const [hydrating, setHydrating] = useState(true);
  const [storageBlocked, setStorageBlocked] = useState(false);
  const [busy, setBusy] = useState(false);
  const [uncertain, setUncertain] = useState(false);
  const [retryReady, setRetryReady] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [confirmCreate, setConfirmCreate] = useState(false);
  const [confirming, setConfirming] = useState<{
    proposal: ExceptionProposal;
    action: ExceptionAction;
  } | null>(null);
  const request = useRef<AbortController | null>(null);
  const attempt = useRef<Attempt | null>(null);
  const page = useQuery(
    `m2-exception-proposals:${actorId}:${companyId}:${filter ?? "all"}:${cursor ?? "first"}`,
    (signal) => listExceptionProposals(api, companyId, filter, cursor, signal),
  );
  const lock =
    hydrating ||
    pending !== null ||
    storageBlocked ||
    (retryReady && attempt.current !== null);

  useEffect(() => {
    try {
      const saved = readPendingExceptionCommand(
        window.sessionStorage,
        storageKey,
        companyId,
      );
      setPending(saved);
      onPendingChange(saved !== null);
      if (saved) {
        setUncertain(true);
        void reconcile(saved);
      }
    } catch (cause) {
      setStorageBlocked(true);
      setError(message(cause));
      onPendingChange(true);
    } finally {
      setHydrating(false);
    }
    return () => request.current?.abort();
  }, [api, companyId, onPendingChange, storageKey]);

  useEffect(() => {
    const currentPage = page.data;
    if (currentPage) {
      setItems((current) => {
        if (!cursor) return currentPage.items;
        const known = new Set(current.map((item) => item.id));
        return [
          ...current,
          ...currentPage.items.filter((item) => !known.has(item.id)),
        ];
      });
    }
  }, [page.data, cursor]);

  useEffect(() => {
    setCursor(null);
    setItems([]);
  }, [filter]);

  function start() {
    request.current?.abort();
    const controller = new AbortController();
    request.current = controller;
    setBusy(true);
    setError("");
    setNotice("");
    return controller;
  }

  function finish(controller: AbortController) {
    if (request.current === controller) setBusy(false);
  }

  function replaceProposal(proposal: ExceptionProposal) {
    setItems((current) => {
      const index = current.findIndex((item) => item.id === proposal.id);
      if (index < 0) return [proposal, ...current];
      return current.map((item) => (item.id === proposal.id ? proposal : item));
    });
    setCursor(null);
    page.reload();
    if (proposal.effectiveStatus === "Effective" && proposal.bookingId)
      onReservationCreated();
  }

  function clearPending(preserveAttempt = false) {
    try {
      const retained = preserveAttempt
        ? (attempt.current?.metadata ?? null)
        : null;
      if (!preserveAttempt)
        clearPendingExceptionCommand(window.sessionStorage, storageKey);
      setPending(retained);
      setUncertain(false);
      setRetryReady(false);
      if (!preserveAttempt) attempt.current = null;
      onPendingChange(retained !== null);
      return true;
    } catch {
      setStorageBlocked(true);
      setUncertain(true);
      onPendingChange(true);
      setError(
        "O registro do comando não pôde ser removido; novas ações seguem bloqueadas.",
      );
      return false;
    }
  }

  async function refreshProposal(proposalId: string) {
    const current = await getExceptionProposal(api, companyId, proposalId);
    replaceProposal(current);
    return current;
  }

  async function reconcile(metadata: PendingExceptionCommand) {
    const controller = start();
    setUncertain(true);
    setRetryReady(false);
    try {
      const command = await getExceptionCommand(
        api,
        companyId,
        metadata.commandId,
        controller.signal,
      );
      if (controller.signal.aborted) return;
      if (command.state === "Applied") {
        if (
          command.kind !== metadata.kind ||
          (metadata.proposalId !== null &&
            command.proposalId !== metadata.proposalId)
        )
          throw new Error(
            "O comando consultado não corresponde à ação pendente.",
          );
        const proposal = await getExceptionProposal(
          api,
          companyId,
          command.proposalId!,
          controller.signal,
        );
        if (controller.signal.aborted) return;
        replaceProposal(proposal);
        if (!clearPending()) return;
        setNotice(
          "O comando foi confirmado e o estado atual da proposta foi atualizado.",
        );
        return;
      }
      let currentProposal: ExceptionProposal | null = null;
      if (metadata.proposalId) {
        try {
          currentProposal = await getExceptionProposal(
            api,
            companyId,
            metadata.proposalId,
            controller.signal,
          );
          if (controller.signal.aborted) return;
          replaceProposal(currentProposal);
        } catch (cause) {
          if (controller.signal.aborted) return;
          if (
            !(cause instanceof Error) ||
            !("status" in cause && cause.status === 404)
          )
            throw cause;
        }
      }
      let currentAttempt = attempt.current;
      if (
        currentAttempt &&
        currentAttempt.metadata.commandId !== metadata.commandId
      )
        throw new Error(
          "O comando pendente não corresponde à tentativa atual.",
        );
      if (
        !currentAttempt &&
        metadata.kind !== "Create" &&
        metadata.proposalId &&
        metadata.factsDigest
      ) {
        currentAttempt = {
          metadata,
          payload: {
            commandId: metadata.commandId,
            factsDigest: metadata.factsDigest,
          },
          action: metadata.kind,
        };
        attempt.current = currentAttempt;
      }
      if (!currentAttempt && metadata.kind === "Create") {
        setError(
          "O comando de criação não aparece na consulta, e os fatos originais não estão disponíveis após recarregar. Novas gravações seguem bloqueadas neste contexto; consulte o resultado novamente antes de iniciar outra proposta.",
        );
        return;
      }
      const retryAction = Boolean(
        currentAttempt?.metadata.commandId === metadata.commandId &&
          (currentAttempt.action === "Create"
            ? metadata.kind === "Create" && !metadata.proposalId
            : currentProposal?.allowedActions.includes(currentAttempt.action)),
      );
      if (!clearPending(retryAction)) return;
      if (retryAction) {
        setRetryReady(true);
        onPendingChange(true);
        setNotice(
          "O comando não aparece como aplicado. Você pode reenviar manualmente a mesma ação, com o mesmo identificador e os mesmos fatos consentidos.",
        );
      } else {
        setConfirmCreate(false);
        if (!metadata.proposalId) onPreviewMustRefresh();
        setNotice(
          currentAttempt?.action === "Create"
            ? "A proposta não foi encontrada. Revise a prévia atualizada antes de criar outra proposta."
            : currentProposal
              ? "O comando não foi encontrado, e a proposta atual não permite repetir essa decisão. Revise o estado atualizado."
              : "O comando não foi encontrado. Consulte novamente os dados antes de iniciar outra ação.",
        );
      }
      if (!retryAction) page.reload();
    } catch (cause) {
      if (!controller.signal.aborted) {
        setUncertain(true);
        setError(message(cause));
      }
    } finally {
      finish(controller);
    }
  }

  async function sendCreate(
    payload: CreatePayload,
    saved?: PendingExceptionCommand,
  ) {
    const metadata = saved ?? {
      commandId: payload.commandId,
      companyId,
      kind: "Create" as const,
      proposalId: null,
      factsDigest: null,
    };
    const controller = start();
    try {
      if (!saved) {
        try {
          writePendingExceptionCommand(
            window.sessionStorage,
            storageKey,
            metadata,
          );
        } catch {
          setStorageBlocked(true);
          setError(
            "Não foi possível registrar o identificador opaco do comando neste navegador. A proposta não foi enviada.",
          );
          onPendingChange(true);
          return;
        }
        attempt.current = { metadata, payload, action: "Create" };
        setPending(metadata);
        setUncertain(false);
        onPendingChange(true);
      }
      const result = await createExceptionProposal(
        api,
        companyId,
        payload,
        controller.signal,
      );
      if (controller.signal.aborted) return;
      if (
        result.reservationHeld ||
        result.id === "00000000-0000-0000-0000-000000000000"
      )
        throw new Error(
          "A proposta recebida não corresponde ao comando enviado.",
        );
      replaceProposal(result);
      if (!clearPending()) return;
      setConfirmSimultaneous(false);
      setConfirmCreate(false);
      setNotice(
        "Proposta criada. Nenhuma reserva foi feita; os dois lados precisam aceitar separadamente.",
      );
    } catch (cause) {
      if (controller.signal.aborted) return;
      if (cause instanceof ApiError && !cause.uncertain) {
        clearPending();
        setConfirmCreate(false);
        setError(message(cause));
        if ([403, 404, 409].includes(cause.status)) onPreviewMustRefresh();
        page.reload();
      } else {
        setUncertain(true);
        setError(uncertainMessage);
        const current = pending ?? metadata;
        void reconcile(current);
      }
    } finally {
      finish(controller);
    }
  }

  async function create() {
    if (
      !preview ||
      !preview.canPrepareException ||
      !customerId ||
      !customerName ||
      lock ||
      busy ||
      uncertain
    )
      return;
    setConfirmCreate(false);
    const payload: CreatePayload = {
      commandId: crypto.randomUUID(),
      customerId,
      professionalId: preview.professionalId,
      spaceId: preview.spaceId,
      serviceId: preview.serviceId,
      date: preview.date,
      startTime: time(preview.startTime),
      previewDigest: preview.previewDigest,
      confirmSimultaneous,
    };
    await sendCreate(payload);
  }

  async function sendDecision(
    proposal: ExceptionProposal,
    action: ExceptionAction,
    payload?: DecisionPayload,
    saved?: PendingExceptionCommand,
  ) {
    const commandPayload = payload ?? {
      commandId: crypto.randomUUID(),
      factsDigest: proposal.factsDigest,
    };
    const metadata = saved ?? {
      commandId: commandPayload.commandId,
      companyId,
      kind: commandKind(action),
      proposalId: proposal.id,
      factsDigest: commandPayload.factsDigest,
    };
    setConfirming(null);
    const controller = start();
    try {
      if (!saved) {
        try {
          writePendingExceptionCommand(
            window.sessionStorage,
            storageKey,
            metadata,
          );
        } catch {
          setStorageBlocked(true);
          setError(
            "Não foi possível registrar o identificador opaco do comando neste navegador. A decisão não foi enviada.",
          );
          onPendingChange(true);
          return;
        }
        attempt.current = { metadata, payload: commandPayload, action };
        setPending(metadata);
        setUncertain(false);
        onPendingChange(true);
      }
      const result = await decideExceptionProposal(
        api,
        companyId,
        proposal.id,
        action,
        commandPayload,
        controller.signal,
      );
      if (controller.signal.aborted) return;
      replaceProposal(result);
      if (!clearPending()) return;
      setConfirming(null);
      setNotice(
        result.effectiveStatus === "Effective"
          ? "Os dois lados aceitaram. O atendimento foi efetivado e a agenda foi atualizada."
          : "A decisão foi registrada. Nenhuma reserva foi feita com o primeiro aceite.",
      );
    } catch (cause) {
      if (controller.signal.aborted) return;
      if (cause instanceof ApiError && !cause.uncertain) {
        if (!clearPending()) return;
        setConfirming(null);
        setError(message(cause));
        try {
          await refreshProposal(proposal.id);
        } catch {
          page.reload();
        }
      } else {
        setUncertain(true);
        setError(uncertainMessage);
        const current = pending ?? metadata;
        void reconcile(current);
      }
    } finally {
      finish(controller);
    }
  }

  async function retrySameAction() {
    const current = attempt.current;
    if (!current || !retryReady || busy || uncertain) return;
    try {
      writePendingExceptionCommand(
        window.sessionStorage,
        storageKey,
        current.metadata,
      );
    } catch {
      setStorageBlocked(true);
      setRetryReady(false);
      setError(
        "Não foi possível registrar o identificador opaco do comando neste navegador. A decisão não foi reenviada.",
      );
      onPendingChange(true);
      return;
    }
    setRetryReady(false);
    setUncertain(true);
    setPending(current.metadata);
    onPendingChange(true);
    if (current.action === "Create") {
      await sendCreate(current.payload as CreatePayload, current.metadata);
      return;
    }
    const proposal = items.find(
      (item) => item.id === current.metadata.proposalId,
    );
    if (!proposal) {
      setError("A proposta precisa ser consultada antes de repetir a ação.");
      void reconcile(current.metadata);
      return;
    }
    await sendDecision(
      proposal,
      current.action,
      current.payload as DecisionPayload,
      current.metadata,
    );
  }

  function chooseAction(proposal: ExceptionProposal, action: ExceptionAction) {
    if (lock || busy || uncertain || !proposal.allowedActions.includes(action))
      return;
    setConfirming({ proposal, action });
  }

  const currentPending = pending;
  return (
    <section
      className="panel exception-proposals"
      aria-label="Propostas de exceção pontual"
    >
      <div className="exception-proposals-header">
        <div>
          <h3>Propostas de exceção</h3>
          <p>
            Cada lado decide separadamente. O horário só é verificado e
            reservado depois do segundo aceite.
          </p>
        </div>
        <button
          className="button secondary"
          type="button"
          disabled={busy || uncertain}
          onClick={() => {
            setCursor(null);
            setItems([]);
            page.reload();
          }}
        >
          Atualizar propostas
        </button>
      </div>
      {preview?.canPrepareException ? (
        <div className="exception-create">
          <p>
            {customerName
              ? `Cliente escolhido: ${customerName}.`
              : "Escolha um cliente para preparar a proposta."}
          </p>
          <label className="checkbox-row exception-simultaneous">
            <input
              type="checkbox"
              checked={confirmSimultaneous}
              disabled={lock || busy || uncertain}
              onChange={(event) => setConfirmSimultaneous(event.target.checked)}
            />
            <span>
              Aceito incluir na proposta a possibilidade de sobreposição de
              horários deste cliente. A efetivação ainda depende da configuração
              atual da empresa e do aceite dos dois lados.
            </span>
          </label>
          <p className="hint">
            Se não marcar, a proposta não consente sobreposição para esse
            cliente. Profissional e espaço nunca podem se sobrepor.
          </p>
          <button
            className="button"
            type="button"
            disabled={!customerId || lock || busy || uncertain}
            onClick={() => setConfirmCreate(true)}
          >
            Propor exceção
          </button>
        </div>
      ) : null}
      {hydrating ? <Spinner label="Conferindo comandos pendentes…" /> : null}
      {uncertain ? (
        <div className="exception-uncertain" role="status">
          <p>
            {error || uncertainMessage} Não repita a ação antes de consultar o
            comando e o estado atual da proposta.
          </p>
          <div className="row-actions">
            <button
              className="button"
              type="button"
              disabled={busy || !pending}
              onClick={() => pending && void reconcile(pending)}
            >
              {busy ? "Consultando resultado…" : "Consultar resultado"}
            </button>
            {retryReady && attempt.current ? (
              <button
                className="button secondary"
                type="button"
                disabled={busy}
                onClick={() => void retrySameAction()}
              >
                Repetir a mesma ação
              </button>
            ) : null}
          </div>
        </div>
      ) : null}
      {!uncertain && retryReady && attempt.current ? (
        <div className="exception-uncertain" role="status">
          <p>
            {notice || "O comando não aparece como aplicado."} Revise a proposta
            e confirme o reenvio da mesma ação.
          </p>
          <button
            className="button"
            type="button"
            disabled={busy}
            onClick={() => void retrySameAction()}
          >
            Repetir a mesma ação
          </button>
        </div>
      ) : null}
      {!uncertain && error ? <ErrorBox>{error}</ErrorBox> : null}
      {notice ? (
        <p className="notice" role="status">
          {notice}
        </p>
      ) : null}
      <div
        className="view-switch exception-filter"
        role="group"
        aria-label="Filtrar propostas"
      >
        {filters.map((item) => (
          <button
            key={item.label}
            className="button secondary"
            type="button"
            aria-pressed={filter === item.value}
            disabled={busy || uncertain || lock}
            onClick={() => setFilter(item.value)}
          >
            {item.label}
          </button>
        ))}
      </div>
      {page.loading && !items.length ? (
        <Spinner label="Consultando propostas…" />
      ) : null}
      {page.error ? (
        <ErrorBox retry={page.reload}>{page.error}</ErrorBox>
      ) : null}
      {!page.loading && !page.error && !items.length ? (
        <p role="status">Nenhuma proposta nesta consulta.</p>
      ) : null}
      <div className="exception-proposal-list">
        {items.map((proposal) => (
          <ProposalCard
            key={proposal.id}
            proposal={proposal}
            busy={busy || lock || uncertain}
            onAction={chooseAction}
            onRefresh={(proposalId) => {
              if (busy || lock || uncertain) return;
              setError("");
              void refreshProposal(proposalId).catch((cause) =>
                setError(message(cause)),
              );
            }}
          />
        ))}
      </div>
      {page.data?.nextCursor ? (
        <button
          className="button secondary"
          type="button"
          disabled={busy || lock || uncertain}
          onClick={() => setCursor(page.data?.nextCursor ?? null)}
        >
          Mostrar mais propostas
        </button>
      ) : null}
      {confirming ? (
        <Confirm
          title={exceptionActionLabel(confirming.action)}
          text={`${confirming.proposal.serviceName}, ${dateLabel(confirming.proposal.date)} às ${time(confirming.proposal.startTime)}, ${money.format(confirming.proposal.price)}. Digest consentido: ${confirming.proposal.factsDigest}. A sobreposição do cliente ${confirming.proposal.confirmSimultaneous ? "foi consentida na proposta" : "não foi consentida"}. O servidor verifica sua autoridade atual. Uma decisão pelo lado não substitui a decisão do outro.`}
          action={exceptionActionLabel(confirming.action)}
          close={() => setConfirming(null)}
          confirm={() =>
            void sendDecision(confirming.proposal, confirming.action)
          }
          busy={busy}
          disabled={uncertain || lock}
          error={error}
        />
      ) : null}
      {confirmCreate && preview?.canPrepareException ? (
        <Confirm
          title="Confirmar fatos da proposta"
          text={`${preview.serviceName} com ${preview.professionalName}, em ${preview.spaceName}, para ${customerName}, ${dateLabel(preview.date)} às ${time(preview.startTime)}–${time(preview.endTime)}, ${money.format(preview.price)} · ${preview.durationMinutes} minutos. Digest da prévia vinculada: ${preview.previewDigest}. ${confirmSimultaneous ? "Você consentiu na possibilidade de sobreposição do cliente." : "A proposta não consentirá sobreposição do cliente."} Criar a proposta não é aceite de nenhum dos lados. Não haverá reserva; o proprietário atual e o profissional precisam aceitar em atos separados.`}
          action="Criar proposta"
          close={() => setConfirmCreate(false)}
          confirm={() => void create()}
          busy={busy && currentPending?.kind === "Create"}
          disabled={!customerId || lock || busy || uncertain}
          error={error}
        />
      ) : null}
    </section>
  );
}

export default function CompanyBookingExceptionProposals(props: Props) {
  return <Workspace key={`${props.actorId}:${props.companyId}`} {...props} />;
}

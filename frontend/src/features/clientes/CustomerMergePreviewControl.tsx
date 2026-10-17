import { useEffect, useRef, useState } from "react";
import type { FormEvent } from "react";
import { ApiError, message } from "../../shared/api";
import type { Api } from "../../shared/api";
import {
  clearCustomerMergeRecovery,
  confirmCustomerMerge,
  getCustomerReviewDetail,
  previewCustomerMerge,
  rememberCustomerMergeRecovery,
} from "./customerMergeApi";
import type {
  CustomerMergeConfirmationRequest,
  CustomerMergePreview,
  CustomerMergePreviewRequest,
  CustomerMergeRecovery,
  CustomerMergeSelections,
  CustomerReview,
} from "./customerMergeApi";
import {
  buildCustomerMergePreviewRequest,
  customerFieldValue,
  customerMergeFields,
  customerMergeMatchesDecision,
  customerSourceValue,
  emptyCustomerMergeSelections,
} from "./customerMergeRules";
import type {
  CustomerMergeField,
  CustomerMergeSource,
} from "./customerMergeRules";
import { ErrorBox } from "../../shared/components/UI";

type Source = CustomerMergeSource;
type Field = CustomerMergeField;
type Props = {
  api: Api;
  basePath: string;
  review: CustomerReview;
  initialRecovery?: CustomerMergeRecovery | null;
  onClose: () => void;
  onUnavailable: (failure: ApiError) => void;
  onLockChange: (locked: boolean) => void;
  onResolved: (detail: CustomerReview, sameChoices: boolean) => void;
  onPendingRefresh: (detail: CustomerReview, reason: string) => void;
};
const labels: Record<Field, string> = {
  name: "Nome",
  email: "E-mail",
  mobile: "Celular",
  active: "Situação do cadastro",
};
export default function CustomerMergePreviewControl({
  api,
  basePath,
  review,
  initialRecovery = null,
  onClose,
  onUnavailable,
  onLockChange,
  onResolved,
  onPendingRefresh,
}: Props) {
  const request = useRef<AbortController | null>(null);
  const [survivor, setSurvivor] = useState(
    initialRecovery?.request?.survivorCustomerId ?? "",
  );
  const [selections, setSelections] = useState<CustomerMergeSelections>(
    initialRecovery?.selections ?? emptyCustomerMergeSelections(),
  );
  const [preview, setPreview] = useState<CustomerMergePreview | null>(
    initialRecovery?.preview ?? null,
  );
  const [previewPayload, setPreviewPayload] =
    useState<CustomerMergePreviewRequest | null>(
      initialRecovery?.request
        ? {
            reviewFingerprint: initialRecovery.request.reviewFingerprint,
            survivorCustomerId: initialRecovery.request.survivorCustomerId,
            fields: initialRecovery.request.fields,
          }
        : null,
    );
  const [stage, setStage] = useState<
    | "editing"
    | "previewing"
    | "preview"
    | "confirming"
    | "uncertain"
    | "resolved"
  >(initialRecovery ? "uncertain" : "editing");
  const [recoveryPhase, setRecoveryPhase] = useState<
    "reading" | "retry-ready" | "failed"
  >("reading");
  const [recovery, setRecovery] = useState<CustomerMergeRecovery | null>(
    initialRecovery,
  );
  const [resolvedDetail, setResolvedDetail] = useState<CustomerReview | null>(
    null,
  );
  const [resolvedMatches, setResolvedMatches] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const locked =
    stage === "uncertain" || stage === "confirming" || stage === "resolved";

  function current(controller: AbortController) {
    return !controller.signal.aborted && request.current === controller;
  }

  function clearRecovery(intent: CustomerMergeRecovery) {
    clearCustomerMergeRecovery(api, basePath, intent.review.id);
    setRecovery(null);
  }

  function finish(detail: CustomerReview, intent: CustomerMergeRecovery) {
    const sameChoices =
      detail.status === "Merged" &&
      customerMergeMatchesDecision(detail, intent.request);
    clearRecovery(intent);
    setResolvedDetail(detail);
    setResolvedMatches(sameChoices);
    setStage("resolved");
    setBusy(false);
    setError("");
    onLockChange(false);
    onResolved(detail, sameChoices);
  }

  async function reconcile(intent: CustomerMergeRecovery) {
    request.current?.abort();
    const controller = new AbortController();
    request.current = controller;
    setRecovery(intent);
    setStage("uncertain");
    setRecoveryPhase("reading");
    setBusy(true);
    setError("");
    onLockChange(true);
    try {
      const detail = await getCustomerReviewDetail(
        api,
        basePath,
        intent.review.id,
        controller.signal,
      );
      if (!current(controller)) return;
      if (detail.status === "Merged" || detail.status === "Different") {
        finish(detail, intent);
        return;
      }
      if (detail.status === "Pending") {
        if (
          !intent.request ||
          detail.reviewFingerprint !== intent.request.reviewFingerprint
        ) {
          clearRecovery(intent);
          setPreview(null);
          setPreviewPayload(null);
          setSurvivor("");
          setSelections(emptyCustomerMergeSelections());
          setStage("editing");
          setBusy(false);
          setError("");
          onLockChange(false);
          onPendingRefresh(
            detail,
            intent.request
              ? "A revisão mudou. As escolhas e a prévia anteriores foram descartadas; faça novas escolhas e gere outra prévia."
              : "A confirmação anterior não pode ser retomada. Faça novas escolhas e gere outra prévia.",
          );
          return;
        }
        setRecovery(intent);
        setStage("uncertain");
        setRecoveryPhase("retry-ready");
        setBusy(false);
        setError("");
        onLockChange(true);
        return;
      }
      setRecoveryPhase("failed");
      setBusy(false);
      setError("A releitura não retornou um estado de revisão reconhecido.");
    } catch (failure) {
      if (!current(controller)) return;
      setRecoveryPhase("failed");
      setBusy(false);
      setError(message(failure));
    } finally {
      if (request.current === controller) request.current = null;
    }
  }

  async function sendConfirmation(intent: CustomerMergeRecovery) {
    if (!intent.request) return;
    request.current?.abort();
    const controller = new AbortController();
    request.current = controller;
    rememberCustomerMergeRecovery(api, basePath, intent);
    setRecovery(intent);
    setStage("confirming");
    setBusy(true);
    setError("");
    onLockChange(true);
    try {
      const detail = await confirmCustomerMerge(
        api,
        basePath,
        intent.review.id,
        intent.request,
        controller.signal,
      );
      if (!current(controller)) return;
      if (detail.status === "Merged") {
        finish(detail, intent);
        return;
      }
      setStage("uncertain");
      setRecoveryPhase("reading");
      await reconcile(intent);
    } catch (failure) {
      if (!current(controller)) return;
      if (!(failure instanceof ApiError) || failure.uncertain) {
        setStage("uncertain");
        setRecoveryPhase("reading");
        await reconcile(intent);
      } else {
        clearRecovery(intent);
        setBusy(false);
        onLockChange(false);
        if ([401, 403, 404, 409].includes(failure.status)) {
          onUnavailable(failure);
        } else {
          setStage("editing");
          setPreview(null);
          setPreviewPayload(null);
          setError(message(failure));
        }
      }
    } finally {
      if (request.current === controller) request.current = null;
    }
  }

  useEffect(() => {
    if (!initialRecovery || initialRecovery.review.id !== review.id) {
      setSurvivor("");
      setSelections(emptyCustomerMergeSelections());
      setPreview(null);
      setPreviewPayload(null);
      setRecovery(null);
      setStage("editing");
      setRecoveryPhase("reading");
      setResolvedDetail(null);
      setError("");
      setBusy(false);
      return () => request.current?.abort();
    }
    setSurvivor(initialRecovery.request?.survivorCustomerId ?? "");
    setSelections(initialRecovery.selections);
    setPreview(initialRecovery.preview);
    setPreviewPayload(
      initialRecovery.request
        ? {
            reviewFingerprint: initialRecovery.request.reviewFingerprint,
            survivorCustomerId: initialRecovery.request.survivorCustomerId,
            fields: initialRecovery.request.fields,
          }
        : null,
    );
    void reconcile(initialRecovery);
    return () => request.current?.abort();
  }, [api, basePath, initialRecovery, review.id, review.reviewFingerprint]);

  async function consult(event: FormEvent) {
    event.preventDefault();
    if (!fieldsComplete || busy || locked || review.status !== "Pending")
      return;
    request.current?.abort();
    const controller = new AbortController();
    request.current = controller;
    const payload = buildCustomerMergePreviewRequest(
      review,
      survivor,
      selections,
    );
    setPreview(null);
    setPreviewPayload(null);
    setError("");
    setStage("previewing");
    setBusy(true);
    try {
      const result = await previewCustomerMerge(
        api,
        basePath,
        review.id,
        payload,
        controller.signal,
      );
      if (!current(controller)) return;
      if (
        result.reviewId !== review.id ||
        result.reviewFingerprint !== payload.reviewFingerprint ||
        result.survivorCustomerId !== payload.survivorCustomerId ||
        !result.previewDigest
      ) {
        setStage("editing");
        setError("A resposta da prévia não corresponde às escolhas enviadas.");
        return;
      }
      setPreview(result);
      setPreviewPayload(payload);
      setStage("preview");
    } catch (failure) {
      if (!current(controller)) return;
      if (
        failure instanceof ApiError &&
        [401, 403, 404, 409].includes(failure.status)
      ) {
        onUnavailable(failure);
      } else {
        setStage("editing");
        setError(message(failure));
      }
    } finally {
      if (current(controller)) {
        request.current = null;
        setBusy(false);
      }
    }
  }

  function changeSelection(field: Field, selected: Source | "") {
    request.current?.abort();
    request.current = null;
    setSelections((previous) => ({ ...previous, [field]: selected }));
    setPreview(null);
    setPreviewPayload(null);
    setStage("editing");
    setBusy(false);
    setError("");
  }

  function changeSurvivor(selected: string) {
    request.current?.abort();
    request.current = null;
    setSurvivor(selected);
    setPreview(null);
    setPreviewPayload(null);
    setStage("editing");
    setBusy(false);
    setError("");
  }

  function confirm() {
    if (
      !preview ||
      !previewPayload ||
      busy ||
      locked ||
      preview.conflicts.length
    )
      return;
    const payload: CustomerMergeConfirmationRequest = {
      ...previewPayload,
      previewDigest: preview.previewDigest,
    };
    void sendConfirmation({
      review,
      selections,
      preview,
      request: payload,
    });
  }

  const customerName = (id: string | null) => {
    if (id === review.firstCustomer.id) return review.firstCustomer.name;
    if (id === review.secondCustomer.id) return review.secondCustomer.name;
    return "Cadastro indisponível";
  };
  const fieldsComplete =
    !!survivor && customerMergeFields.every((field) => selections[field]);

  return (
    <div role="group" aria-label="Escolhas para prévia de unificação">
      <h3>Prévia de unificação</h3>
      <p>
        Escolha o cadastro que sobreviveria e a origem de cada campo. A prévia
        não grava alterações; só a confirmação explícita registra a decisão.
      </p>
      <form className="form-grid" onSubmit={(event) => void consult(event)}>
        <label>
          Cadastro sobrevivente
          <select
            required
            value={survivor}
            disabled={locked || review.status !== "Pending"}
            onChange={(event) => changeSurvivor(event.target.value)}
          >
            <option value="">Escolha o cadastro</option>
            <option value={review.firstCustomer.id}>
              Primeiro cadastro: {review.firstCustomer.name}
            </option>
            <option value={review.secondCustomer.id}>
              Segundo cadastro: {review.secondCustomer.name}
            </option>
          </select>
        </label>
        {customerMergeFields.map((field) => (
          <label key={field}>
            Origem de {labels[field]}
            <select
              required
              value={selections[field]}
              disabled={locked || review.status !== "Pending"}
              onChange={(event) =>
                changeSelection(field, event.target.value as Source | "")
              }
            >
              <option value="">Escolha a origem</option>
              <option value="First">
                Primeiro cadastro:{" "}
                {customerFieldValue(review.firstCustomer, field)}
              </option>
              <option value="Second">
                Segundo cadastro:{" "}
                {customerFieldValue(review.secondCustomer, field)}
              </option>
            </select>
          </label>
        ))}
        <button
          className="button"
          disabled={
            busy || locked || !fieldsComplete || review.status !== "Pending"
          }
        >
          {stage === "previewing"
            ? "Consultando prévia…"
            : "Consultar prévia de unificação"}
        </button>
        <button
          className="button secondary"
          type="button"
          disabled={locked}
          onClick={onClose}
        >
          Voltar às revisões
        </button>
      </form>
      {stage === "previewing" ? (
        <p role="status">Consultando prévia sem alterar dados…</p>
      ) : null}
      {stage === "confirming" ? (
        <p role="status">Gravando a decisão de unificação…</p>
      ) : null}
      {error && stage !== "uncertain" ? <ErrorBox>{error}</ErrorBox> : null}
      {preview ? (
        <section role="region" aria-label="Resultado da prévia de unificação">
          <h3>Cadastro resultante proposto</h3>
          <p>
            Cadastro sobrevivente: {customerName(preview.survivorCustomerId)}.
          </p>
          <dl className="detail-list">
            {customerMergeFields.map((field) => (
              <div key={field}>
                <dt>{labels[field]}</dt>
                <dd>{customerFieldValue(preview.result, field)}</dd>
              </div>
            ))}
          </dl>
          <p>
            Campos divergentes:{" "}
            {preview.differingFields.length
              ? preview.differingFields
                  .map((field) => labels[field as Field] ?? field)
                  .join(", ")
              : "nenhum"}
            .
          </p>
          <h3>Associações a preservar</h3>
          <ul>
            {preview.associations.map((item) => (
              <li key={item.customerId}>
                <strong>{customerName(item.customerId)}</strong>: atendimentos{" "}
                {item.bookings}; propostas {item.proposals}; links {item.links};
                avisos {item.notifications}; avisos falhos{" "}
                {item.failedNotifications}; entradas na caixa local{" "}
                {item.inboxEntries}; revisões {item.reviews}.
              </li>
            ))}
          </ul>
          <h3>Conflitos que exigiriam resolução</h3>
          {preview.conflicts.length ? (
            <ul>
              {preview.conflicts.map((item) => (
                <li key={item.code}>
                  {item.message} · Quantidade: {item.count}.
                </li>
              ))}
            </ul>
          ) : (
            <p>Nenhum conflito identificado nesta consulta.</p>
          )}
          <p>
            A prévia não confirma identidade. Ao confirmar, estas escolhas ficam
            registradas para a revisão; não serão repetidas automaticamente se a
            resposta se perder.
          </p>
          {stage === "preview" && preview.conflicts.length === 0 ? (
            <button
              type="button"
              className="button"
              disabled={busy || !preview.previewDigest}
              onClick={confirm}
            >
              Confirmar unificação
            </button>
          ) : null}
          {preview.conflicts.length ? (
            <p role="status">
              Resolva os conflitos nos fluxos existentes antes de confirmar.
            </p>
          ) : null}
        </section>
      ) : null}
      {stage === "uncertain" ? (
        <section
          role="region"
          aria-label="Recuperação da confirmação de unificação"
        >
          <h3>Resultado da confirmação incerto</h3>
          {recoveryPhase === "reading" ? (
            <p role="status">Conferindo a decisão persistida…</p>
          ) : recoveryPhase === "retry-ready" ? (
            <>
              <p role="status">
                A revisão continua pendente com o mesmo fingerprint. Nenhuma
                repetição foi feita automaticamente.
              </p>
              <button
                type="button"
                className="button"
                disabled={busy || !recovery?.request}
                onClick={() => recovery && void sendConfirmation(recovery)}
              >
                Tentar novamente com as mesmas escolhas
              </button>
            </>
          ) : (
            <>
              <ErrorBox>
                {error || "Não foi possível confirmar o estado da decisão."}
              </ErrorBox>
              <button
                type="button"
                className="button secondary"
                disabled={busy || !recovery}
                onClick={() => recovery && void reconcile(recovery)}
              >
                Conferir a decisão novamente
              </button>
            </>
          )}
        </section>
      ) : null}
      {stage === "resolved" && resolvedDetail ? (
        <section role="region" aria-label="Decisão persistida de unificação">
          <h3>Decisão persistida</h3>
          {resolvedDetail.status === "Merged" ? (
            <>
              <p role="status">
                {resolvedMatches
                  ? "A unificação foi registrada com as mesmas escolhas."
                  : "A revisão já foi unificada com escolhas diferentes; esta decisão é imutável."}
              </p>
              <p>
                Cadastro sobrevivente:{" "}
                {customerName(resolvedDetail.survivorCustomerId)}.
              </p>
              <dl className="detail-list">
                {customerMergeFields.map((field) => {
                  const sourceId =
                    resolvedDetail[`${field}SourceCustomerId` as const];
                  return (
                    <div key={field}>
                      <dt>Origem de {labels[field]}</dt>
                      <dd>
                        {customerSourceValue(resolvedDetail, sourceId, field)}
                      </dd>
                    </div>
                  );
                })}
              </dl>
            </>
          ) : (
            <p role="status">
              A revisão foi encerrada como pessoas diferentes. Nenhuma
              unificação foi registrada.
            </p>
          )}
        </section>
      ) : null}
    </div>
  );
}

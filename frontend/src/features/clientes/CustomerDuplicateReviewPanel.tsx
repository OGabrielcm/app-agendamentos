import { useEffect, useRef, useState } from "react";
import { ApiError, json, message, uncertainMessage } from "../../shared/api";
import type { Api } from "../../shared/api";
import {
  listCustomerReviews,
  pendingCustomerMergeRecovery,
} from "./customerMergeApi";
import type {
  CustomerReview,
  CustomerReviewPage,
  CustomerReviewStatus,
} from "./customerMergeApi";
import { ErrorBox } from "../../shared/components/UI";
import CustomerMergePreviewControl from "./CustomerMergePreviewControl";

type Props = { api: Api; basePath: string; reloadKey?: string | number };

function when(value: string) {
  return new Intl.DateTimeFormat("pt-BR", {
    dateStyle: "short",
    timeStyle: "short",
    timeZone: "UTC",
  }).format(new Date(value));
}

function customerName(review: CustomerReview, id: string | null) {
  if (id === review.firstCustomer.id) return review.firstCustomer.name;
  if (id === review.secondCustomer.id) return review.secondCustomer.name;
  return "Cadastro indisponível";
}

function Panel({ api, basePath, reloadKey }: Props) {
  const request = useRef<AbortController | null>(null);
  const writing = useRef(false);
  const identity = useRef(api);
  const initialRecovery = pendingCustomerMergeRecovery(api, basePath);
  const [status, setStatus] = useState<CustomerReviewStatus>("Pending");
  const [page, setPage] = useState<CustomerReviewPage | null>(null);
  const [selected, setSelected] = useState<CustomerReview | null>(null);
  const [previewSelected, setPreviewSelected] = useState<CustomerReview | null>(
    initialRecovery?.review ?? null,
  );
  const [mergeRecovery, setMergeRecovery] = useState(initialRecovery);
  const [mergeLocked, setMergeLocked] = useState(!!initialRecovery);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [uncertain, setUncertain] = useState(false);
  const [retryMore, setRetryMore] = useState(false);

  useEffect(() => {
    const sessionChanged = identity.current !== api;
    identity.current = api;
    const interruptedWrite = writing.current;
    writing.current = false;
    const pending = pendingCustomerMergeRecovery(api, basePath);
    setPage(null);
    setSelected(null);
    setBusy(false);
    setRetryMore(false);
    setNotice("");
    setError(!sessionChanged && interruptedWrite ? uncertainMessage : "");
    setUncertain((current) =>
      sessionChanged ? false : current || interruptedWrite,
    );
    setMergeRecovery(pending);
    setMergeLocked(!!pending);
    setPreviewSelected(pending?.review ?? null);
    return () => request.current?.abort();
  }, [api, basePath, reloadKey]);

  function current(controller: AbortController) {
    return !controller.signal.aborted && request.current === controller;
  }

  async function consult(more = false) {
    if (busy || mergeLocked || (more && (!page?.nextCursor || uncertain)))
      return;
    request.current?.abort();
    const controller = new AbortController();
    request.current = controller;
    setBusy(true);
    setError("");
    setNotice("");
    setSelected(null);
    setPreviewSelected(null);
    setRetryMore(more);
    if (!more) setPage(null);
    try {
      const result = await listCustomerReviews(
        api,
        basePath,
        status,
        more ? (page?.nextCursor ?? null) : null,
        controller.signal,
      );
      if (!current(controller)) return;
      setPage({
        ...result,
        items: more ? [...(page?.items ?? []), ...result.items] : result.items,
      });
      if (uncertain) {
        setUncertain(false);
        setNotice(
          "Revisões consultadas novamente. Confira o estado atual antes de decidir; decisões concluídas estão no histórico correspondente.",
        );
      }
    } catch (failure) {
      if (!current(controller)) return;
      if (
        failure instanceof ApiError &&
        [401, 403, 404].includes(failure.status)
      )
        setPage(null);
      setError(message(failure));
    } finally {
      if (current(controller)) {
        request.current = null;
        setBusy(false);
      }
    }
  }

  function changeStatus(value: CustomerReviewStatus) {
    if (mergeLocked || uncertain) return;
    request.current?.abort();
    request.current = null;
    setStatus(value);
    setPage(null);
    setSelected(null);
    setPreviewSelected(null);
    setBusy(false);
    setError("");
    setNotice("");
    setRetryMore(false);
  }

  async function confirmDifferent() {
    if (!selected || busy || uncertain || mergeLocked) return;
    request.current?.abort();
    const controller = new AbortController();
    request.current = controller;
    writing.current = true;
    setBusy(true);
    setError("");
    setNotice("");
    try {
      const result = await api<CustomerReview>(
        `${basePath}/revisoes/${selected.id}/pessoas-diferentes`,
        {
          ...json("POST", { fingerprint: selected.reviewFingerprint }),
          signal: controller.signal,
        },
      );
      if (!current(controller)) return;
      setSelected(null);
      setPage((previous) =>
        previous
          ? {
              ...previous,
              items: previous.items.filter((item) => item.id !== result.id),
            }
          : previous,
      );
      setNotice(
        "Revisão registrada como pessoas diferentes. Os clientes e seus atendimentos foram preservados.",
      );
    } catch (failure) {
      if (!current(controller)) return;
      setSelected(null);
      if (!(failure instanceof ApiError) || failure.uncertain) {
        setUncertain(true);
        setError(uncertainMessage);
      } else {
        if ([401, 403, 404, 409].includes(failure.status)) setPage(null);
        setError(
          message(failure) +
            (failure.status === 409
              ? " Consulte as revisões novamente antes de confirmar."
              : ""),
        );
      }
    } finally {
      if (current(controller)) {
        writing.current = false;
        request.current = null;
        setBusy(false);
      }
    }
  }

  function resolved(detail: CustomerReview, sameChoices: boolean) {
    setStatus(detail.status);
    setPage({ items: [detail], nextCursor: null });
    setSelected(null);
    setPreviewSelected(null);
    setMergeRecovery(null);
    setMergeLocked(false);
    setError("");
    setNotice(
      detail.status === "Merged"
        ? sameChoices
          ? "A unificação foi registrada com as mesmas escolhas. A decisão persistida está abaixo."
          : "A revisão já foi unificada com escolhas diferentes. A decisão persistida está abaixo e não pode ser substituída."
        : "A revisão foi encerrada como pessoas diferentes. Nenhuma unificação foi registrada.",
    );
  }

  function pendingRefresh(detail: CustomerReview, reason: string) {
    setStatus("Pending");
    setPage((previous) =>
      previous
        ? {
            ...previous,
            items: previous.items.map((item) =>
              item.id === detail.id ? detail : item,
            ),
          }
        : previous,
    );
    setSelected(null);
    setPreviewSelected(detail);
    setMergeRecovery(null);
    setMergeLocked(false);
    setError("");
    setNotice(reason);
  }

  return (
    <section
      className="panel access-panel operations-audit"
      aria-label="Revisão de clientes semelhantes"
    >
      <h2>Revisão de clientes semelhantes</h2>
      <p>
        Contatos coincidentes não confirmam que os cadastros sejam da mesma
        pessoa. Revise cada par; o atendimento urgente continua permitido.
        Pessoas diferentes conserva os cadastros e o histórico. A unificação
        exige escolhas explícitas, uma nova prévia quando elas mudam e uma
        confirmação separada.
      </p>
      <label>
        Estado das revisões
        <select
          aria-label="Estado das revisões"
          value={status}
          disabled={mergeLocked || uncertain || (busy && writing.current)}
          onChange={(event) =>
            changeStatus(event.target.value as CustomerReviewStatus)
          }
        >
          <option value="Pending">Pendentes</option>
          <option value="Different">Pessoas diferentes · histórico</option>
          <option value="Merged">Unificadas · histórico</option>
        </select>
      </label>
      <button
        type="button"
        className="button secondary"
        disabled={busy || mergeLocked}
        onClick={() => void consult()}
      >
        {uncertain
          ? "Conferir revisões atualizadas"
          : page
            ? "Atualizar revisões"
            : "Consultar revisões"}
      </button>
      {busy && !mergeLocked ? <p role="status">Consultando revisões…</p> : null}
      {error ? (
        <ErrorBox retry={() => void consult(uncertain ? false : retryMore)}>
          {error}
        </ErrorBox>
      ) : null}
      {notice ? <p role="status">{notice}</p> : null}
      {mergeLocked ? (
        <p>
          A revisão está bloqueada até reconciliar o resultado da confirmação.
        </p>
      ) : null}
      {page ? (
        <>
          <p>Até 50 revisões por página. Instantes apresentados em UTC.</p>
          {page.items.length ? (
            <div
              className="audit-list"
              role="list"
              aria-label="Revisões de clientes"
            >
              {page.items.map((item) => (
                <article className="audit-item" role="listitem" key={item.id}>
                  <h3>
                    {item.firstCustomer.name} e {item.secondCustomer.name}
                  </h3>
                  <p>
                    Coincidência de{" "}
                    {item.emailMatches && item.mobileMatches
                      ? "e-mail e celular"
                      : item.emailMatches
                        ? "e-mail"
                        : "celular"}
                    . A coincidência não confirma identidade.
                  </p>
                  {!item.firstCustomer.active ? (
                    <p>{item.firstCustomer.name}: cadastro inativo.</p>
                  ) : null}
                  {!item.secondCustomer.active ? (
                    <p>{item.secondCustomer.name}: cadastro inativo.</p>
                  ) : null}
                  <p>Detectada em {when(item.createdAtUtc)} · UTC.</p>
                  {item.status === "Different" ? (
                    <p>
                      Pessoas diferentes
                      {item.decidedAtUtc
                        ? ` · Decisão em ${when(item.decidedAtUtc)} · UTC`
                        : ""}
                      .
                    </p>
                  ) : item.status === "Merged" ? (
                    <div
                      role="group"
                      aria-label="Decisão persistida de unificação"
                    >
                      <p>
                        Unificação registrada
                        {item.decidedAtUtc
                          ? ` · Decisão em ${when(item.decidedAtUtc)} · UTC`
                          : ""}
                        .
                      </p>
                      <p>
                        Cadastro sobrevivente:{" "}
                        {customerName(item, item.survivorCustomerId)}.
                      </p>
                      <ul>
                        <li>
                          Nome: {customerName(item, item.nameSourceCustomerId)}
                        </li>
                        <li>
                          E-mail:{" "}
                          {customerName(item, item.emailSourceCustomerId)}
                        </li>
                        <li>
                          Celular:{" "}
                          {customerName(item, item.mobileSourceCustomerId)}
                        </li>
                        <li>
                          Situação:{" "}
                          {customerName(item, item.activeSourceCustomerId)}
                        </li>
                      </ul>
                    </div>
                  ) : selected?.id === item.id ? (
                    <div
                      role="group"
                      aria-label="Confirmação de pessoas diferentes"
                    >
                      <p>
                        Confirme que {item.firstCustomer.name} e{" "}
                        {item.secondCustomer.name} são pessoas diferentes. Esta
                        decisão não apaga nem unifica cadastros ou atendimentos.
                      </p>
                      <button
                        type="button"
                        className="button"
                        disabled={busy || uncertain || mergeLocked}
                        onClick={() => void confirmDifferent()}
                      >
                        {busy
                          ? "Registrando decisão…"
                          : "Confirmar pessoas diferentes"}
                      </button>
                      <button
                        type="button"
                        className="button secondary"
                        disabled={busy || uncertain || mergeLocked}
                        onClick={() => setSelected(null)}
                      >
                        Voltar
                      </button>
                    </div>
                  ) : (
                    <div>
                      <button
                        type="button"
                        className="button secondary"
                        disabled={busy || uncertain || mergeLocked}
                        onClick={() => {
                          setSelected(item);
                          setPreviewSelected(null);
                          setError("");
                          setNotice("");
                        }}
                      >
                        Marcar como pessoas diferentes
                      </button>
                      <button
                        type="button"
                        className="button secondary"
                        disabled={busy || uncertain || mergeLocked}
                        onClick={() => {
                          setPreviewSelected(item);
                          setMergeRecovery(null);
                          setSelected(null);
                          setError("");
                          setNotice("");
                        }}
                      >
                        Prévia de unificação
                      </button>
                    </div>
                  )}
                </article>
              ))}
            </div>
          ) : (
            <p>
              {status === "Pending"
                ? "Nenhuma revisão pendente neste contexto."
                : status === "Different"
                  ? "Nenhuma decisão de pessoas diferentes neste contexto."
                  : "Nenhuma unificação registrada neste contexto."}
            </p>
          )}
          {page.nextCursor ? (
            <button
              type="button"
              className="button secondary"
              disabled={busy || uncertain || mergeLocked}
              onClick={() => void consult(true)}
            >
              Mostrar mais revisões
            </button>
          ) : (
            <p>Todas as revisões disponíveis foram consultadas.</p>
          )}
        </>
      ) : null}
      {previewSelected ? (
        <CustomerMergePreviewControl
          key={`${previewSelected.id}:${previewSelected.reviewFingerprint}`}
          api={api}
          basePath={basePath}
          review={previewSelected}
          initialRecovery={mergeRecovery}
          onClose={() => setPreviewSelected(null)}
          onUnavailable={(failure) => {
            setPage(null);
            setSelected(null);
            setPreviewSelected(null);
            setMergeRecovery(null);
            setMergeLocked(false);
            setRetryMore(false);
            setError(
              message(failure) +
                " Consulte as revisões novamente antes de continuar.",
            );
          }}
          onLockChange={(locked) => setMergeLocked(locked)}
          onResolved={resolved}
          onPendingRefresh={pendingRefresh}
        />
      ) : null}
    </section>
  );
}

export default function CustomerDuplicateReviewPanel(props: Props) {
  return <Panel key={props.basePath} {...props} />;
}

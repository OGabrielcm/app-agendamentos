import { useEffect, useRef, useState } from "react";
import { ApiError, json, message, uncertainMessage } from "../api";
import type { Api } from "../api";
import { ErrorBox } from "./UI";
import CustomerMergePreviewControl from "./CustomerMergePreviewControl";

type Customer = {
  id: string;
  name: string;
  email: string;
  mobile: string;
  active: boolean;
};
type Review = {
  id: string;
  status: "Pending" | "Different";
  createdAtUtc: string;
  decidedAtUtc: string | null;
  emailMatches: boolean;
  mobileMatches: boolean;
  firstCustomer: Customer;
  secondCustomer: Customer;
  fingerprint: string;
};
type ReviewPage = { items: Review[]; nextCursor: string | null };
type Props = { api: Api; basePath: string; reloadKey?: string | number };
function when(value: string) {
  return new Intl.DateTimeFormat("pt-BR", {
    dateStyle: "short",
    timeStyle: "short",
    timeZone: "UTC",
  }).format(new Date(value));
}
function Panel({ api, basePath, reloadKey }: Props) {
  const endpoint = `${basePath}/revisoes`;
  const request = useRef<AbortController | null>(null);
  const writing = useRef(false);
  const identity = useRef(api);
  const [status, setStatus] = useState<"Pending" | "Different">("Pending");
  const [page, setPage] = useState<ReviewPage | null>(null);
  const [selected, setSelected] = useState<Review | null>(null);
  const [previewSelected, setPreviewSelected] = useState<Review | null>(null);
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
    setPage(null);
    setSelected(null);
    setPreviewSelected(null);
    setBusy(false);
    setRetryMore(false);
    setNotice("");
    setError(!sessionChanged && interruptedWrite ? uncertainMessage : "");
    setUncertain((current) =>
      sessionChanged ? false : current || interruptedWrite,
    );
    return () => request.current?.abort();
  }, [api, reloadKey]);
  function current(controller: AbortController) {
    return !controller.signal.aborted && request.current === controller;
  }
  async function consult(more = false) {
    if (busy || (more && (!page?.nextCursor || uncertain))) return;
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
      const params = new URLSearchParams({ status });
      if (more && page?.nextCursor) params.set("cursor", page.nextCursor);
      const result = await api<ReviewPage>(`${endpoint}?${params}`, {
        signal: controller.signal,
      });
      if (!current(controller)) return;
      setPage({
        ...result,
        items: more ? [...(page?.items ?? []), ...result.items] : result.items,
      });
      if (uncertain) {
        setUncertain(false);
        setNotice(
          "Revisões consultadas novamente. Confira o estado atual antes de decidir; decisões concluídas estão no histórico de pessoas diferentes.",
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
      if (current(controller)) setBusy(false);
    }
  }
  function changeStatus(value: "Pending" | "Different") {
    request.current?.abort();
    setStatus(value);
    setPage(null);
    setSelected(null);
    setPreviewSelected(null);
    setBusy(false);
    setError("");
    setNotice("");
    setRetryMore(false);
  }
  async function confirm() {
    if (!selected || busy || uncertain) return;
    request.current?.abort();
    const controller = new AbortController();
    request.current = controller;
    writing.current = true;
    setBusy(true);
    setError("");
    setNotice("");
    try {
      const result = await api<Review>(
        `${endpoint}/${selected.id}/pessoas-diferentes`,
        {
          ...json("POST", { fingerprint: selected.fingerprint }),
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
        setBusy(false);
      }
    }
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
        Confirmar pessoas diferentes conserva clientes e histórico. A unificação
        de cadastros ainda não está disponível. Você pode consultar uma prévia
        sem alterar dados.
      </p>
      <label>
        Estado das revisões
        <select
          aria-label="Estado das revisões"
          value={status}
          disabled={uncertain || (busy && writing.current)}
          onChange={(event) =>
            changeStatus(event.target.value as "Pending" | "Different")
          }
        >
          <option value="Pending">Pendentes</option>
          <option value="Different">Pessoas diferentes · histórico</option>
        </select>
      </label>
      <button
        type="button"
        className="button secondary"
        disabled={busy}
        onClick={() => void consult()}
      >
        {uncertain
          ? "Conferir revisões atualizadas"
          : page
            ? "Atualizar revisões"
            : "Consultar revisões"}
      </button>
      {busy ? <p role="status">Consultando revisões…</p> : null}
      {error ? (
        <ErrorBox retry={() => void consult(uncertain ? false : retryMore)}>
          {error}
        </ErrorBox>
      ) : null}
      {notice ? <p role="status">{notice}</p> : null}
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
                        disabled={busy || uncertain}
                        onClick={() => void confirm()}
                      >
                        {busy
                          ? "Registrando decisão…"
                          : "Confirmar pessoas diferentes"}
                      </button>
                      <button
                        type="button"
                        className="button secondary"
                        disabled={busy || uncertain}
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
                        disabled={busy || uncertain}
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
                        disabled={busy || uncertain}
                        onClick={() => {
                          setPreviewSelected(item);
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
                : "Nenhuma decisão de pessoas diferentes neste contexto."}
            </p>
          )}
          {previewSelected ? (
            <CustomerMergePreviewControl
              key={`${previewSelected.id}:${previewSelected.fingerprint}`}
              api={api}
              basePath={basePath}
              review={previewSelected}
              onClose={() => setPreviewSelected(null)}
              onUnavailable={(failure) => {
                setPage(null);
                setSelected(null);
                setPreviewSelected(null);
                setRetryMore(false);
                setError(
                  message(failure) +
                    " Consulte as revisões novamente antes de consultar outra prévia.",
                );
              }}
            />
          ) : null}
          {page.nextCursor ? (
            <button
              type="button"
              className="button secondary"
              disabled={busy || uncertain}
              onClick={() => void consult(true)}
            >
              Mostrar mais revisões
            </button>
          ) : (
            <p>Todas as revisões disponíveis foram consultadas.</p>
          )}
        </>
      ) : null}
    </section>
  );
}
export default function CustomerDuplicateReviewPanel(props: Props) {
  return <Panel key={props.basePath} {...props} />;
}

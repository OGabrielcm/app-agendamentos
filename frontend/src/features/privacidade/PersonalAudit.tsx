import { useEffect, useRef, useState } from "react";
import type { Api } from "../../shared/api";
import { message } from "../../shared/api";
import { auditActionLabel } from "../../shared/auditLabels";
import { ErrorBox } from "../../shared/components/UI";

type Entry = {
  id: string;
  autorId: string | null;
  autor: string;
  acao: string;
  recursoTipo: string;
  recursoId: string;
  ocorridoEm: string;
};
type AuditPage = {
  scope: "personal-operational";
  timeZoneId: string;
  queriedAtUtc: string;
  items: Entry[];
  nextCursor: string | null;
};
type State = {
  api: Api;
  page: AuditPage | null;
  busy: boolean;
  error: string;
  retryMore: boolean;
};

export default function PersonalAudit({ api }: { api: Api }) {
  const request = useRef<AbortController | null>(null);
  const currentApi = useRef(api);
  currentApi.current = api;
  const [state, setState] = useState<State>({
    api,
    page: null,
    busy: false,
    error: "",
    retryMore: false,
  });
  const { page, busy, error, retryMore } =
    state.api === api
      ? state
      : { page: null, busy: false, error: "", retryMore: false };

  useEffect(() => {
    setState({ api, page: null, busy: false, error: "", retryMore: false });
    return () => {
      request.current?.abort();
      request.current = null;
    };
  }, [api]);

  async function consult(more = false) {
    if (request.current || (more && !page?.nextCursor)) return;
    const controller = new AbortController();
    request.current = controller;
    setState({
      api,
      page: more ? page : null,
      busy: true,
      error: "",
      retryMore: more,
    });
    try {
      const params = new URLSearchParams({ limit: "50" });
      if (more && page?.nextCursor) params.set("cursor", page.nextCursor);
      const result = await api<AuditPage>(
        `/api/v2/particular/auditoria?${params}`,
        { signal: controller.signal },
      );
      if (
        controller.signal.aborted ||
        request.current !== controller ||
        currentApi.current !== api
      )
        return;
      if (result.scope !== "personal-operational")
        throw new Error(
          "Não foi possível confirmar o contexto particular. Tente novamente.",
        );
      setState({
        api,
        page: {
          ...result,
          items: more
            ? [...(page?.items ?? []), ...result.items]
            : result.items,
        },
        busy: false,
        error: "",
        retryMore: more,
      });
    } catch (cause) {
      if (
        !controller.signal.aborted &&
        request.current === controller &&
        currentApi.current === api
      )
        setState({
          api,
          page: more ? page : null,
          busy: false,
          error: message(cause),
          retryMore: more,
        });
    } finally {
      if (request.current === controller) request.current = null;
    }
  }

  function when(value: string) {
    return new Intl.DateTimeFormat("pt-BR", {
      dateStyle: "short",
      timeStyle: "short",
      timeZone: page!.timeZoneId,
    }).format(new Date(value));
  }

  return (
    <section
      className="panel operations-audit"
      aria-label="Auditoria particular"
    >
      <h2>Auditoria particular</h2>
      <p>
        Consulte as operações já registradas nos seus cadastros e atendimentos
        particulares, com autoria e data. Auditoria empresarial, gestão de
        contas e relatórios financeiros não estão incluídos.
      </p>
      <button
        type="button"
        className="button secondary"
        disabled={busy}
        onClick={() => void consult()}
      >
        {page ? "Atualizar auditoria" : "Consultar auditoria"}
      </button>
      {busy ? <p role="status">Consultando registros…</p> : null}
      {error ? (
        <ErrorBox retry={() => void consult(retryMore)}>{error}</ErrorBox>
      ) : null}
      {page ? (
        <>
          <p>
            Consulta em {when(page.queriedAtUtc)} · Fuso: {page.timeZoneId}.
          </p>
          {page.items.length ? (
            <div
              className="audit-list"
              role="group"
              aria-label="Registros particulares"
              tabIndex={0}
            >
              {page.items.map((item) => (
                <article className="audit-item" key={item.id}>
                  <h3>
                    {auditActionLabel(
                      item.acao,
                      "Operação particular registrada",
                    )}
                  </h3>
                  <p>
                    {item.autor} · {when(item.ocorridoEm)}
                  </p>
                  <small>Referência {item.recursoId.slice(0, 8)}</small>
                </article>
              ))}
            </div>
          ) : (
            <p>Nenhuma operação particular registrada.</p>
          )}
          {page.nextCursor ? (
            <button
              type="button"
              className="button secondary"
              disabled={busy}
              onClick={() => void consult(true)}
            >
              Mostrar mais
            </button>
          ) : (
            <p>Todos os registros disponíveis foram consultados.</p>
          )}
        </>
      ) : null}
    </section>
  );
}

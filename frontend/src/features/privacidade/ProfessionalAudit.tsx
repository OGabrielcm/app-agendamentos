import { useEffect, useRef, useState } from "react";
import type { Api } from "../../shared/api";
import { ApiError, message } from "../../shared/api";
import { auditActionLabel } from "../../shared/auditLabels";
import { ErrorBox } from "../../shared/components/UI";

type Entry = {
  id: string;
  acao: string;
  recursoTipo: string;
  recursoId: string;
  pessoaAfetadaId: string;
  agreementInvitationId: string;
  ocorridoEm: string;
  categoriaAutor: string;
};
type AuditPage = {
  scope: "professional-operational-partial";
  empresaId: string;
  agreementInvitationId: string;
  timeZoneId: string;
  queriedAtUtc: string;
  coverage: { included: string[]; excluded: string[] };
  items: Entry[];
  nextCursor: string | null;
};
type Props = { api: Api; companyId: string; userId: string };
type State = Props & {
  page: AuditPage | null;
  busy: boolean;
  error: string;
  retryMore: boolean;
};

const authors: Record<string, string> = {
  titular: "Você",
  "outra pessoa": "Outra pessoa",
  "cliente via link": "Cliente via link",
  sistema: "Sistema",
  "não registrado": "Autoria não registrada",
};

export default function ProfessionalAudit({ api, companyId, userId }: Props) {
  const request = useRef<AbortController | null>(null);
  const identity = useRef({ api, companyId, userId });
  identity.current = { api, companyId, userId };
  const [state, setState] = useState<State>({
    api,
    companyId,
    userId,
    page: null,
    busy: false,
    error: "",
    retryMore: false,
  });
  const { page, busy, error, retryMore } =
    state.api === api &&
    state.companyId === companyId &&
    state.userId === userId
      ? state
      : { page: null, busy: false, error: "", retryMore: false };

  useEffect(() => {
    setState({
      api,
      companyId,
      userId,
      page: null,
      busy: false,
      error: "",
      retryMore: false,
    });
    return () => {
      request.current?.abort();
      request.current = null;
    };
  }, [api, companyId, userId]);

  async function consult(more = false) {
    if (request.current || (more && !page?.nextCursor)) return;
    const controller = new AbortController();
    request.current = controller;
    const current = () =>
      !controller.signal.aborted &&
      request.current === controller &&
      identity.current.api === api &&
      identity.current.companyId === companyId &&
      identity.current.userId === userId;
    setState({
      api,
      companyId,
      userId,
      page: more ? page : null,
      busy: true,
      error: "",
      retryMore: more,
    });
    let clear = false;
    try {
      const params = new URLSearchParams({ limit: "50" });
      if (more && page?.nextCursor) params.set("cursor", page.nextCursor);
      const result = await api<AuditPage>(
        `/api/v2/empresas/${companyId}/auditoria-profissional?${params}`,
        { signal: controller.signal, cache: "no-store" },
      );
      if (!current()) return;
      clear = true;
      if (
        result.scope !== "professional-operational-partial" ||
        result.empresaId !== companyId ||
        typeof result.agreementInvitationId !== "string" ||
        !result.agreementInvitationId ||
        !Number.isFinite(Date.parse(result.queriedAtUtc)) ||
        !Array.isArray(result.items) ||
        !(
          result.nextCursor === null || typeof result.nextCursor === "string"
        ) ||
        result.items.some(
          (item) =>
            item.pessoaAfetadaId !== userId ||
            item.agreementInvitationId !== result.agreementInvitationId ||
            typeof item.id !== "string" ||
            typeof item.acao !== "string" ||
            typeof item.recursoId !== "string" ||
            !Number.isFinite(Date.parse(item.ocorridoEm)),
        )
      )
        throw new Error(
          "Não foi possível confirmar o contexto profissional. Atualize a consulta.",
        );
      new Intl.DateTimeFormat("pt-BR", { timeZone: result.timeZoneId });
      if (more && page?.agreementInvitationId !== result.agreementInvitationId)
        throw new Error("O acordo atual mudou. Atualize a consulta.");
      setState({
        api,
        companyId,
        userId,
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
      if (current()) {
        clear ||=
          cause instanceof ApiError &&
          [400, 401, 403, 404, 409].includes(cause.status);
        setState({
          api,
          companyId,
          userId,
          page: more && !clear ? page : null,
          busy: false,
          error: message(cause),
          retryMore: more && !clear,
        });
      }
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
      aria-label="Auditoria profissional"
    >
      <h2>Auditoria profissional</h2>
      <p>
        Consulte registros associados a você no acordo profissional atual desta
        empresa, com data e categoria de autoria.
      </p>
      <p>
        Cobertura parcial: convites e acordos atuais, além da criação de
        atendimentos com associação comprovada. Transferências, remarcações,
        propostas, clientes, serviços, comunicações e operações financeiras não
        estão incluídos. Uma lista vazia não indica ausência de operações
        históricas.
      </p>
      <button
        type="button"
        className="button secondary"
        disabled={busy}
        onClick={() => void consult()}
      >
        {page ? "Atualizar auditoria" : "Consultar auditoria profissional"}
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
              aria-label="Registros profissionais"
              tabIndex={0}
            >
              {page.items.map((item) => (
                <article className="audit-item" key={item.id}>
                  <h3>{auditActionLabel(item.acao, "Operação registrada")}</h3>
                  <p>
                    {authors[item.categoriaAutor] ?? "Autoria não registrada"} ·{" "}
                    {when(item.ocorridoEm)}
                  </p>
                  <small>Referência {item.recursoId.slice(0, 8)}</small>
                </article>
              ))}
            </div>
          ) : (
            <p>Nenhum registro com associação comprovada ao acordo atual.</p>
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
            <p>
              Todos os registros disponíveis nesta cobertura foram consultados.
            </p>
          )}
        </>
      ) : null}
    </section>
  );
}

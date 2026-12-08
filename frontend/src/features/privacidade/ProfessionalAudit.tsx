import type { Api } from "../../shared/api";
import { ApiError } from "../../shared/api";
import { auditActionLabel } from "../../shared/auditLabels";
import { ErrorBox } from "../../shared/components/UI";
import { instantLabel } from "../../shared/time";
import { useAuditPages } from "../../shared/useAuditPages";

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

const authors: Record<string, string> = {
  titular: "Você",
  "outra pessoa": "Outra pessoa",
  "cliente via link": "Cliente via link",
  sistema: "Sistema",
  "não registrado": "Autoria não registrada",
};

export default function ProfessionalAudit({ api, companyId, userId }: Props) {
  const { page, busy, error, retryMore, consult } = useAuditPages<AuditPage>(
    [api, companyId, userId],
    {
      load: (params, signal) =>
        api<AuditPage>(
          `/api/v2/empresas/${companyId}/auditoria-profissional?${params}`,
          { signal, cache: "no-store" },
        ),
      check: (result, previous, more) => {
        if (
          result?.scope !== "professional-operational-partial" ||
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
              item?.pessoaAfetadaId !== userId ||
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
        if (
          more &&
          previous?.agreementInvitationId !== result.agreementInvitationId
        )
          throw new Error("O acordo atual mudou. Atualize a consulta.");
      },
      clears: (cause, answered) =>
        answered ||
        (cause instanceof ApiError &&
          [400, 401, 403, 404, 409].includes(cause.status)),
    },
  );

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
            Consulta em {instantLabel(page.queriedAtUtc, page.timeZoneId)} ·
            Fuso: {page.timeZoneId}.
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
                    {instantLabel(item.ocorridoEm, page.timeZoneId)}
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

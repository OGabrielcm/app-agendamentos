import type { Api } from "../../shared/api";
import { auditActionLabel } from "../../shared/auditLabels";
import { ErrorBox } from "../../shared/components/UI";
import { instantLabel } from "../../shared/time";
import { useAuditPages } from "../../shared/useAuditPages";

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

function knownZone(timeZone: unknown) {
  try {
    new Intl.DateTimeFormat("pt-BR", { timeZone: timeZone as string });
    return typeof timeZone === "string";
  } catch {
    return false;
  }
}

export default function PersonalAudit({ api }: { api: Api }) {
  const { page, busy, error, retryMore, consult } = useAuditPages<AuditPage>(
    [api],
    {
      load: (params, signal) =>
        api<AuditPage>(`/api/v2/particular/auditoria?${params}`, { signal }),
      check: (result) => {
        if (
          result?.scope !== "personal-operational" ||
          !knownZone(result.timeZoneId) ||
          !Number.isFinite(Date.parse(result.queriedAtUtc)) ||
          !Array.isArray(result.items) ||
          !(
            result.nextCursor === null || typeof result.nextCursor === "string"
          ) ||
          result.items.some(
            (item) =>
              typeof item?.id !== "string" ||
              typeof item.autor !== "string" ||
              typeof item.acao !== "string" ||
              typeof item.recursoId !== "string" ||
              !Number.isFinite(Date.parse(item.ocorridoEm)),
          )
        )
          throw new Error(
            "Não foi possível confirmar o contexto particular. Tente novamente.",
          );
      },
      clears: () => false,
    },
  );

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
            Consulta em {instantLabel(page.queriedAtUtc, page.timeZoneId)} ·
            Fuso: {page.timeZoneId}.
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
                    {item.autor} ·{" "}
                    {instantLabel(item.ocorridoEm, page.timeZoneId)}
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

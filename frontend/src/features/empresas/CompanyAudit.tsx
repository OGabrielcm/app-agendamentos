import { useEffect, useRef, useState } from "react";
import type { Api } from "../../shared/api";
import { message } from "../../shared/api";
import { auditActionLabel } from "../../shared/auditLabels";
import { ErrorBox } from "../../shared/components/UI";
import { instantLabel } from "../../shared/time";

type Entry = {
  id: string;
  autor: string;
  acao: string;
  motivo: string | null;
  recursoId: string | null;
  ocorridoEm: string;
};
type AuditPage = {
  companyId: string;
  companyName: string;
  timeZoneId: string;
  queriedAtUtc: string;
  items: Entry[];
  nextCursor: string | null;
};
function Panel({ api, companyId }: { api: Api; companyId: string }) {
  const [page, setPage] = useState<AuditPage | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [retryMore, setRetryMore] = useState(false);
  const request = useRef<AbortController | null>(null);
  useEffect(() => {
    setPage(null);
    setBusy(false);
    setError("");
    return () => request.current?.abort();
  }, [api]);
  async function consult(more = false) {
    if (busy || (more && !page?.nextCursor)) return;
    request.current?.abort();
    const controller = new AbortController();
    request.current = controller;
    setBusy(true);
    setError("");
    setRetryMore(more);
    if (!more) setPage(null);
    try {
      const params = new URLSearchParams({ limit: "50" });
      if (more && page?.nextCursor) params.set("cursor", page.nextCursor);
      const result = await api<AuditPage>(
        `/api/v2/empresas/${companyId}/auditoria?${params}`,
        { signal: controller.signal },
      );
      if (controller.signal.aborted || request.current !== controller) return;
      setPage({
        ...result,
        items: more ? [...(page?.items ?? []), ...result.items] : result.items,
      });
    } catch (cause) {
      if (!controller.signal.aborted && request.current === controller)
        setError(message(cause));
    } finally {
      if (!controller.signal.aborted && request.current === controller)
        setBusy(false);
    }
  }
  return (
    <section
      className="panel operations-audit"
      aria-label="Auditoria da empresa"
    >
      <h2>Auditoria da empresa</h2>
      <p>
        Consulte quem registrou as alterações desta empresa e quando ocorreram.
      </p>
      <button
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
            Consulta de {page.companyName} em{" "}
            {instantLabel(page.queriedAtUtc, page.timeZoneId)} · Fuso:{" "}
            {page.timeZoneId}.
          </p>
          {page.items.length ? (
            <div
              className="audit-list"
              role="group"
              aria-label="Registros da empresa"
              tabIndex={0}
            >
              {page.items.map((item) => (
                <article className="audit-item" key={item.id}>
                  <h3>{auditActionLabel(item.acao, item.acao)}</h3>
                  <p>
                    {item.autor} ·{" "}
                    {instantLabel(item.ocorridoEm, page.timeZoneId)}
                  </p>
                  {item.motivo ? <p>{item.motivo}</p> : null}
                  {item.recursoId ? (
                    <small>Referência {item.recursoId.slice(0, 8)}</small>
                  ) : null}
                </article>
              ))}
            </div>
          ) : (
            <p>Nenhuma alteração registrada nesta empresa.</p>
          )}
          {page.nextCursor ? (
            <button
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
export default function CompanyAudit(props: { api: Api; companyId: string }) {
  return <Panel key={props.companyId} {...props} />;
}

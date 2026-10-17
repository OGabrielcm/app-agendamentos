import { useEffect, useRef, useState } from "react";
import {
  ApiError,
  json,
  message,
  uncertainMessage,
  useQuery,
} from "../../shared/api";
import type { Api } from "../../shared/api";
import { ErrorBox, Spinner } from "../../shared/components/UI";

type FinancialNotice = {
  id: string;
  companyId: string;
  membershipId: string;
  versionId: string;
  versionNumber: number;
  kind: string;
  createdAtUtc: string;
  readAtUtc: string | null;
};
const kinds: Record<string, string> = {
  Proposed: "Nova condição proposta",
  Accepted: "Condição aceita",
  Declined: "Condição recusada",
  Revoked: "Proposta revogada",
};

export default function FinancialNoticesPanel({
  api,
  companies,
}: {
  api: Api;
  companies: { id: string; nome: string }[];
}) {
  const notices = useQuery<FinancialNotice[]>(
    "financial-term-notices",
    (signal) => api("/api/v2/financeiro/avisos", { signal }),
  );
  return (
    <section className="panel access-panel" aria-label="Avisos dos acordos">
      <h2>Avisos dos acordos</h2>
      <p>Confira as propostas e decisões registradas para seus vínculos.</p>
      <button className="button" type="button" onClick={notices.reload}>
        Atualizar avisos dos acordos
      </button>
      {notices.loading ? (
        <Spinner />
      ) : notices.error ? (
        <ErrorBox retry={notices.reload}>{notices.error}</ErrorBox>
      ) : notices.data?.length ? (
        notices.data.map((notice) => (
          <NoticeCard
            key={`${notice.id}:${notice.readAtUtc || "unread"}`}
            api={api}
            notice={notice}
            companyName={
              companies.find((company) => company.id === notice.companyId)?.nome
            }
            reload={notices.reload}
          />
        ))
      ) : (
        <p>Nenhum aviso de acordo para esta conta.</p>
      )}
      <a className="button" href="#/empresas">
        Consultar condições nas empresas
      </a>
    </section>
  );
}

function NoticeCard({
  api,
  notice,
  companyName,
  reload,
}: {
  api: Api;
  notice: FinancialNotice;
  companyName?: string;
  reload: () => void;
}) {
  const [busy, setBusy] = useState(false);
  const [uncertain, setUncertain] = useState(false);
  const [error, setError] = useState("");
  const alive = useRef(true);
  useEffect(() => {
    alive.current = true;
    return () => {
      alive.current = false;
    };
  }, []);
  async function markRead() {
    setBusy(true);
    setError("");
    try {
      await api<FinancialNotice>(
        `/api/v2/financeiro/avisos/${notice.id}/lido`,
        json("PUT"),
      );
      if (alive.current) reload();
    } catch (cause) {
      if (!alive.current) return;
      setUncertain(cause instanceof ApiError && cause.uncertain);
      setError(
        cause instanceof ApiError && cause.uncertain
          ? uncertainMessage
          : message(cause),
      );
    } finally {
      if (alive.current) setBusy(false);
    }
  }
  return (
    <article
      className="invitation-card"
      aria-label={`${kinds[notice.kind] || notice.kind} · versão ${notice.versionNumber}`}
    >
      <h3>{kinds[notice.kind] || notice.kind}</h3>
      <p>
        {companyName || "Empresa do vínculo"} · versão {notice.versionNumber}.
      </p>
      <p className="hint">
        Registrado em{" "}
        {new Date(notice.createdAtUtc).toLocaleString("pt-BR", {
          timeZone: "UTC",
        })}{" "}
        (UTC).
      </p>
      <p>{notice.readAtUtc ? "Aviso lido" : "Aviso não lido"}.</p>
      {!notice.readAtUtc ? (
        <button
          className="button"
          type="button"
          disabled={busy || uncertain}
          onClick={() => void markRead()}
        >
          {busy ? "Registrando leitura…" : "Marcar aviso como lido"}
        </button>
      ) : null}
      <ErrorBox retry={uncertain ? reload : undefined}>{error}</ErrorBox>
    </article>
  );
}

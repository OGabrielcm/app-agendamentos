import { useEffect, useRef, useState } from "react";
import {
  ApiError,
  json,
  message,
  uncertainMessage,
  useQuery,
} from "../../shared/api";
import type { Api } from "../../shared/api";
import {
  TermSummary,
  financialTermStatusLabels,
} from "./CompanyFinancialTerms";
import type { FinancialTerm } from "./CompanyFinancialTerms";
import { ErrorBox, Modal, Spinner } from "../../shared/components/UI";

type AgreementHistory = {
  companyId: string;
  companyName: string;
  membershipId: string;
  role: string;
  status: string;
  versions: FinancialTerm[];
};

export default function MyFinancialAgreements({ api }: { api: Api }) {
  const history = useQuery<AgreementHistory[]>(
    "my-financial-agreements",
    (signal) => api("/api/v2/financeiro/meus-acordos", { signal }),
  );
  const [decision, setDecision] = useState<{
    agreement: AgreementHistory;
    term: FinancialTerm;
  } | null>(null);
  const [busy, setBusy] = useState(false);
  const [uncertain, setUncertain] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const writing = useRef(false);
  const alive = useRef(true);
  useEffect(() => {
    alive.current = true;
    return () => {
      alive.current = false;
    };
  }, []);
  const unavailable =
    busy || uncertain || history.loading || Boolean(history.error);
  const selected = history.data
    ?.find(
      (agreement) =>
        agreement.companyId === decision?.agreement.companyId &&
        agreement.membershipId === decision?.agreement.membershipId,
    )
    ?.versions.find(
      (term) =>
        term.id === decision?.term.id &&
        term.membershipId === decision?.agreement.membershipId &&
        term.status === "Pending",
    );

  async function reconcile() {
    if (writing.current) return;
    writing.current = true;
    setBusy(true);
    try {
      await api<AgreementHistory[]>("/api/v2/financeiro/meus-acordos");
      if (!alive.current) return;
      setUncertain(false);
      setDecision(null);
      setError("");
      history.reload();
    } catch (cause) {
      if (alive.current)
        setError(
          cause instanceof ApiError && cause.uncertain
            ? uncertainMessage
            : message(cause),
        );
    } finally {
      writing.current = false;
      if (alive.current) setBusy(false);
    }
  }

  async function refuse() {
    if (writing.current || unavailable || !decision || !selected) return;
    writing.current = true;
    setBusy(true);
    setError("");
    setNotice("");
    try {
      await api<FinancialTerm>(
        `/api/v2/empresas/${decision.agreement.companyId}/vinculos/${decision.agreement.membershipId}/termos-financeiros/${selected.id}/recusar`,
        json("POST"),
      );
      if (!alive.current) return;
      setNotice(
        "Condição recusada. As condições aceitas anteriores permanecem.",
      );
      setDecision(null);
      history.reload();
    } catch (cause) {
      if (!alive.current) return;
      const unknown = cause instanceof ApiError && cause.uncertain;
      setUncertain(unknown);
      setError(unknown ? uncertainMessage : message(cause));
      if (!unknown) {
        setDecision(null);
        history.reload();
      }
    } finally {
      writing.current = false;
      if (alive.current) setBusy(false);
    }
  }
  return (
    <section
      className="panel access-panel"
      aria-label="Histórico dos meus acordos"
    >
      <h2>Histórico dos meus acordos</h2>
      <p>
        Consulte as condições dos seus próprios vínculos, inclusive após a saída
        da empresa. Este histórico preserva o acordo sem liberar acesso à equipe
        ou à operação empresarial.
      </p>
      <button
        className="button"
        type="button"
        disabled={busy}
        onClick={() => void reconcile()}
      >
        {uncertain
          ? "Conferir resultado antes de repetir"
          : "Atualizar histórico dos meus acordos"}
      </button>
      {history.loading ? (
        <Spinner />
      ) : history.error ? (
        <ErrorBox retry={history.reload}>{history.error}</ErrorBox>
      ) : history.data?.length ? (
        history.data.map((agreement) => (
          <article
            className="invitation-card"
            key={agreement.membershipId}
            aria-label={`Meu acordo em ${agreement.companyName}`}
          >
            <h3>{agreement.companyName}</h3>
            <p>
              Seu vínculo: {agreement.role} · {agreement.status}.
            </p>
            {agreement.versions.map((term) => (
              <div className="invitation-period" key={term.id}>
                <h4>
                  Versão {term.versionNumber} ·{" "}
                  {financialTermStatusLabels[term.status] || term.status}
                </h4>
                <TermSummary term={term} />
                {!term.belongsToCurrentAgreement ? (
                  <p>
                    Versão histórica. Esta condição não se aplica ao acordo
                    profissional atual.
                  </p>
                ) : (
                  <p>
                    Versão do acordo atual. Consulte a empresa para conferir a
                    condição vigente ou aceitar uma proposta elegível.
                  </p>
                )}
                {term.status === "Pending" ? (
                  <button
                    className="button"
                    type="button"
                    disabled={unavailable}
                    onClick={() => {
                      setError("");
                      setNotice("");
                      setDecision({ agreement, term });
                    }}
                  >
                    Recusar condição
                  </button>
                ) : null}
              </div>
            ))}
          </article>
        ))
      ) : (
        <p>Nenhum acordo seu com versões registradas.</p>
      )}
      {!decision ? <ErrorBox>{error}</ErrorBox> : null}
      {notice ? <p role="status">{notice}</p> : null}
      {decision ? (
        <Modal
          title="Recusar condição"
          busy={busy}
          close={() => {
            if (!busy) setDecision(null);
          }}
        >
          <div className="modal-body">
            <p>
              Confira a versão {decision.term.versionNumber} do seu acordo em{" "}
              {decision.agreement.companyName}.
            </p>
            <TermSummary term={decision.term} />
            <p>
              Esta proposta deixará de aguardar resposta. As condições aceitas
              anteriormente permanecem válidas.
            </p>
            <ErrorBox>{error}</ErrorBox>
            {uncertain ? (
              <button
                className="button"
                type="button"
                disabled={busy}
                onClick={() => void reconcile()}
              >
                Conferir resultado antes de repetir
              </button>
            ) : null}
          </div>
          <footer className="modal-footer">
            <button
              className="button"
              type="button"
              disabled={busy}
              onClick={() => setDecision(null)}
            >
              Voltar
            </button>
            <button
              className="button primary"
              type="button"
              disabled={unavailable || !selected}
              onClick={() => void refuse()}
            >
              {busy ? "Confirmando…" : "Confirmar recusa da condição"}
            </button>
          </footer>
        </Modal>
      ) : null}
    </section>
  );
}

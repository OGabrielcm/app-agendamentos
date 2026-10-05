import { useQuery } from "../api";
import type { Api } from "../api";
import {
  TermSummary,
  financialTermStatusLabels,
} from "./CompanyFinancialTerms";
import type { FinancialTerm } from "./CompanyFinancialTerms";
import { ErrorBox, Spinner } from "./UI";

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
      <button className="button" type="button" onClick={history.reload}>
        Atualizar histórico dos meus acordos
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
                    condição vigente ou responder a uma proposta.
                  </p>
                )}
              </div>
            ))}
          </article>
        ))
      ) : (
        <p>Nenhum acordo seu com versões registradas.</p>
      )}
    </section>
  );
}

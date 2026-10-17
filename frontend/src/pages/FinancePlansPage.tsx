import { useState } from "react";
import { useQuery } from "../api";
import type { Api } from "../api";
import ManualReceiptsPanel from "../components/ManualReceiptsPanel";
import PersonalExpensesPanel from "../components/PersonalExpensesPanel";
import PlanRightsPanel from "../components/PlanRightsPanel";
import FinancialNoticesPanel from "../components/FinancialNoticesPanel";
import MyFinancialAgreements from "../components/MyFinancialAgreements";
import { ErrorBox, Spinner } from "../components/UI";

type Company = { id: string; nome: string; acesso: string };

export default function FinancePlansPage({
  api,
  actorId,
}: {
  api: Api;
  actorId: string;
}) {
  const companies = useQuery<Company[]>("financial-contexts", (signal) =>
    api("/api/v2/empresas", { signal }),
  );
  const [contextId, setContextId] = useState("personal");
  const selected = companies.data?.find((company) => company.id === contextId);
  return (
    <section className="page">
      <header className="page-header">
        <div>
          <h1>Planos e financeiro</h1>
          <p>
            Confira os direitos e a vigência da sua atuação antes de operar.
          </p>
        </div>
      </header>
      <div className="panel access-panel">
        <h2>Contexto do plano</h2>
        {companies.loading ? (
          <Spinner />
        ) : companies.error ? (
          <ErrorBox retry={companies.reload}>{companies.error}</ErrorBox>
        ) : (
          <label>
            Atuação
            <select
              value={contextId}
              onChange={(event) => setContextId(event.target.value)}
            >
              <option value="personal">Minha atuação particular</option>
              {companies.data?.map((company) => (
                <option value={company.id} key={company.id}>
                  {company.nome} · {company.acesso}
                </option>
              ))}
            </select>
          </label>
        )}
        <p>
          O financeiro particular do proprietário pode ser um benefício do ciclo
          pago de sua empresa. Isso não dá acesso aos dados particulares da
          equipe.
        </p>
      </div>
      {contextId === "personal" || selected ? (
        <PlanRightsPanel
          key={contextId}
          api={api}
          companyId={contextId === "personal" ? undefined : contextId}
          companies={companies.data || []}
        />
      ) : null}
      {contextId === "personal" || selected ? (
        <ManualReceiptsPanel
          key={`${actorId}:${contextId}`}
          api={api}
          actorId={actorId}
          companyId={contextId === "personal" ? undefined : contextId}
        />
      ) : null}
      {contextId === "personal" ? (
        <PersonalExpensesPanel key={actorId} api={api} actorId={actorId} />
      ) : null}
      <FinancialNoticesPanel api={api} companies={companies.data || []} />
      <MyFinancialAgreements api={api} />
      <div className="panel access-panel">
        <h2>Condições dos vínculos</h2>
        <p>
          Consulte ou proponha condições na empresa correspondente. Cada
          alteração exige aceite do profissional e uma data futura de vigência.
        </p>
        <a className="button" href="#/empresas">
          Consultar condições nas empresas
        </a>
        <p className="hint">
          Despesas recorrentes, cálculos, relatórios e exportação financeira
          serão disponibilizados nos próximos recortes. Preços e cobrança do
          plano ainda aguardam definição.
        </p>
      </div>
    </section>
  );
}

import CompanyMembers from "../components/CompanyMembers";
import CompanyMembershipExit from "../components/CompanyMembershipExit";
import CompanyClosurePreview from "../components/CompanyClosurePreview";
import CompanyAudit from "../components/CompanyAudit";
import ProfessionalAudit from "../components/ProfessionalAudit";
import CompanyFinancialTerms from "../components/CompanyFinancialTerms";
import PlanRightsPanel from "../components/PlanRightsPanel";
import {
  ReceivedCompanyInvitations,
  OwnerCompanyInvitations,
} from "../components/CompanyInvitations";
import {
  CompanySpaceEditor,
  CompanyWorkspaceSettings,
} from "../components/CompanyWorkspaceSettings";
import { useEffect, useState } from "react";
import type { FormEvent } from "react";
import { ApiError, json, message, uncertainMessage, useQuery } from "../api";
import type { Api } from "../api";
import { ErrorBox, Spinner } from "../components/UI";

type Company = {
  id: string;
  nome: string;
  proprietarioId: string;
  limiteEspacos: number;
  assinaturaAtiva: boolean;
  pilotoAtivo: boolean;
  operacaoHabilitada: boolean;
  acesso: string;
  podeGerirEspacos: boolean;
  podeGerirCatalogo: boolean;
  modoCatalogo: string;
  vinculoProfissional: boolean;
};
type Space = { id: string; nome: string; ativo: boolean };

export default function CompaniesPage({
  api,
  userId,
}: {
  api: Api;
  userId: string;
}) {
  const companies = useQuery<Company[]>("companies", (signal) =>
    api("/api/v2/empresas", { signal }),
  );
  const zone = useQuery<{ timeZoneId: string }>(
    "company-invitation-zone",
    (signal) => api("/api/v2/fuso-horario", { signal }),
  );
  const [selectedId, setSelectedId] = useState("");
  const [receivedRevision, setReceivedRevision] = useState(0);
  const [lastCompanies, setLastCompanies] = useState<Company[]>([]);
  useEffect(() => {
    if (companies.data) setLastCompanies(companies.data);
  }, [companies.data]);
  const selected = (
    companies.data ?? (companies.error ? [] : lastCompanies)
  ).find((item) => item.id === selectedId);
  const spaces = useQuery<Space[]>(`spaces:${selectedId}`, (signal) =>
    selectedId
      ? api(`/api/v2/empresas/${selectedId}/espacos`, { signal })
      : Promise.resolve([]),
  );
  const [companyName, setCompanyName] = useState("");
  const [spaceName, setSpaceName] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");

  async function createCompany(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError("");
    try {
      const created = await api<Company>(
        "/api/v2/empresas",
        json("POST", { nome: companyName.trim() }),
      );
      setCompanyName("");
      setSelectedId(created.id);
      companies.reload();
      spaces.reload();
    } catch (cause) {
      setError(
        cause instanceof ApiError && cause.uncertain
          ? uncertainMessage
          : message(cause),
      );
    } finally {
      setBusy(false);
    }
  }

  async function createSpace(event: FormEvent) {
    event.preventDefault();
    if (!selected) return;
    setBusy(true);
    setError("");
    try {
      await api(
        `/api/v2/empresas/${selected.id}/espacos`,
        json("POST", { nome: spaceName.trim() }),
      );
      setSpaceName("");
      spaces.reload();
    } catch (cause) {
      setError(
        cause instanceof ApiError && cause.uncertain
          ? uncertainMessage
          : message(cause),
      );
      spaces.reload();
    } finally {
      setBusy(false);
    }
  }

  return (
    <section className="page">
      <header className="page-header">
        <div>
          <h1>Empresas</h1>
          <p>
            Organize seus espaços. Cada empresa tem dados e acessos próprios.
          </p>
        </div>
      </header>
      <ErrorBox>{error}</ErrorBox>
      <ErrorBox retry={zone.reload}>{zone.error}</ErrorBox>
      <ReceivedCompanyInvitations
        api={api}
        onAccepted={companies.reload}
        zone={zone.data?.timeZoneId}
        revision={receivedRevision}
      />
      <div className="panel access-panel">
        <h2>Minhas empresas</h2>
        {companies.loading ? (
          <Spinner />
        ) : companies.error ? (
          <ErrorBox retry={companies.reload}>{companies.error}</ErrorBox>
        ) : companies.data?.length ? (
          <label>
            Empresa
            <select
              value={selectedId}
              onChange={(event) => setSelectedId(event.target.value)}
            >
              <option value="">Selecione uma empresa</option>
              {companies.data.map((company) => (
                <option key={company.id} value={company.id}>
                  {company.nome} · {company.acesso}
                </option>
              ))}
            </select>
          </label>
        ) : (
          <p>Você ainda não tem empresas nesta conta.</p>
        )}
        <form className="form-grid" onSubmit={createCompany}>
          <label>
            Nova empresa
            <input
              required
              maxLength={150}
              value={companyName}
              onChange={(event) => setCompanyName(event.target.value)}
              placeholder="Nome da empresa"
            />
          </label>
          <button
            className="button primary"
            disabled={busy || !companyName.trim()}
          >
            Criar rascunho
          </button>
        </form>
      </div>
      {selected ? (
        <div className="panel access-panel">
          <h2>{selected.nome}</h2>
          <p>
            {selected.pilotoAtivo
              ? "Piloto interno"
              : "Confira a vigência no painel de direitos do plano"}
            {` · ${spaces.data?.filter((space) => space.ativo).length ?? 0} de ${selected.limiteEspacos} espaços ativos`}
          </p>
          <p>Estes espaços pertencem à agenda desta empresa.</p>
          {spaces.loading ? (
            <Spinner />
          ) : spaces.error ? (
            <ErrorBox retry={spaces.reload}>{spaces.error}</ErrorBox>
          ) : spaces.data?.length ? (
            <ul>
              {spaces.data.map((space) =>
                selected.podeGerirEspacos ? (
                  <CompanySpaceEditor
                    key={space.id}
                    api={api}
                    companyId={selected.id}
                    space={space}
                    onSaved={spaces.reload}
                  />
                ) : (
                  <li key={space.id}>
                    {space.nome}
                    {space.ativo ? "" : " · Inativo"}
                  </li>
                ),
              )}
            </ul>
          ) : (
            <p>Nenhum espaço cadastrado.</p>
          )}
          {selected.podeGerirEspacos ? (
            <form className="form-grid" onSubmit={createSpace}>
              <label>
                Novo espaço
                <input
                  required
                  maxLength={150}
                  value={spaceName}
                  onChange={(event) => setSpaceName(event.target.value)}
                  placeholder="Ex.: Cadeira 1 ou Sala 2"
                />
              </label>
              <button
                className="button primary"
                disabled={
                  busy ||
                  !spaceName.trim() ||
                  (spaces.data?.filter((space) => space.ativo).length ?? 0) >=
                    selected.limiteEspacos
                }
              >
                Adicionar espaço
              </button>
            </form>
          ) : null}
        </div>
      ) : null}
      {selected ? (
        <PlanRightsPanel
          key={`rights:${selected.id}`}
          api={api}
          companyId={selected.id}
        />
      ) : null}
      {selected ? (
        <CompanyWorkspaceSettings
          key={`settings:${selected.id}`}
          api={api}
          company={selected}
          onCompanyUpdated={companies.reload}
        />
      ) : null}
      {selected?.acesso === "Proprietario" ? (
        <>
          <CompanyClosurePreview
            key={`closure:${selected.id}`}
            api={api}
            companyId={selected.id}
          />
          <CompanyAudit
            key={`audit:${selected.id}`}
            api={api}
            companyId={selected.id}
          />
          <OwnerCompanyInvitations
            key={`invites:${selected.id}`}
            api={api}
            companyId={selected.id}
            spaces={spaces.data || []}
            zone={zone.data?.timeZoneId}
            onOwnProposal={() => setReceivedRevision((value) => value + 1)}
          />
          <CompanyMembers
            key={`members:${selected.id}`}
            api={api}
            companyId={selected.id}
          />
        </>
      ) : null}
      {selected &&
      (selected.acesso === "Proprietario" || selected.vinculoProfissional) ? (
        <>
          <CompanyFinancialTerms
            key={`terms:${selected.id}`}
            api={api}
            companyId={selected.id}
            owner={selected.acesso === "Proprietario"}
            userId={userId}
            zone={zone.data?.timeZoneId}
          />
          <CompanyMembershipExit
            key={`exit:${selected.id}`}
            api={api}
            companyId={selected.id}
            owner={selected.acesso === "Proprietario"}
            canRequest={selected.vinculoProfissional}
          />
        </>
      ) : null}
      {selected?.vinculoProfissional ? (
        <ProfessionalAudit
          key={`professional-audit:${selected.id}:${userId}`}
          api={api}
          companyId={selected.id}
          userId={userId}
        />
      ) : null}
    </section>
  );
}

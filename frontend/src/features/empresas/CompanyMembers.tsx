import { useState } from "react";
import {
  ApiError,
  json,
  message,
  uncertainMessage,
  useQuery,
} from "../../shared/api";
import type { Api } from "../../shared/api";
import { ErrorBox, Spinner } from "../../shared/components/UI";

type Member = {
  id: string;
  nome: string;
  papel: string;
  estado: string;
  funcoes: string[];
};
const functionGroups = [
  [
    "Agenda e cadastros",
    [
      ["AgendaCompletaLer", "Consultar agenda da equipe"],
      ["AgendaGerir", "Gerenciar agenda"],
      ["ClientesGerir", "Gerenciar clientes"],
      ["EspacosGerir", "Gerenciar espaços"],
      ["CatalogoGerir", "Gerenciar catálogo"],
    ],
  ],
  [
    "Financeiro",
    [
      ["FinanceiroDashboardLer", "Consultar resultados financeiros da empresa"],
      [
        "FinanceiroPagamentosConfirmar",
        "Confirmar pagamentos no caixa da empresa",
      ],
      ["FinanceiroDespesasGerir", "Gerenciar despesas da empresa"],
      [
        "FinanceiroRelatoriosExportar",
        "Exportar relatórios financeiros da empresa",
      ],
    ],
  ],
] as const;
export default function CompanyMembers({
  api,
  companyId,
}: {
  api: Api;
  companyId: string;
}) {
  const members = useQuery<Member[]>(`company-members:${companyId}`, (signal) =>
    api(`/api/v2/empresas/${companyId}/vinculos`, { signal }),
  );
  return (
    <div className="panel access-panel">
      <h2>Equipe e permissões</h2>
      <p>
        As permissões valem apenas nesta empresa. Atendentes e profissionais
        mantêm suas contas particulares separadas.
      </p>
      <button className="button" type="button" onClick={members.reload}>
        Atualizar equipe
      </button>
      {members.loading ? (
        <Spinner />
      ) : members.error ? (
        <ErrorBox retry={members.reload}>{members.error}</ErrorBox>
      ) : members.data?.length ? (
        members.data.map((member) => (
          <MemberPermissions
            key={member.id + member.funcoes.join("|")}
            api={api}
            companyId={companyId}
            member={member}
            reload={members.reload}
          />
        ))
      ) : (
        <p>Nenhum vínculo nesta empresa. Convide uma pessoa para começar.</p>
      )}
    </div>
  );
}

function MemberPermissions({
  api,
  companyId,
  member,
  reload,
}: {
  api: Api;
  companyId: string;
  member: Member;
  reload: () => void;
}) {
  const [unknown, setUnknown] = useState(false);
  const [grants, setGrants] = useState(member.funcoes);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  async function change(key: string, enabled: boolean) {
    const before = grants;
    setGrants(
      enabled ? [...grants, key] : grants.filter((item) => item !== key),
    );
    setBusy(true);
    setError("");
    try {
      const confirmed = await api<Member>(
        `/api/v2/empresas/${companyId}/vinculos/${member.id}/funcoes/${key}`,
        json("PUT", { conceder: enabled }),
      );
      setGrants(confirmed.funcoes);
    } catch (cause) {
      setGrants(before);
      setUnknown(cause instanceof ApiError && cause.uncertain);
      setError(
        cause instanceof ApiError && cause.uncertain
          ? uncertainMessage
          : message(cause),
      );
    } finally {
      setBusy(false);
    }
  }
  return (
    <div>
      <fieldset
        className="invitation-period"
        disabled={busy || unknown || member.estado !== "Ativo"}
      >
        <legend>
          {member.nome} · {member.papel} · {member.estado}
        </legend>
        {functionGroups.map(([title, functions]) => (
          <fieldset className="permission-group" key={title}>
            <legend>{title}</legend>
            {title === "Financeiro" ? (
              <p>
                A gestão de despesas e a exportação de relatórios empresariais
                ainda estão em preparação.
              </p>
            ) : null}
            {functions.map(([key, label]) => (
              <label className="checkbox-row" key={key}>
                <input
                  type="checkbox"
                  checked={grants.includes(key)}
                  onChange={(event) => void change(key, event.target.checked)}
                />
                {label}
              </label>
            ))}
          </fieldset>
        ))}
        {busy ? <p role="status">Salvando acesso…</p> : null}
      </fieldset>
      <ErrorBox retry={reload}>{error}</ErrorBox>
    </div>
  );
}

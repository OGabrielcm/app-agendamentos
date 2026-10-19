import { useEffect, useRef, useState } from "react";
import type { Api } from "../../shared/api";
import { message } from "../../shared/api";
import { ErrorBox, Spinner } from "../../shared/components/UI";

export type PrivacyPreview = {
  schemaVersion: 1;
  scope: "conta" | "empresa";
  subjectId: string;
  generatedAtUtc: string;
  readonly: true;
  canExecute: false;
  eligibility: "indeterminada";
  counts: {
    category: string;
    count: number;
    scheduledCount: number | null;
    purpose: string;
    action:
      | "pendente_politica"
      | "preservacao_minima_a_definir"
      | "resolver_antes"
      | "revogar_na_execucao";
  }[];
  blockers: { code: string; message: string; count: number | null }[];
  dependencies: {
    code: string;
    status: "nao_integrada" | "nao_definida";
    message: string;
  }[];
  references: { kind: string; id: string; status: string | null }[];
};

const categories: Record<string, string> = {
  perfil: "Perfil da conta",
  sessoes: "Sessões de acesso",
  links_acesso: "Links de acesso",
  clientes_particulares: "Clientes particulares",
  servicos_particulares: "Serviços particulares",
  preferencias_particulares: "Preferências particulares",
  reservas_particulares: "Atendimentos particulares",
  series_particulares: "Séries particulares",
  propostas_particulares: "Propostas particulares",
  revisoes_particulares: "Revisões de clientes particulares",
  comunicacoes_particulares: "Comunicações particulares",
  capturas_particulares: "Capturas locais particulares",
  empresas_proprias: "Empresas sob sua propriedade",
  vinculos: "Vínculos profissionais",
  convites_recebidos: "Convites recebidos",
  acordos_vinculo: "Acordos dos vínculos",
  pedidos_saida: "Pedidos de saída",
  servicos_profissionais: "Serviços profissionais",
  reservas_profissionais: "Atendimentos profissionais",
  propostas_profissionais: "Propostas profissionais",
  autoria_clientes_empresa: "Autoria de clientes empresariais",
  autoria_revisoes_empresa: "Autoria de revisões empresariais",
  autoria_auditoria_empresa: "Autoria em auditorias empresariais",
  autoria_permissoes_empresa: "Autoria de permissões empresariais",
  autoria_saidas_empresa: "Autoria de decisões de saída",
  referencias_identidade: "Referências de autenticação da conta",
  auditoria_conta: "Auditoria da conta",
  recebimentos_manuais_f1: "Confirmações manuais de recebimento F1",
  empresa: "Cadastro da empresa",
  espacos: "Espaços",
  permissoes: "Permissões dos vínculos",
  convites: "Convites da empresa",
  clientes: "Clientes da empresa",
  servicos: "Serviços da empresa",
  reservas: "Atendimentos da empresa",
  series: "Séries da empresa",
  propostas: "Propostas da empresa",
  revisoes: "Revisões de clientes da empresa",
  comunicacoes: "Comunicações da empresa",
  capturas: "Capturas locais da empresa",
  auditoria: "Auditoria da empresa",
  autores_referenciados: "Autores referenciados no histórico",
};
const actions: Record<PrivacyPreview["counts"][number]["action"], string> = {
  pendente_politica: "Destino e prazo dependem da política de retenção.",
  preservacao_minima_a_definir:
    "Preservação mínima ainda precisa ser definida.",
  resolver_antes: "Pendências precisam ser resolvidas antes da execução.",
  revogar_na_execucao: "Revogação prevista somente na futura execução.",
};
const referenceKinds: Record<string, string> = {
  empresa_propria: "Empresa sob sua propriedade",
  empresa: "Empresa consultada",
  vinculo: "Seu vínculo profissional",
};

type Props = { api: Api; scope: "conta" | "empresa"; subjectId: string };
type State = {
  api: Api;
  preview: PrivacyPreview | null;
  busy: boolean;
  error: string;
  consulted: boolean;
};

function Panel({ api, scope, subjectId }: Props) {
  const request = useRef<AbortController | null>(null);
  const currentApi = useRef(api);
  currentApi.current = api;
  const [state, setState] = useState<State>({
    api,
    preview: null,
    busy: false,
    error: "",
    consulted: false,
  });
  const active = state.api === api;
  const preview = active ? state.preview : null;
  const busy = active && state.busy;
  const error = active ? state.error : "";
  const title =
    scope === "conta"
      ? "Prévia de exclusão da conta"
      : "Prévia de encerramento definitivo da empresa";

  useEffect(() => {
    setState({ api, preview: null, busy: false, error: "", consulted: false });
    return () => {
      request.current?.abort();
      request.current = null;
    };
  }, [api]);

  async function consult() {
    if (request.current) return;
    const controller = new AbortController();
    request.current = controller;
    setState({ api, preview: null, busy: true, error: "", consulted: true });
    try {
      const result = await api<PrivacyPreview>(
        scope === "conta"
          ? "/api/v2/minha-conta/previa-exclusao"
          : `/api/v2/empresas/${subjectId}/previa-encerramento-definitivo`,
        { signal: controller.signal },
      );
      if (
        controller.signal.aborted ||
        request.current !== controller ||
        currentApi.current !== api
      )
        return;
      if (
        !result ||
        result.schemaVersion !== 1 ||
        result.scope !== scope ||
        result.subjectId !== subjectId ||
        result.readonly !== true ||
        result.canExecute !== false ||
        result.eligibility !== "indeterminada" ||
        !Number.isFinite(Date.parse(result.generatedAtUtc)) ||
        !Array.isArray(result.counts) ||
        !Array.isArray(result.blockers) ||
        !Array.isArray(result.dependencies) ||
        !Array.isArray(result.references)
      )
        throw new Error(
          "Não foi possível confirmar esta prévia. Atualize a consulta.",
        );
      setState({
        api,
        preview: result,
        busy: false,
        error: "",
        consulted: true,
      });
    } catch (cause) {
      if (
        !controller.signal.aborted &&
        request.current === controller &&
        currentApi.current === api
      )
        setState({
          api,
          preview: null,
          busy: false,
          error: message(cause),
          consulted: true,
        });
    } finally {
      if (request.current === controller) request.current = null;
    }
  }

  return (
    <section
      className={scope === "conta" ? "panel access-panel" : undefined}
      aria-label={title}
    >
      <h2>{title}</h2>
      <p>
        {scope === "conta"
          ? "Confira seus registros particulares, vínculos e referências profissionais antes de planejar a exclusão da conta."
          : "Confira os registros e compromissos desta empresa antes de planejar seu encerramento definitivo. Esse fluxo é distinto do fechamento de uma data da agenda."}
      </p>
      <p>
        Nenhum dado foi alterado. A prévia não autoriza exclusão/encerramento.
      </p>
      <button
        type="button"
        className="button secondary"
        disabled={busy}
        onClick={() => void consult()}
      >
        {active && state.consulted
          ? "Atualizar prévia"
          : scope === "conta"
            ? "Consultar prévia de exclusão"
            : "Consultar prévia de encerramento definitivo"}
      </button>
      {busy ? <Spinner label="Consultando inventário de privacidade…" /> : null}
      <ErrorBox retry={() => void consult()}>{error}</ErrorBox>
      {preview ? (
        <div role="region" aria-label="Inventário de privacidade consultado">
          <p>
            Consulta em{" "}
            <time dateTime={preview.generatedAtUtc}>
              {new Intl.DateTimeFormat("pt-BR", {
                dateStyle: "short",
                timeStyle: "medium",
                timeZone: "UTC",
              }).format(new Date(preview.generatedAtUtc))}
            </time>{" "}
            · UTC. Atualize a prévia se os registros mudarem.
          </p>
          <p>Elegibilidade indeterminada. Execução indisponível.</p>
          <h3>Impedimentos</h3>
          <ul>
            {preview.blockers.map((item) => (
              <li key={item.code}>
                {item.message}
                {item.count !== null ? ` Quantidade: ${item.count}.` : ""}
              </li>
            ))}
          </ul>
          <h3>Dependências pendentes</h3>
          <ul>
            {preview.dependencies.map((item) => (
              <li key={item.code}>
                {item.status === "nao_integrada"
                  ? "Integração pendente"
                  : "Definição pendente"}
                : {item.message}
              </li>
            ))}
          </ul>
          <h3>Inventário por finalidade</h3>
          <p>
            As contagens podem se sobrepor e não devem ser somadas. Pendências
            seguem o estado registrado, inclusive atendimentos ainda agendados
            em datas passadas. Contagens zero não significam elegibilidade.
          </p>
          <div
            className="audit-list"
            role="group"
            aria-label="Categorias do inventário"
            tabIndex={0}
          >
            {preview.counts.map((item) => (
              <article className="audit-item" key={item.category}>
                <div>
                  <h4>{categories[item.category] ?? item.category}</h4>
                  <p>
                    Registros: {item.count}.
                    {item.scheduledCount !== null
                      ? ` Pendências no estado atual: ${item.scheduledCount}.`
                      : ""}
                  </p>
                  <p>Finalidade: {item.purpose}</p>
                  <p>{actions[item.action]}</p>
                </div>
              </article>
            ))}
          </div>
          <h3>Referências mínimas</h3>
          {preview.references.length ? (
            <ul>
              {preview.references.map((item) => (
                <li key={`${item.kind}:${item.id}`}>
                  {referenceKinds[item.kind] ?? "Referência"} ·{" "}
                  {item.id.slice(0, 8)}
                  {item.status ? ` · ${item.status}` : ""}
                </li>
              ))}
            </ul>
          ) : (
            <p>Nenhuma referência mínima neste escopo.</p>
          )}
        </div>
      ) : null}
    </section>
  );
}

export default function PrivacyInventoryPreview(props: Props) {
  return <Panel key={`${props.scope}:${props.subjectId}`} {...props} />;
}

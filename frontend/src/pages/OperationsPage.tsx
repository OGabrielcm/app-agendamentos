import { useQuery } from "../api";
import type { Api } from "../api";
import { ErrorBox, Spinner } from "../components/UI";
type Routine = {
  tipo: string;
  sucesso: boolean;
  ultimaTentativa: string;
  ultimoSucesso: string | null;
  detalhe: string;
  bytes: number | null;
  tabelas: number | null;
};
type Status = {
  verificadoEm: string;
  bancoBytes: number;
  desde: string;
  requisicoes: number;
  falhasServidor: number;
  execucao: string;
  rotinas: Routine[];
};
type Event = {
  id: string;
  autor: string;
  acao: string;
  motivo?: string | null;
  recursoId: string | null;
  ocorridoEm: string;
};
const actions: Record<string, string> = {
  ContaConvidada: "Pessoa convidada",
  ContaAtualizada: "Acesso atualizado",
  ContaBloqueada: "Conta bloqueada",
  LinkAcessoGerado: "Link de acesso gerado",
  AcessoDefinido: "Senha definida",
  SenhaAlterada: "Senha alterada",
  GestorProvisionadoCLI: "Gestão de contas concedida",
};
function actionLabel(action: string) {
  if (actions[action]) return actions[action];
  const [entity, verb] = action.split(".");
  const entities: Record<string, string> = {
    ClienteContextual: "Cliente",
    ServicoContextual: "Serviço",
    AgendamentoContextual: "Atendimento particular",
    AgendamentoEmpresa: "Atendimento da empresa",
    AgendamentoCliente: "Atendimento do cliente",
    Empresa: "Empresa",
    Espaco: "Espaço",
    ConviteEmpresa: "Convite da empresa",
  };
  const verbs: Record<string, string> = {
    Criado: "criado",
    Atualizado: "atualizado",
    Excluido: "excluído",
    Inativado: "inativado",
    Reativado: "reativado",
    Cancelado: "cancelado",
    Concluido: "concluído",
    Remarcado: "remarcado",
    NaoCompareceu: "sem comparecimento",
    Criada: "criada",
    LinkGerado: "com link gerado",
    PilotoAtivado: "com piloto ativado",
    PilotoDesativado: "com piloto desativado",
  };
  return entities[entity] && verbs[verb]
    ? `${entities[entity]} ${verbs[verb]}`
    : "Alteração registrada";
}
const when = (value?: string | null) =>
  value ? new Date(value).toLocaleString("pt-BR") : "Ainda não registrado";
export default function OperationsPage({ api }: { api: Api }) {
  const status = useQuery<Status>("operations", (signal) =>
    api("/api/operacao", { signal }),
  );
  const audit = useQuery<Event[]>("audit", (signal) =>
    api("/api/operacao/auditoria", { signal }),
  );
  function routineLabel(item: Routine | undefined, minutes: number) {
    if (!item) return "Sem registro";
    if (!item.sucesso) return "Precisa de atenção";
    const age =
      Date.parse(status.data!.verificadoEm) -
      Date.parse(item.ultimoSucesso || item.ultimaTentativa);
    return age > minutes * 60000 ? "Sem atualização recente" : "Em dia";
  }
  return (
    <section className="page operations-page">
      <header className="page-header">
        <div>
          <h1>Operação</h1>
          <p>Backups, verificações e histórico de alterações da equipe.</p>
        </div>
        <button
          className="button secondary"
          onClick={() => {
            status.reload();
            audit.reload();
          }}
        >
          Atualizar operação
        </button>
      </header>
      {status.loading ? (
        <Spinner />
      ) : status.error ? (
        <ErrorBox retry={status.reload}>{status.error}</ErrorBox>
      ) : status.data ? (
        <>
          <p className="notice">
            As rotinas são executadas no Mac do responsável. O computador
            precisa estar ligado, conectado e com Docker disponível para
            conferir a restauração.
          </p>
          <div className="operations-routines">
            {[
              { type: "backup", label: "Backup diário", minutes: 1500 },
              { type: "monitor", label: "Monitoramento", minutes: 30 },
            ].map((kind) => {
              const item = status.data!.rotinas.find(
                (x) => x.tipo === kind.type,
              );
              return (
                <article className="panel operations-routine" key={kind.type}>
                  <h2>{kind.label}</h2>
                  <strong>{routineLabel(item, kind.minutes)}</strong>
                  <p>Última verificação: {when(item?.ultimaTentativa)}</p>
                  <p>Último sucesso: {when(item?.ultimoSucesso)}</p>
                  {item ? (
                    <p>{item.detalhe}</p>
                  ) : (
                    <p>
                      O monitor enviará o primeiro registro após sua
                      configuração.
                    </p>
                  )}
                  {item?.tabelas ? (
                    <p>{item.tabelas} tabelas conferidas na restauração.</p>
                  ) : null}
                </article>
              );
            })}
          </div>
          <div className="panel operations-summary">
            <h2>Uso da instalação</h2>
            <dl>
              <div>
                <dt>Tamanho do banco</dt>
                <dd>
                  {(status.data.bancoBytes / 1048576).toLocaleString("pt-BR", {
                    maximumFractionDigits: 1,
                  })}{" "}
                  MB
                </dd>
              </div>
              <div>
                <dt>Requisições nesta inicialização</dt>
                <dd>{status.data.requisicoes}</dd>
              </div>
              <div>
                <dt>Falhas de servidor nesta inicialização</dt>
                <dd>{status.data.falhasServidor}</dd>
              </div>
            </dl>
            <p className="hint">
              Contadores desde {when(status.data.desde)}. O tamanho do banco não
              inclui todo o espaço do volume da hospedagem.
            </p>
          </div>
        </>
      ) : null}
      <div className="panel operations-audit">
        <h2>Últimas alterações</h2>
        <p>
          Até 100 registros recentes. Senhas, tokens e conteúdo dos pedidos de
          IA não entram neste histórico.
        </p>
        {audit.loading ? (
          <Spinner />
        ) : audit.error ? (
          <ErrorBox retry={audit.reload}>{audit.error}</ErrorBox>
        ) : audit.data?.length ? (
          <div
            className="audit-list"
            role="group"
            aria-label="Registros de alterações"
            tabIndex={0}
          >
            {audit.data.map((item) => (
              <article className="audit-item" key={item.id}>
                <div>
                  <h3>{actionLabel(item.acao)}</h3>
                  <p>
                    {item.autor} · {when(item.ocorridoEm)}
                  </p>
                </div>
                {item.motivo ? <p>{item.motivo}</p> : null}
                {item.recursoId ? (
                  <small>Referência {item.recursoId.slice(0, 8)}</small>
                ) : null}
              </article>
            ))}
          </div>
        ) : (
          <p>Nenhuma alteração registrada ainda.</p>
        )}
      </div>
    </section>
  );
}

const actions: Record<string, string> = {
  ContaConvidada: "Pessoa convidada",
  ContaAtualizada: "Acesso atualizado",
  ContaBloqueada: "Conta bloqueada",
  LinkAcessoGerado: "Link de acesso gerado",
  AcessoDefinido: "Senha definida",
  SenhaAlterada: "Senha alterada",
  GestorProvisionadoCLI: "Gestão de contas concedida",
  "AssinaturaEmpresa.CicloPagoRegistrado": "Ciclo pago da empresa registrado",
  "AssinaturaEmpresa.CicloPagoAnulado": "Ciclo pago da empresa anulado",
  "PropostaAtendimento.Criada": "Proposta de atendimento criada",
  "PropostaAtendimento.Revogada": "Proposta de atendimento revogada",
  "PropostaAtendimento.AceitaPeloCliente": "Proposta aceita pelo cliente",
  "PropostaAtendimento.RecusadaPeloCliente": "Proposta recusada pelo cliente",
  "PropostaAtendimento.Expirada": "Proposta de atendimento expirada",
  "PropostaAtendimento.Invalidada": "Proposta de atendimento invalidada",
  "SerieParticular.Criada": "Série particular criada",
  "AgendaParticular.PrazoAlterado": "Prazo da agenda particular alterado",
  "ClienteSemelhante.Detectado": "Possível cliente semelhante detectado",
  "ClienteSemelhante.PessoasDiferentes":
    "Clientes confirmados como pessoas diferentes",
  "ClienteSemelhante.Unificado": "Cadastros de clientes unificados",
  "ExcecaoAgenda.Proposta": "Proposta de exceção criada",
  "ExcecaoAgenda.AceitaProfissional": "Exceção aceita pelo profissional",
  "ExcecaoAgenda.AceitaEmpresa": "Exceção aceita pela empresa",
  "ExcecaoAgenda.Recusada": "Proposta de exceção recusada",
  "ExcecaoAgenda.Desistida": "Desistência da proposta de exceção",
  "ExcecaoAgenda.Expirada": "Proposta de exceção expirada",
  "ExcecaoAgenda.Invalidada": "Proposta de exceção invalidada",
  "ExcecaoAgenda.Efetivada": "Atendimento de exceção efetivado",
  "AgendamentoEmpresa.SimultaneidadeConfirmada":
    "Simultaneidade do cliente confirmada",
  "Comunicacao.DestinatarioCorrigido": "Destinatário da comunicação corrigido",
  "Comunicacao.ReenvioSolicitado": "Reenvio de comunicação solicitado",
  "Comunicacao.FalhaPersistente": "Falha persistente na comunicação",
  "TermosFinanceiros.Propostos": "Condição do vínculo proposta",
  "TermosFinanceiros.Aceitos": "Condição do vínculo aceita",
  "TermosFinanceiros.Recusados": "Condição do vínculo recusada",
  "TermosFinanceiros.Revogados": "Proposta de condição revogada",
  "ConviteEmpresa.Accepted": "Convite da empresa aceito",
  "ConviteEmpresa.Declined": "Convite da empresa recusado",
  "ConviteEmpresa.Revoked": "Convite da empresa revogado",
  "ConviteEmpresa.LinkRenovado": "Link do convite renovado",
  "AcordoEmpresa.AlteracaoProposta": "Alteração do acordo proposta",
  "AcordoEmpresa.AlteracaoAceita": "Alteração do acordo aceita",
  "AcordoEmpresa.AlteracaoRecusada": "Alteração do acordo recusada",
  "AcordoEmpresa.AlteracaoRevogada": "Alteração do acordo revogada",
  "AcordoEmpresa.AlteracaoInvalidadaPelaSaida":
    "Alteração invalidada pela saída",
};
export function auditActionLabel(
  action: string,
  fallback = "Alteração registrada",
) {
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
    : fallback;
}

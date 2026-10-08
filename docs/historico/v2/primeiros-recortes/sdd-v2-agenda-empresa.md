Fonte histórica: [a92f7ff / docs/sdd-v2-agenda-empresa.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/docs/sdd-v2-agenda-empresa.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# Recorte v2: agenda da empresa

**Documento histórico do primeiro recorte empresarial.** Foi integrado e publicado depois; suas referências à ausência de piloto/comunicação, à v1 e à remarcação direta não descrevem o contrato atual. Ver [API](../../../contratos/api.md), [proposta com aceite](../../../contratos/agenda/sdd-v2-propostas-atendimento.md) e [arquitetura](../../../../ARCHITECTURE.md).

## Comportamento implementado

- Um agendamento empresarial referencia empresa, cliente empresarial, serviço empresarial, profissional com vínculo ativo e espaço ativo da mesma empresa. A empresa precisa de assinatura ativa para criar ou remarcar; pode consultar, cancelar e registrar o resultado de atendimentos existentes mesmo depois da assinatura.
- A criação e a remarcação só aceitam o intervalo completo dentro de um período semanal de convite **aceito**, no espaço acordado. O profissional organiza os próprios horários; o proprietário ou quem tem `AgendaGerir` pode agendar para os profissionais da empresa. O profissional sem delegação só altera os próprios atendimentos.
- Proprietário e quem tem `AgendaCompletaLer` ou `AgendaGerir` veem toda a agenda empresarial, com filtros por profissional e espaço. Os demais membros veem só os próprios atendimentos. Nenhum dado de agenda particular ou de outra empresa entra na resposta.
- Nome, preço e duração do serviço ficam congelados no agendamento. Alterações posteriores do catálogo não reescrevem o histórico. A remarcação preserva esses valores e valida novamente intervalo, contrato e conflitos.
- Exclusões no PostgreSQL impedem dois atendimentos ativos do mesmo profissional ou no mesmo espaço, mesmo em requisições concorrentes. Cadeiras diferentes podem operar em paralelo. Na mesma empresa, o mesmo cliente também não pode ter horários sobrepostos por padrão. Se o proprietário habilitar a exceção, o operador precisa confirmar a simultaneidade em cada criação/remarcação conflitante; o evento é auditado. A exceção não remove a proteção de profissional ou espaço.
- O proprietário define se a exceção de cliente existe e o prazo de aviso de cancelamento de 0 a 168 horas (padrão 12). Cancelar libera o intervalo e classifica o ato como tardio ou regular; conclusão e falta são explícitas, sem registro automático de pagamento.

## Contratos HTTP

Todas as rotas exigem autenticação e contexto empresarial explícito.

| Método e rota | Acesso | Resultado |
| --- | --- | --- |
| `GET/PUT /api/v2/empresas/{id}/agenda/configuracao` | Leitura para membro; escrita só para proprietário | `allowCustomerOverlap`, `cancellationNoticeHours`. |
| `GET /api/v2/empresas/{id}/agendamentos?from=YYYY-MM-DD&to=YYYY-MM-DD` | Agenda completa por permissão; profissional apenas os seus | Inclui filtros opcionais `professionalId` e `spaceId`; intervalo máximo de 31 dias. |
| `GET /api/v2/empresas/{id}/agendamentos/{bookingId}` | Mesma visibilidade | Atendimento individual. |
| `POST /api/v2/empresas/{id}/agendamentos` | `AgendaGerir` ou próprio profissional | `customerId`, `serviceId`, `professionalId`, `spaceId`, `date`, `startTime`, `confirmSimultaneous` opcional. Retorna 201. |
| `PUT /api/v2/empresas/{id}/agendamentos/{bookingId}/reagendar` | Mesma regra de gestão | `date`, `startTime`, `confirmSimultaneous` opcional. |
| `PUT /api/v2/empresas/{id}/agendamentos/{bookingId}/cancelar` | Mesma regra de gestão | Cancela um atendimento agendado e audita. |
| `PUT /api/v2/empresas/{id}/agendamentos/{bookingId}/concluir` ou `/nao-compareceu` | Mesma regra de gestão | Registra resultado após o início do atendimento. |

IDs fora do escopo autorizado retornam 404. `FORA_DO_ACORDO`, `CLIENTE_OCUPADO`, `ASSINATURA_INATIVA`, `HORARIO_INDISPONIVEL` e `CONCORRENCIA_REPETIR` usam 409. O servidor é a autoridade; `confirmSimultaneous` só vale se a empresa permitir e houver conflito de cliente.

`CONCORRENCIA_REPETIR` também cobre falha de serialização e deadlock detectados pelo PostgreSQL durante a escrita; o operador precisa atualizar a agenda antes de tentar outra vez.

## Limites deste recorte

O [formulário empresarial](../../../contratos/agenda/sdd-v2-marcacao-empresa.md) cobre a criação inicial e o [calendário](sdd-v2-resultado-empresa.md) registra conclusão ou falta, mas ainda não há envio de e-mail, proposta/aceite do cliente, fechamento, recorrência, saída de vínculo, horário avulso fora do contrato nem alocação do próprio dono como profissional. Por isso, estas rotas ainda não formam um fluxo completo de atendimento ao cliente. As reservas do MVP continuam em outra tabela: antes de ativar a v2 para usuários reais, é obrigatório reconciliar os registros antigos e comprovar a proteção de conflitos entre os dois caminhos. A empresa criada pela API continua com assinatura inativa até existir o fluxo de cobrança. Não usar atualização manual do banco como ativação de produto.

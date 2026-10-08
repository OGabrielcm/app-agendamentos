Fonte histórica: [a92f7ff / docs/sdd-v2-agenda-particular.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/docs/sdd-v2-agenda-particular.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# SDD — agenda particular contextual, terceiro recorte 1B

**Documento histórico do primeiro recorte particular.** Foi integrado e publicado depois; suas referências à v1, à ausência de comunicação e ao `PUT .../reagendar` não descrevem a API atual. Contrato vigente: [API](../../../contratos/api.md), [proposta com aceite](../../../contratos/agenda/sdd-v2-propostas-atendimento.md) e [arquitetura](../../../../ARCHITECTURE.md).

## Propriedade, histórico e concorrência

`AgendamentosContextuais` exige exatamente um dono: pessoa na atuação particular ou empresa. Cada linha aponta cliente e serviço contextuais, profissional e, no futuro empresarial, espaço. A API deste recorte aceita somente a atuação particular e verifica que cliente e serviço pertencem à pessoa autenticada. Ela não copia nem atribui automaticamente reservas antigas. Contas que ainda possuem `PrestadorId` do MVP recebem 409 `RECONCILIACAO_LEGADO` ao tentar criar reserva particular v2, até que a ponte entre agendas seja ensaiada.

A reserva congela nome do serviço, preço e duração no momento da criação. Alterações posteriores no catálogo não mudam atendimentos existentes. Data e horas locais são convertidas para UTC no fuso configurado da agenda. O início deve ser futuro, em minuto exato e com término no mesmo dia; horas inexistentes ou ambíguas pelo horário de verão são rejeitadas. A coluna calculada `tstzrange` usa intervalo fechado no início e aberto no fim. Exclusões GiST impedem, sob concorrência, sobreposição do mesmo profissional ou espaço para estados não cancelados. A exclusão antiga do MVP continua intacta; a proteção entre as duas agendas ainda exige reconciliação antes de produção.

Conflitos de exclusão retornam 409 `HORARIO_INDISPONIVEL`. Se o PostgreSQL detectar falha de serialização ou deadlock durante a escrita, a API retorna 409 `CONCORRENCIA_REPETIR` para que o operador atualize a agenda e tente novamente; a transação não confirma uma reserva parcial.

## Operações e limite gratuito

`GET/POST /api/v2/particular/agendamentos`, `GET /{id}`, `PUT /{id}/reagendar`, `PUT /{id}/cancelar`, `PUT /{id}/concluir` e `PUT /{id}/nao-compareceu`. Listagem exige `from` e `to` e admite até 31 dias entre as datas. Criação recebe `customerId`, `serviceId`, `date` e `startTime`. Remarcação recebe nova data e hora inicial; mantém o preço e a duração originais. Todos os IDs são filtrados pelo dono particular e a resposta não inclui dados de outro contexto. Criação, remarcação, cancelamento, conclusão, falta e mudança da regra de cancelamento entram na auditoria sem nome, preço ou contato no texto do evento.

Cada pessoa é tratada como plano gratuito até existir um cadastro de assinatura individual. São permitidos 30 atendimentos particulares por mês da data do serviço. `Agendado`, `Concluido` e `NaoCompareceu` contam; `Cancelado` libera a vaga. Remarcar dentro do mês não conta duas vezes; ao mudar de mês, verifica o destino antes de mover. A contagem e a escrita ocorrem em transação serializável para impedir ultrapassagem sob corrida. Quando a futura assinatura paga existir, este cálculo deve ler o benefício efetivo, sem apagar reservas anteriores.

O atendimento não é concluído automaticamente. Concluir ou marcar falta exige que o horário tenha começado. O cancelamento do operador pode ocorrer até em cima da hora; sua classificação regular/tardia usa inicialmente 12 horas, configuráveis de 0 a 168 em `GET/PUT /api/v2/particular/agendamentos/configuracao`. O valor personalizado fica em `ConfiguracoesAgendaParticular`, sem alterar o schema antigo de usuários. O prazo classifica, não impede cancelar nem aplica multa. Estados finais não voltam a `Agendado` por estas rotas. Atualizações simultâneas de estado usam token de concorrência e conflito 409.

## Limites de entrega e critérios de revisão

Não há tela pública de agendamento v2 neste recorte. As rotas do backend são uma fundação de desenvolvimento e **não devem ser usadas em produção** antes de e-mail de confirmação, lembretes, links do cliente, notificações internas e calendário visual. Ainda faltam convite/vínculo com horários, reserva de espaço, bloqueio cruzado com período empresarial, agenda unificada, recorrência, plano pago, reconciliação de registros antigos e comunicação. O MVP publicado segue com as rotas/tabelas anteriores.

Verificação exigida: integração HTTP com PostgreSQL para isolamento e snapshot, restrição de horário sob corrida, classificação configurável de cancelamento, cota/remarcação e conta legada; teste de modelo sem migração pendente e CI completa. Migração aditiva não deve ser aplicada diretamente na base publicada; primeiro ensaiar com cópia e plano de retorno.

Fonte histórica: [a92f7ff / docs/sdd-v2-resultado-empresa.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/docs/sdd-v2-resultado-empresa.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# Recorte v2: resultado de atendimento empresarial

**Documento histórico do primeiro recorte de resultado empresarial.** O fluxo foi publicado e depois ganhou comunicação local e proposta de horário. Para o contrato atual, ver [API](../../../contratos/api.md) e [entrega de propostas](../../../evidencias/entrega-propostas-atendimento.md).

## Comportamento

- A API de listagem e detalhe empresarial acrescenta `canManage` a cada atendimento. A resposta é calculada conforme o usuário atual: proprietário ou membro com `AgendaGerir` pode agir em todos; profissional ativo sem essa função pode agir apenas nos próprios. Ter `AgendaCompletaLer` permite consultar, mas não agir nos atendimentos de colegas. A API continua validando a permissão em cada escrita; o campo apenas orienta a interface.
- O **Calendário v2** mostra **Concluir** e **Cliente não compareceu** somente em atendimento ainda agendado, já iniciado e gerenciável. Na agenda pessoal unificada, o profissional pode registrar o resultado dos próprios atendimentos particulares e empresariais. Na visão da empresa, a ação aparece conforme `canManage`.
- Antes de enviar, a pessoa confirma a ação. Concluir não presume pagamento; falta não registra recebimento. Em falha de resultado incerto, a tela recarrega a agenda e exige conferência antes de permitir nova tentativa.
- O mesmo componente de resultado serve aos dois contextos, apontando para a rota correspondente. A API de escrita já existente continua auditando a transição e rejeitando resultado antes do início ou após outra transição.

## Verificação e limites

Teste HTTP/PostgreSQL verifica o campo `canManage` para proprietário, atendente, profissional e leitura delegada, além da recusa de escrita indevida. Navegação automatizada confere que um atendimento empresarial somente de leitura não apresenta os botões e que um atendimento gerenciável pode registrar falta. Build e formatação são verificados na CI.

Pagamento permanece separado. Ainda faltam remarcação, cancelamento, comunicação com o cliente, recorrência e reconciliação com reservas da tabela antiga. Nenhuma tabela ou migração nova é necessária para este recorte.

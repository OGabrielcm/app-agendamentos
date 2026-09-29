# Saída do vínculo empresarial — recorte de mudanças v2

**Estado:** desenho em `feature/company-membership-exit`; não integrado nem publicado. Fonte: [regras aprovadas](regras-negocio-v2.md) §5.1. A publicação da alteração de horários `c4f7328` permanece pendente por [pausa do Railway](publicacao-acordo-horarios-pendente.md); este recorte usa seu código integrado como base, sem presumir que já esteja no ar.

## Resultado e limites

O profissional vinculado solicita sair da empresa e informa a data desejada. O proprietário vê a solicitação e aprova ou recusa; **sete dias sem resposta não encerram automaticamente o vínculo**. Após aprovação, novas reservas para esse profissional nessa empresa, inclusive séries e alternativas propostas, são barradas a partir da data aprovada (inclusive). Atendimentos empresariais futuros já confirmados nessa janela aparecem como pendências dinâmicas: a equipe pode cancelá-los ou propor remarcação/transferência com aceite do cliente, pelos fluxos existentes. O atendimento original permanece até a decisão do cliente. O vínculo só pode terminar quando chega a data aprovada e nenhuma reserva incompatível permanece. A empresa preserva histórico; o profissional perde acesso empresarial após o encerramento, mas sua atuação particular segue intacta.

**Execução inicial:** após aprovação, chegada da data e pendências zeradas, o worker da própria API conclui automaticamente o vínculo, em transação serializável. Esta foi a recomendação apresentada a Gabriel; uma preferência posterior por confirmação final do proprietário será reconciliada antes da integração. **Pedido sem resposta há sete dias nunca dispara saída automática.**

Termos financeiros, aluguel de espaço e acerto na saída geram pendência manual para o pacote financeiro; não calcular, cobrar nem perdoar valores por suposição. Nenhum e-mail externo é enviado neste recorte.

## Estado e invariantes

- Registrar cada pedido em `MembershipExitRequest`: vínculo, data desejada, estado (`Pending`, `Approved`, `Declined`, `Completed`), autor e instantes de solicitação/decisão/conclusão. Não sobrescrever pedidos anteriores; no máximo um pedido pendente ou aprovado por vínculo. Índices/FKs protegem consultas e histórico. A data usa o fuso da agenda. O dono não escolhe unilateralmente outra data nesse aceite: eventual contraproposta exige fluxo próprio.
- Pedido pendente não altera agenda, vínculo ou períodos. Resposta administrativa é transacional e auditada. Com mais de sete dias sem resposta, a interface indica análise manual pelo suporte; não há cron que aprove ou encerre por falta de resposta.
- Ao aprovar, consultar a data em uma política central no servidor. Opções de agenda escondem o profissional em dias bloqueados; criação, prévia e confirmação de série, proposta/aceite de mudança de atendimento revalidam o destino dentro da mesma transação serializável. Propostas pendentes que exigiriam o profissional depois da data (e alterações pendentes da escala) são invalidadas com auditoria, liberando sua reserva temporária; **nenhum atendimento confirmado** muda sozinho. Consulta, cancelamento, histórico e resolução de compromissos existentes continuam autorizados.
- A lista de impacto retorna somente atendimentos `Agendado` dessa empresa/profissional com `Date >= ApprovedExitDate`, sem expor compromissos particulares ou de outras empresas. Conclusão/ausência não entram porque só podem ser marcadas após o atendimento; cancelamento ou transferência aceita retiram o item. Proposta pendente de mudança **não** resolve o original.
- Na conclusão, marcar `VinculoEmpresa.Estado=Encerrado` e pedido `Completed` na mesma transação, após revalidar data e impacto vazio. Um worker com bloqueio de linha `SKIP LOCKED` processa apenas pedidos **aprovados** a cada minuto e audita a conclusão como automática. Propostas pendentes de escala são invalidadas para liberar a cadeira. Períodos deixam de bloquear agenda particular porque as leituras já exigem vínculo ativo. Remover permissões efetivas pelo estado, sem apagar seus registros ou reservas históricas; impedir que rotas empresariais ofereçam novos dados ao antigo membro.

## API e interface

- Rotas privadas em `/api/v2/empresas/{companyId}/saidas-vinculo`: profissional solicita `{desiredExitDate}` para seu vínculo ativo; proprietário lista pedidos da empresa e decide por ID; ambos consultam o pedido/impacto que lhes pertence. Respostas usam códigos existentes 400/403/404/409, sem nomes de clientes em mensagem de conflito.
- Em **Empresas**, o profissional vê a própria solicitação e sua data; o proprietário vê pedidos pendentes/aprovados, data, estado e atendimentos a resolver. A **Agenda** existente é o caminho para cancelar ou propor alternativa. A UI diferencia “solicitada”, “aprovada, pendências em resolução” e “encerrada”, trata carregamento, vazio, erro e requisição de resultado incerto.
- A tela informa que a aprovação bloqueia novas reservas, mas **não** cancela atendimentos nem libera a cadeira imediatamente. Após a data e a lista de impacto vazia, a conclusão ocorre sem novo clique; a equipe pode atualizar a tela para ver o estado `Completed`.

## Critérios de aceite

1. Só profissional do vínculo ativo solicita saída; só proprietário decide. Pedido repetido, data inválida, acesso cruzado e decisão concorrente não criam duplicidade nem alteram outra empresa. Recusa deixa vínculo/agenda intactos; sete dias sem resposta não fazem saída automática.
2. Após aprovação, data anterior continua permitida e data a partir da saída é recusada por opções, reserva, série e proposta/aceite, no servidor. Corrida entre aprovação e nova reserva não deixa confirmação posterior à data aprovada.
3. Reserva futura existente após a data aparece como pendência; cancelar ou transferir com aceite do cliente reduz a lista. Proposta ainda pendente não basta. O vínculo só termina após data e impacto vazio; acesso empresarial some, atuação particular e histórico persistem.
4. Migration ensaiada em backup restaurado, modelo EF sem drift, testes PostgreSQL/API e navegador/CI aprovados. Publicação interna exige versão conjunta de API/UI, smoke sintético no domínio, backup pós-publicação restaurado e monitor ativo. Não chamar o pacote completo de “Mudanças e resolução” concluído: ausência e fechamento ainda faltam.

# Preparação das fatias seguintes — correção, devolução e F2

07/10/2026, Dev #02. Maturidade: proposta para revisão posterior à primeira confirmação da PR #50; nenhuma destas operações implementada nesta PR. Consome o [contrato F1 v1.2](../contratos/financeiro/contrato-f1-recebimento-manual-2026-10-07.md), direitos v0.2 e captura v1 integrados na base `f56c94dafd2b0c6ad6466cf32d6d6f5c2df5e8b8`. Não concede direitos, não migra produção e não transforma ausência de dívida conhecida em zero.

## F1 seguinte: corrigir uma declaração equivocada

Gatilho: o usuário declarou recebido, mas o dinheiro não foi recebido. A operação registra um evento de correção com referência obrigatória ao recebimento original, motivo não vazio, autor e instante UTC, mais auditoria atômica. Não editar/apagar o recebimento, a captura, o preço ou o atendimento; não afirmar que houve devolução. A consulta precisa distinguir a declaração original de sua correção e conservar ambas após encerramento do vínculo/ciclo.

Proposta técnica a revisar: comando próprio por autor/chave, expectativa da versão do histórico e unicidade do efeito sobre o recebimento original. Concorrência de correção, devolução e reconfirmação deve ser validada sobre esse mesmo histórico serializado, com reconciliação de resposta incerta. Antes da escrita, mostrar cliente, serviço, valor, recebedor original e efeito proposto; motivo e ação explícitos.

Decisões consumidoras ainda necessárias: quem pode corrigir declaração de outro autor, quais direitos de resolução sobrevivem ao fim do ciclo/saída e como reconfirmar após correção sem alterar o fato original. O agregado CanCreateFinancialEntries não resolve essas decisões. F1 atual não oferece correção nem reconfirmação.

## F1 seguinte: devolver dinheiro realmente recebido

Gatilho distinto: dinheiro efetivamente recebido foi efetivamente devolvido. Evento próprio referencia o recebimento original e guarda motivo, autor, instante e evidência da declaração manual da devolução, com auditoria atômica. Correção de declaração não comprova devolução e não consome automaticamente um valor devolvido. Não afirmar liquidação de gateway.

Antes de implementar, contratar valor/limite permitido, eventual devolução parcial, titular/recebedor material e autorização de resolução após encerramento. A regra de recebimento integral não decide sozinha esses pontos. A consulta preserva recebimento, correções e devoluções, sem reescrever históricos. Reutilizar a proteção de comando incerto e a coordenação de revogação da F1 somente após revisão do contrato específico.

## F2 seguinte: despesa única

Recorte separado: despesa particular paga do próprio titular ou despesa empresarial no contexto autorizado, com valor BRL em centavos, data, categoria e descrição obrigatórios; comprovante opcional depende de contrato próprio de arquivo/armazenamento. Financeiro particular pago/benefício e permissão empresarial exata FinanceiroDespesasGerir são provas distintas; FinanceiroPagamentosConfirmar não concede gestão de despesas.

Proposta de estados a revisar: prevista e paga são fatos diferentes; despesa prevista não reduz saldo realizado. Nova coleção e eventos/auditoria terão inventário/FKs próprios, sem reutilizar atendimento ou preço de catálogo como origem fictícia. Confirmar formato de categoria/data, pagamento manual, alteração/correção, idempotência e consulta após expiração antes da migration. Sem despesas recorrentes, acertos, dashboards, saldo, exportação, estoque, impostos, preços/provedor ou cobrança real nesta fatia.

## Ponto de retomada

Após a primeira confirmação publicada, consultar novamente main efetiva e comentários gerais/reviews/linhas/CI da própria PR. Revisão, merge e fechamento ficam com o orquestrador; comentários não acordam este chat. Publicar contratos específicos antes de consumir as dependências das próximas PRs. Esta preparação não autoriza implementação de decisões pendentes nem resolve a política de retenção/exportação de outros consumidores.

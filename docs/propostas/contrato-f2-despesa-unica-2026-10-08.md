# Preparação contratual F2 — primeira despesa única

Versão **0.2**, 13/10/2026. Maturidade: proposta reconciliada com as regras aprovadas; **não habilita escrita enquanto as decisões de produto abaixo estiverem abertas**. Recorte desta entrega: uma despesa única. A recorrência semanal, quinzenal ou mensal está aprovada no produto e fica para outra fatia.

## Proveniência e dependências

A main consultada nesta retomada é `1de69afdc54674824ec46502759270a3a6813620`. Fontes normativas: [PRD v2](../../PRD-v2.md), blob `5da9333adf7aaacafeb354288590c6c6365bd205`; [regras aprovadas v2](../produto/regras-negocio-v2.md), blob `00cbe2511290218d8f7cb783220871d8640b8b12`, §§2.1, 5.1, 11.3 e 14.1; [direitos e planos v0.2](../contratos/financeiro/contrato-paralelo-financeiro-planos-2026-10-05.md), blob `b7a9afbee92e9c3c35145299b1516c0cd51fac34`; [termos monetários e snapshot v1](../contratos/financeiro/contrato-termos-monetarios-snapshot-2026-10-05.md), blob `4d206dc8a667c3f34c334085372a7fecadf76bce`.

A dependência produtora F1 é a PR #58, HEAD `29db2b6671a4065ecbef166812fdaba0624a6d75`; esse contrato não é presumido na main. Esta PR #61 deriva da #60, HEAD-base `a9adb69e40eed36bfb4eb2cf4f6e40d98a00e8b1`, encadeada à #58. A composição e atualização dessas bases ficam com o orquestrador. Os consumidores #59 (HEAD `6f0af8540e38d2a134edb30fee5ea3c6e02a000b`) e #62 (HEAD `1395bb0312fc6fa2f4c96add8458e5cf0518045c`) mantêm contratos próprios; nenhum deles concede direitos F2.

## Escopo e inventário existente

A fundação tem cinco coleções financeiras implementadas: SubscriptionPaidCycles, FinancialTermsVersions, FinancialTermsNotices, BookingFinancialSnapshots e ManualBookingReceipts. Não existe coleção, endpoint ou evento de despesa. Esses fatos não compõem livro-caixa e não demonstram saldo, dívida ou quitação igual a zero.

Esta fatia descreve uma despesa individual do profissional em seu financeiro pessoal pago. Não inclui recorrência, aluguel/comissão/acertos, reembolso, estorno, repasse, pagamento automático, dashboard, exportação/transferência, impostos, estoque, arquivo/comprovante armazenado ou cobrança de plano. Não reutilizar CustomerId, BookingId, snapshot ou FK de F1 como origem artificial. A confirmação F1 do profissional que recebe diretamente um atendimento empresarial usa financeiro pessoal pago — decisão já aprovada; ela não concede grant a terceiros nem decide novas ações de correção.

## Regras aprovadas

| Regra | Fonte e efeito |
| --- | --- |
| A despesa exige valor, data, categoria e descrição; comprovante é opcional. | Regras v2 §11.3. Os quatro campos não são candidatos opcionais. |
| O produto permite despesa única ou recorrente semanal, quinzenal ou mensal. | Regras v2 §11.3. Somente a despesa única está neste recorte. |
| Despesas previstas não reduzem saldo realizado; somente despesas pagas reduzem. | Regras v2 §11.3. O resultado é aprovado; o momento e a autoridade para marcar como paga ainda precisam de contrato. |
| O financeiro e lançamentos de despesas são benefício do plano pessoal pago; após downgrade, o histórico permanece consultável/exportável e novos lançamentos ficam bloqueados. | Regras v2 §2.1; direitos v0.2 também preservam consulta, resolução e exportação de dados existentes após fim do ciclo. |
| BRL em centavos. | Decisão explícita de Gabriel já aprovada para a fundação financeira. Não reabrir como pedido de autorização rotineiro. |
| Fatos ausentes e dívida desconhecida não significam zero. | Direitos v0.2; nenhum saldo ou dívida será calculado nesta fatia. |

A saída do vínculo empresarial preserva o histórico da empresa; o profissional perde acesso empresarial e conserva seus dados particulares (§5.1). Como §11.3 reúne despesas particulares e empresariais do próprio profissional no financeiro pessoal, a titularidade e o acesso pós-saída a uma despesa lançada com contexto empresarial precisam ser definidos sem reabrir a consulta/exportação pessoal já aprovada.

## Escolhas técnicas de contrato

Estas escolhas podem ser fechadas no contrato técnico sem nova aprovação de produto:

- Validar no servidor os quatro campos obrigatórios e os limites/formatos de entrada que forem definidos; comprovante deve continuar opcional.
- Persistir valores BRL como inteiros em centavos.
- Definir chave e reconciliação idempotente para repetição/resposta incerta, conflitos de concorrência e constraints de unicidade.
- Registrar autoria e instante; gravar lançamento e auditoria na mesma transação; definir FKs reais de contexto e titularidade sem fabricar uma origem de agenda.
- Escolher representação técnica para categoria/descrição e seus limites, preservando a exigência de ambos. Não inventar taxonomia de produto.
- Manter testes de persistência real e isolamento de contexto para a futura escrita.

Idempotência, validação, FKs, concorrência e auditoria transacional são decisões ordinárias do contrato de persistência, não pedidos novos de autorização.

## Decisões de produto indispensáveis antes de escrever

1. **Data e pagamento:** qual fato representa a data obrigatória (ocorrência, competência ou pagamento) e qual regra/ator muda uma despesa de prevista para paga? Somente o efeito de cada estado sobre saldo realizado está aprovado.
2. **Zero e valores negativos:** são aceitos para uma despesa? Não presumir regra de zero, sinal ou limite.
3. **Histórico com vínculo encerrado:** para uma despesa marcada com contexto empresarial, quem conserva consulta e resolução após a saída do profissional, considerando a fronteira já aprovada entre histórico da empresa e dados particulares do profissional? Não revogar por inferência a consulta/exportação do financeiro pessoal após downgrade.

## Perguntas essenciais F1 a manter separadas

A proposta F1 v0.2 descendente da #60 registra as perguntas ainda abertas: quem pode corrigir declaração própria ou de outra pessoa e quais direitos de resolução persistem para novas correções após fim de ciclo/vínculo; se uma declaração corrigida pode ser confirmada novamente e sob quais condições; se devolução pode ser parcial ou repetida e qual limite se aplica. O motivo e a auditoria da correção já são aprovados; idempotência e atomicidade são escolhas técnicas. A regra aprovada continua sendo que devolução só existe quando dinheiro realmente recebido foi devolvido.

## Gate da próxima entrega

A próxima fatia será uma única despesa não recorrente ou uma correção F1, somente depois do fechamento das decisões de produto que a afetam e do contrato produtor/consumidor aplicável. Terá persistência real, revisão e testes próprios antes de ampliar para recorrência, acertos ou dashboard. Sem escrita dependente das decisões abertas; sem migration de produção, preço/provedor, cobrança real ou mudança nas coleções consumidoras.

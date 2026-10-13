# Preparação contratual F1 — correção e devolução

Versão **0.2**, 13/10/2026. Maturidade: proposta reconciliada com regras aprovadas; **nenhuma nova escrita, permissão, coleção ou migration autorizada por este documento**. Esta cópia descendente corrige a preparação publicada pela PR #60 e será entregue pela ponta #61, sem alterar o branch-base da #60. A PR #61 permanece encadeada à #60 e à #58; atualização de base e integração pertencem ao orquestrador.

## Proveniência

- Regras aprovadas v2, main `1de69afdc54674824ec46502759270a3a6813620`, blob `00cbe2511290218d8f7cb783220871d8640b8b12`, §§2.1, 11.1 e 14.1.
- Contrato F1 v1.2 e coleção integrada na main consultada; PR #50 integrada em `3007222d32818d74f6fde9dac500005ead930465`.
- Contrato produtor financeiro para consumidores: PR #58, HEAD `29db2b6671a4065ecbef166812fdaba0624a6d75`; o contrato descreve referências, FKs, snapshots, autoria e limites efetivamente implementados. Não presumir a PR #58 na main.
- Proposta anterior: PR #60 HEAD `a9adb69e40eed36bfb4eb2cf4f6e40d98a00e8b1`; correção documental publicada como descendente na PR #61.

## Escopo e fatos existentes

F1 registra uma declaração manual positiva de recebimento integral após o atendimento concluído. Não há coleção nem endpoint de correção, devolução ou reconfirmação. A ausência dessas coleções não significa dívida zero.

O produtor #58 inventaria cinco coleções financeiras existentes. ManualBookingReceipts é a única com FK direta CustomerId → ClientesContextuais.Id; BookingId referencia o atendimento e BookingFinancialSnapshots. As FKs são Restrict. Recebimento, snapshot, CustomerId, CustomerName, valor/preço capturado, autoria e versão de termos são fontes históricas. A aplicação não oferece atualização/exclusão do recebimento e a migration protege referências; não se afirma impossibilidade de escrita SQL administrativa externa à aplicação. Não reatribuir recebimentos nem snapshots durante unificação, saída ou correção.

## Regras aprovadas e limites existentes

| Regra ou limite | Fonte e efeito |
| --- | --- |
| Pagamento do cliente é integral e posterior ao atendimento; quem recebeu confirma, e atendente somente com permissão financeira delegada. | Regras v2 §11.1. A confirmação direta do profissional empresarial usa financeiro pessoal pago, decisão já aprovada. |
| Marcação incorreta como paga é desfeita com motivo e auditoria. | Regras v2 §11.1. Motivo e auditoria não estão pendentes. |
| Devolução só existe quando dinheiro realmente recebido foi devolvido. | Regras v2 §11.1. Não transformar correção de declaração em prova de devolução ou de pagamento externo. |
| Recebimento/snapshot e referências capturadas não são editados ou apagados para representar ação posterior. | Contrato F1 v1.2, implementação integrada e produtor #58; preservar fatos originais e sua ligação via FK. |
| Consulta/resolução de dados existentes após fim do ciclo/vínculo conserva a matriz F1 e credencial válida; revogação da credencial não mantém acesso. | Contrato F1 v1.2 e direitos v0.2. Isso não concede direito de gravar uma nova correção ou devolução. |
| BRL em centavos, idempotência de comando e autoria/auditoria transacional. | BRL está aprovado; idempotência e atomicidade são escolhas do contrato técnico e não exigem autorização rotineira. |

## Escolhas técnicas para o contrato

A proposta pode especificar evento posterior append-only ligado por FK ao recebimento original, autoria e instante UTC, motivo de correção, chave de idempotência/conciliação, constraints concorrentes e gravação do evento/auditoria na mesma transação. Os campos imutáveis do recebimento e snapshot permanecem intactos. A consulta apresenta a declaração original e eventos posteriores autorizados separadamente. Essas são escolhas de integridade e persistência, não novas decisões de produto.

## Decisões de produto indispensáveis antes da escrita

1. **Autoridade e direitos de resolução:** quem pode corrigir a própria declaração e a de outra pessoa em cada modalidade (particular, caixa empresarial ou recebimento direto)? Quais ações novas permanecem disponíveis após fim do ciclo/vínculo, e para quais papéis? A decisão aprovada para o recebimento direto — financeiro pessoal pago do profissional — não responde autorização de correção/devolução.
2. **Reconfirmação:** depois de desmarcar uma confirmação incorreta, pode existir uma nova confirmação para o mesmo atendimento? Quem pode fazê-la e sob quais condições, preservando a declaração corrigida?
3. **Parcialidade e limites da devolução:** devoluções somente são registradas após dinheiro retornar. Podem ser parciais ou múltiplas? Qual limite total e vínculo com o recebimento original se aplica?

## Gate de implementação futura

Resolver apenas as perguntas aplicáveis à fatia escolhida e publicar o contrato correspondente antes da escrita. Demonstrar persistência real, FKs, autoria, auditoria transacional, idempotência/concorrência, imutabilidade do recebimento/snapshot e consulta/resolução segundo os direitos aprovados. A revisão e testes próprios precedem expansão para outros fluxos. Sem endpoint, entidade, grant, migration de produção, preço/provedor, confirmação externa ou pagamento automatizado nesta proposta.

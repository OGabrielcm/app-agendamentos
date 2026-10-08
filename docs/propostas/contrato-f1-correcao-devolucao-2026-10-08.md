# Preparação contratual F1 — correção e devolução

Versão **0.1**, 08/10/2026. Maturidade: proposta de contrato para revisão; **nenhuma escrita, permissão, coleção ou migration autorizada**. Esta fatia depende da PR #58, HEAD `29db2b6671a4065ecbef166812fdaba0624a6d75`, ainda aberta, que inventaria referências F1 reais para consumidores. Fonte funcional: contrato F1 v1.2, blob `cfd3a94ec0ef82a255e40549e75dead8ad72825d`, já integrado na main `1de69afdc54674824ec46502759270a3a6813620`. Não editar a proposta histórica de 07/10; este documento separa preparação revisável de decisão implementável.

## Escopo e fatos existentes

F1 atual registra uma declaração manual positiva de recebimento integral para atendimento concluído. O recebimento e o snapshot são registros históricos; a API não os atualiza/exclui e a FK protege referências. Não há coleção ou fluxo de correção, devolução ou reconfirmação. A ausência dessas coleções não significa dívida zero.

O contrato F1 atual preserva consulta/resolução autorizada do recebimento após encerramento do ciclo/vínculo, sem manter credencial revogada. Isso não define novos direitos para eventos futuros. O inventário F1 observa apenas cinco coleções já implementadas; nenhum saldo, dívida calculada, despesa ou devolução é persistido.

## Limites aprovados ou já contratados

| Limite | Fonte e efeito |
| --- | --- |
| Não editar nem apagar recebimento, captura, preço ou atendimento para representar uma correção posterior. | F1 v1.2 e implementação integrada; a história original permanece distinguível. |
| Uma declaração incorreta e uma devolução de dinheiro são fatos diferentes. | Limite já registrado na preparação financeira de 07/10; corrigir a declaração não comprova transferência de dinheiro. |
| Consulta e resolução histórica seguem o contrato F1 mesmo após fim de ciclo/vínculo; credencial revogada não conserva acesso. | F1 v1.2; não transfere essa autorização para novas ações. |
| Desconhecido não equivale a zero, quitação ou prova de ausência de obrigação. | Contrato financeiro v0.2 e instrução vigente. |
| Nenhum gateway/provedor, confirmação externa, cobrança automática, migration ou escrita de produção é parte deste recorte. | Limite operacional deste trabalho. |

Esta tabela registra limites preexistentes; não escolhe o ator, valor ou direito de uma futura correção/devolução.

## Proposta técnica para revisão — sem aprovação de negócio

Uma correção deve ser um fato novo que referencia o recebimento original e informa que a declaração de recebimento foi corrigida. A devolução deve ser outro fato, que só pode ser registrada quando o dinheiro tiver realmente voltado ao pagador. Cada fato futuro deve conservar autor e instante UTC, e ser consultável junto da origem sem alterar o recebimento nem o snapshot.

Como candidata de implementação, revisar evento append-only com referência restrita ao recebimento, autoria/instante/motivo, auditoria na mesma transação e chave de comando para reconciliar resposta incerta. Essa lista não fixa nomes de campos, obrigatoriedade de motivo, unicidade, cardinalidade, sequência, permissões ou esquema. Concorrência entre correção, devolução e eventual nova confirmação precisa ser especificada sobre o mesmo histórico antes de escolher constraints.

O resultado de consulta precisará mostrar separadamente a declaração original e os eventos posteriores que o ator pode ler. Não derivar saldo ou dívida automaticamente, não transformar correção em valor negativo e não apresentar uma devolução como prova de gateway. A resolução futura deve continuar possível após encerramento segundo uma matriz de leitura explícita, sem reabrir escrita automaticamente.

## Decisões pendentes antes de escrita

1. Quem pode corrigir a própria declaração e quem pode corrigir uma declaração feita por outra pessoa? A modalidade particular, caixa empresarial ou recebimento direto profissional não ganha direito por inferência.
2. Qual função/grant e qual prova de plano autorizam correção e devolução em cada modalidade? `CanCreateFinancialEntries`, `FinanceiroPagamentosConfirmar`, autoria de auditoria e gestão de clientes não bastam sem contrato explícito.
3. Quais direitos de leitura, reconciliação e resolução persistem após saída, expiração e revogação de vínculo/credencial, e quais deixam de existir?
4. A correção permite nova declaração de recebimento para o mesmo atendimento? Em que condição e com que vínculo ao original? O estado atual, com uma confirmação por atendimento, não responde.
5. A devolução é sempre integral ou pode ser parcial? Qual valor é admissível, quem é o recebedor material elegível e como registrar mais de uma devolução? **Não definido.**
6. Quais evidências, motivo, confirmação humana e autoria são necessários para cada ação? Não presumir comprovante ou integração externa.
7. Qual unicidade/idempotência vale por autor, comando e evento? Como disputa concorrente é resolvida e como uma resposta incerta é reconciliada?
8. Como casos com preço capturado zero são tratados? Permanecem bloqueados até decisão específica; não inferir recebimento, correção ou devolução de valor zero.

## Gate técnico para futura implementação

Depois de resolver e aprovar essas decisões, publicar contrato específico antes de escrever. A implementação deve demonstrar persistência real em PostgreSQL, FKs e auditoria atômica, imutabilidade do recebimento/snapshot, isolamento entre modalidades, direitos e revogações, concorrência/idempotência e consulta/resolução após término. Cobrir declaração corrigida sem devolução, devolução sem correção da declaração e os casos permitidos de reconfirmação. A suíte deve provar o armazenamento e os efeitos observáveis; mocks não substituem banco.

Esta PR é somente documental. Não cria endpoint, entidade, teste de aplicação, direito novo ou migration. Integração/merge pertence ao orquestrador; produção permanece fora de autorização.

# Preparação contratual F2 — primeira despesa única

Versão **0.1**, 08/10/2026. Maturidade: proposta de produto/contrato para revisão; **sem escrita autorizada**. Recorte estrito de uma despesa individual, não recorrente. Esta PR deriva da PR #60 e, por ela, da PR #58; os contratos F1/consumidor permanecem dependências documentais abertas. Fontes consultadas na main `1de69afdc54674824ec46502759270a3a6813620`: direitos/planos v0.2 (blob `b7a9afbee92e9c3c35145299b1516c0cd51fac34`), termos/snapshot v1 (blob `4d206dc8a667c3f34c334085372a7fecadf76bce`) e contrato produtor F1 na PR #58 HEAD `29db2b6671a4065ecbef166812fdaba0624a6d75`.

## Escopo e registro atual

A base tem ciclos pagos, versões de termos, avisos, snapshots e recebimentos manuais. Não tem coleção, endpoint ou evento de despesa. As cinco coleções existentes não compõem um livro-caixa e não autorizam inferir saldo, despesa igual a zero, dívida ou quitação.

O único recorte preparado aqui é uma entrada de despesa individual e isolada. Não inclui recorrência, aluguel/comissão/acertos por calendário, reembolso, estorno, repasse, pagamento automático, dashboard, exportação/transferência, impostos, estoque, anexos/arquivo ou cobrança de plano. Não reutilizar CustomerId, BookingId, snapshot ou FK de F1 como origem artificial.

## Fatos e limites aprovados

| Fato | Limite |
| --- | --- |
| Se um valor monetário for contratado, sua representação geral segue BRL em centavos. | Isso não define faixa, sinal permitido ou regra de valor zero. |
| O contrato de direitos separa criação financeira, leitura de histórico, exportação e relatório pago. | Nenhuma dessas capacidades, sozinha, concede uma permissão F2 ainda não contratada. |
| O nome `FinanceiroDespesasGerir` aparece entre direitos/grants existentes. | A existência do identificador não decide contexto, titular, ciclo, concessão, leitura, criação ou resolução no escopo desta despesa. |
| O benefício financeiro pessoal pago e a regra aprovada para recebimento direto profissional referem-se às capacidades e ao caso F1 já definidos. | Não os propagar para despesa pessoal ou empresarial sem decisão explícita. |
| A ausência de evento de despesa ou de obrigação conhecida não é prova de saldo/dívida zero. | Não calcular nem expor balanço nesta fatia. |

As aprovações existentes não respondem qual ator pode registrar ou consultar uma despesa. Não inferir direito de agenda, cliente, auditoria, exportação, `CanCreateFinancialEntries` ou `FinanceiroPagamentosConfirmar`.

## Decisões pendentes antes da escrita

1. **Quem registra e em qual contexto?** Definir particular/empresa, titular financeiro, origem e se há uma ou mais modalidades. Definir direito/grant pago exato para leitura, criação, resolução e acesso após encerramento. Sem concessão por inferência.
2. **Qual fato está sendo registrado?** Decidir se a entrada representa valor efetivamente incorrido, planejado ou outro estado. Não chamar previsão de pagamento realizado nem deduzir saldo por lançamento.
3. **Faixa e moeda do valor:** centavos BRL são a representação aprovada; aceitação de zero, sinal, limites e restrições seguem pendentes. Nenhum formulário ou endpoint deve gravar caso que dependa dessas decisões.
4. **Data:** definir se representa ocorrência, competência ou pagamento, timezone/fuso de apresentação e se correção de data é permitida.
5. **Descrição/categoria:** decidir taxonomia controlada ou texto livre, campos obrigatórios, limites e forma de revisão. Não inventar categorias nem preço.
6. **Evidência:** decidir se há comprovante, que dado é guardado, armazenamento/retenção/escopo, e quem pode ler. Anexo não existe por este contrato.
7. **Correção, cancelamento ou duplicidade:** definir se são novos eventos ou alteração, motivo/autoria, efeitos e preservação histórica. Nenhuma edição/estorno está aprovada.
8. **Idempotência e concorrência:** definir chave, resposta incerta, conflito e ação duplicada antes de escrever; não copiar automaticamente o desenho de F1.
9. **Histórico e fim de acesso:** definir leitura/resolução após expiração/saída/revogação, mantendo prova e retenção conforme os contratos consumidores. Direitos de F1 não se estendem à F2 por analogia.
10. **Preço ou fornecedor do produto:** não definido. Sem preço, provedor, cobrança, gasto operacional ou serviço externo.

## Candidato de contrato para revisão

Uma futura escrita precisará identificar a pessoa autora, o contexto/titular autorizado e o evento de despesa sem tomar o cliente, serviço ou atendimento da agenda como origem. Candidatos de dados — valor, data, categoria, descrição e status — permanecem campos a decidir; nenhum é, nesta proposta, obrigatório por regra aprovada. Evidência de pagamento e evidência documental são assuntos separados.

Se aprovada, a persistência deve preservar o evento e autoria, usar relações e constraints próprias do F2 e ligar evento/auditoria na mesma transação. O inventário de privacidade/exportação deve listar a coleção real, FKs, autoria, retenção e leituras autorizadas antes de qualquer consumidor integrar dados. Contratos M2/M3, transferência, inventários/exportação e retenção conservam suas próprias decisões.

## Gate para implementação futura

Antes de criar escrita: resolução registrada das pendências aplicáveis, contrato de direitos próprio, revisão dos consumidores de privacidade, schema/API/estados e requisitos de auditoria publicados. Depois: persistência real em PostgreSQL em ambiente descartável, migration local revisada, constraints, testes de autorização/contexto, idempotência, concorrência e auditoria/rollback conforme decisões aprovadas. Demonstrar leitura e resolução com ciclo/vínculo encerrado sem quebrar retenção ou ampliar acesso. Testes exclusivamente em memória não provam gravação.

Esta PR só publica pendências e limites. Não cria endpoint, entidade, teste de aplicação, grant, preço, provedor, migration, dado real ou integração de pagamento. Merge e fechamento permanecem com o orquestrador.

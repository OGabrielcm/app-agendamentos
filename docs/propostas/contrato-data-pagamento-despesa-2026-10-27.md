# Data do pagamento da despesa particular — proposta v1.0

27/10/2026. Maturidade: **proposta aprovada por Gabriel, aguardando revisão Codex**; implementação em branch própria (`feat/despesa-data-pagamento-2026-10-27`), sem merge antes da revisão. Revisão 1 (27/10): migration passou a não preencher pagamentos antigos, para não tocar fatos imutáveis nem depender de fuso fixo no SQL. Decisões de Gabriel (27/10): pagamento antes da ocorrência é permitido; "Já foi paga?" vem com Sim por padrão; contrato passa por revisão Codex. Base: main `db5f88d`. Estende o [contrato F2 v0.3](../contratos/financeiro/contrato-f2-despesa-unica-2026-10-14-v0.3.md). Origem: pedido de Gabriel de 27/10 para o modal "Registrar despesa" perguntar se a despesa já foi paga.

## 1. Problema

Hoje o pagamento da despesa só guarda `PaidAtUtc`, o instante do servidor no clique de "Marcar como paga". O Balanço do Financeiro (modo profissional) conta a despesa pela data do pagamento. Quem lança depois do fato cai no período errado: uma despesa de 28/10 lançada e marcada paga em 02/11 sai do balanço de outubro e entra no de novembro. Fazer "criar + marcar paga" em duas chamadas na tela repetiria o problema e abriria uma janela em que a despesa existe como prevista.

## 2. Proposta

Separar a data de negócio do instante de auditoria, como já é feito com `OccurrenceDate` × `CreatedAtUtc`.

| Item | Mudança |
| --- | --- |
| `PersonalExpensePayments.PaidOn` | Coluna nova `date`, anulável: dia em que o titular pagou. Todo pagamento novo grava a data; pagamentos anteriores ficam nulos e a leitura usa o dia local de `PaidAtUtc` no fuso da agenda (`Agenda:TimeZoneId`). `PaidAtUtc` continua como instante causal do servidor (auditoria, ordem), sem mudança. |
| Criação | `CreatePersonalExpenseInput` ganha `paidOn` opcional. Com `paidOn`, a despesa e o pagamento nascem na **mesma transação e no mesmo comando** (o pagamento usa a mesma `commandId`): duas linhas, dois eventos de auditoria com o mesmo instante, resposta já `Paid`. Sem `paidOn`, nada muda (`Planned`). |
| Marcar paga | `MarkPersonalExpensePaidInput` ganha `paidOn` opcional; ausente vale o dia de hoje no fuso do titular (comportamento atual). |
| DTO | `PersonalExpenseDto` ganha `paidOn` (nulo em `Planned`). `paidAtUtc` permanece. |
| Validação | `paidOn` entre `2000-01-01` e `2099-12-31` (400 genérico fora disso) e não depois de hoje no fuso da agenda (400 `EXPENSE_PAID_ON_INVALID`). Pagar antes da ocorrência é permitido (adiantamento de aluguel, por exemplo). |
| Idempotência | Na criação, `paidOn` entra no payload comparado: mesma chave com `paidOn` diferente ou ausente responde 409. Em marcar paga, `paidOn` informado e diferente do gravado responde 409; replay sem `paidOn` devolve o fato. O replay de uma criação paga devolve `Paid`, já previsto no F2 v0.3. |
| Migration | Aditiva: coluna anulável com CHECK de faixa. Não atualiza pagamentos existentes, então os gatilhos de imutabilidade continuam intactos. O `Down` é recusado quando já existe `PaidOn` gravado. |

Os fatos continuam imutáveis: não há edição de `paidOn` depois de pago.

## 3. Interface (mesma entrega)

- Modal "Registrar despesa": pergunta "Já foi paga?" (Sim/Não, padrão Sim) e, com Sim, campo "Paga em" pré-preenchido com a data da despesa. Um único envio.
- "Marcar como paga": a confirmação ganha o campo "Paga em", padrão hoje.
- Balanço e "Despesas pagas" passam a usar `paidOn` em vez do dia de `paidAtUtc`. A lista mostra "Paga em 28 out.".
- Modo antigo (`FinancePlansPage`) segue funcionando sem enviar `paidOn`.

## 4. Critérios de aceite

1. PostgreSQL real: criação com `paidOn` grava despesa e pagamento juntos ou nada (falha forçada na auditoria não deixa linha); criação sem `paidOn` continua `Planned`; marcar paga com e sem `paidOn`.
2. `paidOn` futuro, fora da faixa ou mal formado responde 400; mesma chave com `paidOn` diferente responde 409; replay idêntico devolve a mesma resposta e um evento por fato.
3. Fuso: "hoje" perto da meia-noite em UTC−3 aceita o dia local e recusa o seguinte.
4. Migration aditiva sem UPDATE em pagamento; pagamento antigo (`PaidOn` nulo) lido com o dia local de `PaidAtUtc`; `Down` recusado com `PaidOn` gravado.
5. Interface: modal com "Já foi paga?" envia uma vez; Balanço de outubro conta a despesa de 28/10 paga em 28/10 mesmo lançada em novembro; jornadas mockadas e o roteiro do Financeiro passam nos dois temas.

## 5. Fora deste recorte

Edição ou estorno de pagamento, pagamento parcial, recorrência e anexos. Tamanho estimado: cerca de 1 dia mais revisão; risco moderado por tocar idempotência e fatos financeiros.

# F1 — forma de pagamento, desconto, chave Pix e resumo financeiro — proposta v1.3

21/10/2026. Maturidade: **proposta para revisão do Codex**, com implementação na mesma PR. Base: main `02c03f2`. Consome o [contrato F1 v1.2](../contratos/financeiro/contrato-f1-recebimento-manual-2026-10-07.md) sem reescrevê-lo, o [ADR-79](../../ADR.md#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) (só profissional autônomo; dinheiro exige contrato e revisão Codex) e o [protótipo do Financeiro](https://claude.ai/artifact/TwpjcHt6RoN93y2y3AHf7N).

## Decisões de Gabriel consumidas — 21/10/2026

1. O modelo estende o F1, sem tabela nova de pagamento.
2. O Financeiro continua **no plano pago**. No plano gratuito, a página mostra a oferta do plano. A regra atual de direito (`PERSONAL_FINANCIAL_RIGHT_REQUIRED`) não muda.
3. Chave Pix do profissional, editada em Minha conta.
4. Um endpoint de resumo para a página Financeiro.
5. Fora: cobrança online, sinal, taxa de falta, comissão, despesas, nota fiscal e exportação.

## 1. Recebimento: forma de pagamento e desconto

Duas colunas novas em `ManualBookingReceipts`:

| Coluna | Tipo | Regra |
| --- | --- | --- |
| `PaymentMethod` | varchar(20), anulável | `Pix`, `Credito`, `Debito` ou `Dinheiro`. Nulo só quando o cliente da API não informa (recebimentos antigos e a tela empresarial congelada). Exibido como "Não informado". |
| `DiscountCents` | bigint, padrão 0 | `0 <= DiscountCents < PriceCents`. O total recebido nunca é zero; preço zero continua decisão aberta do F1. |

- Valor recebido = `PriceCents - DiscountCents`, calculado, sem coluna.
- A data do pagamento continua sendo `ConfirmedAtUtc`. Troco é cálculo de tela e não é gravado.
- `ConfirmManualBookingReceiptInput` ganha `paymentMethod` e `discountCents`, ambos opcionais, para não quebrar clientes existentes. Valor fora do domínio responde 400.
- O replay idempotente compara também forma e desconto. Diferença responde 409 `RECEIPT_COMMAND_MISMATCH`, sem gravação.
- `ManualBookingReceiptDto` acrescenta `paymentMethod`, `discountCents` e `receivedCents`.
- O recebimento continua imutável. A migration só acrescenta colunas, com `DEFAULT 0` e sem reescrever linhas. O `Down` é recusado quando houver recebimento com forma ou desconto informados.
- Auditoria, transação Serializable, direito pago, captura de preço e status `Concluido` continuam iguais ao v1.2.

## 2. Chave Pix do profissional

Tabela `ProfessionalPaymentSettings`: `UserId` (PK e FK Restrict para `AspNetUsers`), `PixKey` varchar(77) e `UpdatedAtUtc`. Fica separada da entidade de identidade, para não tocar a área de autenticação.

- `GET /api/v2/financeiro/chave-pix` devolve `{pixKey}` do próprio usuário (`null` quando não há).
- `PUT /api/v2/financeiro/chave-pix` com `{pixKey}`: texto de 1 a 77 caracteres sem espaço nas pontas, ou `null` para apagar. Cria ou atualiza só a própria linha. Não gera evento na auditoria global, que o administrador vê; mesmo cuidado de privacidade da F2. Corrida na primeira gravação responde 409 `CHAVE_PIX_CONCORRENTE`.
- Não valida formato de CPF, CNPJ, e-mail, telefone ou chave aleatória; o profissional é responsável pelo valor.
- Dado pessoal: entra no inventário e na exportação pessoal quando o pacote de privacidade incluir esta coleção. Até lá, aparece só para o próprio titular.

## 3. Resumo financeiro do profissional

`GET /api/v2/financeiro/resumo?from=YYYY-MM-DD&to=YYYY-MM-DD`, autenticado, só contexto particular do próprio usuário, intervalo de até 31 dias (limite retirado pela [ADR-91](../../ADR.md#adr-91--período-personalizado-do-financeiro-sem-limite-de-31-dias); vale qualquer intervalo entre 2000 e 2099), no fuso da agenda. Leitura `RepeatableRead`, somente leitura, `no-store`. Disponível também no plano gratuito, porque o histórico continua consultável; a tela decide quando mostrar a oferta.

| Campo | Definição |
| --- | --- |
| `received` | Recebimentos com `ConfirmedAtUtc` no intervalo: soma de `receivedCents` e quantidade |
| `receivable` | **Todos** os atendimentos `Concluido` sem recebimento, sem filtro de período: soma do preço capturado e quantidade |
| `scheduled` | Atendimentos `Agendado` com data no intervalo |
| `missed` | Atendimentos `NaoCompareceu` com data no intervalo |
| `byMethod` | `received` por forma, incluindo `NaoInformado` |
| `byDay` | `received` por dia do intervalo |
| `receivables` | Lista de `receivable`, do mais antigo para o mais recente, com cliente, celular, serviço, data, hora e preço |
| `movements` | Atendimentos do intervalo e todos os `receivable`, com status `Pago`, `AReceber`, `Agendado` ou `Faltou`, forma, desconto e valor |

Atendimento sem preço capturado (`LegacyUnknown`) aparece com `priceCents: null` e fica fora das somas. Cancelados não entram.

## 4. Interface (PR própria, Claude)

Página **Financeiro** no modo profissional, entre Clientes e Minha conta, seguindo o protótipo: período (Hoje, Semana, Mês), os 4 números, lista A receber com "Registrar pagamento" e "Cobrar no WhatsApp", recebido por forma, recebido por dia (Semana e Mês), movimentações com filtros e painel lateral de pagamento (atendimento, forma, desconto, chave Pix, troco e total). Atendimento passado ainda `Agendado` pode ser concluído e pago no mesmo painel: a interface chama o resultado existente e depois a confirmação. Campo Chave Pix em Minha conta.

## 5. Critérios de aceite

1. PostgreSQL real: confirmação com forma e desconto grava e devolve `receivedCents`; desconto igual ou maior que o preço responde 400; forma inválida responde 400; replay com forma ou desconto diferentes responde 409 sem gravar; confirmação sem os campos novos continua funcionando.
2. A migration é aditiva; linhas antigas ficam com forma nula e desconto 0; o `Down` é recusado com dados novos.
3. Chave Pix: só o próprio titular lê e grava; limite de 77 caracteres; `null` apaga.
4. Resumo: somas por período, forma e dia batem com os recebimentos; A receber ignora o período; cancelados ficam fora; sem preço capturado fica fora das somas; outro usuário não vê nada.
5. A interface com a flag desligada não muda; as jornadas com mocks continuam passando.

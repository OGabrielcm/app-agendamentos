# Tela de planos e contratação manual — proposta de contrato v0.1

19/10/2026. Maturidade: **proposta para revisão, sem implementação**. Base consultada: main `f84ea99`. Assunto financeiro e de permissões: exige contrato antes do código ([ADR-72](../../ADR.md#adr-72--ritmo-de-entrega-proporcional-ao-risco)) e revisão Codex. Esta proposta registra os valores aprovados por Gabriel, não integra gateway e não altera produção. O registro das decisões no ADR e nas regras de produto fica com o Codex, que compõe essa memória.

## Decisões de Gabriel consumidas — 19/10/2026

1. A tela de planos mostra **preços definidos por Gabriel**, mensais: plano pessoal pago R$ 50,00; empresa com 5 espaços R$ 150,00; com 10 espaços R$ 300,00; com 20 espaços R$ 500,00.
2. Nesta versão, só existe a periodicidade **mensal**.
3. Prazo de liberação: o plano é liberado em **até 1 dia útil após o pagamento**. É o prazo que o administrador tem para registrar o ciclo, e o trecho de pagamento mostra esse prazo.
4. A contratação começa **manual**: a pessoa pede pelo app, paga fora dele e o administrador global registra o ciclo pago.
5. O registro aberto foi aprovado para qualquer pessoa, em contrato próprio. Esta proposta não depende dele.
6. E-mail real, verificação e recuperação estão na [proposta da PR #96](https://github.com/OGabrielcm/app-agendamentos/pull/96). Esta proposta não depende de e-mail.

## Ponto de partida

Fatos do código e dos contratos vigentes que este desenho reutiliza:

- [Regras v2 §2](../produto/regras-negocio-v2.md#2-contas-planos-e-contexto): plano gratuito com 30 agendamentos particulares por mês, contados pelo mês do atendimento; plano pessoal pago libera financeiro pessoal; empresa sempre paga, com faixas de 5, 10 e 20 espaços; o plano empresarial inclui o financeiro pessoal do proprietário. §3.1: o empreendedor administra a assinatura. §12: upgrade, downgrade e proporcionalidade já aprovados para cobrança.
- [Financeiro e planos v0.2](../contratos/financeiro/contrato-paralelo-financeiro-planos-2026-10-05.md): `GET /api/v2/particular/direitos` e `GET /api/v2/empresas/{companyId}/direitos` devolvem estado (`Free`, `Paid`, `AdministrativePilot`, `Unverified`, `Inactive`, `Expired`, `NeedsSpaceSelection`), ciclo vigente, limites e capacidades. `debtState` continua `Unknown`.
- `PlanEntitlementService.FreeMonthlyBookingLimit = 30`. `ContextBookingService` e `BookingChangeProposalService` aplicam a cota. O DTO devolve o limite, mas **não devolve quanto já foi usado** no mês.
- `SubscriptionPaidCycles` aceita titular pessoal ou empresa (`CK_PaidCycle_Context`), com exclusão PostgreSQL contra sobreposição no mesmo contexto. O filtro global `AnnulmentId == null` tira ciclos anulados de todos os direitos.
- [A2](../contratos/financeiro/contrato-a2-ciclo-pago-empresa-2026-10-16-v0.2.md): só o administrador global com `CanManageUsers` atual registra e anula ciclo **empresarial**, com comando idempotente, transação Serializable e limites de 1 a 366 dias. **Não existe registro de ciclo pessoal**: a contratação manual do plano pessoal depende de um equivalente (A3, §4).
- A tela **Planos e financeiro** (`FinancePlansPage`, `PlanRightsPanel`) já mostra direitos e pendências por contexto, sem catálogo nem preço.

## Escopo

Entra: catálogo de planos com preço versionado; tela de planos com plano atual e cota usada; pedido de contratação; caixa do administrador; registro de ciclo pessoal (A3); vínculo entre pedido e ciclo.

Fica fora: gateway e cobrança automática; upgrade ou downgrade dentro de um ciclo vigente (a proporcionalidade da §12 fica para o recorte do gateway); comprovante ou dado bancário dentro do app; nota fiscal; página pública de preços (vai com o registro aberto); avisos por e-mail (dependem da PR #96); `debtState` diferente de `Unknown`.

## 1. Catálogo e preços

Itens do catálogo, fixos nesta versão: `personal-paid`, `company-5`, `company-10`, `company-20`. Benefícios exibidos vêm das regras §2, sem texto inventado.

Preço em tabela append-only `PlanPriceVersions`: `Id`, `PlanCode`, `AmountCents` (bigint, maior que zero), `Currency` (`BRL`, fixo), `Period` (`Monthly` nesta versão), `EffectiveFromUtc`, `CreatedById`, `CreatedAtUtc`. O preço vigente é a versão de maior `EffectiveFromUtc` que já começou. UPDATE e DELETE são bloqueados por SQL, no mesmo padrão dos fatos financeiros.

Valores iniciais aprovados em 19/10/2026:

| `PlanCode` | `AmountCents` | Exibição |
| --- | ---: | --- |
| `personal-paid` | 5000 | R$ 50,00 por mês |
| `company-5` | 15000 | R$ 150,00 por mês |
| `company-10` | 30000 | R$ 300,00 por mês |
| `company-20` | 50000 | R$ 500,00 por mês |

Nesta versão, o preço é cadastrado por comando administrativo `set-plan-price --plan <code> --amount-cents <n> --effective-from <utc>`, no padrão de `set-company-pilot`, sem tela de administração. Item sem preço vigente aparece como "preço ainda não definido" e não aceita pedido.

## 2. Tela de planos

Seção nova em **Planos e financeiro**, por contexto:

- **Particular:** estado, vigência do ciclo, e cota usada no mês corrente sobre o limite (por exemplo, 12 de 30). Quando o financeiro vem como benefício da empresa, a tela diz isso e mostra que a cota gratuita continua valendo.
- **Empresa:** visível ao proprietário. Mostra estado, vigência, capacidade e espaços ativos sobre o limite.
- **Catálogo:** itens com benefícios, preço vigente e período.
- **Pedido:** estado do pedido pendente, instruções de pagamento e botão de retirar.

Leitura nova e aditiva em `GET /api/v2/particular/direitos`: `monthlyBookingsUsed` e `quotaMonth` (mês do fuso do contexto). A contagem **reutiliza a mesma consulta** que `ContextBookingService` usa para bloquear, para a tela nunca divergir da regra. `GET /api/v2/planos/catalogo` devolve itens e preços vigentes a qualquer conta autenticada.

## 3. Pedido de contratação

Tabela `PlanContractRequests`: `Id`, `CommandId`, `RequesterId`, `PersonalOwnerId` ou `CompanyId` (exatamente um), `PlanCode`, `SpaceLimit` (só empresa), `PriceVersionId`, cópia de `AmountCents`, `Currency` e `Period`, `Kind` (`New` ou `Renewal`), `Status`, `CreatedAtUtc`, `DecidedAtUtc`, `DecidedById`, `DeclineReason`, `FulfilledCycleId`.

Estados: `Pending`, `Fulfilled`, `Declined`, `Withdrawn`, `Invalidated`. Só `Pending` muda de estado; os outros são finais.

Regras:

1. Pedido pessoal: só o próprio titular. Pedido da empresa: só o **proprietário atual**. Funções delegadas, inclusive financeiras, não pedem.
2. Um único `Pending` por contexto (índice único parcial).
3. Sem ciclo vigente: `Kind=New`. Com ciclo vigente: só `Renewal` do mesmo item, para começar no fim do ciclo atual. Outro item com ciclo vigente responde 409 `MUDANCA_DE_PLANO_FORA_DO_ESCOPO`.
4. Empresa: capacidade pedida menor que os espaços ativos responde 409 `ESPACOS_ACIMA_DO_PLANO`.
5. O preço fica copiado no pedido. Mudança de preço depois não altera pedido existente.
6. Depois de criar, a tela mostra obrigatoriamente um trecho explicativo de pagamento, configurado em `Plans__PaymentInstructions` (texto sem segredo). O trecho explica: valor e item do pedido; como pagar; que o plano só é liberado depois que o administrador confirma o pagamento; o prazo de liberação de até 1 dia útil; e que o pedido pode ser retirado enquanto estiver pendente. Sem texto configurado, o pedido não é aceito. O app não recebe comprovante, dado bancário nem confirmação de pagamento do usuário.
7. O solicitante pode retirar enquanto estiver `Pending`.

Rotas: `POST /api/v2/particular/planos/pedidos`, `POST /api/v2/empresas/{companyId}/planos/pedidos`, `GET .../planos/pedidos` (histórico do contexto), `POST .../planos/pedidos/{id}/retirar`. Todas com `Cache-Control: no-store`.

## 4. Atendimento pelo administrador e registro pessoal (A3)

- `GET /api/v2/administracao/planos/pedidos?status=Pending`: caixa do administrador, com a mesma reconsulta de credencial e `CanManageUsers` do A2.
- `POST .../planos/pedidos/{id}/recusar`: motivo obrigatório, até 500 caracteres, sem dado de pagamento.
- **A3:** `POST /api/v2/administracao/usuarios/{userId}/ciclos-pagos` registra ciclo pessoal com os mesmos limites, idempotência, Serializable, anulação e substituição do A2. Reutiliza `SubscriptionPaidCycles` com `PersonalOwnerId`; não muda o esquema da tabela.
- O registro de ciclo (A2 ou A3) aceita `requestId` opcional. Com ele, a mesma transação confere que o pedido está `Pending`, que contexto e item coincidem, grava o ciclo e marca o pedido `Fulfilled` com `FulfilledCycleId`. O administrador continua informando o período.
- No atendimento, o servidor reconsulta o solicitante: conta ativa (pessoal) ou proprietário atual (empresa). Se não for mais, o pedido vira `Invalidated` e nenhum ciclo é gravado.
- Anular um ciclo ligado a pedido não reabre o pedido. A correção é o fato de anulação do A2.

## 5. Autorização e privacidade

- Veem o pedido: o titular (pessoal), o proprietário atual (empresa) e o administrador global. Profissionais, atendentes e funções financeiras delegadas não veem.
- O pedido guarda o mínimo: contexto, item, preço copiado, estados e autoria. Nada de pagamento.
- `DeclineReason` não entra em listagens genéricas de auditoria.
- Pedidos pessoais entram no inventário de privacidade do titular quando o pacote de privacidade incluir coleções financeiras. Até lá, a retenção segue a regra vigente de fatos financeiros.

## 6. Concorrência, idempotência e auditoria

- Criar, retirar, recusar e atender usam Serializable e reconhecem SQLSTATE em toda a cadeia de exceções, como no A2.
- `(ActorId, CommandId)` com hash do payload: mesmo comando devolve o mesmo resultado; payload diferente responde 409 sem gravar.
- Disputas com resultado único: dois pedidos simultâneos do mesmo contexto; retirar × atender; recusar × atender; atender × transferência de propriedade.
- Eventos de auditoria na mesma transação: `PlanoPrecoDefinido`, `PlanoPedidoCriado`, `PlanoPedidoRetirado`, `PlanoPedidoRecusado`, `PlanoPedidoAtendido`, `PlanoPedidoInvalidado`.

## 7. Comunicação

Até a PR #96 virar código, o solicitante acompanha o estado na tela, e a navegação do administrador mostra quantos pedidos estão pendentes. Depois disso, a fila de mensagens de conta da PR #96 avisa o administrador sobre pedido novo e o solicitante sobre a decisão. Sem WhatsApp.

## 8. Recortes e critérios de aceite

| Recorte | Entrega | Migration |
| --- | --- | --- |
| P1 | Catálogo, `set-plan-price`, tela de planos, `monthlyBookingsUsed` | `PlanPriceVersions` |
| P2 | Pedido, retirada, caixa do administrador, recusa | `PlanContractRequests` |
| P3 | A3 (ciclo pessoal) e atendimento com `requestId` em A2/A3 | Sem tabela nova |

Critérios:

1. A cota exibida coincide com o bloqueio real em PostgreSQL, inclusive cancelamento, mudança de mês e atendimento da empresa (que não conta).
2. Mudar o preço não altera pedido existente nem ciclo registrado.
3. Matriz de autorização com titular, proprietário, função financeira delegada, profissional, administrador revogado e anônimo.
4. As disputas da §6 deixam um único resultado, sem gravação parcial.
5. Ciclo anulado não conta como vigente, e o pedido ligado continua `Fulfilled`.
6. Jornadas reais desktop e celular: pedir, ver instruções, retirar, atender e ver o plano mudar.
7. Migrations aditivas com `Down` protegido quando houver fatos; ensaio só em banco sintético.

## Decisões abertas para Gabriel

1. Conteúdo do trecho de pagamento: forma de pagamento (por exemplo, chave PIX) e nome de quem recebe.
2. Upgrade e downgrade dentro do ciclo: em aberto por decisão de Gabriel em 19/10/2026. Até lá, a regra 3 da §3 vale.

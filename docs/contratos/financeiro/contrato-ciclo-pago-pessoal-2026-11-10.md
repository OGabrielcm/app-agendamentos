# Ciclo pago pessoal registrado pelo administrador — contrato v1.0

10/11/2026. Fase 2 do [plano de lançamento](../../planejamento/plano-lancamento-2026-11-10.md); decisão em [ADR-96](../../../ADR.md#adr-96--ciclo-pago-pessoal-registrado-pelo-administrador). Espelha o registro de ciclo pago de empresa (A2, [ADR-70](../../../ADR.md#adr-70--registro-de-ciclo-pago-empresarial-exige-administrador-global) e [ADR-73](../../../ADR.md#adr-73--anulação-a2-inclui-ciclos-encerrados)) para o plano pessoal de R$ 50,00 por mês da [ADR-75](../../../ADR.md#adr-75--planos-mensais-e-contratação-manual).

## Problema

O plano pago pessoal aparece na landing page, mas só o seed do staging criava ciclos pessoais. Sem um caminho administrativo, nenhum profissional conseguia passar para o plano pago depois de pagar.

## Comportamento

- `GET/POST /api/v2/administracao/contas/{userId}/ciclos-pagos`, `POST .../{cycleId}/anulacao` e `GET .../comandos/{commandId}`, com política `AccountManager`.
- Autorização no servidor, na mesma transação e de novo antes de responder: credencial válida, `CanManageUsers` atual, acesso ligado e sem convite pendente. Conta alvo precisa existir e não estar com cadastro pendente; caso contrário, 404.
- Registro: `{commandId, startsAtUtc, endsAtUtc, evidenceReference}`. Período de 1 a 366 dias, início entre 15 minutos atrás e 90 dias à frente. Início futuro só como renovação que começa exatamente no fim do ciclo vigente. A tela sugere um mês de calendário (ADR-75). `evidenceReference` identifica o pagamento (por exemplo o ID do Pix) e não pode repetir entre ciclos válidos.
- Anulação: `{commandId, reason}` com motivo de 10 a 500 caracteres, só para ciclos `ApprovedPayment`. Ciclos sintéticos do seed não são anuláveis por esta área. Um ciclo anulado deixa de contar e libera o período para um registro corrigido.
- Idempotência por `(administrador, commandId)`: repetir o mesmo comando devolve o mesmo fato; dados diferentes com a mesma chave respondem 409 `PAID_CYCLE_COMMAND_MISMATCH`. A consulta de comando devolve `Applied`, `Annulled` ou `NotFound` para resolver resultado incerto.
- Transação serializável com bloqueio da conta alvo; conflito de concorrência é reconciliado pelo comando e, sem fato, responde 409 `PAID_CYCLE_CONCURRENCY_RETRY`.
- Auditoria: `AssinaturaPessoal.CicloPagoRegistrado` e `AssinaturaPessoal.CicloPagoAnulado`, com o administrador como ator e o ciclo como recurso, na mesma transação. Essas ações não entram na auditoria pessoal do profissional.

## Banco

Migration `AddPersonalPaidCycleAdministration`:

- tabelas `PersonalPaidCycleCommands` e `PersonalPaidCycleAnnulments`, somente inserção, com coerência conferida por trigger contra o ciclo;
- a marcação de anulação em `SubscriptionPaidCycles` passa a aceitar prova pessoal além da de empresa, nas funções `guard_subscription_paid_cycle_mutation` e `validate_paid_cycle_annulment_proof`;
- `excl_paid_cycle_personal` passa a ignorar ciclos anulados, como `excl_paid_cycle_company`;
- `Down` recusado.

## Fora

Cobrança automática, gateway de pagamento (pesquisa em sessão própria), troca de plano no meio do ciclo, reembolso e planos de empresa.

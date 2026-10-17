# Transferência de propriedade — proposta de contrato v1

07/10/2026. Maturidade: **preparado para revisão, sem implementação**. Preparado após publicação funcional da auditoria profissional na [PR #51](https://github.com/OGabrielcm/app-agendamentos/pull/51), SHA `ccf09c2870ffc7d4d6d2c34357f1855eda32cdc6`, e consulta de comentários gerais/reviews/linhas, sem pedidos remotos nessa consulta. Consome regras v2 §13–14, privacidade v1 e contratos financeiros v0.2/termos v1 da main `f56c94d`; CI/merge não comprovam schema/publicação. [Consulta entregue](../evidencias/entrega-auditoria-profissional-2026-10-07.md) continua fatia independente.

## Regras já aprovadas e fatos necessários

- Mesma empresa, histórico, clientes, vínculos, agenda e configurações permanecem; dados particulares não acompanham a transferência.
- Destinatário precisa de conta, sem assinatura empresarial prévia. Proposta revogável, válida por sete dias, sem efeito antes do aceite.
- Assinatura e ciclo pago pertencem à empresa e acompanham a propriedade. Cada outra empresa mantém sua assinatura própria.
- Meio de pagamento do antigo dono não é transferido. O novo proprietário cadastra seu próprio meio antes da renovação.
- Antigo dono escolhe permanecer com outra função ou encerrar vínculo; não criar vínculo, papel ou grants por inferência de propriedade anterior. Preservação mínima não abre consulta empresarial após saída.
- Cobrança vencida deve ser regularizada antes da transferência. Assinatura somente encerrada, **com ausência de débito comprovada**, não impede transferir; novo dono escolhe plano para reativar operação. Ausência de assinatura ativa não comprova ausência de dívida.

## Matriz de elegibilidade futura

| Fato financeiro | Resultado da prévia proposta | Ação executável nesta fatia |
| --- | --- | --- |
| Dívida vencida comprovada | Bloqueada por regularização pendente | Nenhuma |
| Dívida desconhecida/sem fonte suficiente | Indeterminada, dependência F/P3 explícita | Nenhuma |
| Ausência de dívida comprovada + ciclo empresarial ainda pago | Pode atender o requisito financeiro; conferir demais requisitos e conservar ciclo | Nenhuma |
| Ausência de dívida comprovada + assinatura encerrada | Encerramento sozinho não bloqueia transferência; operação permanece inativa até plano próprio do novo dono | Nenhuma |
| Piloto/flag legada sem ciclo/fatos de dívida | Não prova pagamento nem dívida zero | Nenhuma |
| Meio de pagamento ausente ou antigo | Não herdar instrumento; prontidão de renovação é fato separado, sem cobrança automática nesta proposta | Nenhuma |

`PlanEntitlementPolicy`/ciclos/versões/snapshots implementados não são contas a receber, dívida liquidada ou provedor de pagamento. `DebtState.Unknown` permanece Unknown. F1 futuro de recebimento de atendimento também não resolve cobrança da assinatura empresarial. O consumidor deverá receber evidência versionada por empresa, instante e origem para dívida vencida/ausência comprovada, assinatura/ciclo/renovação e instrumento do novo dono; P3/provedor ainda sem contrato suficiente. Não substituir essa dependência por booleano de piloto, um GET financeiro ou ausência de registros.

Inventário atual: [PlanEntitlementService](../../backend/Agendamentos.Api/Features/Financeiro/PlanEntitlementService.cs) retorna DebtState Unknown; Expired deriva do fim do ciclo. [SubscriptionPaidCycle](../../backend/Agendamentos.Api/Features/Financeiro/SubscriptionPaidCycle.cs) conserva CompanyId/datas/origem/evidência, sem fatura/dívida/instrumento. O benefício pessoal reconsulta o proprietário atual; o teste existente muda somente a fixture e não comprova fluxo de transferência implementado.

## Recorte técnico proposto para revisão futura

Primeiro inventário/prévia readonly próprio, com `canExecute:false`, elegibilidade indeterminada quando faltarem fatos, dependências por finalidade e revalidação atual de credencial/propriedade. Não transformar a prévia atual de encerramento em autorização de transferência. Rotas, DTOs e códigos definitivos devem ser revisados antes do próximo código; este documento não publica API nova.

Uma implementação posterior separará proposta, aceite, recusa, revogação e expiração. No aceite: validar dono ainda atual, destinatário habilitado/credencial atual, proposta pendente/não expirada, empresa/contexto, evidências financeiras atuais e escolha explícita sobre atuação do antigo dono. Exigir propriedade exclusiva e transação serializável/concorrência para aceite versus revogação/outra transferência/mudança financeira. Troca de propriedade, decisão e auditoria/avisos aprovados deverão ser atômicos; sem cobrança ou registro fictício de pagamento. A política de grants, o vínculo do destinatário e a transição de papel do dono anterior devem ter contrato explícito, sem conservar acesso amplo por serviço/ator histórico.

Antes de schema: revisar entidades/DTOs, FKs Restrict, índices/unicidade, versão dos fatos financeiros e producers auditáveis. Qualquer associação profissional nova precisa raiz temporal de cada pessoa afetada; ActorId sozinho não basta. Não fabricar backfill. Migrations somente locais após review; ensaio aditivo de preservação/atomicidade/backup e restauração em QA sintético antes de publicar código, sem migration de produção.

## Pendências e aceite futuro

Dependências: contrato F/P3 para fatos de dívida/renovação/instrumentos; desenho revisto de atuação pós-transferência; política por finalidade e backups para a etapa destrutiva posterior. Nenhuma data de corte, preço/provedor, retenção ou transição M4 é decidida aqui.

Provas futuras: duas empresas/pessoas, titularidade única, destinatário sem assinatura, proposta de sete dias/revogação/expiração, aceite concorrente, dívida vencida/Unknown/ausência comprovada, assinatura encerrada sem débito, preservação do ciclo e exclusão do instrumento antigo, dados particulares intactos, rollback completo/auditoria atômica, perda de grants do ex-dono conforme escolha explícita. Depois, revisão independente, gates da main e QA isolado real. Transferência, encerramento e exclusão são execuções diferentes; resolver agenda, retenção por finalidade e backups antes de qualquer destruição. Sem implementação, migration, custo, e-mail externo ou operação real neste contrato.

# Inventário consumidor F1 — recebimentos manuais

07/10/2026, Dev #02, PR #50. Maturidade: coleção implementada nesta branch; validação e integração devem ser consultadas na entrega/PR. Base main `f56c94dafd2b0c6ad6466cf32d6d6f5c2df5e8b8`. Este inventário não afirma que a migration foi aplicada na main ou na produção. [Contrato F1 v1.2](contrato-f1-recebimento-manual-2026-10-07.md).

## Coleção efetiva

`ManualBookingReceipts`, entidade `Finance/ManualBookingReceipt`, migration `20261007133522_AddManualBookingReceipts`. Uma declaração integral positiva por atendimento. Não há coleção de saldo, dívida, comissão, despesa, correção ou devolução nesta fatia.

| Campo                   | Tipo PostgreSQL | Associação/finalidade                                 |
| ----------------------- | --------------- | ----------------------------------------------------- |
| Id                      | uuid            | PK do evento imutável                                 |
| CommandId               | uuid            | Chave operacional do comando do autor                 |
| ActorId                 | uuid            | Usuário que declarou                                  |
| BookingId               | uuid            | Mesmo atendimento e captura                           |
| PersonalOwnerId         | uuid opcional   | Titular do contexto particular de origem              |
| CompanyId               | uuid opcional   | Empresa de origem, mesmo se recebimento direto        |
| ReceiverKind            | varchar(20)     | Personal, ProfessionalDirect ou CompanyCash           |
| ReceiverUserId          | uuid            | Recebedor material, igual ao ator                     |
| ReceiverName            | varchar(150)    | Nome conservado da declaração                         |
| FinancialOwnerUserId    | uuid opcional   | Titular particular/direto; nulo no caixa empresarial  |
| OriginalProfessionalId  | uuid            | Profissional original comprovado pela captura         |
| CustomerId              | uuid            | Referência autorizada na confirmação                  |
| CustomerName            | varchar(150)    | Expectativa/nome confirmado conservado                |
| ServiceId               | uuid            | Serviço do atendimento                                |
| ServiceName             | varchar(150)    | Nome conservado do atendimento                        |
| PriceCents              | bigint          | Integral capturado, BRL, positivo até 999999999999    |
| Currency                | varchar(3)      | BRL                                                   |
| SnapshotState           | varchar(20)     | Personal, Known ou Unknown comprovados                |
| FinancialTermsVersionId | uuid opcional   | Versão original da captura, sem resolver versão atual |
| ConfirmedAtUtc          | timestamptz     | Ponto temporal confiável da declaração manual         |

Todas as 11 FKs são Restrict: BookingId → AgendamentosContextuais.Id **e** BookingFinancialSnapshots.BookingId; ActorId, ReceiverUserId, PersonalOwnerId, FinancialOwnerUserId e OriginalProfessionalId → AspNetUsers.Id; CompanyId → Empresas.Id; CustomerId → ClientesContextuais.Id; ServiceId → ServicosContextuais.Id; FinancialTermsVersionId → FinancialTermsVersions.Id. Não há cascata de eliminação. As associações contextuais/proveniência são verificadas pelo serviço, além das FKs.

PK e dez índices: únicos BookingId e (ActorId, CommandId); compostos (CompanyId, ConfirmedAtUtc), (FinancialOwnerUserId, ConfirmedAtUtc); índices de CustomerId, FinancialTermsVersionId, OriginalProfessionalId, PersonalOwnerId, ReceiverUserId e ServiceId. Sete CHECKs: Context, Receiver, Mode, Price, KnownVersion, Identity e Names. O modelo EF rejeita alterações das propriedades após save; a API não oferece update/delete de recebimento. Down protegido recusa remover histórico. Isso não substitui política de retenção, backup ou autorização destrutiva.

## Auditoria e consulta

`AuditEvents` já existente recebe `RecebimentoManual.Confirmado`, ActorId, EmpresaId de origem ou nulo, ResourceId = ManualBookingReceipts.Id e OccurredAt = ConfirmedAtUtc na mesma transação. Associação tipada disponível: AuditEvents.ResourceId → recebimento → BookingId/OriginalProfessionalId/PersonalOwnerId. Não existe FK nova no evento de auditoria genérico.

A F1 permite consulta mínima por origem/autorização financeira atual e reconciliação do comando próprio após perda do direito de criação, exigindo sempre credencial válida. O recorte empresarial expõe somente o fato autorizado do recebimento do atendimento de origem empresarial; não libera despesas/financeiro particular do profissional. Consulta pela chave não concede novo POST nem acesso geral à empresa.

O consumidor Dev #03 ainda precisa contratar e implementar sua associação temporal/auditoria profissional e composição de inventário/retenção. Não declarar o evento elegível para exportação particular/empresarial existente, nem copiar whitelist ou branches de outro Dev. Dívida continua Unknown; presença/ausência de recebimentos não comprova saldo devedor zero ou elegibilidade de exclusão/encerramento. Após encerramento, conservar histórico e preparar resolução conforme contrato consumidor próprio.

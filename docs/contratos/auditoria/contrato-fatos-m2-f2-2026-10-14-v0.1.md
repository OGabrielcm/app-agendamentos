# Fatos de auditoria M2/F2 — contrato produtor/consumidor

**Versão proposta:** v0.1, 14/10/2026. **Maturidade:** contrato técnico em revisão; nenhuma classe está implementada, integrada ou publicada. Base: branch `docs/m2-f2-approved-rules-2026-10-14` (PR #65) em `2bdd1d4`, que compõe a identidade da PR #64. Somente documentação: não altera aplicação, schema, testes, PROGRESS, ADR, KNOWLEDGE ou vault.

Fontes normativas: regras M2 e F2 aprovadas em [ADR-62/63](../../../ADR.md), [M2 v0.2](../agenda/contrato-m2-excecao-pontual-2026-10-14-v0.2.md), [F2 v0.1](../financeiro/contrato-f2-despesa-unica-2026-10-14-v0.1.md), [auditoria profissional v1](contrato-auditoria-profissional-2026-10-07.md), [auditoria particular](contrato-auditoria-particular-2026-10-05.md), [privacidade](../privacidade/contrato-paralelo-privacidade-2026-10-05.md) e [unificação de identidade v0.4](../agenda/contrato-unificacao-identidade-cliente-2026-10-08.md). A [matriz temporal da PR #63](https://github.com/OGabrielcm/app-agendamentos/pull/63) é usada como critério de prova, não como autorização.

## Alcance e regra de ampliação

Este contrato fecha, para cada classe nova de M2 escrita e da primeira F2, o que o produtor grava e o que cada consumidor pode ler. Uma classe só entra numa lista de auditoria com allowlist quando **(a)** está nominalmente aprovada aqui, **(b)** o produtor da ponta revisada grava a prova descrita na mesma transação do fato e **(c)** o consumidor implementa as verificações de coerência abaixo. Ausente qualquer uma, a linha fica fora. Nenhum evento existente é reclassificado; nenhuma classe é acrescentada por prefixo, semelhança de nome ou `ActorId`.

Base observada no código atual (`backend/Agendamentos.Api`):

| Consumidor atual | Seleção vigente | Efeito para fatos novos |
| --- | --- | --- |
| `ProfessionalAuditService` | Allowlist: convites/alterações da cadeia da raiz atual e `AgendamentoEmpresa.Criado` com `BookingFinancialSnapshot` cuja `AgreementInvitationId` é a raiz atual | Classes M2 só entram pela ampliação abaixo; F2 nunca entra |
| `PersonalAuditService` | `EmpresaId == null` e allowlist por ação + associação a recurso particular próprio | Classes F2 só entram pela ampliação abaixo; M2 nunca entra (tem `EmpresaId`) |
| `CompanyAuditService` | Todos os eventos com `EmpresaId == companyId`, somente para `Empresa.ProprietarioId` atual; projeta `Reason` e nome do autor | M2 aparece automaticamente; F2 nunca (sem `EmpresaId`) |
| `OperationsService.AuditAsync` | Últimos 100 eventos globais, política `AccountManager`; projeta `Reason` e nome | Recebe M2 e F2 sem filtro; ver pergunta P2 |
| `PrivacyInventoryService` | Contagens `autoria_auditoria_empresa`, `auditoria_conta`, `auditoria` | Contam os novos eventos sem nova categoria; entidades novas exigem categoria versionada |

Exportações pessoal (schema 3) e empresarial (schema 2) não leem `AuditEvent` nem as entidades novas; continuam sem cobertura até versão própria.

## Invariantes comuns dos produtores

1. **Um evento por transição.** Cada transição grava exatamente um `AuditEvent` na mesma transação PostgreSQL do fato de domínio e da linha de decisão/estado. Falha antes do commit desfaz tudo; replay idempotente (mesmo `commandId` e payload canônico) devolve o fato persistido e **não** grava novo evento. Dois eventos da mesma ação para o mesmo recurso são inconsistência para todo consumidor.
2. **`OccurredAt` = instante causal persistido.** O produtor obtém um único `now` do `TimeProvider` por transação e grava o mesmo valor no recurso e no evento; consumidores comparam por igualdade, como já fazem para convites. A resposta é mapeada dos valores recarregados, conforme ADR-61, para que a truncagem do PostgreSQL não produza divergência.
3. **`Reason` nulo.** Nenhum valor monetário, categoria, descrição, nome de cliente, contato ou motivo livre entra em `Reason`, porque `CompanyAuditService` e `OperationsService` o projetam. Causa de invalidação é código enumerado na linha de domínio, não texto no evento.
4. **`ActorId` é autoria, nunca prova.** A associação a pessoa, contexto e raiz vem exclusivamente das colunas imutáveis do recurso e da decisão. Evento cujo `ActorId` contradiz a decisão é inconsistente.
5. **Imutabilidade.** Snapshot da proposta, decisões por lado e campos de origem da despesa são protegidos por trigger ou constraint contra `UPDATE`/`DELETE` fora das transições contratadas; FKs `Restrict`; migration Down recusa apagar linhas persistidas.
6. **Sem backfill.** As coleções são novas; não existe legado a completar. Nenhuma migration fabrica decisão, raiz, evento ou estado terminal para dados anteriores.

## M2 — exceção pontual

### Prova persistida exigida do produtor

Nomes são sugestões para alinhar com o M2 v0.3; a semântica é obrigatória.

**Proposta (`CompanyExceptionProposal`, imutável exceto estado terminal):** `Id`, `CompanyId`, `ProfessionalId`, `MembershipId`, `AgreementInvitationId` (raiz da cadeia aceita na criação, calculada pelo mesmo algoritmo de `ProfessionalAuditService.AgreementAsync`), `AgreementHeadInvitationId`, `OwnerIdAtCreation`, `CustomerId` histórico e `IdentityCustomerId` corrente na criação, `ServiceId`, `SpaceId`, `StartsAtUtc`, `EndsAtUtc`, `TimeZoneId`, `FactsVersion`, `CreatedById`, `CreatedAtUtc`, `CreatedCommandId`. Estado terminal: `Status`, `TerminalAtUtc` (causal), `TerminalRecordedAtUtc` (processamento), `TerminalCause` enumerado, `BookingId` único e nulo fora de `Effective`.

**Decisão por lado (`CompanyExceptionDecision`, append-only):** `Id`, `ProposalId`, `Side` (`Professional` | `Company`), `Kind` (`Accepted` | `Declined` | `Withdrawn`), `ActorId`, `FactsVersion`, `DecidedAtUtc`, `CommandId`; para `Professional`, `MembershipId` e `AgreementInvitationId` observados na decisão; para `Company`, `ObservedOwnerId` lido de `Empresa.ProprietarioId` na mesma transação. Unicidade: no máximo um `Accepted` por (`ProposalId`, `Side`) e uma decisão terminal (`Declined`/`Withdrawn`) por proposta.

**Raiz de cada participante no instante causal.** O profissional é a pessoa afetada de todas as classes; sua prova é a raiz gravada na proposta e repetida em cada decisão `Professional`, que deve ser igual. Se a raiz atual divergir da proposta no instante da decisão, a proposta é invalidada (`AgreementChanged`), nunca aceita. O proprietário não possui raiz de acordo: sua prova é `ObservedOwnerId` igual ao proprietário lido sob `Serializable`. Não existe histórico de propriedade no schema; a linha de decisão é a única prova e não pode ser reconstruída depois. Pessoa que acumula os dois papéis grava duas decisões distintas.

### Classes aprovadas para M2

Todas: `EmpresaId = CompanyId`, `ResourceId = proposta.Id` (exceto o evento de reserva), `Reason = null`.

| Ação | Momento e atomicidade | Coerência exigida pelo consumidor | Autor |
| --- | --- | --- | --- |
| `ExcecaoPontual.Criada` | Insere proposta em `AwaitingBoth`; criação não conta como aceite | `OccurredAt == CreatedAtUtc < StartsAtUtc`; `ActorId == CreatedById` | ator |
| `ExcecaoPontual.AceitaPeloProfissional` | Decisão `Professional/Accepted` e novo estado | Decisão existe; `ActorId == ProfessionalId`; raiz da decisão = raiz da proposta; `OccurredAt == DecidedAtUtc < StartsAtUtc` | titular |
| `ExcecaoPontual.AceitaPelaEmpresa` | Decisão `Company/Accepted` e novo estado | Decisão existe; `ActorId == ObservedOwnerId`; `OccurredAt == DecidedAtUtc < StartsAtUtc` | proprietário |
| `ExcecaoPontual.Recusada` | Decisão `Declined` e `Status = Declined` | `OccurredAt == DecidedAtUtc == TerminalAtUtc`; lado registrado | ator |
| `ExcecaoPontual.Desistida` | Decisão `Withdrawn` e `Status = Withdrawn` | Mesmo critério de recusa; só antes de `Effective` | ator |
| `ExcecaoPontual.Expirada` | Worker/comando materializa `Expired` se ainda pendente | `OccurredAt == TerminalAtUtc == StartsAtUtc`; `TerminalRecordedAtUtc >= StartsAtUtc`; `ActorId == null` | sistema |
| `ExcecaoPontual.Invalidada` | `Status = Invalidated`, `TerminalCause` enumerado | `OccurredAt == TerminalAtUtc < StartsAtUtc`; causa conhecida; `ActorId == null` | sistema |
| `ExcecaoPontual.Efetivada` | Revalidação final cria booking, `BookingFinancialSnapshot`, `Status = Effective`, `BookingId` e este evento | Duas decisões `Accepted`, ambas `<= TerminalAtUtc`; `OccurredAt == TerminalAtUtc < StartsAtUtc`; snapshot com `OriginalProfessionalId == ProfessionalId`, `AgreementInvitationId` = raiz da proposta, `CapturedAtUtc == booking.CreatedAtUtc == TerminalAtUtc` | ator do aceite final |

A efetivação também grava, na mesma transação, o evento existente `AgendamentoEmpresa.Criado` com `ResourceId = booking.Id`. Ele continua governado pela prova do contrato v1 (snapshot da raiz atual) e não amplia aquela classe. Causas mínimas de invalidação: `OwnerChanged`, `ProfessionalExited`, `AgreementChanged`, `CustomerIdentityChanged`, `FactsUnavailable` (serviço, espaço, direito ou conflito no aceite final). A saída do vínculo invalida propostas pendentes da mesma transação que encerra o vínculo; a unificação de clientes invalida ou rejeita propostas pendentes do cliente de origem conforme o M2 v0.3, sempre com evento atômico. Leitura GET que apenas calcula `Expired` não grava evento.

### Consumidores M2 e visibilidade

- **Auditoria profissional (ampliação aprovada aqui):** consulta continua exigindo vínculo atual Ativo/Profissional e cadeia validada. Inclui as oito classes somente quando `proposta.ProfessionalId == titular`, `proposta.CompanyId == companyId` e `proposta.AgreementInvitationId == raiz atual`. Propostas com raiz anterior aceita do mesmo titular são excluídas em silêncio: saída retira acesso e reentrada com nova raiz não recupera nem herda propostas antigas, inclusive com `VinculoEmpresa.Id` reutilizado. Proposta do titular nesta empresa com raiz desconhecida ou incoerente, ou evento que viole a tabela, gera 409 `AUDITORIA_DADOS_INCONSISTENTES`. `recursoTipo = "excecao_pontual"`; categorias de autor: `titular`, `outra pessoa`, `sistema` (expiração/invalidação), `não registrado`. Não projetar cliente, serviço, preço, causa ou nome do proprietário. Cobertura passa a declarar `excecoes_pontuais_do_acordo_atual` incluída; transferências seguem excluídas.
- **Auditoria empresarial do proprietário:** já recebe todas as classes por `EmpresaId`. Proprietário anterior perde a consulta ao deixar de ser proprietário; o atual vê o histórico da empresa, inclusive decisões do anterior, como hoje.
- **Auditoria particular:** não recebe M2.
- **Inventário de privacidade:** os eventos já entram nas contagens existentes. Propostas e decisões precisam de categorias novas (`excecoes_pontuais` na empresa; `excecoes_pontuais_profissionais` e `decisoes_excecao_pontual` na conta), com `scheduledCount` igual às pendentes, em versão própria do inventário. Até essa versão, o inventário não declara cobertura de M2.
- **Exportações:** nenhuma inclusão nesta versão; exigem schema versionado próprio.

## F2 — primeira despesa pessoal

### Prova persistida exigida do produtor

`PersonalExpense` conforme F2 v0.1: `Id`, `PersonalOwnerId`, `AmountCents > 0`, `Currency = BRL`, `OccurrenceDate`, `Category`, `Description`, `Status`, `CreatedById`, `CreatedAtUtc`, `CreatedCommandId`, `PaidById`, `PaidAtUtc`, `PaidCommandId`. Constraint: `CreatedById == PersonalOwnerId`; `Paid` exige `PaidById == PersonalOwnerId` e `PaidAtUtc` não nulo; `Planned` exige ambos nulos. Não há `CompanyId`. Contexto pessoal não possui raiz de acordo: a prova de associação é `PersonalOwnerId` imutável; nenhuma raiz é inventada. A saída de qualquer vínculo empresarial não altera nem condiciona a despesa.

### Classes aprovadas para F2

Ambas: `EmpresaId = null`, `ResourceId = despesa.Id`, `ActorId == PersonalOwnerId`, `Reason = null`.

| Ação | Momento e atomicidade | Coerência exigida pelo consumidor |
| --- | --- | --- |
| `DespesaPessoal.Criada` | Insere despesa `Planned` e comando idempotente | `OccurredAt == CreatedAtUtc`; autor = titular |
| `DespesaPessoal.MarcadaPaga` | Transição única `Planned → Paid` | `Status == Paid`; `OccurredAt == PaidAtUtc >= CreatedAtUtc`; autor = titular |

`OccurrenceDate` é dado de negócio e nunca substitui `OccurredAt`.

### Consumidores F2 e visibilidade

- **Auditoria particular (ampliação aprovada aqui):** inclui as duas classes quando `despesa.PersonalOwnerId == titular`. Despesa própria com evento de outro autor, `EmpresaId` preenchido ou incoerência da tabela gera 409. `recursoTipo = "despesa_pessoal"`; nenhum valor, categoria, descrição ou data de ocorrência é projetado. O histórico continua visível ao mesmo titular após sair de empresas.
- **Auditoria profissional e empresarial:** nunca recebem F2. Empresa, proprietário, colegas e gestores não têm caminho de leitura.
- **Inventário de privacidade:** eventos já contam em `auditoria_conta`. A coleção exige categoria `despesas_pessoais` na prévia da conta, com `scheduledCount` igual às `Planned`, em versão própria; o inventário F1 (`ManualBookingReceipts`) não a absorve.
- **Exportação pessoal:** permanece sem financeiro; nenhuma inclusão nesta versão.

## O que os contratos paralelos precisam produzir

**M2 v0.3:** nomes finais de entidades/colunas acima ou mapeamento explícito; estados e transições com `TerminalAtUtc`/`TerminalRecordedAtUtc`; enum de causas; algoritmo de raiz compartilhado com a auditoria profissional; escrita das oito ações e de `AgendamentoEmpresa.Criado` na efetivação; invalidação atômica pela saída do vínculo e pela unificação; idempotência sem evento duplicado; quem pode desistir quando o criador não é parte.

**F2 v0.2:** colunas e constraints de autoria/pagamento acima; as duas ações com `EmpresaId` nulo; `OccurredAt` igual aos instantes persistidos; comando idempotente sem evento duplicado; nenhum dado da despesa em `Reason`.

Se algum nome divergir, este contrato recebe v0.2 de alinhamento; a semântica de prova não é renegociada por renomeação.

## Plano de testes temporais

PostgreSQL real com massa sintética; mocks não contam como prova.

1. **Atomicidade:** falha injetada após inserir decisão/despesa e antes do commit não deixa recurso nem evento; replay idempotente não duplica evento; comandos concorrentes produzem uma transição e um evento.
2. **Saída/reentrada:** proposta criada e aceita sob raiz R1; titular sai (pendentes invalidadas com `ProfessionalExited` na mesma transação); reentra com R2 e `VinculoEmpresa.Id` reutilizado. Auditoria profissional sob R2 não mostra nada de R1; proposta nova sob R2 aparece. Sem vínculo ativo, 404.
3. **A→B→A e alteração de acordo:** raiz da decisão diferente da proposta resulta em `Invalidated/AgreementChanged`, nunca em aceite; alteração semanal que preserva a raiz não invalida.
4. **Troca de proprietário:** aceite do proprietário anterior permanece; aceite empresarial seguinte exige o atual; proposta pendente invalida com `OwnerChanged`; proprietário anterior perde a auditoria empresarial e o atual vê as decisões antigas. Ensaio por atualização sintética de `ProprietarioId` até existir transferência implementada.
5. **Limite de tempo:** aceite com `now == StartsAtUtc` rejeitado; disputa worker × aceite final em `Serializable` termina em `Expired` ou `Effective`, nunca ambos; evento de expiração com `OccurredAt == StartsAtUtc` e processamento posterior.
6. **Unificação:** merge concorrente com aceite final; proposta do cliente de origem invalida ou rejeita, e a referência histórica não é reescrita.
7. **Consumidores:** eventos adulterados (`OccurredAt` divergente, `ActorId` contraditório, evento duplicado, `EmpresaId` incoerente, raiz inexistente) geram 409 na profissional e na particular; F2 ausente das consultas profissional/empresarial; M2 ausente da particular; `Reason` nulo em todos.
8. **F2 pós-saída:** titular com despesa criada durante vínculo sai da empresa e continua vendo `Criada`/`MarcadaPaga`; proprietário e colega não veem; valor zero/negativo e marcação por outro usuário rejeitados sem evento.

## Fora deste contrato

Transferência profissional, transferência de propriedade, correção/devolução F1, recorrência/edição/exclusão F2, exportações, retenção e destruição, IA real, e-mail externo, custos e produção. Esses recortes exigem contratos próprios; ausência de evento não prova ausência de dívida ou de operação.

## Perguntas de produto pendentes

- **P1 — Retenção:** por quanto tempo propostas/decisões M2 e despesas F2, com seus eventos, persistem após exclusão de conta ou encerramento da empresa? Este contrato não presume prazo nem destruição.
- **P2 — Auditoria operacional global:** eventos `DespesaPessoal.*` devem aparecer na auditoria global da operação (`AccountManager`), que projeta autor e ação? Sem valores, ainda revelam que a pessoa usa o financeiro pessoal. Proposta técnica padrão: excluir essas ações da listagem global até decisão.

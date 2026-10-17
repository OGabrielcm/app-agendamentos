# Fatos de auditoria M2/F2 — contrato produtor/consumidor alinhado

**Versão:** v0.2, 14/10/2026, America/Fortaleza. **Maturidade:** contrato técnico aprovado na PR [#75](https://github.com/OGabrielcm/app-agendamentos/pull/75). Exclusões F2 integradas pela #88; consumidor M2 integrado na [#82](https://github.com/OGabrielcm/app-agendamentos/pull/82), com estado de integração e provas no [relatório do marco](../../evidencias/relatorio-parada-obrigatoria-2026-10-17.md). Consome [M2 escrita v0.4](../agenda/contrato-m2-excecao-pontual-2026-10-14-v0.4.md) e [F2 v0.3](../financeiro/contrato-f2-despesa-unica-2026-10-14-v0.3.md). Regras de produto aprovadas e ADR-62/63 mantidos. ADR-64 pertence ao runner, não a esta fatia.

Preserva o [v0.1](contrato-fatos-m2-f2-2026-10-14-v0.1.md) da #70 `b25c086`; reconstrução a partir dessa fonte, da [revisão pública](https://github.com/OGabrielcm/app-agendamentos/pull/70#issuecomment-6180043318) e do handoff #71. Pacote externo indisponível neste workspace; não alegar recuperação byte a byte dos rascunhos. [Auditoria profissional v1](contrato-auditoria-profissional-2026-10-07.md), [particular](contrato-auditoria-particular-2026-10-05.md), [privacidade](../privacidade/contrato-paralelo-privacidade-2026-10-05.md) e [identidade v0.4](../agenda/contrato-unificacao-identidade-cliente-2026-10-08.md) continuam fontes. Matriz #63 é critério de prova, não autorização automática.

## 1. Regra de inclusão e estado dos consumidores

Uma ação entra somente quando nominalmente prevista neste contrato, com produtor que grava a prova imutável na mesma transação e consumidor que verifica a coerência da fonte efetiva. Sem os três, fica fora. Sem prefixos, ActorId como prova isolada, reclassificação do legado ou backfill inventado. Cada par ação/recurso deve ter exatamente um evento correspondente à decisão/fato; duplicidade é inconsistência, não uma segunda transição válida.

| Consumidor | Comportamento atual | Exigência desta versão |
| --- | --- | --- |
| `ProfessionalAuditService` | Allowlist de convites/acordo e reserva com snapshot da raiz corrente | Acrescentar somente as oito ações M2 e a prova M2 específica de simultaneidade abaixo; F2 fora |
| `PersonalAuditService` | EmpresaId nulo + allowlists por associação própria | Acrescentar somente as duas ações F2, com prova das duas tabelas; M2 fora |
| `CompanyAuditService` | Eventos da empresa para proprietário atual | M2 conserva fluxo empresarial; F2 nunca, sem empresa. Não projetar novos dados privados em Reason |
| `OperationsService.AuditAsync` | Últimos 100 globais sem allowlist | Excluir nominalmente os dois eventos F2 antes de ordenar/Take/projetar, obrigatoriamente antes de publicar produtores F2 |
| `PrivacyInventoryService` | Contagens genéricas de auditoria | Não declarar cobertura das entidades M2/F2 sem categorias/versão próprias |
| Exportações pessoal/empresarial schemas 3/2 | Não incluem entidades/eventos novos | Cobertura permanece fora desta fatia; nenhuma exportação financeira gratuita |

`CanManageUsers`/AccountManager não concede histórico financeiro pessoal alheio. `EmpresaId=null` e `Reason=null` não ocultam autoria/atividade da listagem global. A exclusão operacional é gate de privacidade, sem depender de pergunta nova de produto. Incluir metadados F2 futuramente exige consumidor aprovado próprio.

## 2. Invariantes de produção

- Fato, decisão/comando e eventos na mesma transação PostgreSQL serializável. Rollback pré-commit desfaz todos; replay não emite evento. Commit incerto é reconciliado pela chave própria, com credencial e visibilidade atuais, antes de retry.
- `Reason=null` para todos os eventos novos: não gravar valor, categoria, descrição, cliente, contato, motivo livre ou autoridade em texto genérico. Código de causa fica no domínio.
- `OccurredAt` igual ao instante causal **persistido** da decisão/fato; instantes de processamento permanecem separados. Respostas usam reload dos valores PostgreSQL, com precisão de microssegundo. Nunca fabricar instante passado de mudança que não foi gravada.
- `ActorId` deve concordar com a prova, mas não estabelece contexto/raiz/pessoa afetada. FKs Restrict, NOT NULL nos fatos obrigatórios, CHECKs/guardas SQL e Down protegido são garantias distintas; testar cada uma no motor real.
- Provas financeiras e decisões são append-only. Projeção M2 corrente pode mudar pela identidade; snapshot/digest/decisões/terminais/reserva confirmada continuam históricos. Nenhuma migration cria prova para evento antigo.

## 3. M2 — entidades e campos nominais

**Tabela `PropostasExcecaoAgenda`, entidade `CompanyBookingExceptionProposal`:** `Id`, `CompanyId`, `ProfessionalId`, `MembershipId`, `CurrentInvitationId`, `RootInvitationId`, `OwnerIdAtCreation`, `CustomerId` histórico resolvido na criação, `IdentityCustomerId` corrente, serviço/espaço/intervalo/preço/duração congelados, `ConfirmSimultaneous`, `PreviewDigest`, `FactsDigest`, `ContractVersion`, `CreatedById`, `CreatedAtUtc`; projeção de `Status`, aceites, `TerminalAtUtc` (registro), `TerminalCausalAtUtc` (causal), `TerminalReason` e `BookingId`. Sem aliases divergentes como AgreementHeadInvitationId ou TerminalRecordedAtUtc.

**Tabela `DecisoesExcecaoAgenda`, entidade `CompanyBookingExceptionDecision`:** `Id`, `ProposalId`, `Kind`, `ActorId`, `CommandId`, `PayloadHash`, **`FactsDigest NOT NULL`**, `ActedAsProfessional`, `ActedAsOwner`, `ObservedOwnerId`, `ObservedMembershipId`, `ObservedCurrentInvitationId`, `ObservedRootInvitationId`, `ObservedIdentityReviewId` (FK Restrict nullable para a revisão contextual observada somente em Create), `FromStatus`, `ToStatus`, `ReasonCode`, `CausalAtUtc`, `RecordedAtUtc`, `TriggeredByDecisionId`. `Kind` é exatamente `Create`, `AcceptProfessional`, `AcceptCompany`, `Decline`, `Withdraw`, `Expire`, `Invalidate`, `Effectivate`.

Toda decisão tem digest imutável igual ao snapshot, inclusive Create/Expire/Invalidate/Effectivate. PayloadHash opaco não substitui essa igualdade. Fonte do algoritmo/campos de FactsDigest é M2 v0.4 §4.3; o consumidor não redefine outro digest. SQL protege transições, autoridade observada e igualdade da prova, junto às unicidades previstas no produtor.

### 3.1 Allowlist M2 nominal

Todas as oito ações: `EmpresaId=proposta.CompanyId`, `ResourceId=proposta.Id`, `Reason=null`. `ActorId` deve ser igual à decisão vinculada, com nulidade somente quando prevista. A decisão exata é encontrada por Kind/ação, instante/recurso e as unicidades do produtor; não adivinhar uma decisão corrente por nome de ação.

| Ação | Kind | Prova temporal/estrutural obrigatória |
| --- | --- | --- |
| `ExcecaoAgenda.Proposta` | `Create` | Decisão registra criação em AwaitingBoth, `OccurredAt=CausalAtUtc=RecordedAtUtc=CreatedAtUtc < StartsAtUtc`, autor=CreatedById. ObservedIdentityReviewId conserva a revisão corrente observada na criação, ou null se inexistente, validada atomicamente na inserção; demais Kinds exigem null. Não exigir que Status corrente ainda seja AwaitingBoth |
| `ExcecaoAgenda.AceitaProfissional` | `AcceptProfessional` | Ator=ProfessionalId, ActedAsProfessional, vínculo/current/root observados iguais ao snapshot; instante antes do início; transição compatível, digest igual. Não exigir que o estado corrente ainda esteja aguardando |
| `ExcecaoAgenda.AceitaEmpresa` | `AcceptCompany` | ActedAsOwner e ActorId=ObservedOwnerId=OwnerIdAtCreation; raiz/current observadas iguais ao snapshot; transição/digest/instante compatíveis. Não exigir que o decisor antigo ainda seja proprietário |
| `ExcecaoAgenda.Recusada` | `Decline` | Parte observada elegível com lado ainda não aceito; destino Declined; causal=registro=TerminalCausalAtUtc=TerminalAtUtc antes do início |
| `ExcecaoAgenda.Desistida` | `Withdraw` | Parte atual observada, destino Withdrawn; causal=registro=terminais antes do início. **Não exige aceite prévio**; AwaitingBoth é origem válida |
| `ExcecaoAgenda.Expirada` | `Expire` | ActorId/CommandId nulos; origem aguardando, destino Expired; `OccurredAt=CausalAtUtc=TerminalCausalAtUtc=StartsAtUtc`, `RecordedAtUtc=TerminalAtUtc >= StartsAtUtc` |
| `ExcecaoAgenda.Invalidada` | `Invalidate` | Origem aguardando, destino Invalidated; ActorId é ator do comando autorizado que detectou; causal=registro=terminais da detecção, antes do início; ReasonCode=TerminalReason permitido; raiz observada pode diferir/faltar pela própria causa |
| `ExcecaoAgenda.Efetivada` | `Effectivate` | Duas decisões de aceite com mesmo digest; TriggeredByDecisionId é o aceite final; causal=registro=terminais antes do início; BookingId único; snapshot/reserva/prova financeira coerentes |

`Create`/aceites são fatos históricos. Status atual terminal não os remove; coerência vem das decisões imutáveis e da cadeia de transições. Para terminalidade, além da decisão, conferir projeção terminal atual correspondente; só IdentityCustomerId pode ter sido atualizada pela unificação.

`Effectivate` também exige `BookingFinancialSnapshot.OriginalProfessionalId=ProfessionalId`, `AgreementInvitationId=RootInvitationId`, `CapturedAtUtc=booking.CreatedAtUtc=CausalAtUtc`. Na transição de efetivação, a reserva coincide integralmente com contexto, profissional, espaço, CustomerId histórico, serviço, intervalo, preço/duração do snapshot; a transação preserva a prova imutável dessa origem. Nas consultas/projeções posteriores, validar proposta, decisões e snapshot financeiro imutáveis e os campos estáveis da reserva: Id, contexto, CustomerId histórico, identidade resolvida corrente, ServiceId/ServiceName, Price/DurationMinutes e CreatedAtUtc. Remarcação/transferência legitimamente aceita pelo fluxo existente pode alterar profissional, espaço e intervalo correntes; esses campos mutáveis não são comparados ao snapshot causal M2 para rejeitar um histórico legítimo. Não reescrever consentimentos, raiz ou fatos da origem. Identidade corrente da reserva/proposta é validada pela resolução corrente, sem reescrever os IDs históricos.

FinancialTermsState da proposta é observação histórica da criação; o snapshot financeiro da reserva pode refletir versão monetária aceita posteriormente e aplicável à data do atendimento. Diferença de estado exige a versão aceita concreta do mesmo vínculo/raiz, com número, vigência, condição e valores coerentes; não basta um ID ou estado isolado. O consumidor preserva esse vínculo imutável e não exige igualdade artificial com a observação anterior da proposta. Sem versão que justifique a diferença, recusa a origem incoerente.

### 3.2 Reserva criada e simultaneidade

`AgendamentoEmpresa.Criado` usa `ResourceId=booking.Id` e conserva a prova da v1, sem ampliar a classe por inferência. Quando a reserva M2 teve sobreposição de cliente efetivamente confirmada, também produz `AgendamentoEmpresa.SimultaneidadeConfirmada` sobre booking.Id. A seleção profissional **dessa ação em M2** exige ligação única proposta→booking, Effectivate/aceites/digest, `ConfirmSimultaneous=true` consentido, flag de reserva resultante e prova financeira/contextual descrita acima, com ator/instante iguais ao aceite final. A configuração vigente da empresa é validada na efetivação; não exigir que ela continue igual no futuro para mostrar fato histórico. Não ampliar a whitelist genérica da mesma ação para reservas sem prova M2.

Profissional e espaço nunca recebem bypass de simultaneidade. Essa regra consome §17.1 aprovada e o mecanismo da reserva existente, sem configurar permissão nova.

### 3.3 Raiz, invalidação e visibilidade

O profissional é a pessoa afetada. Proposta guarda RootInvitationId e CurrentInvitationId, obtidos pela cadeia real validada. Aceites repetem as observações correntes; ambas precisam coincidir com snapshot para efetivar. Proprietário não tem raiz de acordo fictícia: prova de autoridade empresarial é ObservedOwnerId na decisão, lida na transação.

Invalidação é **lazy**, pelo próximo comando autorizado; GET apenas calcula EffectiveStatus, sem evento. Unificação/saída/troca de proprietário não fabricam evento retroativo nem transição M2 por conta própria. Causas exatas: `PROPRIETARIO_ALTERADO`, `IDENTIDADE_CLIENTE_ALTERADA`, `ACORDO_ALTERADO`, `PROFISSIONAL_INDISPONIVEL`, `SAIDA_APROVADA`. Emenda semanal que mude CurrentInvitationId invalida a pendente mesmo se a raiz for igual. Depois do início, expiração prevalece se nada foi materializado antes. Terminais nunca são invalidados por mudança posterior.

Unificação atualiza exclusivamente IdentityCustomerId de todas as propostas pertinentes; preserva fatos/decisões/estado terminal. A detecção de Source **ou Survivor** incorporado depois da criação invalida só a pendente: comparar a projeção resolvida e, com igualdade explícita entre nulos, a revisão corrente de CustomerIdentityMergeMember com Create.ObservedIdentityReviewId. Revisões diferentes invalidam mesmo com timestamps iguais ou relógio recuado; proposta criada após unificação já concluída permanece válida enquanto sua observação estrutural coincidir. Não usar somente DecidedAtUtc versus CreatedAtUtc. A prova histórica observada permanece imutável e não é revalidada contra a revisão corrente como condição de coerência de um terminal. Evento de Invalidated usa ator/instante da detecção, não o instante desconhecido da mudança. Evento Expired é automático com causalidade no início, sem alegar prova observada nesse instante.

Auditoria profissional continua exigindo credencial/vínculo ativo atual, papel profissional e cadeia da raiz atual. A linha é elegível somente com CompanyId correto, ProfessionalId=titular e RootInvitationId=raiz atual. Fato coerente de raiz anterior aceita fica fora em silêncio; raiz desconhecida/contaminada do titular nesta empresa, duplicidade ou violação da tabela é 409 `AUDITORIA_DADOS_INCONSISTENTES`. Saída retira acesso; reentrada com R2 não recupera R1 mesmo com MembershipId reutilizado. ActorId não recupera prova ausente. Criar/aceitar no passado não concede leitura hoje.

DTO profissional mantém recursoTipo `excecao_pontual` e categorias `titular`, `outra pessoa`, `sistema` e `não registrado`. Não projeta cliente/serviço/preço/causa/nome do proprietário. Invalidate normalmente é ator do comando, não sistema; Expire é sistema. Auditoria empresarial conserva acesso apenas do proprietário atual ao histórico da empresa; o antigo perde acesso. M2 nunca entra na particular.

## 4. F2 — duas tabelas e prova nominal

**`PersonalExpenses`/`PersonalExpense`:** Id, CommandId, PersonalOwnerId, CreatedById, AmountCents, Currency, OccurrenceDate, Category, Description, CreatedAtUtc, todos NOT NULL e imutáveis.

**`PersonalExpensePayments`/`PersonalExpensePayment`:** Id, CommandId, ExpenseId, PersonalOwnerId, PaidById, PaidAtUtc, todos NOT NULL e imutáveis. Único ExpenseId e FK composta `(ExpenseId, PersonalOwnerId)` para `(Id, PersonalOwnerId)` da despesa. PaidAtUtc >= CreatedAtUtc. Guardas SQL recusam UPDATE/DELETE nos dois fatos. Não há Status persistido, CreatedCommandId/PaidCommandId ou pagamento na mesma linha; Planned/Paid é derivado da existência do pagamento.

| Ação | ResourceId e contexto | Prova exigida |
| --- | --- | --- |
| `DespesaPessoal.Criada` | despesa.Id; EmpresaId=null; Reason=null | PersonalExpenses própria, ActorId=CreatedById=PersonalOwnerId, OccurredAt=CreatedAtUtc; comando idempotente único. Continua válida se a despesa foi paga depois |
| `DespesaPessoal.MarcadaPaga` | despesa.Id; EmpresaId=null; Reason=null | Pagamento único da despesa, mesma titularidade pela FK, ActorId=PaidById=PersonalOwnerId, OccurredAt=PaidAtUtc >= CreatedAtUtc; CommandId do pagamento, distinto uso de criação |

OccurrenceDate é dado de negócio, não instante causal. Contexto pessoal não tem raiz de acordo; não inventar associação empresarial. Replay conserva fatos/eventos, com precedência de comando divergente descrita no produtor F2 v0.3.

Consumidor particular versionado inclui nominalmente as duas ações para PersonalOwnerId=titular, com credencial atual e prova da tabela. Próprio evento incoerente/duplicado/autoria divergente/contexto empresarial contaminado gera 409; outro titular é excluído sem vazamento. recursoTipo `despesa_pessoal`; nenhum valor/categoria/descrição/ocorrência no DTO. Mesmo titular conserva leitura após saída de empresa/fim do ciclo; isso não concede criação nova. Profissional/empresarial nunca recebem F2; global exclui as ações antes de publicar o produtor.

## 5. Paginação e reconciliação

Cursores codificados em Base64Url não autenticam posição. Validar sintaxe, versão, ator, contexto, filtro e ordenação; posição própria válida diferente não exige recusa. Aplicar todos os filtros/autorização antes de paginar/projetar. Cada página é snapshot próprio, sem garantir snapshot entre requisições.

Expiração pode ser materializada tardiamente com OccurredAt antigo. Paginação descendente não prova chegada monotônica nem que uma varredura antiga cobriu todos os eventos futuros. Interface oferece recarga/reinício da consulta; após materialização, reiniciar a paginação para conferir histórico atualizado. Não usar cursor como checkpoint de ingestão e não modificar OccurredAt para parecer evento novo. O consumidor testa essa limitação, sem inventar campo de ingestão inexistente.

## 6. Inventários e exportações

Contagens genéricas de auditoria podem crescer com eventos atômicos, mas não estabelecem cobertura das coleções. Propostas/decisões M2 e despesas/pagamentos F2 exigem categorias/versionamento próprios antes de qualquer alegação de inventário completo. F2 não é absorvida pelo inventário F1 de ManualBookingReceipts. Exportações existentes continuam sem financeiro/entidades novas; exclusão permanece bloqueada pela integração financeira indeterminada. Dívida desconhecida não é zero. Não criar categoria ou prazo de retenção nesta fatia.

## 7. Verificação proporcional futura

1. PostgreSQL real: NOT NULL, FK/contexto/digest/imutabilidade/Down atacados por SQL direto; fatos/eventos atômicos com falha injetada; idempotência e concorrência sem duplicidade.
2. M2 nas duas ordens e papéis acumulados; decisões guardam digest igual; desistência sem aceite em AwaitingBoth; criação/aceites ainda visíveis depois de terminalizar; rejeição de provas alteradas, ausência de decisão e digest divergente.
3. Saída/reentrada R1→R2 com MembershipId reutilizado; histórico coerente R1 excluído, raiz incoerente rejeitada. Sem vínculo ativo, 404. Emenda de currentInvitation com mesma raiz invalida pendente pelo próximo comando, sem evento retroativo.
4. Troca de proprietário sintética: pendente invalidada somente na detecção, ator atual registrado; aceite antigo preservado; proprietário anterior sem leitura, atual com histórico empresarial. Sem implementar transferência real por este ensaio.
5. Limite now=StartsAtUtc rejeita aceite; worker×aceite final tem uma transição vencedora/rollback íntegro; Expire causal no início e registro tardio. GET não escreve. Recarregar paginação evidencia eventos materializados depois.
6. Merge×efetivação e cliente como Source/Survivor: pendentes revalidadas; terminais recebem somente projeção. Nenhum snapshot/aceite/CustomerId/reserva confirmada reescrito. Relógio fixo prova Source/Survivor posteriores no mesmo microssegundo e criação após merge já concluído; ObservedIdentityReviewId ausente/divergente na criação ou presente em outro Kind é recusado. Efetivação seguida de remarcação/transferência aceita e unificação conserva auditoria/projeção; adulteração de campos estáveis ou da prova de origem continua recusada.
7. Simultaneidade: ausência de confirmação/configuração recusa; ambas consentidas permitem somente sobreposição do cliente; ação de reserva incluída somente com prova M2 específica e raiz atual, nunca por whitelist genérica.
8. F2: criação Planned e pagamento único; prova no pagamento separado; NULL/UPDATE/DELETE/pagamento anterior recusados; fim do ciclo/saída preservam resolução/histórico próprio, terceiros/global sem exposição.
9. Eventos adulterados/duplicados/contexto/autoria/instante incoerentes geram o erro definido nas auditorias elegíveis, sem substituir associação temporal por ActorId.
10. Comparar baseline e fonte composta. Jornadas reais desktop/celular, CI padrão e revisão de código/segurança quando aplicar os consumidores; mocks não provam persistência. IA real, e-mail externo e QA global continuam na parada obrigatória.

## 8. Fora desta versão e maturidade

Sem transferência profissional/propriedade, correção/devolução F1, recorrência/edição/exclusão F2, novas exportações/retencão/destruição, IA real, e-mail externo, custos, credenciais, dados reais ou produção. Não perguntar retenção para bloquear auditoria readonly; decisão será necessária no recorte destrutivo correspondente.

**Acompanhamento corrente:** contrato aprovado na #75; exclusões F2 integradas e consumidor M2 integrado na #82. Estado final e evidências no [relatório do marco](../../evidencias/relatorio-parada-obrigatoria-2026-10-17.md). Esta atualização de maturidade não amplia allowlists nem comprova publicação.

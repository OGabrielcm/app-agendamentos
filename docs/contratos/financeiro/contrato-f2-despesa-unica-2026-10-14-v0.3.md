# F2 — primeira despesa única do financeiro pessoal

**Versão proposta:** v0.3, 14/10/2026. **Maturidade:** regras de produto aprovadas; contrato técnico em revisão; não implementado. Esta versão fecha o recorte técnico do [v0.1](contrato-f2-despesa-unica-2026-10-14-v0.1.md), que permanece preservado e inalterado. Nenhuma migration, rota, UI ou teste foi criado por este documento.

Esta versão preserva também o [v0.2](contrato-f2-despesa-unica-2026-10-14-v0.2.md) publicado em #69 `a8eeaac` e aplica a [revisão pública](https://github.com/OGabrielcm/app-agendamentos/pull/69#issuecomment-6180043013). Reconstruída dessas fontes e do handoff #71; pacote externo indisponível neste workspace. Não afirma recuperação byte a byte do rascunho anterior.

## Fontes e base

Base documental: branch `docs/m2-f2-approved-rules-2026-10-14` (PR #65), que compõe a identidade da PR #64. Regras aprovadas: [regras v2 §11.3 e §17.7](../../produto/regras-negocio-v2.md), ADR-63. Padrões reaproveitados do código F1 nessa base: `Finance/ManualBookingReceiptService`, `Finance/ManualBookingReceipt`, `Finance/PlanEntitlementService`, `Finance/SubscriptionPaidCycle`, migration `20261007133522_AddManualBookingReceipts`. Contratos consumidos: [F1 v1.2](contrato-f1-recebimento-manual-2026-10-07.md), [financeiro e planos v0.2](contrato-paralelo-financeiro-planos-2026-10-05.md), [auditoria profissional](../auditoria/contrato-auditoria-profissional-2026-10-07.md). A proposta F2 da PR #61 e o contrato produtor da PR #58 foram consultados apenas como referência histórica; nada deles é consumido como regra.

## Regras aprovadas — não reabertas aqui

Despesa única no financeiro pessoal. O próprio titular registra e marca paga. Valor positivo em BRL/centavos. A data informada é a de ocorrência, não a do pagamento. Categoria e descrição obrigatórias; comprovante opcional. Somente despesa paga reduz o realizado. O lançamento permanece no histórico pessoal do mesmo titular após sair da empresa, sem acesso da empresa, do proprietário, de colegas ou de terceiros.

Fora deste recorte: `CompanyId` ou rota empresarial, recorrência, edição/correção, reversão, exclusão, devolução/acerto, upload ou arquivo de comprovante, dashboard/totais/relatório, exportação gratuita financeira, retenção após exclusão de conta, preço/provedor/cobrança, IA real, e-mail externo e QA global. O limite é desta fatia; não é proibição permanente do produto.

## Modelo persistido

Dois fatos imutáveis, no padrão de `ManualBookingReceipts`: a despesa registrada e o pagamento. O estado é derivado da existência do pagamento, o que evita UPDATE em linha financeira e torna "pago uma vez" uma unicidade do banco.

### `PersonalExpenses` — entidade `Finance/PersonalExpense`

| Coluna | Tipo PostgreSQL | Regra |
| --- | --- | --- |
| `Id` | uuid PK | Gerado pelo servidor. |
| `CommandId` | uuid | Chave idempotente do comando de criação. |
| `PersonalOwnerId` | uuid | Titular = ator autenticado. FK → `AspNetUsers.Id` Restrict. |
| `CreatedById` | uuid | Autor; igual ao titular. FK → `AspNetUsers.Id` Restrict. |
| `AmountCents` | bigint | 1 até `FinancialMonetaryTerms.MaximumCents` (999999999999). |
| `Currency` | varchar(3) | Sempre `BRL`; não vem do cliente. |
| `OccurrenceDate` | date | Data de negócio sem fuso, informada pelo titular. |
| `Category` | varchar(60) | Texto livre aparado, não vazio. Sem taxonomia nova. |
| `Description` | varchar(500) | Texto livre aparado, não vazio. |
| `CreatedAtUtc` | timestamptz | Instante do servidor truncado a microssegundo antes de gravar. |

Todas as colunas nas duas tabelas são **NOT NULL**; nenhuma CHECK substitui essa exigência. IDs/titular/autor/pagador/commandId são UUIDs não vazios. Instantes, ocorrência, moeda, valor e textos obrigatórios não admitem NULL por SQL direto.

CHECKs: `CK_PersonalExpense_Identity` (`Id` e `CommandId` diferentes do UUID vazio); `CK_PersonalExpense_Author` (`"CreatedById" = "PersonalOwnerId"`); `CK_PersonalExpense_Amount` (`"AmountCents" BETWEEN 1 AND 999999999999 AND "Currency" = 'BRL'`); `CK_PersonalExpense_Text` (`length(btrim("Category")) > 0 AND length(btrim("Description")) > 0`); `CK_PersonalExpense_OccurrenceDate` (`"OccurrenceDate" BETWEEN DATE '2000-01-01' AND DATE '2099-12-31'`, limite técnico de sanidade).

Índices: único `(PersonalOwnerId, CommandId)`; chave alternativa única `(Id, PersonalOwnerId)` para a FK composta do pagamento; `(PersonalOwnerId, OccurrenceDate, Id)` para a listagem; `CreatedById`.

### `PersonalExpensePayments` — entidade `Finance/PersonalExpensePayment`

| Coluna | Tipo PostgreSQL | Regra |
| --- | --- | --- |
| `Id` | uuid PK | Gerado pelo servidor. |
| `CommandId` | uuid | Chave idempotente do comando de pagamento. |
| `ExpenseId` | uuid | Despesa paga; único. |
| `PersonalOwnerId` | uuid | Titular da despesa. |
| `PaidById` | uuid | Igual ao titular. FK → `AspNetUsers.Id` Restrict. |
| `PaidAtUtc` | timestamptz | Instante do servidor truncado a microssegundo; não substitui `OccurrenceDate`. |

FK composta `(ExpenseId, PersonalOwnerId)` → `PersonalExpenses(Id, PersonalOwnerId)` Restrict: o banco impede pagamento atribuído a outro titular. CHECKs: `CK_PersonalExpensePayment_Identity` e `CK_PersonalExpensePayment_Author` (`"PaidById" = "PersonalOwnerId"`). Índices: único `ExpenseId`; único `(PersonalOwnerId, CommandId)`; `PaidById`. Constraint trigger valida também `PaidAtUtc >= PersonalExpenses.CreatedAtUtc` e existência/titularidade da despesa na gravação; não confiar apenas no serviço.

### Migration aditiva proposta

`AddPersonalExpenses`, posterior a `20261008221200_AddCustomerIdentityMerges`; cria somente as duas tabelas, FKs, CHECKs e índices acima. Não altera tabelas existentes nem migrations anteriores. `Down` lança `NotSupportedException`, como F1: a reversão apagaria fatos financeiros. Em ambas as entidades, `SetAfterSaveBehavior(Throw)` em todas as propriedades e triggers PostgreSQL `BEFORE UPDATE OR DELETE` rejeitam sempre. Caminho EF não é proteção contra SQL direto. A API não oferece UPDATE ou DELETE. Essas guardas são independentes do Down protegido e devem ser atacadas por SQL real; nenhuma correção/reversão implícita. Aplicação apenas em QA descartável; produção segue janela própria.

## Estados e transições

| Estado derivado | Condição | Efeito |
| --- | --- | --- |
| `Planned` | Despesa sem pagamento. | Registrada; não reduz o realizado. |
| `Paid` | Existe exatamente um `PersonalExpensePayment`. | Reduz o realizado uma vez. |

Transições: criação → `Planned`; `Planned → Paid` somente pelo próprio titular com comando explícito. Não há `Paid → Planned`, cancelamento, edição ou exclusão nesta fatia. Valor, data, categoria, descrição e origem são imutáveis. Nenhum endpoint calcula total ou saldo; "reduz o realizado" é a semântica entregue ao consumidor futuro (dashboard), não um cálculo desta fatia.

## Direitos e acesso

O titular é sempre `PersonalExportCredential.Actor`; o cliente não escolhe titular, autor, pagador, instante, moeda ou estado.

| Operação | Exige |
| --- | --- |
| Criar com `commandId` novo | Credencial/sessão válidas e o mesmo direito do F1 modo `Personal`: ciclo pessoal pago vigente ou benefício de ciclo empresarial pago vigente de empresa da qual o ator é proprietário atual. É a fonte de `PersonalAsync(actor).CanCreateFinancialEntries`. Sem ele: 403 `PERSONAL_FINANCIAL_RIGHT_REQUIRED`. |
| Replay de comando já persistido | Credencial válida e o comando ser do próprio ator; não exige direito de nova criação (padrão F1). |
| Marcar paga | Credencial válida e despesa própria. É resolução de registro existente, preservada após fim do ciclo conforme o contrato de planos; não exige ciclo vigente. Decisão já consumida do contrato financeiro; não requer reconfirmação de produto. |
| Listar, detalhe, consultar comando | Credencial válida e titularidade. `canReadFinancialHistory` pessoal já é sempre verdadeiro. |

`FinanceiroDespesasGerir`, grants empresariais, propriedade de empresa e `CanManageUsers` não dão acesso a despesas de outra pessoa. Detalhe/pagamento de despesa de outro titular ou inexistente responde 404, sem revelar existência. A consulta de comando é restrita ao ator e segue a tabela HTTP: chave ausente nesse escopo responde 200 com state=NotFound, igualmente para chave existente somente para outro titular. Saída de vínculo não altera nada: a despesa não referencia empresa.

## HTTP

Controlador próprio `PersonalExpensesController`, `[Authorize]`, `ResponseCache(NoStore = true, Location = None)` em todas as respostas, inclusive erros. Campos desconhecidos são recusados pelo `UnmappedMemberHandling` existente (400).

| Rota | Entrada | Sucesso |
| --- | --- | --- |
| `POST /api/v2/particular/despesas` | `CreatePersonalExpenseInput { commandId, amountCents, occurrenceDate, category, description }` | 200 `PersonalExpenseDto` (primeira vez e replay idênticos). |
| `GET /api/v2/particular/despesas?status=&limit=50&cursor=` | `status` opcional `Planned`/`Paid`; `limit` 1–100 | 200 `PersonalExpensePageDto { items, nextCursor }`. |
| `GET /api/v2/particular/despesas/{id}` | — | 200 `PersonalExpenseDto`. |
| `POST /api/v2/particular/despesas/{id}/marcar-paga` | `MarkPersonalExpensePaidInput { commandId }` | 200 `PersonalExpenseDto` em `Paid`. |
| `GET /api/v2/particular/despesas/comandos/{commandId}` | — | 200 `PersonalExpenseCommandDto { commandId, state, expense }`, `state` = `NotFound`, `Created` ou `MarkedPaid`. |

`PersonalExpenseDto { id, amountCents, currency, occurrenceDate, category, description, status, createdAtUtc, paidAtUtc }`; `paidAtUtc` é nulo em `Planned`. Não expõe IDs de outras pessoas, empresa, saldo ou direito.

Validação de entrada (400 `DADOS_INVALIDOS`, nada persistido): `commandId` ausente/vazio; `amountCents` ausente, não inteiro, ≤ 0 ou acima do máximo; `occurrenceDate` fora de `YYYY-MM-DD` ou do intervalo técnico; `category` ou `description` ausentes, vazias após trim, acima de 60/500 caracteres ou com caracteres de controle; campos extras como `currency`, `status`, `paidAtUtc`, `personalOwnerId`; `limit`, `status` ou `cursor` inválidos. Texto é armazenado aparado; a comparação de idempotência usa o valor aparado com igualdade ordinal.

| Código | Quando |
| --- | --- |
| 401 | Credencial, conta ou sessão inválida/revogada. |
| 403 `PERSONAL_FINANCIAL_RIGHT_REQUIRED` | Criação nova sem direito vigente no instante final. |
| 404 `RECURSO_NAO_ENCONTRADO` | Despesa inexistente ou de outro titular. |
| 409 `EXPENSE_COMMAND_MISMATCH` | Mesma chave com payload, despesa ou tipo de comando diferente. |
| 409 `EXPENSE_ALREADY_PAID` | Outra chave tenta pagar despesa já paga. |
| 409 `EXPENSE_CONCURRENCY_RETRY` | Conflito serializável sem comando próprio persistido; consultar o comando antes de repetir. |

Cursor: codificação Base64Url não é autenticação nem assinatura. Uma alteração que preserve sintaxe, ator, versão, filtro e posição válida é apenas outra posição, permitida; não concede dados de outro titular nem cobre snapshot entre páginas. Não prometer recusa de toda adulteração. Base64Url versionado `1|personal-expenses|{actor}|{status|-}|{OccurrenceDate}|{Id}`, ordenação `OccurrenceDate` desc, `Id` desc, mesmo formato defensivo do F1; cursor de outro ator, filtro ou formato é 400.

## Escrita, idempotência e concorrência

As duas escritas usam `IsolationLevel.Serializable`, no padrão de `ManualBookingReceiptService.ConfirmAsync`.

**Criar.** Validar entrada → `LockCredentialAsync` (FOR SHARE em `AspNetUsers` e `BrowserSessions`) → `VerifyAsync` → procurar `commandId` do ator nas **duas** tabelas. Se existir como criação com o mesmo payload aparado, devolver o fato persistido; se existir com outro payload ou como pagamento, 409 `EXPENSE_COMMAND_MISMATCH`. Senão, selecionar a prova paga (mesma regra do modo `Personal` do F1), travá-la FOR SHARE (`SubscriptionPaidCycles` e, para benefício, `Empresas`), revalidar credencial em contexto novo, obter um instante único, verificar credencial e prova nesse instante (`FixedClock`), inserir despesa e auditoria, `SaveChanges`, recarregar os valores persistidos, mapear a resposta e só então `Commit`.

**Marcar paga.** Validar → travar/verificar credencial → procurar `commandId` nas duas tabelas: pagamento da mesma despesa devolve o fato; outro uso é 409. Depois, `SELECT … FROM "PersonalExpenses" WHERE "Id" = @id AND "PersonalOwnerId" = @actor FOR UPDATE`; ausente é 404; pagamento existente é 409 `EXPENSE_ALREADY_PAID`. Obter o instante, verificar a credencial nesse instante, inserir pagamento e auditoria, recarregar, mapear e confirmar.

A seleção da prova paga deve reutilizar a semântica já integrada do F1. Se extraída para helper compartilhado, F1 não muda de comportamento e suas regressões continuam passando.

Conflitos `40001`, `40P01` e `23505`, procurados em toda a cadeia de exceções como em `ManualBookingReceiptService.Concurrent`, causam rollback e reconciliação em contexto novo: procurar a chave própria nas duas tabelas após revalidar credencial/titularidade. Comando próprio com payload/tipo/recurso diferentes tem precedência: 409 `EXPENSE_COMMAND_MISMATCH`, inclusive se já houver pagamento. Mesmo comando/payload devolve o fato. Só se não houver chave própria: pagamento existente é 409 `EXPENSE_ALREADY_PAID`; restante é 409 `EXPENSE_CONCURRENCY_RETRY`. Serializable também detecta o uso concorrente da mesma chave em criação e pagamento, já que cada transação lê as duas tabelas. Nenhum retry automático esconde o conflito.

Os instantes são truncados a microssegundo antes do save e a resposta vem dos valores recarregados na mesma transação (lição do ADR-61), para que POST, detalhe, lista, consulta de comando e replay sejam iguais byte a byte. Erro de rede, 5xx ou resposta ilegível podem significar commit. A UI conserva o `commandId` e bloqueia novo envio até consultar `/comandos/{commandId}`. O armazenamento local contém somente IDs, tipo do comando e SHA-256 opaco do payload canônico, sem valor, categoria ou descrição.

Replay devolve o detalhe corrente do mesmo fato: uma criação já paga pode retornar Paid. Igualdade exata POST/leitura/replay vale para o mesmo estado persistido, sem cache de uma resposta Planned antiga. A mesma chave não cria segundo fato/evento e nunca paga por inferência.

## Auditoria atômica e produtor de evento

O fato, o comando (embutido no fato como `CommandId`, padrão F1) e o `AuditEvent` são gravados no mesmo `SaveChanges` da mesma transação. Falha antes do commit desfaz tudo; replay não cria novo evento.

| Campo | `DespesaPessoal.Criada` | `DespesaPessoal.MarcadaPaga` |
| --- | --- | --- |
| `ActorId` | Titular | Titular |
| `EmpresaId` | `null` | `null` |
| `ResourceId` | `PersonalExpenses.Id` | `PersonalExpenses.Id` (pagamento único por `ExpenseId`) |
| `OccurredAt` | `CreatedAtUtc` | `PaidAtUtc` |
| `Reason` | `null` | `null` |

Descritor do produtor para o contrato consumidor temporal, nos termos exigidos pelo [contrato de auditoria profissional](../auditoria/contrato-auditoria-profissional-2026-10-07.md):

- **Ação e recurso:** as duas ações acima; recurso tipado `PersonalExpense`.
- **Contexto:** particular; `EmpresaId` nulo; sem empresa ou vínculo.
- **Pessoa afetada:** `PersonalOwnerId`, igual ao autor por CHECK.
- **Raiz de acordo:** não aplicável. A despesa não pertence a acordo, não pode ser associada a vínculo atual ou passado e não deve ser incluída em auditoria profissional ou empresarial.
- **Instante causal:** `CreatedAtUtc` ou `PaidAtUtc`. `OccurrenceDate` é data de negócio e não serve como instante causal.
- **Unidade transacional:** a transação Serializable descrita acima; prova imutável nas duas tabelas.

`OperationsService.AuditAsync` atualmente lê eventos globais sem allowlist; por isso recebe as novas ações automaticamente se nada mudar. **Gate obrigatório antes de publicar produtores F2:** excluir nominalmente `DespesaPessoal.Criada` e `DespesaPessoal.MarcadaPaga` na consulta global, antes de ordenação/Take/projeção. `CanManageUsers`/AccountManager não dá acesso a esse histórico. Reason/EmpresaId nulos não ocultam uso/autoria financeira. Só um consumidor próprio aprovado pode reabrir a inclusão. Testar histórico/lista global, inclusive evento duplicado ou incoerente, sem vazamento.

Nenhum consumidor com allowlist recebe essas ações automaticamente. A allowlist de `PersonalAuditService`, que hoje também não inclui `RecebimentoManual.Confirmado`, só passa a exibi-las por um contrato consumidor versionado. As auditorias empresarial e profissional filtram por empresa e raiz e devem continuar excluindo-as.

## Privacidade, inventário e exportação

As coleções `PersonalExpenses` e `PersonalExpensePayments` não entram no [inventário F1](inventario-f1-recebimentos-manuais-2026-10-07.md), que cobre somente `ManualBookingReceipts`. Também ficam fora da exportação pessoal básica gratuita, que exclui o financeiro. A prévia de exclusão de conta já declara a dependência `financeiro` como `nao_integrada` com o bloqueio `FINANCEIRO_NAO_INTEGRADO`. A implementação mantém essa resposta, sem contar despesas nem alegar cobertura. As FKs Restrict para `AspNetUsers` fazem qualquer remoção futura de conta precisar tratar as coleções explicitamente. Um consumidor versionado de inventário, exportação ou retenção fica para depois e não entra nesta fatia.

## Interface mínima

Entrada em "Planos e financeiro" (particular): formulário com valor em BRL convertido para centavos inteiros sem truncamento, data de ocorrência, categoria e descrição; lista com estados vazio, `Planned`, `Paid`, erro e permissão (sem direito: lista visível, criação bloqueada com o motivo). Marcar paga pede confirmação explícita e mostra o instante do servidor. O rótulo deixa claro que a data informada é de ocorrência.

## Plano de testes

**PostgreSQL real** (infraestrutura de testes existente, sem mocks de persistência):

1. Validação 400 sem persistência: valor 0, negativo, acima do máximo, decimal ou string; data inválida ou fora do intervalo; categoria/descrição vazias, só espaços, longas ou com controle; campos extras; `commandId` vazio.
2. NOT NULL, UUIDs não vazios, CHECKs, FKs e triggers por SQL direto: valor 0, moeda ≠ BRL, autor ≠ titular, pagador ≠ titular, pagamento com titular divergente (FK composta), segundo pagamento da mesma despesa; UPDATE/DELETE de despesa/pagamento são recusados no PostgreSQL e via EF; NULL e pagamento anterior à criação recusados sem escrita parcial.
3. Direitos: sem ciclo → 403; ciclo pessoal e benefício de proprietário → 200; ciclo expirando exatamente no instante final → 403; sessão revogada → 401; replay de criação após expirar ciclo → 200 idêntico; nova criação após expirar → 403; marcar paga após expirar → 200.
4. Titularidade: outro usuário em detalhe/pagamento → 404; consulta de comando sem chave própria → 200 state=NotFound, sem revelar chave alheia; dono da empresa onde o titular trabalhou não obtém acesso; após a saída do vínculo o titular ainda lista, detalha e marca paga.
5. Idempotência: mesmo comando e payload → mesma linha, mesma resposta e um evento; payload diferente → 409; chave de criação usada em pagamento e chave de pagamento usada em outra despesa → 409.
6. Concorrência real: duas criações com a mesma chave → uma linha; dois pagamentos com chaves distintas → um pagamento, um evento e um 409 `EXPENSE_ALREADY_PAID`; mesma chave usada ao mesmo tempo em criação e pagamento → no máximo um fato. Reconciliação divergente retorna COMMAND_MISMATCH antes de ALREADY_PAID/CONCURRENCY_RETRY.
7. Atomicidade: falha forçada na inserção da auditoria (interceptor de teste) → nenhuma despesa e nenhum pagamento.
8. Datas e precisão: `OccurrenceDate` intacta com qualquer `PaidAtUtc`; data perto da meia-noite em UTC−3; relógio submicrossegundo com igualdade exata entre POST, detalhe, lista, comando e replay.
9. Auditoria: dois eventos com `EmpresaId` nulo e `OccurredAt` igual ao fato; ausentes das auditorias particular antes de consumidor aprovado, empresarial, profissional e operacional global. O consumidor particular versionado é verificado separadamente pela prova das duas tabelas.
10. Privacidade: com despesa presente, a prévia de exclusão continua `nao_integrada` e bloqueada, e a exportação pessoal gratuita não muda.
11. Paginação: filtro de estado/ordem; cursor malformado, versão/filtro/ator divergentes → 400. Cursor sintaticamente válido com outra posição própria → página filtrada, sem vazamento; não exigir autenticação inexistente.
12. Migration: modelo EF sem drift, aplicação sobre banco sintético preenchido, `Down` recusado. Regressões F1 inalteradas.

**Jornada real** (runner isolado, desktop e celular, titular sintético exclusivo por viewport e ciclo `SyntheticTest`): estado vazio → criar → `Planned` → marcar paga com confirmação → `Paid` após reload; titular sem ciclo vê a lista e a criação bloqueada. Mocks verificam apenas apresentação, incluindo o bloqueio por resultado incerto. CI e evidência se referem ao SHA verificado, não à produção.

## Decisões pendentes fora desta fatia

Nenhuma regra adicional é indispensável à primeira despesa. Marcar paga após fim do ciclo é resolução já prevista; categoria livre de 1 a 60 caracteres é limite técnico desta entrega, sem taxonomia nova. Período de totais futuros (ocorrência/pagamento), cobrança/provedor, recorrência/correção e retenção exigem recortes próprios; esta versão guarda ambos os fatos e não calcula saldo.

## Verificação desta versão

Somente documentação: validador documental e testes do validador. Nenhum teste de aplicação foi executado.

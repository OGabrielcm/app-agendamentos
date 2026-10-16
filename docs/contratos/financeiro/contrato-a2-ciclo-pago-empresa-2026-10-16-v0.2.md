# A2 — registro administrativo de ciclo pago empresarial

**Versão proposta:** v0.2, 16/10/2026. **Maturidade:** autoridade de produto aprovada por Gabriel; contrato técnico final proposto para aprovação do orquestrador; não implementado. Esta versão fecha o desenho técnico da [v0.1](contrato-a2-ciclo-pago-empresa-2026-10-15.md), que permanece preservada e inalterada. Nenhuma migration, rota, UI ou teste foi criado por este documento.

## Fontes e base

Base: main `adebbc7`. Revisões aplicadas: [pré-revisão da v0.1](https://github.com/OGabrielcm/app-agendamentos/pull/80#issuecomment-6204230213) e o [encaminhamento do orquestrador](https://github.com/OGabrielcm/app-agendamentos/pull/80#issuecomment-6214990475), que declarou os itens 1–5 bloqueantes. Regras: [regras v2 §12](../../produto/regras-negocio-v2.md), ADR-70 (autoridade A2). Contratos consumidos: [financeiro e planos](contrato-paralelo-financeiro-planos-2026-10-05.md), [F1](contrato-f1-recebimento-manual-2026-10-07.md), [F2 v0.3](contrato-f2-despesa-unica-2026-10-14-v0.3.md), [coordenação de 15/10](../../planejamento/coordenacao-codex-claude-2026-10-15.md). Código conferido: `Finance/SubscriptionPaidCycle`, `Finance/PlanEntitlementService`, `Finance/PlanEntitlementPolicy`, `Finance/ManualBookingReceiptService`, `Controllers/PlanEntitlementsController`, `Companies/CompanyPilotAdministration`, `Companies/CompanyAuditService`, `Operations/OperationsService`, `Privacy/PrivacyInventoryService`, `Accounts/AccountAdministration`, `Accounts/PersonalDataExportContracts`, `Configuration/AuthenticationSetup`, migration `20261005181534_AddPlanRightsAndFinancialTermConditions`, `frontend/src/App.tsx` e `AccountsPage.tsx`.

### Itens bloqueantes da revisão e onde são resolvidos

| Item | Resolução nesta versão |
| --- | --- |
| 1. Imutabilidade de `SubscriptionPaidCycles` só no EF | [Migration aditiva](#migration-aditiva-e-imutabilidade-sql): triggers SQL `BEFORE UPDATE OR DELETE` nas duas tabelas, `Down` recusado e impacto nos testes F1 atuais. |
| 2. Ciclo errado sem correção; upgrade no meio do ciclo | [Vigência e limites](#vigência-sobreposição-e-limites-de-intervalo) e [pendências](#decisões-pendentes-de-produto-e-operação): upgrade/downgrade fora da A2; limites técnicos reduzem o dano; correção fica como decisão D-A2-1, sem SQL manual. |
| 3. Evento entra na auditoria do proprietário | [Auditoria](#auditoria-atômica-e-visibilidade): exclusão nominal em `CompanyAuditService` e no inventário empresarial; presença apenas na auditoria global de operação. |
| 4. DTOs, códigos 409, hash, schema, intervalos, microssegundos | [HTTP](#http), [hash canônico](#comando-hash-canônico-e-idempotência), [schema](#modelo-persistido), [limites](#vigência-sobreposição-e-limites-de-intervalo). |
| 5. Ordem 403/404 e comando de admin revogado | [Autorização](#autorização-e-ordem-de-avaliação). |

## Escopo e limites

Registrar um pagamento já aprovado fora do sistema como novo `SubscriptionPaidCycle` empresarial, por quem tem `CanManageUsers` no momento da escrita. Somente inserção: nenhuma rota altera, encurta, cancela ou apaga ciclo.

Fora desta fatia: cobrança, preço, valor, moeda, gateway/provedor, fatura, dívida (`DebtState=Unknown` permanece), upgrade/downgrade dentro do período, compensação/correção de ciclo, alteração de piloto (`PilotoAtivo`), `LimiteEspacos`, `AssinaturaAtiva`, transferência de propriedade, ciclo pessoal (`PersonalOwnerId`), IA real, e-mail externo e QA global. Nenhuma duração comercial padrão: o administrador informa o período do pagamento aprovado.

## Modelo persistido

### `SubscriptionPaidCycles` (existente, sem colunas novas)

A escrita A2 grava sempre: `PersonalOwnerId = null`, `CompanyId` da rota, `SpaceLimit` ∈ {5, 10, 20}, `StartsAtUtc`/`EndsAtUtc` do comando, `RecordedAtUtc` = instante do servidor truncado a microssegundo, `Origin = ApprovedPayment` e `EvidenceReference` do comando. O cliente nunca envia origem, titular pessoal, empresa no corpo, instante de registro ou flags. CHECKs existentes (`CK_PaidCycle_Context`, `_Period`, `_Capacity`, `_Origin`, `_Evidence`), GiST `excl_paid_cycle_company` e unicidade `(Origin, EvidenceReference)` continuam a garantia final; a validação do serviço só produz mensagens melhores.

`SyntheticTest` continua restrito a fixtures, seeds e massa sintética; a A2 nunca o grava. A unicidade `(Origin, EvidenceReference)` permite a mesma referência nas duas origens; isso é intencional e a checagem de duplicidade A2 considera só `ApprovedPayment`.

### `CompanyPaidCycleCommands` — entidade `Finance/CompanyPaidCycleCommand`

| Coluna | Tipo PostgreSQL | Regra |
| --- | --- | --- |
| `Id` | uuid PK | Gerado pelo servidor. |
| `ActorId` | uuid | Administrador autenticado. FK → `AspNetUsers.Id` Restrict. |
| `CommandId` | uuid | Chave idempotente informada pelo cliente. |
| `CompanyId` | uuid | Empresa da rota. FK → `Empresas.Id` Restrict. |
| `CycleId` | uuid | Ciclo criado. FK → `SubscriptionPaidCycles.Id` Restrict. |
| `PayloadHash` | varchar(64) | SHA-256 hexadecimal minúsculo do payload canônico. |
| `RecordedAtUtc` | timestamptz | Igual a `SubscriptionPaidCycles.RecordedAtUtc` do ciclo. |

Todas as colunas são NOT NULL. CHECKs: `CK_PaidCycleCommand_Identity` (`Id`, `ActorId`, `CommandId`, `CompanyId` e `CycleId` diferentes do UUID vazio) e `CK_PaidCycleCommand_Hash` (`"PayloadHash" ~ '^[0-9a-f]{64}$'`). Índices: único `(ActorId, CommandId)`, único `CycleId`, `CompanyId`.

Trigger `TR_PaidCycleCommand_Coherent` (`BEFORE INSERT`): recusa com ERRCODE `23514` se o ciclo referenciado não tiver `CompanyId = NEW."CompanyId"`, `PersonalOwnerId IS NULL`, `Origin = 'ApprovedPayment'` e `RecordedAtUtc = NEW."RecordedAtUtc"`. A FK composta foi descartada porque o EF não modela chave alternativa com `CompanyId` anulável. O ciclo é inserido antes do comando no mesmo `SaveChanges`, pela dependência de FK.

### Migration aditiva e imutabilidade SQL

`AddCompanyPaidCycleCommands`, posterior à última migration integrada no momento da composição. A ordem segue a coordenação: uma migration por vez; quem integra por último recria só a própria migration e compõe o `ModelSnapshot`. Conteúdo:

1. Tabela, FKs, CHECKs, índices e trigger de coerência acima.
2. Função `reject_paid_cycle_fact_mutation()` e triggers `TR_SubscriptionPaidCycle_Immutable` em `SubscriptionPaidCycles` e `TR_CompanyPaidCycleCommand_Immutable` em `CompanyPaidCycleCommands`, `BEFORE UPDATE OR DELETE FOR EACH ROW`, sempre recusando com ERRCODE `23514` e `CONSTRAINT` igual ao nome do trigger. É o mesmo padrão de `TR_CustomerDuplicateReview_Immutable`. Vale para todas as linhas de ciclo, pessoais, empresariais e sintéticas, como o `SetAfterSaveBehavior(Throw)` já declara no EF.
3. `CompanyPaidCycleCommand` recebe `SetAfterSaveBehavior(Throw)` em todas as propriedades.
4. `Down` lança `NotSupportedException`, como `20261005181534` e F2: a reversão removeria a proteção de fatos financeiros. Migrations já integradas não são editadas.

O `TRUNCATE` não aciona triggers de linha e continua possível para quem tem privilégio de dono da tabela. O fixture de testes (`PostgresFixture`: `TRUNCATE … CASCADE`) depende disso. A proteção cobre a aplicação e o SQL comum; privilégio de manutenção do banco é questão operacional fora deste contrato.

**Impacto obrigatório nos testes atuais.** Dois testes F1 alteram ciclo por SQL e falharão com a trigger: `ManualBookingReceiptTests.cs:270` (`ExecuteUpdateAsync` em `EndsAtUtc`) e o caso `"cycle"` de `ManualBookingReceiptSecurityTests.cs:314` (`UPDATE "SubscriptionPaidCycles"`). A PR de implementação reescreve esses testes sem afrouxar a asserção. O fim do ciclo passa a ser simulado pelo tempo: ciclo criado com `EndsAtUtc` no instante desejado e relógio de teste avançado. O caso de segurança passa a provar a mesma recusa quando o ciclo deixa de estar vigente entre a primeira leitura e o instante final. A PR lista esse ajuste explicitamente para revisão. Nenhum outro UPDATE/DELETE em ciclos foi encontrado na base `adebbc7` (busca em `backend/`).

## Autorização e ordem de avaliação

Controlador `CompanyPaidCyclesAdminController`, `[ApiController, Authorize(Policy = "AccountManager"), RequestSizeLimit(8192), ResponseCache(NoStore = true, Location = None)]`. Todas as respostas, inclusive erros, levam `Cache-Control: no-store`. A credencial é `PersonalExportCredential.FromPrincipal(User)`. `ActorId` nunca é prova de autoridade: a autoridade é `CanManageUsers` lido do banco na transação.

| Ordem | Verificação | Falha |
| --- | --- | --- |
| 1 | Autenticação (JWT ou sessão de navegador). `OnTokenValidated` confere conta habilitada, convite concluído, `SecurityStamp`, igualdade da claim `manageUsers` com o banco e sessão ativa. | 401 `NAO_AUTENTICADO` |
| 2 | Política `AccountManager` (claim `manageUsers=true`), antes do model binding. | 403 `ACESSO_NEGADO` |
| 3 | Entrada estrutural e semântica sem banco (seção HTTP). | 400 |
| 4 | Dentro da transação: `FOR SHARE` em `AspNetUsers` do ator e em `BrowserSessions` quando houver `sid`; `credential.VerifyAsync`. | 401 `NAO_AUTENTICADO` |
| 5 | Mesma linha travada: `CanManageUsers = true`, `AccessEnabled`, sem convite pendente. | 403 `ACESSO_NEGADO` |
| 6 | Empresa da rota. Só depois de 1–5. | 404 `RECURSO_NAO_ENCONTRADO` |
| 7 | Comando, limites, duplicidade e sobreposição. | 409 / 400 |

Consequências:

- Não administrador recebe sempre 403 em toda rota A2, para empresa existente ou não, com corpo válido ou não. Por isso não consegue enumerar empresas, comandos ou formato de entrada.
- Revogar `CanManageUsers` troca o `SecurityStamp` (`AccountAdministration.UpdateAsync`). Credencial antiga recebe 401 no passo 1, ou no passo 4 se a revogação confirmar entre a autenticação e a transação. Isso vale para POST, replay e `GET …/comandos/{commandId}`. O `FOR SHARE` na linha do ator faz a revogação concorrente esperar o commit do registro ou acontecer antes dele, nunca no meio. Credencial íntegra com flag falsa no banco recebe 403 no passo 5. Esse caso é teórico, porque a flag e o stamp mudam juntos, mas é verificado.
- Proprietário, profissional, grants financeiros (`FinanceiroPagamentosConfirmar`, `FinanceiroDespesasGerir`, `FinanceiroDashboardLer`, `FinanceiroRelatoriosExportar`) e propriedade histórica não concedem nada: só `CanManageUsers` atual conta.
- A CLI de piloto (`CompanyPilotAdministration`) não é reaproveitada nem ampliada.

## HTTP

Base `api/v2/administracao/empresas/{companyId:guid}/ciclos-pagos`.

| Rota | Entrada | Sucesso |
| --- | --- | --- |
| `GET …/ciclos-pagos` | — | 200 `CompanyPaidCycleListDto` |
| `POST …/ciclos-pagos` | `RegisterCompanyPaidCycleInput` | 200 `CompanyPaidCycleDto`, idêntico na primeira vez e no replay |
| `GET …/ciclos-pagos/comandos/{commandId:guid}` | — | 200 `CompanyPaidCycleCommandDto` |

DTOs (JSON camelCase, instantes em ISO 8601 UTC com `Z` e 6 casas decimais):

- `RegisterCompanyPaidCycleInput { commandId, startsAtUtc, endsAtUtc, spaceLimit, evidenceReference }` com `[JsonUnmappedMemberHandling(Disallow)]`. `startsAtUtc` e `endsAtUtc` chegam como **string** para validação exata do formato.
- `CompanyPaidCycleDto { id, companyId, startsAtUtc, endsAtUtc, spaceLimit, origin, recordedAtUtc }`. Não inclui `evidenceReference`, `ActorId`, nome do administrador, preço ou dívida.
- `CompanyPaidCycleListDto { companyId, companyName, evaluatedAtUtc, activeCycleId, items, hasMore }`. `items` contém até 100 ciclos da empresa, das duas origens, ordenados por `StartsAtUtc` desc e `Id` desc. `companyName` existe para o administrador confirmar a empresa antes de registrar, porque não há correção. `activeCycleId` usa `PlanEntitlementService.Active` no `evaluatedAtUtc`.
- `CompanyPaidCycleCommandDto { commandId, state, cycle }`, com `state` = `NotFound` ou `Applied`. O escopo é ator + empresa da rota: chave inexistente, chave de outro administrador ou chave do mesmo ator em outra empresa respondem igualmente 200 `NotFound`.

O GET de listagem lê com `IsolationLevel.RepeatableRead`, como `CompanyAuditService`, depois dos passos 1–6 sem travas de escrita.

### Validação de entrada (400, nada persistido)

`DADOS_INVALIDOS`:

- `commandId` ausente ou UUID vazio. Campo desconhecido: `origin`, `companyId`, `personalOwnerId`, `recordedAtUtc`, `price` e outros.
- Instante fora do formato `yyyy-MM-ddTHH:mm:ss[.f{1,6}]Z`: sem `Z`, com offset diferente, mais de 6 casas decimais (recusa em vez de truncar, para o hash ser igual ao valor persistido) ou ano fora de 2020–2099.
- `spaceLimit` ausente ou fora de {5, 10, 20}.
- `evidenceReference` ausente ou fora de `^[A-Za-z0-9][A-Za-z0-9._-]{0,149}$`. Assim ficam bloqueados espaço periférico, URL, e-mail, texto livre, quebra de linha e caracteres de controle. A comparação é ordinal e diferencia maiúsculas.

`CYCLE_INTERVAL_INVALID`: ver os limites abaixo. O passo 3 aplica a parte que não depende do relógio (`startsAtUtc < endsAtUtc`, duração). A parte relativa ao instante do servidor é avaliada na transação, depois da busca do comando.

### Códigos

| Código | Quando |
| --- | --- |
| 401 `NAO_AUTENTICADO` | Credencial, conta, stamp ou sessão inválida/revogada, inclusive revogação de `CanManageUsers`. |
| 403 `ACESSO_NEGADO` | Credencial válida sem `CanManageUsers` atual. |
| 400 `DADOS_INVALIDOS` | Entrada estrutural inválida. |
| 400 `CYCLE_INTERVAL_INVALID` | Limite de intervalo violado. |
| 404 `RECURSO_NAO_ENCONTRADO` | Empresa inexistente, somente para administrador autorizado. |
| 409 `PAID_CYCLE_COMMAND_MISMATCH` | Mesma chave do mesmo ator com hash ou empresa diferente. |
| 409 `PAID_CYCLE_EVIDENCE_DUPLICATE` | `EvidenceReference` já usada em ciclo `ApprovedPayment`, de qualquer empresa. |
| 409 `PAID_CYCLE_OVERLAP` | Período sobrepõe ciclo existente da empresa em `[)`. |
| 409 `PAID_CYCLE_FUTURE_START_REQUIRES_ACTIVE` | Início futuro sem ciclo vigente que ele renove. |
| 409 `PAID_CYCLE_CONCURRENCY_RETRY` | Conflito serializável sem comando próprio persistido; consultar o comando antes de repetir. |

As mensagens são em português, sem eco de `evidenceReference` nem dados de outra empresa.

## Vigência, sobreposição e limites de intervalo

Período UTC semiaberto `[StartsAtUtc, EndsAtUtc)`. Ciclos adjacentes (`novo.StartsAtUtc = anterior.EndsAtUtc`) são permitidos e formam renovação contínua; qualquer interseção é recusada. A GiST existente é a garantia final.

Limites técnicos propostos, avaliados no instante `now` do servidor dentro da transação (o mesmo usado em `RecordedAtUtc`):

| Regra | Valor | Motivo |
| --- | --- | --- |
| Duração | de 1 dia a 366 dias | Um erro de digitação (por exemplo, 2036) não bloqueia a empresa por anos, já que não há correção. Não define plano comercial. |
| Retroatividade | `StartsAtUtc ≥ now − 15 min` | Sem registro retroativo. A tolerância cobre o preenchimento do formulário e a diferença de relógio. Um início passado mudaria `Expired`, prova F1 e histórico já avaliado. |
| Início futuro | `StartsAtUtc ≤ now + 90 dias` | Limita reserva antecipada. |
| Início futuro sem ciclo vigente | só se existir ciclo da empresa ativo em `now`; com GiST, o novo começa em ou após o fim dele | Ver abaixo. |

O último limite vem do código atual, não de nova regra de produto. Em `PlanEntitlementPolicy.EnsureExistingCycleAllowsInvitationsAsync` e em `PlanEntitlementService.CompanyAsync` (`CanCreateInvitations`), qualquer ciclo existente (`cycles.Length > 0`) sem operação vigente bloqueia convites. Um ciclo só futuro numa empresa sem piloto e sem ciclo ativo bloquearia convites até começar, o que hoje é permitido com `cycles.Length == 0`. A alternativa seria mudar essa política para ignorar ciclos futuros, mas isso altera comportamento integrado e fica fora da A2. Por isso, início futuro só como renovação; caso contrário, o início deve ficar na tolerância de 15 minutos ("agora").

Esses quatro valores são limites técnicos conservadores: os mais restritivos que ainda permitem registrar e renovar. Relaxá-los depois é aditivo; endurecê-los depois de haver dados, não. Se o orquestrador considerar algum deles decisão de produto, ele vai a Gabriel como D-A2-3, sem bloquear o restante do desenho.

**Upgrade e downgrade dentro do período ficam fora da A2.** As regras §12 aprovadas não são revogadas. Este mecanismo não as implementa e não inventa encurtamento, ciclo paralelo ou crédito proporcional. Mudança de capacidade só acontece com um novo ciclo adjacente ao vigente, a partir do fim dele. Se o novo ciclo reduzir a capacidade, a seleção de espaços existente (`NeedsSpaceSelection`) passa a valer no início dele.

## Comando, hash canônico e idempotência

Payload canônico, UTF-8, linhas separadas por `\n` e sem `\n` final:

```text
a2-paid-cycle-command-v1
{companyId em formato "D" minúsculo}
{startsAtUtc em yyyy-MM-ddTHH:mm:ss.ffffffZ}
{endsAtUtc em yyyy-MM-ddTHH:mm:ss.ffffffZ}
{spaceLimit em inteiro invariante}
{evidenceReference exata}
```

`PayloadHash = lower(hex(SHA-256(payload)))`. O conjunto de caracteres da referência exclui `\n`, então a separação não é ambígua. Os instantes já chegam com no máximo 6 casas e são formatados com exatamente 6. O valor persistido em `timestamptz`, com precisão de microssegundo, é igual ao do hash. O prefixo de versão permite outro formato futuro sem colisão.

Regras:

- Chave `(ActorId, CommandId)`. A mesma `commandId` de outro administrador é outro comando.
- Mesma chave, mesmo hash e mesma empresa: devolve o ciclo persistido, depois dos passos 1–6 de autorização atual, sem reavaliar limites de tempo. O fato já existe e não cria segundo ciclo, comando ou evento.
- Mesma chave com hash ou empresa diferente: 409 `PAID_CYCLE_COMMAND_MISMATCH`, sem gravação.
- `EvidenceReference` não é chave de replay. Só a duplicidade é recusada.

`RecordedAtUtc = new DateTime(ticks - ticks % 10, Utc)` (ADR-61). A resposta é mapeada dos valores recarregados do banco na mesma transação, antes do commit. Assim, POST, replay, listagem e consulta de comando são iguais byte a byte para o mesmo ciclo.

## Transação e concorrência

`IsolationLevel.Serializable`, contexto novo por tentativa (padrão `ManualBookingReceiptService.ConfirmAsync`):

1. Validar entrada (400) e montar a credencial (401).
2. `BeginTransaction(Serializable)`. `FOR SHARE` em `AspNetUsers`/`BrowserSessions`, `VerifyAsync` (401), `CanManageUsers` (403).
3. `SELECT 1 FROM "Empresas" WHERE "Id" = @company FOR NO KEY UPDATE` (404 se ausente). Serializa escritas A2 da mesma empresa e mudanças de piloto (que usam `FOR UPDATE`), sem bloquear inserções com FK para a empresa (`FOR KEY SHARE`).
4. Buscar o comando `(ActorId, CommandId)`: replay ou 409 de divergência.
5. `now = clock.GetUtcNow()`. Limites relativos ao relógio (400/409).
6. Duplicidade de evidência em `ApprovedPayment` (409). Sobreposição na empresa, `StartsAtUtc < @end AND EndsAtUtc > @start` (409).
7. Inserir ciclo, comando e `AuditEvent` em um `SaveChanges`.
8. Revalidar a credencial em contexto novo com `FixedClock(now)` (padrão F1). Recarregar o ciclo `AsNoTracking`, mapear e só então `Commit`.

Erros reconhecidos em toda a cadeia de `InnerException`: `40001`, `40P01`, `23505` e também `23P01` (`ExclusionViolation` da GiST, ausente do `Concurrent` do F1 e acrescentado aqui). Eles causam rollback e reconciliação em contexto novo: repetir os passos 2–3 (401/403/404 continuam valendo) e aplicar a precedência:

1. Comando próprio com mesmo hash e empresa: 200 com o ciclo persistido.
2. Comando próprio divergente: 409 `PAID_CYCLE_COMMAND_MISMATCH`.
3. Evidência já usada: 409 `PAID_CYCLE_EVIDENCE_DUPLICATE`. Vem antes da sobreposição porque indica o mesmo pagamento já registrado.
4. Sobreposição existente: 409 `PAID_CYCLE_OVERLAP`.
5. Restante: 409 `PAID_CYCLE_CONCURRENCY_RETRY`.

Não há retry automático. Erros de trigger `23514` nunca são esperados no caminho normal e respondem 500 genérico com log sem payload.

**Commit incerto.** Timeout, erro de rede, 5xx ou resposta ilegível podem significar commit. A UI conserva `commandId` e o payload em memória e bloqueia novo envio com outra chave até `GET …/comandos/{commandId}` responder. `Applied` mostra o ciclo; `NotFound` permite reenviar **a mesma chave e o mesmo payload**. O `sessionStorage`, se usado, guarda só `companyId`, `commandId` e `PayloadHash`, nunca a referência de evidência.

## Auditoria atômica e visibilidade

O evento é gravado no mesmo `SaveChanges` do ciclo e do comando. Falha antes do commit desfaz os três; replay não cria evento.

| Campo | `AssinaturaEmpresa.CicloPagoRegistrado` |
| --- | --- |
| `ActorId` | Administrador real. Não é substituído por "sistema" para ocultar autoria. |
| `EmpresaId` | `CompanyId` |
| `ResourceId` | `SubscriptionPaidCycles.Id` |
| `OccurredAt` | `RecordedAtUtc` do ciclo |
| `Reason` | `null`. A evidência nunca vai para a auditoria. |

| Superfície | Comportamento |
| --- | --- |
| `OperationsService.AuditAsync`, auditoria global, somente `AccountManager` | **Aparece**, com o nome do administrador. É o público autorizado da ação. |
| `CompanyAuditService`, auditoria do proprietário | **Não aparece.** Exclusão nominal `x.Action != "AssinaturaEmpresa.CicloPagoRegistrado"` no `IQueryable` base, antes do cursor, da ordenação, do `Take` e da projeção, para não mudar a paginação nem expor o nome do administrador. |
| `ProfessionalAuditService`, `PersonalAuditService` | Não aparece. As allowlists atuais não incluem a ação e não são ampliadas. |
| Inventário de privacidade da empresa (`CompanyCountsAsync`) | Exclusão nominal da ação nas categorias `auditoria` e `autores_referenciados`, coerente com a auditoria do proprietário. |
| Inventário pessoal do administrador | Continua contando em `autoria_auditoria_empresa` (`EmpresaId != null && ActorId == actor`), que é a própria autoria dele. |
| Exportações pessoal e operacional da empresa | Não leem `AuditEvents`. Nenhuma mudança. |

A inclusão na auditoria do proprietário, com ou sem nome do administrador, só pode ser reaberta por um contrato consumidor próprio aprovado. O piloto (`Empresa.PilotoAtivado`, sem `ActorId`) não é precedente, porque vem da CLI.

## Efeitos nos direitos e nas fatias F1/F2

Nenhuma mudança de código em `PlanEntitlementService` ou `PlanEntitlementPolicy`. O ciclo novo é lido por `CompanyCyclesAsync`, com os efeitos que o código já produz:

- Ciclo vigente: `state` passa a `Paid`, ou `NeedsSpaceSelection` se houver espaços ativos acima de `SpaceLimit`. A capacidade passa a vir do ciclo, mesmo abaixo de `LimiteEspacos`. Com piloto ativo, `Paid` tem precedência na exibição, e o limite do ciclo rege `NeedsSpaceSelection`.
- Ciclo futuro de renovação: nada muda até o início. No instante `EndsAtUtc` do anterior, o novo assume sem lacuna.
- Fim sem renovação: `Expired` e `PAID_CYCLE_EXPIRED`, como hoje.
- Benefício pessoal do proprietário (`PersonalAsync`): ciclo empresarial vigente concede o direito financeiro pessoal. Com duas empresas, vale `OrderBy(CompanyId).First`, sem mudança.
- F1: o ciclo vira prova para `CompanyCash` e para o benefício do proprietário. `LockPaidProofAsync` (`FOR SHARE`) e a trigger se complementam.
- F2 v0.3: o benefício do proprietário habilita a criação de despesa pessoal.
- Exportação operacional da empresa: `CompanySpaceLimitAsync` e `CompanyOperationEnabledAsync` refletem o ciclo. Nenhum fato de ciclo é exportado.
- Inalterados: `DebtState = "Unknown"`, `PAYMENT_INTEGRATION_PENDING`, `DEBT_STATUS_UNKNOWN`, `PilotoAtivo`, `AssinaturaAtiva`, `LimiteEspacos`. `SYNTHETIC_PAYMENT_FACT` não aparece para `ApprovedPayment`.

## Privacidade, inventário e exportação

- `EvidenceReference` é identificador administrativo opaco. Não pode conter comprovante, URL individual, contato, token, dado bancário ou texto livre, o que o padrão de caracteres reforça. Não é projetada em DTO, auditoria, log nem mensagem de erro. Logs da rota não registram o corpo da requisição.
- A A2 não cria categoria nova de inventário nem exportação. `SubscriptionPaidCycles` e `CompanyPaidCycleCommands` não entram nas exportações gratuitas. A FK Restrict de `CompanyPaidCycleCommands.ActorId` para `AspNetUsers` obriga qualquer remoção futura de conta a tratar a autoria A2 explicitamente. Um consumidor de inventário/retenção dessa autoria fica pendente, fora desta fatia.
- O nome da empresa na listagem é dado já acessível a quem administra contas globais. Não expõe proprietário, membros, contatos nem agenda.

## Interface mínima

Estende o painel global existente em `App.tsx`, sem reimplementar `CanManageUsers`. Novo item de navegação "Ciclos pagos", visível sob a mesma condição de "Contas da equipe" e "Operação". O ocultamento na UI é só conveniência: o servidor é a autoridade.

Página `CompanyPaidCyclesPage.tsx`:

1. Campo de ID da empresa (UUID) e botão "Consultar". Mostra nome da empresa, ciclo vigente e lista de ciclos com início, fim, capacidade e origem. Estados: carregando, vazio, 404 "Empresa não encontrada", 403, erro.
2. Formulário: início e fim (data e hora no fuso de agenda informado pela API, mostrando também o UTC enviado), capacidade (5/10/20), referência do pagamento aprovado. Botão "Começar agora" preenche o início com o instante atual; início futuro só é oferecido quando há ciclo vigente.
3. Resumo de confirmação: empresa (nome e ID), período local e UTC, duração em dias, capacidade e referência. Exige marcar "Confirmo que o pagamento foi aprovado fora do sistema e que estes dados não poderão ser corrigidos nesta versão". Não há campo de preço, valor ou provedor.
4. Resultado: ciclo registrado; 409 com a mensagem do código; incerto, com botão "Verificar registro" que consulta o comando.

Desktop e celular, com os componentes existentes (`ErrorBox`, `Modal`, `Spinner`) e tokens do [DESIGN](../../../DESIGN.md).

## Plano de testes

**PostgreSQL real** (infraestrutura de integração existente, sem mock de persistência):

1. Autorização: anônimo → 401; usuário comum, proprietário, profissional e cada grant financeiro → 403 nas três rotas, com empresa existente, inexistente e corpo inválido (sem enumeração). Revogar `CanManageUsers` antes do POST → 401; revogar concorrentemente com o registro → ou registro antes da revogação, ou 401, nunca escrita depois da revogação. Admin revogado em replay e em `GET comandos` → 401. Sessão revogada → 401.
2. Validação: cada caso de `DADOS_INVALIDOS` e `CYCLE_INTERVAL_INVALID`, incluindo instante sem `Z`, 7 casas decimais, ano 2019/2100, capacidade 7, referência com espaço, `@`, `://` e 151 caracteres, campo `origin` extra. Nada persistido em nenhum caso.
3. Limites: duração de 1 dia e de 366 dias aceitas, de 366 dias + 1 µs recusada; início em `now − 15 min` aceito e um microssegundo antes recusado; início em `now + 90 dias` aceito com ciclo vigente; início futuro sem ciclo vigente → 409 `PAID_CYCLE_FUTURE_START_REQUIRES_ACTIVE`; replay depois de vencida a tolerância → 200 idêntico.
4. Sobreposição: adjacente aceito; interseção de 1 µs → 409 `PAID_CYCLE_OVERLAP`; empresas diferentes no mesmo período aceitas.
5. Evidência: mesma referência em outra empresa → 409 `PAID_CYCLE_EVIDENCE_DUPLICATE`; mesma referência existente só como `SyntheticTest` → aceita.
6. Idempotência: mesmo comando → mesma linha, mesmo JSON, um comando, um evento; hash diferente ou outra empresa → 409 `PAID_CYCLE_COMMAND_MISMATCH`; mesma `commandId` por outro administrador → ciclo independente; consulta de comando alheio ou de outra empresa → 200 `NotFound`. Vetor fixo de hash documentado no teste.
7. Concorrência real: dois POST simultâneos sobrepostos com chaves diferentes → um ciclo, um 409 (`OVERLAP` ou `CONCURRENCY_RETRY`); mesma chave simultânea → um ciclo e dois 200 iguais; mesma evidência em empresas diferentes → um ciclo e 409 `EVIDENCE_DUPLICATE`; precedência de `COMMAND_MISMATCH` na reconciliação. A GiST (`23P01`) é reconhecida na cadeia de exceções.
8. Imutabilidade SQL: `UPDATE` e `DELETE` em `SubscriptionPaidCycles` (pessoal, empresarial e sintético) e em `CompanyPaidCycleCommands`, por SQL direto e por EF → recusados com o nome do trigger, sem efeito parcial. `INSERT` de comando incoerente (outra empresa, `SyntheticTest`, instante diferente) → recusado. `Down` → `NotSupportedException`. Modelo EF sem drift.
9. Atomicidade: falha forçada na inserção do evento (interceptor de teste) → nenhum ciclo e nenhum comando; commit incerto simulado → consulta de comando reconcilia.
10. Precisão: relógio com submicrossegundo → `recordedAtUtc` igual em POST, replay, listagem e comando.
11. Auditoria: evento único com campos da tabela; presente em `/api/operacao/auditoria`; ausente da auditoria empresarial, inclusive com paginação completa por cursor ao redor do evento, sem lacuna nem duplicata; ausente das auditorias profissional e pessoal; inventário da empresa sem mudança de contagem; inventário pessoal do administrador incrementado.
12. Direitos: ciclo vigente → `Paid` e capacidade do ciclo; capacidade menor que os espaços ativos → `NeedsSpaceSelection`; piloto ativo + ciclo → `Paid`; renovação adjacente sem lacuna no instante de troca; fim → `Expired`; benefício do proprietário com duas empresas; dívida e piloto inalterados; prova F1 `CompanyCash` aceita com ciclo A2.
13. Regressões: F1 e planos completos, incluindo os dois testes reescritos pela trigger, sem afrouxar asserções.

**Jornada real** (runner isolado, desktop e celular, banco sintético, administrador e empresa sintéticos exclusivos por viewport, referências com prefixo `SINT-`): login do administrador → "Ciclos pagos" → consultar empresa → registrar "agora" → resumo e confirmação → ciclo na lista após reload → renovação adjacente → tentativa sobreposta mostra 409. Login de proprietário: o item não aparece, a URL direta da API dá 403 e a auditoria da empresa não mostra o evento. Mocks só para apresentação (estado incerto). Baseline antes da mudança, `/code-review` e `/security-review` (autorização e constraints), CI da fonte composta. A evidência vale para o SHA verificado, não para produção.

## Decisões pendentes de produto e operação

Nenhuma delas é decidida aqui e nenhuma impede implementar a A2 em ambiente sintético. Todas impedem usar a A2 em produção, que já espera a parada obrigatória.

| ID | Pendência | Estado nesta versão |
| --- | --- | --- |
| D-A2-1 | Correção de ciclo registrado errado. | Opções para Gabriel: (A) fato compensatório append-only, por exemplo revogação com motivo, consultado pelos direitos; (B) fora do produto, só restauração operacional aprovada com backup; (C) híbrido. O schema A2 é compatível com qualquer uma: imutabilidade e comando são aditivos, e uma compensação seria tabela nova. Até a decisão, os limites de intervalo, a confirmação explícita e o nome da empresa reduzem o risco. SQL manual em produção não é saída padrão. |
| D-A2-2 | Upgrade/downgrade dentro do período (§12: proporcional, crédito, falha de cobrança). | Fora da A2. Exige preço, cobrança e provedor. Só renovação adjacente com nova capacidade. |
| D-A2-3 | Valores dos limites técnicos (1–366 dias, −15 min, +90 dias, início futuro só como renovação). | Proposta técnica para o orquestrador; se for decisão de produto, vai a Gabriel. |
| D-A2-4 | Preço, valor, moeda, cobrança, provedor, fatura e dívida. | Não decididos. Nenhum campo nem padrão fictício. |
| D-A2-5 | Como o administrador recebe o ID da empresa e a referência do pagamento aprovado. | Fluxo operacional fora do sistema; a UI só recebe os valores. |
| D-A2-6 | Consumidor de inventário/retenção da autoria A2 e eventual exibição ao proprietário. | Pendente de contrato consumidor. |

## Produção e parada

Contrato, aprovação e CI não autorizam registro em produção, migration ou startup manual, credenciais, custos, dados reais ou publicação. O CD automático espera a parada obrigatória. Parar antes de IA real, e-mail externo e QA global.

## Verificação desta versão

Somente documentação: validador documental e testes do validador. Nenhum teste de aplicação foi executado. Leituras de código na main `adebbc7`.

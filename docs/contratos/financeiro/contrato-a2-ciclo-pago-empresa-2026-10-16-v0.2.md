# A2 — registro administrativo de ciclo pago empresarial

**Versão proposta:** v0.2, 16/10/2026. **Maturidade:** autoridade de produto aprovada por Gabriel; contrato técnico final proposto para aprovação do orquestrador; não implementado. Esta versão fecha o desenho técnico da [v0.1](contrato-a2-ciclo-pago-empresa-2026-10-15.md), que permanece preservada e inalterada. Nenhuma migration, rota, UI ou teste foi criado por este documento. Incorpora a decisão de Gabriel de 16/10/2026 sobre D-A2-1: correção por [revogação append-only](#revogação-de-ciclo-d-a2-1-decidida).

## Fontes e base

Base: main `adebbc7`. Revisões aplicadas: [pré-revisão da v0.1](https://github.com/OGabrielcm/app-agendamentos/pull/80#issuecomment-6204230213) e o [encaminhamento do orquestrador](https://github.com/OGabrielcm/app-agendamentos/pull/80#issuecomment-6214990475), que declarou os itens 1–5 bloqueantes. Regras: [regras v2 §12](../../produto/regras-negocio-v2.md), ADR-70 (autoridade A2). Contratos consumidos: [financeiro e planos](contrato-paralelo-financeiro-planos-2026-10-05.md), [F1](contrato-f1-recebimento-manual-2026-10-07.md), [F2 v0.3](contrato-f2-despesa-unica-2026-10-14-v0.3.md), [coordenação de 15/10](../../planejamento/coordenacao-codex-claude-2026-10-15.md). Código conferido: `Finance/SubscriptionPaidCycle`, `Finance/PlanEntitlementService`, `Finance/PlanEntitlementPolicy`, `Finance/ManualBookingReceiptService`, `Controllers/PlanEntitlementsController`, `Companies/CompanyPilotAdministration`, `Companies/CompanyAuditService`, `Operations/OperationsService`, `Privacy/PrivacyInventoryService`, `Accounts/AccountAdministration`, `Accounts/PersonalDataExportContracts`, `Configuration/AuthenticationSetup`, migration `20261005181534_AddPlanRightsAndFinancialTermConditions`, `frontend/src/App.tsx` e `AccountsPage.tsx`.

### Itens bloqueantes da revisão e onde são resolvidos

| Item | Resolução nesta versão |
| --- | --- |
| 1. Imutabilidade de `SubscriptionPaidCycles` só no EF | [Migration](#migration-e-imutabilidade-sql): triggers SQL `BEFORE UPDATE OR DELETE` em ciclos, comandos e revogações; a única alteração aceita num ciclo é a marcação única de revogação. `Down` recusado e impacto nos testes F1 atuais. |
| 2. Ciclo errado sem correção; upgrade no meio do ciclo | [Revogação](#revogação-de-ciclo-d-a2-1-decidida) (D-A2-1 decidida por Gabriel em 16/10/2026) e [vigência e limites](#vigência-sobreposição-e-limites-de-intervalo): fato compensatório append-only com motivo; upgrade/downgrade fora da A2. Sem SQL manual. |
| 3. Evento entra na auditoria do proprietário | [Auditoria](#auditoria-atômica-e-visibilidade): exclusão nominal em `CompanyAuditService` e no inventário empresarial; presença apenas na auditoria global de operação. |
| 4. DTOs, códigos 409, hash, schema, intervalos, microssegundos | [HTTP](#http), [hash canônico](#comando-hash-canônico-e-idempotência), [schema](#modelo-persistido), [limites](#vigência-sobreposição-e-limites-de-intervalo). |
| 5. Ordem 403/404 e comando de admin revogado | [Autorização](#autorização-e-ordem-de-avaliação). |

## Escopo e limites

Registrar um pagamento já aprovado fora do sistema como novo `SubscriptionPaidCycle` empresarial, por quem tem `CanManageUsers` no momento da escrita, e revogar um ciclo registrado errado com motivo obrigatório. Nenhuma rota edita, encurta ou apaga ciclo: a revogação é fato novo, e o ciclo original continua no histórico.

Fora desta fatia: cobrança, preço, valor, moeda, gateway/provedor, fatura, dívida (`DebtState=Unknown` permanece), upgrade/downgrade dentro do período, edição de ciclo, desfazer revogação, alteração de piloto (`PilotoAtivo`), `LimiteEspacos`, `AssinaturaAtiva`, transferência de propriedade, ciclo pessoal (`PersonalOwnerId`), IA real, e-mail externo e QA global. Nenhuma duração comercial padrão: o administrador informa o período do pagamento aprovado.

## Modelo persistido

### `SubscriptionPaidCycles` (existente, uma coluna nova)

A escrita A2 grava sempre: `PersonalOwnerId = null`, `CompanyId` da rota, `SpaceLimit` ∈ {5, 10, 20}, `StartsAtUtc`/`EndsAtUtc` do comando, `RecordedAtUtc` = instante do servidor truncado a microssegundo, `Origin = ApprovedPayment`, `EvidenceReference` do comando e `RevocationId = null`. O cliente nunca envia origem, titular pessoal, empresa no corpo, instante de registro ou flags. CHECKs existentes (`CK_PaidCycle_Context`, `_Period`, `_Capacity`, `_Origin`, `_Evidence`), GiST `excl_paid_cycle_company` e unicidade `(Origin, EvidenceReference)` continuam a garantia final, ambas restritas a ciclos não revogados (ver a migration). A validação do serviço só produz mensagens melhores.

Coluna nova `RevocationId uuid NULL`: marcador da revogação. Nasce nulo e só pode passar uma vez de nulo para o `Id` de uma linha de `CompanyPaidCycleRevocations` do mesmo ciclo. A trigger de guarda recusa qualquer outra alteração. A coluna não tem FK, para evitar FK circular com a revogação; a coerência é garantida pelas triggers dos dois lados. A entidade mantém `SetAfterSaveBehavior(Throw)` em todas as propriedades, e a marcação é feita por SQL parametrizado no serviço de revogação, nunca por rastreamento EF.

Filtro global EF `HasQueryFilter(x => x.RevocationId == null)`: todo leitor existente passa a ignorar ciclos revogados sem mudança de lógica. São eles, na base conferida, `PlanEntitlementPolicy` (`HasPersonalPaidCycleAsync`, `CompanyCyclesAsync`), `PlanEntitlementService.PersonalAsync` (ciclos e benefício), `ManualBookingReceiptService` (`SelectPaidProofAsync`, `EnsurePaidProofAsync`), `CompanyService` (linha 76) e `SeriesProposalService` (linha 217). Só a listagem administrativa, a revogação e a reconciliação usam `IgnoreQueryFilters()`. `CompanyPaidCycleCommand` e `CompanyPaidCycleRevocation` referenciam o ciclo só por FK, sem navegação, para não herdar o filtro.

`SyntheticTest` continua restrito a fixtures, seeds e massa sintética; a A2 nunca o grava nem o revoga. A unicidade `(Origin, EvidenceReference)` permite a mesma referência nas duas origens; isso é intencional e a checagem de duplicidade A2 considera só `ApprovedPayment` não revogado.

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

### `CompanyPaidCycleRevocations` — entidade `Finance/CompanyPaidCycleRevocation`

| Coluna | Tipo PostgreSQL | Regra |
| --- | --- | --- |
| `Id` | uuid PK | Gerado pelo servidor; é o valor gravado em `SubscriptionPaidCycles.RevocationId`. |
| `CycleId` | uuid | Ciclo revogado. FK → `SubscriptionPaidCycles.Id` Restrict. Único. |
| `CompanyId` | uuid | Empresa da rota. FK → `Empresas.Id` Restrict. |
| `ActorId` | uuid | Administrador autenticado. FK → `AspNetUsers.Id` Restrict. |
| `CommandId` | uuid | Chave idempotente informada pelo cliente. |
| `Reason` | varchar(500) | Motivo obrigatório, aparado, de 10 a 500 caracteres, sem caracteres de controle. |
| `PayloadHash` | varchar(64) | SHA-256 hexadecimal minúsculo do payload canônico de revogação. |
| `RevokedAtUtc` | timestamptz | Instante do servidor truncado a microssegundo. |

Todas as colunas são NOT NULL. CHECKs: `CK_PaidCycleRevocation_Identity` (UUIDs não vazios), `CK_PaidCycleRevocation_Hash` (mesmo padrão do comando) e `CK_PaidCycleRevocation_Reason` (`"Reason" = btrim("Reason") AND length("Reason") BETWEEN 10 AND 500 AND "Reason" !~ '[[:cntrl:]]'`). Índices: único `CycleId` (no máximo uma revogação por ciclo), único `(ActorId, CommandId)`, `CompanyId`.

Triggers:

- `TR_PaidCycleRevocation_Coherent` (`BEFORE INSERT`): recusa com ERRCODE `23514` se o ciclo não tiver `CompanyId = NEW."CompanyId"`, `PersonalOwnerId IS NULL`, `Origin = 'ApprovedPayment'`, `RevocationId IS NULL`, `RecordedAtUtc <= NEW."RevokedAtUtc"` e `EndsAtUtc > NEW."RevokedAtUtc"`.
- `TR_PaidCycleRevocation_Applied` (`CONSTRAINT TRIGGER AFTER INSERT DEFERRABLE INITIALLY DEFERRED`): no commit, recusa se o ciclo não estiver com `RevocationId = NEW."Id"`. Assim, revogação sem marcação ou marcação sem revogação nunca confirmam.

### Migration e imutabilidade SQL

`AddCompanyPaidCycleAdministration`, posterior à última migration integrada no momento da composição. A ordem segue a coordenação: uma migration por vez; quem integra por último recria só a própria migration e compõe o `ModelSnapshot`. Conteúdo:

1. Coluna `SubscriptionPaidCycles.RevocationId` (nula, sem default; linhas existentes ficam não revogadas).
2. Tabelas `CompanyPaidCycleCommands` e `CompanyPaidCycleRevocations`, com FKs, CHECKs, índices e triggers de coerência acima.
3. **Constraints existentes recriadas, mesmos nomes, só com o predicado de não revogado.** `excl_paid_cycle_company` vira `EXCLUDE USING gist ("CompanyId" WITH =, tstzrange("StartsAtUtc", "EndsAtUtc", '[)') WITH &&) WHERE ("CompanyId" IS NOT NULL AND "RevocationId" IS NULL)`. `IX_SubscriptionPaidCycles_Origin_EvidenceReference` continua único, com filtro `"RevocationId" IS NULL` (EF `HasFilter`). Como as linhas existentes têm `RevocationId` nulo, as constraints valem para elas exatamente como hoje. `excl_paid_cycle_personal` não muda, porque ciclos pessoais nunca são revogados. Sem isso, um ciclo revogado continuaria ocupando o período e a referência, e o registro corrigido seria impossível. Mudança em `EXCLUDE USING gist` cai no gate de ADR-25/27: exige disputa real no PostgreSQL e `/security-review`.
4. Função `guard_subscription_paid_cycle()` e trigger `TR_SubscriptionPaidCycle_Immutable` (`BEFORE UPDATE OR DELETE FOR EACH ROW`). `DELETE` é sempre recusado. `UPDATE` só passa se todas as colunas originais forem iguais (`IS NOT DISTINCT FROM`), `OLD."RevocationId" IS NULL`, `NEW."RevocationId" IS NOT NULL` e existir revogação com `Id = NEW."RevocationId"` e `CycleId = OLD."Id"`. Qualquer outro caso é recusado com ERRCODE `23514` e `CONSTRAINT` igual ao nome do trigger, no padrão de `TR_CustomerDuplicateReview_Immutable`. Vale para todas as linhas de ciclo, pessoais, empresariais e sintéticas.
5. Função `reject_paid_cycle_fact_mutation()` e triggers `TR_CompanyPaidCycleCommand_Immutable` e `TR_CompanyPaidCycleRevocation_Immutable`, `BEFORE UPDATE OR DELETE FOR EACH ROW`, sempre recusando.
6. `CompanyPaidCycleCommand` e `CompanyPaidCycleRevocation` recebem `SetAfterSaveBehavior(Throw)` em todas as propriedades.
7. `Down` lança `NotSupportedException`, como `20261005181534` e F2: a reversão removeria a proteção de fatos financeiros. Migrations já integradas não são editadas.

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
| 7 | Comando; na revogação, o ciclo da rota dentro da empresa (inexistente ou de outra empresa = 404); limites, duplicidade, sobreposição e estado do ciclo. | 404 / 409 / 400 |

Consequências:

- Não administrador recebe sempre 403 em toda rota A2, para empresa existente ou não, com corpo válido ou não. Por isso não consegue enumerar empresas, comandos ou formato de entrada.
- Revogar `CanManageUsers` troca o `SecurityStamp` (`AccountAdministration.UpdateAsync`). Credencial antiga recebe 401 no passo 1, ou no passo 4 se a revogação confirmar entre a autenticação e a transação. Isso vale para registro, revogação, replay e `GET …/comandos/{commandId}`. O `FOR SHARE` na linha do ator faz a revogação concorrente esperar o commit do registro ou acontecer antes dele, nunca no meio. Credencial íntegra com flag falsa no banco recebe 403 no passo 5. Esse caso é teórico, porque a flag e o stamp mudam juntos, mas é verificado.
- Proprietário, profissional, grants financeiros (`FinanceiroPagamentosConfirmar`, `FinanceiroDespesasGerir`, `FinanceiroDashboardLer`, `FinanceiroRelatoriosExportar`) e propriedade histórica não concedem nada: só `CanManageUsers` atual conta.
- A CLI de piloto (`CompanyPilotAdministration`) não é reaproveitada nem ampliada.

## HTTP

Base `api/v2/administracao/empresas/{companyId:guid}/ciclos-pagos`.

| Rota | Entrada | Sucesso |
| --- | --- | --- |
| `GET …/ciclos-pagos` | — | 200 `CompanyPaidCycleListDto` |
| `POST …/ciclos-pagos` | `RegisterCompanyPaidCycleInput` | 200 `CompanyPaidCycleDto`, idêntico na primeira vez e no replay |
| `POST …/ciclos-pagos/{cycleId:guid}/revogacao` | `RevokeCompanyPaidCycleInput` | 200 `CompanyPaidCycleDto` com `revocation`, idêntico na primeira vez e no replay |
| `GET …/ciclos-pagos/comandos/{commandId:guid}` | — | 200 `CompanyPaidCycleCommandDto` |

DTOs (JSON camelCase, instantes em ISO 8601 UTC com `Z` e 6 casas decimais):

- `RegisterCompanyPaidCycleInput { commandId, startsAtUtc, endsAtUtc, spaceLimit, evidenceReference }` com `[JsonUnmappedMemberHandling(Disallow)]`. `startsAtUtc` e `endsAtUtc` chegam como **string** para validação exata do formato.
- `RevokeCompanyPaidCycleInput { commandId, reason }` com `[JsonUnmappedMemberHandling(Disallow)]`.
- `CompanyPaidCycleDto { id, companyId, startsAtUtc, endsAtUtc, spaceLimit, origin, recordedAtUtc, revocation }`. `revocation` é `null` ou `{ revokedAtUtc, reason }`. Não inclui `evidenceReference`, `ActorId`, nome de administrador, preço ou dívida.
- `CompanyPaidCycleListDto { companyId, companyName, evaluatedAtUtc, activeCycleId, items, hasMore }`. `items` contém até 100 ciclos da empresa, das duas origens, revogados ou não, ordenados por `StartsAtUtc` desc e `Id` desc. `companyName` existe para o administrador confirmar a empresa antes de registrar ou revogar. `activeCycleId` usa `PlanEntitlementService.Active` sobre os ciclos não revogados no `evaluatedAtUtc`.
- `CompanyPaidCycleCommandDto { commandId, state, cycle }`, com `state` = `NotFound`, `Applied` (registro) ou `Revoked` (revogação). `cycle` é o estado corrente do ciclo, inclusive uma revogação posterior a um registro. O escopo é ator + empresa da rota, nas duas tabelas de comando: chave inexistente, chave de outro administrador ou chave do mesmo ator em outra empresa respondem igualmente 200 `NotFound`.

O GET de listagem lê com `IsolationLevel.RepeatableRead`, como `CompanyAuditService`, depois dos passos 1–6 sem travas de escrita.

### Validação de entrada (400, nada persistido)

`DADOS_INVALIDOS`:

- `commandId` ausente ou UUID vazio. Campo desconhecido: `origin`, `companyId`, `personalOwnerId`, `recordedAtUtc`, `price` e outros.
- Instante fora do formato `yyyy-MM-ddTHH:mm:ss[.f{1,6}]Z`: sem `Z`, com offset diferente, mais de 6 casas decimais (recusa em vez de truncar, para o hash ser igual ao valor persistido) ou ano fora de 2020–2099.
- `spaceLimit` ausente ou fora de {5, 10, 20}.
- `evidenceReference` ausente ou fora de `^[A-Za-z0-9][A-Za-z0-9._-]{0,149}$`. Assim ficam bloqueados espaço periférico, URL, e-mail, texto livre, quebra de linha e caracteres de controle. A comparação é ordinal e diferencia maiúsculas.
- `reason` (revogação) ausente, com caractere de controle (inclusive quebra de linha) ou com menos de 10 ou mais de 500 caracteres depois de aparado. O valor é gravado aparado, e o hash usa o valor aparado.

`CYCLE_INTERVAL_INVALID`: ver os limites abaixo. O passo 3 aplica a parte que não depende do relógio (`startsAtUtc < endsAtUtc`, duração). A parte relativa ao instante do servidor é avaliada na transação, depois da busca do comando.

### Códigos

| Código | Quando |
| --- | --- |
| 401 `NAO_AUTENTICADO` | Credencial, conta, stamp ou sessão inválida/revogada, inclusive revogação de `CanManageUsers`. |
| 403 `ACESSO_NEGADO` | Credencial válida sem `CanManageUsers` atual. |
| 400 `DADOS_INVALIDOS` | Entrada estrutural inválida. |
| 400 `CYCLE_INTERVAL_INVALID` | Limite de intervalo violado. |
| 404 `RECURSO_NAO_ENCONTRADO` | Empresa inexistente ou, na revogação, ciclo inexistente ou de outra empresa; somente para administrador autorizado. |
| 409 `PAID_CYCLE_COMMAND_MISMATCH` | Mesma chave do mesmo ator com hash, empresa, ciclo ou tipo de comando diferente (chave de registro usada em revogação e vice-versa). |
| 409 `PAID_CYCLE_EVIDENCE_DUPLICATE` | `EvidenceReference` já usada em ciclo `ApprovedPayment` não revogado, de qualquer empresa. |
| 409 `PAID_CYCLE_OVERLAP` | Período sobrepõe ciclo não revogado da empresa em `[)`. |
| 409 `PAID_CYCLE_ALREADY_REVOKED` | Ciclo já revogado por outro comando. |
| 409 `PAID_CYCLE_NOT_REVOCABLE` | Ciclo `SyntheticTest`. |
| 409 `PAID_CYCLE_REVOCATION_ENDED` | Ciclo já encerrado (`EndsAtUtc <= now`). |
| 409 `PAID_CYCLE_FUTURE_START_REQUIRES_ACTIVE` | Início futuro sem ciclo vigente que ele renove. |
| 409 `PAID_CYCLE_CONCURRENCY_RETRY` | Conflito serializável sem comando próprio persistido; consultar o comando antes de repetir. |

As mensagens são em português, sem eco de `evidenceReference`, do motivo nem de dados de outra empresa.

## Vigência, sobreposição e limites de intervalo

Período UTC semiaberto `[StartsAtUtc, EndsAtUtc)`. Ciclos adjacentes (`novo.StartsAtUtc = anterior.EndsAtUtc`) são permitidos e formam renovação contínua; qualquer interseção com ciclo não revogado é recusada. A GiST recriada é a garantia final. Ciclo revogado não ocupa período nem referência de evidência.

Limites técnicos propostos, avaliados no instante `now` do servidor dentro da transação (o mesmo usado em `RecordedAtUtc`):

| Regra | Valor | Motivo |
| --- | --- | --- |
| Duração | de 1 dia a 366 dias | Limita o efeito de um erro de digitação (por exemplo, 2036) até a revogação. Não define plano comercial. |
| Retroatividade | `StartsAtUtc ≥ now − 15 min` | Sem registro retroativo. A tolerância cobre o preenchimento do formulário e a diferença de relógio. Um início passado mudaria `Expired`, prova F1 e histórico já avaliado. |
| Início futuro | `StartsAtUtc ≤ now + 90 dias` | Limita reserva antecipada. |
| Início futuro sem ciclo vigente | só se existir ciclo da empresa ativo em `now`; com GiST, o novo começa em ou após o fim dele | Ver abaixo. |

O último limite vem do código atual, não de nova regra de produto. Em `PlanEntitlementPolicy.EnsureExistingCycleAllowsInvitationsAsync` e em `PlanEntitlementService.CompanyAsync` (`CanCreateInvitations`), qualquer ciclo existente (`cycles.Length > 0`) sem operação vigente bloqueia convites. Um ciclo só futuro numa empresa sem piloto e sem ciclo ativo bloquearia convites até começar, o que hoje é permitido com `cycles.Length == 0`. A alternativa seria mudar essa política para ignorar ciclos futuros, mas isso altera comportamento integrado e fica fora da A2. Por isso, início futuro só como renovação; caso contrário, o início deve ficar na tolerância de 15 minutos ("agora").

Esses quatro valores são limites técnicos conservadores: os mais restritivos que ainda permitem registrar e renovar. Relaxá-los depois é aditivo; endurecê-los depois de haver dados, não. Se o orquestrador considerar algum deles decisão de produto, ele vai a Gabriel como D-A2-3, sem bloquear o restante do desenho.

**Upgrade e downgrade dentro do período ficam fora da A2.** As regras §12 aprovadas não são revogadas. Este mecanismo não as implementa e não inventa encurtamento, ciclo paralelo ou crédito proporcional. Mudança de capacidade só acontece com um novo ciclo adjacente ao vigente, a partir do fim dele. Se o novo ciclo reduzir a capacidade, a seleção de espaços existente (`NeedsSpaceSelection`) passa a valer no início dele. Revogação não é upgrade: corrige registro errado e não cria crédito, proporcional ou reembolso.

## Revogação de ciclo (D-A2-1, decidida)

**Decisão de Gabriel, 16/10/2026:** opção (A). Revogação no app como fato compensatório append-only, com motivo obrigatório, registrada por quem tem `CanManageUsers` no momento. O ciclo original permanece no histórico, nada é apagado, e os direitos (`PlanEntitlementService`) deixam de considerar o ciclo revogado.

Regras técnicas:

- Qualquer administrador com `CanManageUsers` atual pode revogar, não só quem registrou. Autorização na mesma ordem da tabela acima.
- Revogável: ciclo da empresa da rota, `Origin = ApprovedPayment`, não revogado e ainda não encerrado (`EndsAtUtc > now`), vigente ou futuro. Ciclo encerrado não tem mais efeito sobre direitos além do estado `Expired`; revogá-lo reescreveria o histórico derivado, por isso a recusa `PAID_CYCLE_REVOCATION_ENDED`. Esse limite é técnico e está incluído em D-A2-3.
- Uma revogação por ciclo, irreversível nesta fatia. Não há "desfazer revogação"; um erro na revogação se corrige com um novo registro.
- A correção típica é revogar e depois registrar o ciclo certo. São dois comandos com chaves próprias, sem transação conjunta. A mesma `EvidenceReference` pode ser reutilizada no registro corrigido, porque a unicidade passa a valer só entre ciclos não revogados. O novo registro segue os limites normais: começa "agora" ou como renovação. Recuperar dias anteriores não é possível, porque a retroatividade continua vetada (D-A2-3).
- Fatos já gravados com base no ciclo enquanto ele valia não são desfeitos: confirmações F1, despesas F2, convites e atendimentos permanecem, com a prova do instante em que foram feitos. A revogação vale a partir do commit.

Payload canônico de revogação, nas mesmas convenções do registro:

```text
a2-paid-cycle-revocation-v1
{companyId em formato "D" minúsculo}
{cycleId em formato "D" minúsculo}
{reason aparado}
```

O motivo não admite caracteres de controle, então a separação não é ambígua.

Transação `Serializable`, contexto novo por tentativa:

1. Validar entrada (400) e montar a credencial (401).
2. `FOR SHARE` em `AspNetUsers`/`BrowserSessions`, `VerifyAsync` (401), `CanManageUsers` (403).
3. `Empresas … FOR NO KEY UPDATE` (404). Serializa com registros da mesma empresa.
4. Buscar `(ActorId, CommandId)` **nas duas tabelas de comando**. Revogação com mesmo hash, empresa e ciclo devolve o ciclo corrente. Qualquer outro uso da chave é 409 `PAID_CYCLE_COMMAND_MISMATCH`.
5. `SELECT … FROM "SubscriptionPaidCycles" WHERE "Id" = @cycle AND "CompanyId" = @company FOR NO KEY UPDATE`, ignorando o filtro global (404). Depois: `SyntheticTest` → 409 `PAID_CYCLE_NOT_REVOCABLE`; `RevocationId` preenchido → 409 `PAID_CYCLE_ALREADY_REVOKED`; `now = clock.GetUtcNow()` e `EndsAtUtc <= now` → 409 `PAID_CYCLE_REVOCATION_ENDED`. A trava de linha espera confirmações F1 em andamento que seguram `FOR SHARE` no mesmo ciclo (`LockPaidProofAsync`). Assim, uma confirmação termina antes da revogação ou relê a prova já sem o ciclo e recebe 403.
6. Inserir a revogação e o `AuditEvent` e chamar `SaveChanges`. Em seguida, `UPDATE "SubscriptionPaidCycles" SET "RevocationId" = @revocation WHERE "Id" = @cycle AND "RevocationId" IS NULL`, exigindo exatamente 1 linha afetada.
7. Revalidar a credencial em contexto novo com `FixedClock(now)`, recarregar o ciclo e a revogação, mapear e só então `Commit`. A trigger adiada confirma a marcação no commit.

Reconciliação após `40001`, `40P01`, `23505` ou `23P01`, em contexto novo, repetindo os passos 2–3: (1) comando próprio de revogação com mesmo hash → 200; (2) chave própria em uso divergente → `PAID_CYCLE_COMMAND_MISMATCH`; (3) ciclo já revogado → `PAID_CYCLE_ALREADY_REVOKED`; (4) restante → `PAID_CYCLE_CONCURRENCY_RETRY`. Sem retry automático. O commit incerto segue a mesma regra do registro: consultar `GET …/comandos/{commandId}`, com estado `Revoked` ou `NotFound`.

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
- Mesma chave com hash ou empresa diferente, ou já usada numa revogação: 409 `PAID_CYCLE_COMMAND_MISMATCH`, sem gravação. Registro e revogação leem as duas tabelas de comando na mesma transação Serializable, então o uso concorrente da mesma chave nos dois tipos também é detectado.
- Replay de registro cujo ciclo foi revogado depois devolve o estado corrente, com `revocation` preenchido; não registra de novo.
- `EvidenceReference` não é chave de replay. Só a duplicidade é recusada.

`RecordedAtUtc = new DateTime(ticks - ticks % 10, Utc)` (ADR-61). A resposta é mapeada dos valores recarregados do banco na mesma transação, antes do commit. Assim, POST, replay, listagem e consulta de comando são iguais byte a byte para o mesmo ciclo.

## Transação e concorrência

`IsolationLevel.Serializable`, contexto novo por tentativa (padrão `ManualBookingReceiptService.ConfirmAsync`):

1. Validar entrada (400) e montar a credencial (401).
2. `BeginTransaction(Serializable)`. `FOR SHARE` em `AspNetUsers`/`BrowserSessions`, `VerifyAsync` (401), `CanManageUsers` (403).
3. `SELECT 1 FROM "Empresas" WHERE "Id" = @company FOR NO KEY UPDATE` (404 se ausente). Serializa escritas A2 da mesma empresa e mudanças de piloto (que usam `FOR UPDATE`), sem bloquear inserções com FK para a empresa (`FOR KEY SHARE`).
4. Buscar o comando `(ActorId, CommandId)`: replay ou 409 de divergência.
5. `now = clock.GetUtcNow()`. Limites relativos ao relógio (400/409).
6. Duplicidade de evidência em `ApprovedPayment` não revogado (409). Sobreposição com ciclo não revogado da empresa, `StartsAtUtc < @end AND EndsAtUtc > @start` (409). O filtro global já exclui os revogados.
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

Cada evento é gravado na mesma transação do seu fato: o registro, no mesmo `SaveChanges` do ciclo e do comando; a revogação, no mesmo `SaveChanges` da revogação, antes da marcação do ciclo. Falha antes do commit desfaz tudo; replay não cria evento.

| Campo | `AssinaturaEmpresa.CicloPagoRegistrado` | `AssinaturaEmpresa.CicloPagoRevogado` |
| --- | --- | --- |
| `ActorId` | Administrador real. Não é substituído por "sistema" para ocultar autoria. | Administrador real que revogou. |
| `EmpresaId` | `CompanyId` | `CompanyId` |
| `ResourceId` | `SubscriptionPaidCycles.Id` | `SubscriptionPaidCycles.Id` do ciclo revogado |
| `OccurredAt` | `RecordedAtUtc` do ciclo | `RevokedAtUtc` |
| `Reason` | `null`. A evidência nunca vai para a auditoria. | Motivo da revogação (como em `Empresa.PilotoAtivado`), visível só na auditoria global. |

As exclusões abaixo valem para as **duas** ações, por uma lista nominal única no código, por exemplo `CompanyPaidCycleAuditActions`.

| Superfície | Comportamento |
| --- | --- |
| `OperationsService.AuditAsync`, auditoria global, somente `AccountManager` | **Aparece**, com o nome do administrador e, na revogação, o motivo. É o público autorizado da ação. |
| `CompanyAuditService`, auditoria do proprietário | **Não aparece.** Exclusão nominal `!CompanyPaidCycleAuditActions.Contains(x.Action)` no `IQueryable` base, antes do cursor, da ordenação, do `Take` e da projeção, para não mudar a paginação nem expor nome do administrador ou motivo. |
| `ProfessionalAuditService`, `PersonalAuditService` | Não aparece. As allowlists atuais não incluem as ações e não são ampliadas. |
| Inventário de privacidade da empresa (`CompanyCountsAsync`) | Exclusão nominal das duas ações nas categorias `auditoria` e `autores_referenciados`, coerente com a auditoria do proprietário. |
| Inventário pessoal do administrador | Continua contando em `autoria_auditoria_empresa` (`EmpresaId != null && ActorId == actor`), que é a própria autoria dele. |
| Exportações pessoal e operacional da empresa | Não leem `AuditEvents`. Nenhuma mudança. |

A inclusão na auditoria do proprietário, com ou sem nome do administrador, só pode ser reaberta por um contrato consumidor próprio aprovado. O piloto (`Empresa.PilotoAtivado`, sem `ActorId`) não é precedente, porque vem da CLI.

## Efeitos nos direitos e nas fatias F1/F2

Nenhuma mudança de lógica em `PlanEntitlementService` ou `PlanEntitlementPolicy`. O filtro global de não revogados é a única mudança que eles herdam. O ciclo novo é lido por `CompanyCyclesAsync`, com os efeitos que o código já produz:

- Ciclo vigente: `state` passa a `Paid`, ou `NeedsSpaceSelection` se houver espaços ativos acima de `SpaceLimit`. A capacidade passa a vir do ciclo, mesmo abaixo de `LimiteEspacos`. Com piloto ativo, `Paid` tem precedência na exibição, e o limite do ciclo rege `NeedsSpaceSelection`.
- Ciclo futuro de renovação: nada muda até o início. No instante `EndsAtUtc` do anterior, o novo assume sem lacuna.
- Fim sem renovação: `Expired` e `PAID_CYCLE_EXPIRED`, como hoje.
- Benefício pessoal do proprietário (`PersonalAsync`): ciclo empresarial vigente concede o direito financeiro pessoal. Com duas empresas, vale `OrderBy(CompanyId).First`, sem mudança.
- F1: o ciclo vira prova para `CompanyCash` e para o benefício do proprietário. `LockPaidProofAsync` (`FOR SHARE`) e a trigger se complementam.
- F2 v0.3: o benefício do proprietário habilita a criação de despesa pessoal.
- Exportação operacional da empresa: `CompanySpaceLimitAsync` e `CompanyOperationEnabledAsync` refletem o ciclo. Nenhum fato de ciclo é exportado.
- Inalterados: `DebtState = "Unknown"`, `PAYMENT_INTEGRATION_PENDING`, `DEBT_STATUS_UNKNOWN`, `PilotoAtivo`, `AssinaturaAtiva`, `LimiteEspacos`. `SYNTHETIC_PAYMENT_FACT` não aparece para `ApprovedPayment`.

Efeitos da revogação, a partir do commit, todos derivados do filtro global:

- O ciclo some de `CompanyCyclesAsync`: não é mais `Active` nem conta em `cycles.Length` ou em `Expired`. O estado da empresa volta ao que os ciclos restantes e o piloto produzem: outro ciclo vigente, `AdministrativePilot`, `Expired`, `Unverified` ou `Inactive`. Uma empresa cujo único ciclo foi revogado volta a `cycles.Length == 0`, sem o bloqueio de convites de `EnsureExistingCycleAllowsInvitationsAsync`.
- Se restar um ciclo futuro de renovação sem vigente, os convites ficam bloqueados até o início dele, pela política atual. O administrador revoga também o futuro ou registra um ciclo "agora" que termine no início do futuro. Esse comportamento é consequência documentada, não regra nova.
- O benefício pessoal do proprietário (`PersonalAsync`) deixa de vir desse ciclo. O direito F1/F2 do proprietário passa a depender de outro ciclo vigente.
- Novas confirmações F1 que usariam o ciclo como prova recebem o 403 atual de direito pago ausente. `EnsurePaidProofAsync` relê a prova com o filtro no instante final.
- `PlanEntitlementDto.PaidCycle` (visível ao proprietário) nunca mostra ciclo revogado. O proprietário vê só o efeito no estado, sem motivo nem autor.
- Dívida, piloto, espaços, vínculos, atendimentos, recebimentos e despesas não mudam.

## Privacidade, inventário e exportação

- `EvidenceReference` é identificador administrativo opaco. Não pode conter comprovante, URL individual, contato, token, dado bancário ou texto livre, o que o padrão de caracteres reforça. Não é projetada em DTO, auditoria, log nem mensagem de erro. Logs da rota não registram o corpo da requisição.
- O motivo da revogação é texto livre administrativo. A UI orienta a descrever o erro do registro sem dados pessoais, bancários, contatos ou links. Ele aparece só na listagem administrativa e na auditoria global, nunca ao proprietário, em logs ou em mensagens de erro.
- A A2 não cria categoria nova de inventário nem exportação. `SubscriptionPaidCycles`, `CompanyPaidCycleCommands` e `CompanyPaidCycleRevocations` não entram nas exportações gratuitas. As FKs Restrict de `ActorId` para `AspNetUsers` nas duas tabelas novas obrigam qualquer remoção futura de conta a tratar a autoria A2 explicitamente. Um consumidor de inventário/retenção dessa autoria fica pendente, fora desta fatia.
- O nome da empresa na listagem é dado já acessível a quem administra contas globais. Não expõe proprietário, membros, contatos nem agenda.

## Interface mínima

Estende o painel global existente em `App.tsx`, sem reimplementar `CanManageUsers`. Novo item de navegação "Ciclos pagos", visível sob a mesma condição de "Contas da equipe" e "Operação". O ocultamento na UI é só conveniência: o servidor é a autoridade.

Página `CompanyPaidCyclesPage.tsx`:

1. Campo de ID da empresa (UUID) e botão "Consultar". Mostra nome da empresa, ciclo vigente e lista de ciclos com início, fim, capacidade, origem e, quando houver, "Revogado em … — motivo". Estados: carregando, vazio, 404 "Empresa não encontrada", 403, erro.
2. Formulário: início e fim (data e hora no fuso de agenda informado pela API, mostrando também o UTC enviado), capacidade (5/10/20), referência do pagamento aprovado. Botão "Começar agora" preenche o início com o instante atual; início futuro só é oferecido quando há ciclo vigente.
3. Resumo de confirmação: empresa (nome e ID), período local e UTC, duração em dias, capacidade e referência. Exige marcar "Confirmo que o pagamento foi aprovado fora do sistema. Estes dados não podem ser editados; um erro só se corrige revogando o ciclo com motivo e registrando outro". Não há campo de preço, valor ou provedor.
4. Resultado: ciclo registrado; 409 com a mensagem do código; incerto, com botão "Verificar registro" que consulta o comando.
5. Revogar: ação "Revogar" só em ciclo `ApprovedPayment` não revogado e não encerrado. Abre um `Modal` com o resumo do ciclo, o efeito ("a empresa deixa de ter este ciclo a partir de agora; o histórico é mantido"), um campo de motivo (10–500 caracteres, com a orientação de privacidade) e a confirmação explícita. O tratamento de resultado e de incerteza é o mesmo do registro. Depois, oferece "Registrar ciclo corrigido" com o formulário vazio.

Desktop e celular, com os componentes existentes (`ErrorBox`, `Modal`, `Spinner`) e tokens do [DESIGN](../../../DESIGN.md).

## Plano de testes

**PostgreSQL real** (infraestrutura de integração existente, sem mock de persistência):

1. Autorização: anônimo → 401; usuário comum, proprietário, profissional e cada grant financeiro → 403 nas quatro rotas, com empresa existente, inexistente e corpo inválido (sem enumeração). Revogar `CanManageUsers` antes do POST → 401; revogar concorrentemente com o registro → ou registro antes da revogação, ou 401, nunca escrita depois da revogação. Admin revogado em replay e em `GET comandos` → 401. Sessão revogada → 401.
2. Validação: cada caso de `DADOS_INVALIDOS` e `CYCLE_INTERVAL_INVALID`, incluindo instante sem `Z`, 7 casas decimais, ano 2019/2100, capacidade 7, referência com espaço, `@`, `://` e 151 caracteres, campo `origin` extra. Nada persistido em nenhum caso.
3. Limites: duração de 1 dia e de 366 dias aceitas, de 366 dias + 1 µs recusada; início em `now − 15 min` aceito e um microssegundo antes recusado; início em `now + 90 dias` aceito com ciclo vigente; início futuro sem ciclo vigente → 409 `PAID_CYCLE_FUTURE_START_REQUIRES_ACTIVE`; replay depois de vencida a tolerância → 200 idêntico.
4. Sobreposição: adjacente aceito; interseção de 1 µs → 409 `PAID_CYCLE_OVERLAP`; empresas diferentes no mesmo período aceitas.
5. Evidência: mesma referência em outra empresa → 409 `PAID_CYCLE_EVIDENCE_DUPLICATE`; mesma referência existente só como `SyntheticTest` → aceita.
6. Idempotência: mesmo comando → mesma linha, mesmo JSON, um comando, um evento; hash diferente ou outra empresa → 409 `PAID_CYCLE_COMMAND_MISMATCH`; mesma `commandId` por outro administrador → ciclo independente; consulta de comando alheio ou de outra empresa → 200 `NotFound`. Vetor fixo de hash documentado no teste.
7. Concorrência real: dois POST simultâneos sobrepostos com chaves diferentes → um ciclo, um 409 (`OVERLAP` ou `CONCURRENCY_RETRY`); mesma chave simultânea → um ciclo e dois 200 iguais; mesma evidência em empresas diferentes → um ciclo e 409 `EVIDENCE_DUPLICATE`; precedência de `COMMAND_MISMATCH` na reconciliação. A GiST (`23P01`) é reconhecida na cadeia de exceções.
8. Imutabilidade SQL: `DELETE` em `SubscriptionPaidCycles` (pessoal, empresarial e sintético), em `CompanyPaidCycleCommands` e em `CompanyPaidCycleRevocations`, e `UPDATE` nas tabelas novas, por SQL direto e por EF → recusados com o nome do trigger, sem efeito parcial. `UPDATE` de ciclo recusado quando altera qualquer coluna original, quando muda `RevocationId` já preenchido, quando grava `RevocationId` sem revogação correspondente ou de outro ciclo, e quando junta a marcação com outra alteração. `INSERT` de comando incoerente (outra empresa, `SyntheticTest`, instante diferente) → recusado. `INSERT` de revogação incoerente (outra empresa, ciclo pessoal ou sintético, já revogado, já encerrado) → recusado. Revogação sem marcação → recusada no commit pela trigger adiada. `Down` → `NotSupportedException`. Modelo EF sem drift, incluindo o filtro do índice único.
9. Atomicidade: falha forçada na inserção do evento (interceptor de teste) → nenhum ciclo e nenhum comando; commit incerto simulado → consulta de comando reconcilia.
10. Precisão: relógio com submicrossegundo → `recordedAtUtc` igual em POST, replay, listagem e comando.
11. Auditoria: evento único com campos da tabela; presente em `/api/operacao/auditoria`; ausente da auditoria empresarial, inclusive com paginação completa por cursor ao redor do evento, sem lacuna nem duplicata; ausente das auditorias profissional e pessoal; inventário da empresa sem mudança de contagem; inventário pessoal do administrador incrementado.
12. Direitos: ciclo vigente → `Paid` e capacidade do ciclo; capacidade menor que os espaços ativos → `NeedsSpaceSelection`; piloto ativo + ciclo → `Paid`; renovação adjacente sem lacuna no instante de troca; fim → `Expired`; benefício do proprietário com duas empresas; dívida e piloto inalterados; prova F1 `CompanyCash` aceita com ciclo A2.
13. Revogação, caminho feliz e validação: ciclo vigente revogado → 200 com `revocation`, linha original intacta (todas as colunas iguais), uma revogação e um evento. Motivo com 9 ou 501 caracteres, só espaços ou quebra de linha → 400. Ciclo de outra empresa ou inexistente → 404. `SyntheticTest` → 409 `NOT_REVOCABLE`. Encerrado → 409 `REVOCATION_ENDED`. Segunda revogação com outra chave → 409 `ALREADY_REVOKED`. Revogação por administrador diferente de quem registrou → 200.
14. Revogação, idempotência e concorrência: mesma chave → mesma resposta e nenhuma segunda linha; chave de registro reutilizada na revogação e vice-versa → 409 `COMMAND_MISMATCH`, inclusive com as duas operações simultâneas; duas revogações simultâneas do mesmo ciclo com chaves diferentes → uma revogação e um 409 (`ALREADY_REVOKED` ou `CONCURRENCY_RETRY`); revogação concorrente com confirmação F1 que usa o ciclo como prova → ou a confirmação termina antes, ou recebe 403, nunca uma confirmação com prova revogada depois do commit da revogação; revogação concorrente com registro adjacente na mesma empresa → serializados pela trava em `Empresas`. Falha forçada no evento ou na marcação → nada persistido.
15. Revogação, efeitos: direitos da empresa antes e depois (`Paid` → estado restante, `cycles.Length` sem o revogado, convites desbloqueados quando não sobra ciclo); benefício do proprietário removido; F1 `CompanyCash` → 403 depois da revogação; ciclo corrigido no mesmo período e com a mesma `EvidenceReference` → aceito (GiST e índice único parciais); revogado continua na listagem administrativa e em `GET comandos` do registro original com `revocation`; `PlanEntitlementDto` nunca mostra o revogado. Todos os leitores listados no filtro global ignoram o revogado.
16. Auditoria da revogação: `CicloPagoRevogado` com o motivo em `Reason`, presente na auditoria global e ausente da empresarial (com paginação por cursor), profissional, pessoal e inventário da empresa.
17. Regressões: F1 e planos completos, incluindo os dois testes reescritos pela trigger, sem afrouxar asserções. Disputa real das constraints recriadas (ADR-25/27) comparada com o baseline.

**Jornada real** (runner isolado, desktop e celular, banco sintético, administrador e empresa sintéticos exclusivos por viewport, referências com prefixo `SINT-`): login do administrador → "Ciclos pagos" → consultar empresa → registrar "agora" → resumo e confirmação → ciclo na lista após reload → renovação adjacente → tentativa sobreposta mostra 409 → revogar o ciclo futuro com motivo → aparece como revogado → registrar o corrigido no mesmo período. Login de proprietário: o item não aparece, a URL direta da API dá 403 e a auditoria da empresa não mostra o evento. Mocks só para apresentação (estado incerto). Baseline antes da mudança, `/code-review` e `/security-review` (autorização e constraints), CI da fonte composta. A evidência vale para o SHA verificado, não para produção.

## Decisões de produto e operação

| ID | Tema | Estado nesta versão |
| --- | --- | --- |
| D-A2-1 | Correção de ciclo registrado errado. | **Decidida por Gabriel em 16/10/2026: opção (A).** Revogação append-only com motivo obrigatório, por `CanManageUsers` atual; ciclo original preservado; direitos ignoram o revogado. Especificada em [Revogação](#revogação-de-ciclo-d-a2-1-decidida). |

As pendências abaixo não são decididas aqui e nenhuma impede implementar a A2 em ambiente sintético. Todas impedem usar a A2 em produção, que já espera a parada obrigatória.

| ID | Pendência | Estado nesta versão |
| --- | --- | --- |
| D-A2-2 | Upgrade/downgrade dentro do período (§12: proporcional, crédito, falha de cobrança). | Fora da A2. Exige preço, cobrança e provedor. Só renovação adjacente com nova capacidade. |
| D-A2-3 | Valores dos limites técnicos (1–366 dias, −15 min, +90 dias, início futuro só como renovação, revogação só de ciclo não encerrado). | Proposta técnica para o orquestrador; se for decisão de produto, vai a Gabriel. |
| D-A2-4 | Preço, valor, moeda, cobrança, provedor, fatura e dívida. | Não decididos. Nenhum campo nem padrão fictício. |
| D-A2-5 | Como o administrador recebe o ID da empresa e a referência do pagamento aprovado. | Fluxo operacional fora do sistema; a UI só recebe os valores. |
| D-A2-6 | Consumidor de inventário/retenção da autoria A2 e eventual exibição ao proprietário. | Pendente de contrato consumidor. |

## Produção e parada

Contrato, aprovação e CI não autorizam registro em produção, migration ou startup manual, credenciais, custos, dados reais ou publicação. O CD automático espera a parada obrigatória. Parar antes de IA real, e-mail externo e QA global.

## Verificação desta versão

Somente documentação: validador documental e testes do validador. Nenhum teste de aplicação foi executado. Leituras de código na main `adebbc7`.

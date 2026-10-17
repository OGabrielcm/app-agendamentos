# A2 — registro administrativo de ciclo pago empresarial

**Versão:** v0.2, 16/10/2026, revisada em 17/10/2026. **Maturidade:** autoridade e decisões de produto aprovadas por Gabriel ([ADR-70](../../../ADR.md#adr-70--registro-de-ciclo-pago-empresarial-exige-administrador-global), [ADR-71](../../../ADR.md#adr-71--correção-a2-conserva-histórico-e-limita-a-vigência-inicial), [regras §12.1](../../produto/regras-negocio-v2.md#121-registro-administrativo-a2)); aprovação técnica registrada na PR [#85](https://github.com/OGabrielcm/app-agendamentos/pull/85), contrato integrado na main `131c9d5d040bd3f11da42fc14b36fdbc1fa69044`. A implementação foi integrada pela PR [#91](https://github.com/OGabrielcm/app-agendamentos/pull/91), fonte aprovada `e12ffcfcdfe3d16f010b6c963954e53f6b78627d`, main `15f2650b299a44f04764d6081e588e521030a314`; CI e pós-merge aprovados. Esta versão fecha o desenho técnico da [v0.1](contrato-a2-ciclo-pago-empresa-2026-10-15.md), que permanece preservada e inalterada. Nenhuma migration, rota, UI ou teste foi criado por este documento. Em 17/10/2026, incorporada ao contrato a decisão de Gabriel de permitir anular também ciclos encerrados (D-A2-7); o [ADR-73](../../../ADR.md#adr-73--anulação-a2-inclui-ciclos-encerrados) registra essa decisão no marco documental.

## Fontes e base

Base: main `689842c`, que contém a #86 com ADR-71 e regras §12.1. Revisões aplicadas:

- [pré-revisão da v0.1](https://github.com/OGabrielcm/app-agendamentos/pull/80#issuecomment-6204230213) e [encaminhamento](https://github.com/OGabrielcm/app-agendamentos/pull/80#issuecomment-6214990475) na #80, com os itens 1–5;
- revisões do orquestrador na #85: [6222175496](https://github.com/OGabrielcm/app-agendamentos/pull/85#issuecomment-6222175496), [6225355777](https://github.com/OGabrielcm/app-agendamentos/pull/85#issuecomment-6225355777) e [6234874152](https://github.com/OGabrielcm/app-agendamentos/pull/85#issuecomment-6234874152);
- decisões de Gabriel registradas em [6222307017](https://github.com/OGabrielcm/app-agendamentos/pull/85#issuecomment-6222307017).

Contratos consumidos: [financeiro e planos](contrato-paralelo-financeiro-planos-2026-10-05.md), [F1](contrato-f1-recebimento-manual-2026-10-07.md), [F2 v0.3](contrato-f2-despesa-unica-2026-10-14-v0.3.md) e [coordenação de 15/10](../../planejamento/coordenacao-codex-claude-2026-10-15.md). Código conferido: `Finance/SubscriptionPaidCycle`, `Finance/PlanEntitlementService`, `Finance/PlanEntitlementPolicy`, `Finance/ManualBookingReceiptService`, `Controllers/PlanEntitlementsController`, `Companies/CompanyPilotAdministration`, `Companies/CompanyAuditService`, `Companies/CompanyService`, `Contexts/SeriesProposalService`, `Operations/OperationsService`, `Privacy/PrivacyInventoryService`, `Accounts/AccountAdministration`, `Accounts/PersonalDataExportContracts`, `Configuration/AuthenticationSetup`, migration `20261005181534_AddPlanRightsAndFinancialTermConditions`, `frontend/src/App.tsx` e `AccountsPage.tsx`. Padrão de COMMIT rejeitado: M2 `2860511`.

Nomenclatura: segue a #86. **Anulação** é o fato compensatório append-only que corrige um ciclo registrado errado; não é cancelamento comercial, reembolso nem dívida.

### Itens bloqueantes da #80 e onde são resolvidos

| Item | Resolução nesta versão |
| --- | --- |
| 1. Imutabilidade de `SubscriptionPaidCycles` só no EF | [Migration](#migration-e-imutabilidade-sql): triggers SQL em ciclos, comandos e anulações. A única alteração aceita num ciclo é a marcação única de anulação, com coerência nos dois sentidos também no `INSERT`. `Down` recusado e impacto nos testes F1 atuais. |
| 2. Ciclo errado sem correção; upgrade no meio do ciclo | [Anulação](#anulação-de-ciclo) (ADR-71) e [vigência e limites](#vigência-sobreposição-e-limites-de-intervalo). Upgrade/downgrade fora da A2. Sem SQL manual. |
| 3. Evento entra na auditoria do proprietário | [Auditoria](#auditoria-atômica-e-visibilidade): exclusão nominal só no leitor `CompanyAuditService`. Contagens do inventário preservadas. |
| 4. DTOs, códigos 409, hash, schema, intervalos, microssegundos | [HTTP](#http), [hash canônico](#comando-hash-canônico-e-idempotência), [schema](#modelo-persistido), [limites](#vigência-sobreposição-e-limites-de-intervalo). |
| 5. Ordem 403/404 e comando de admin revogado | [Autorização](#autorização-e-ordem-de-avaliação) e [credencial fresca](#credencial-fresca-e-instante-do-fato). |

## Escopo e limites

Registrar um pagamento já aprovado fora do sistema como novo `SubscriptionPaidCycle` empresarial. Anular um ciclo registrado errado por novo fato, com motivo obrigatório, e registrar o ciclo correto. As duas operações são exclusivas de quem tem `CanManageUsers` no momento. Nenhuma rota edita, encurta ou apaga ciclo: o ciclo original e seus fatos derivados continuam no histórico.

Fora desta fatia: cobrança, preço, valor, moeda, gateway/provedor, fatura, dívida (`DebtState=Unknown` permanece), reembolso, upgrade/downgrade dentro do período (§12 continua aprovada em recorte próprio), edição de ciclo, desfazer anulação, alteração de piloto (`PilotoAtivo`), `LimiteEspacos`, `AssinaturaAtiva`, transferência de propriedade, ciclo pessoal (`PersonalOwnerId`), IA real, e-mail externo e QA global. Nenhum período ou preço comercial padrão: o administrador informa o período aprovado.

## Modelo persistido

### `SubscriptionPaidCycles` (existente, uma coluna nova)

A escrita A2 grava sempre: `PersonalOwnerId = null`, `CompanyId` da rota, `SpaceLimit` ∈ {5, 10, 20}, `StartsAtUtc`/`EndsAtUtc` do comando, `RecordedAtUtc` = instante do servidor truncado a microssegundo, `Origin = ApprovedPayment`, `EvidenceReference` do comando e `AnnulmentId = null`. O cliente nunca envia origem, titular pessoal, empresa no corpo, instante de registro ou flags.

CHECKs existentes (`CK_PaidCycle_Context`, `_Period`, `_Capacity`, `_Origin`, `_Evidence`) continuam iguais. A GiST `excl_paid_cycle_company` e a unicidade `(Origin, EvidenceReference)` continuam a garantia final para todo ciclo **não anulado** (ver a migration). A validação do serviço só produz mensagens melhores.

Coluna nova `AnnulmentId uuid NULL`: marcador da anulação.

- Todo ciclo nasce com `AnnulmentId` nulo; um `INSERT` com valor não nulo é recusado.
- O marcador só pode passar uma vez de nulo para o `Id` da anulação do mesmo ciclo, e só em ciclo empresarial `ApprovedPayment`.
- As triggers dos dois lados verificam isso no commit.
- A coluna não tem FK, para evitar FK circular com a anulação.
- A entidade mantém `SetAfterSaveBehavior(Throw)` em todas as propriedades. A marcação é feita por SQL parametrizado no serviço de anulação, nunca por rastreamento EF.

Filtro global EF `HasQueryFilter(x => x.AnnulmentId == null)`: todo leitor existente passa a ignorar ciclos anulados sem mudança de lógica. Na base conferida, os leitores são:

- `PlanEntitlementPolicy`: `HasPersonalPaidCycleAsync` e `CompanyCyclesAsync`;
- `PlanEntitlementService.PersonalAsync`: ciclos e benefício;
- `ManualBookingReceiptService`: `SelectPaidProofAsync` e `EnsurePaidProofAsync`;
- `CompanyService` (linha 76) e `SeriesProposalService` (linha 217).

Só a listagem administrativa, a anulação e a reconciliação usam `IgnoreQueryFilters()`. `CompanyPaidCycleCommand` e `CompanyPaidCycleAnnulment` referenciam o ciclo só por FK, sem navegação, para não herdar o filtro.

`SyntheticTest` continua restrito a fixtures, seeds e massa sintética; a A2 nunca o grava nem o anula. A unicidade `(Origin, EvidenceReference)` permite a mesma referência nas duas origens. Isso é intencional, e a checagem de duplicidade A2 considera só `ApprovedPayment` não anulado.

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

### `CompanyPaidCycleAnnulments` — entidade `Finance/CompanyPaidCycleAnnulment`

| Coluna | Tipo PostgreSQL | Regra |
| --- | --- | --- |
| `Id` | uuid PK | Gerado pelo servidor; é o valor gravado em `SubscriptionPaidCycles.AnnulmentId`. |
| `CycleId` | uuid | Ciclo anulado. FK → `SubscriptionPaidCycles.Id` Restrict. Único. |
| `CompanyId` | uuid | Empresa da rota. FK → `Empresas.Id` Restrict. |
| `ActorId` | uuid | Administrador autenticado. FK → `AspNetUsers.Id` Restrict. |
| `CommandId` | uuid | Chave idempotente informada pelo cliente. |
| `Reason` | varchar(500) | Motivo obrigatório, aparado, de 10 a 500 caracteres, sem caracteres de controle. |
| `PayloadHash` | varchar(64) | SHA-256 hexadecimal minúsculo do payload canônico de anulação. |
| `AnnulledAtUtc` | timestamptz | Instante do fato, do servidor, truncado a microssegundo. |

Todas as colunas são NOT NULL. CHECKs:

- `CK_PaidCycleAnnulment_Identity`: UUIDs não vazios;
- `CK_PaidCycleAnnulment_Hash`: mesmo padrão do comando;
- `CK_PaidCycleAnnulment_Reason`: `"Reason" = btrim("Reason") AND length("Reason") BETWEEN 10 AND 500 AND "Reason" !~ '[[:cntrl:]]'`.

Índices: único `CycleId` (no máximo uma anulação por ciclo), único `(ActorId, CommandId)`, `CompanyId`.

### Coerência do marcador nos dois sentidos

| Objeto | Momento | Recusa (ERRCODE `23514`, `CONSTRAINT` = nome do objeto) |
| --- | --- | --- |
| `TR_SubscriptionPaidCycle_InsertUnannulled` | `BEFORE INSERT` em ciclos | `NEW."AnnulmentId" IS NOT NULL`. Ciclo nunca nasce anulado: a anulação referencia por FK um ciclo já existente, então nenhum `INSERT` legítimo traz marcador. Também impede contornar GiST, índice parcial e filtro EF com um ciclo marcado sem prova. |
| `TR_SubscriptionPaidCycle_Immutable` | `BEFORE UPDATE OR DELETE` em ciclos | `DELETE` sempre. `UPDATE` exceto quando todas as colunas originais são iguais (`IS NOT DISTINCT FROM`), `OLD."AnnulmentId" IS NULL`, `NEW."AnnulmentId" IS NOT NULL`, `OLD."CompanyId" IS NOT NULL`, `OLD."PersonalOwnerId" IS NULL`, `OLD."Origin" = 'ApprovedPayment'` e existe anulação com `Id = NEW."AnnulmentId"`, `CycleId = OLD."Id"` e `CompanyId = OLD."CompanyId"`. |
| `TR_SubscriptionPaidCycle_AnnulmentProof` | `CONSTRAINT TRIGGER AFTER INSERT OR UPDATE DEFERRABLE INITIALLY DEFERRED` em ciclos | No commit: se `AnnulmentId` não for nulo, exige a mesma prova da linha acima, lida no estado final da transação. |
| `TR_PaidCycleAnnulment_Coherent` | `BEFORE INSERT` em anulações | Ciclo sem `CompanyId = NEW."CompanyId"`, `PersonalOwnerId IS NULL`, `Origin = 'ApprovedPayment'`, `AnnulmentId IS NULL`, `RecordedAtUtc <= NEW."AnnulledAtUtc"`. Sem condição sobre `EndsAtUtc`: ciclo vigente, futuro ou encerrado é anulável (decisão de Gabriel de 17/10/2026). |
| `TR_PaidCycleAnnulment_Applied` | `CONSTRAINT TRIGGER AFTER INSERT DEFERRABLE INITIALLY DEFERRED` em anulações | No commit: ciclo sem `AnnulmentId = NEW."Id"`. |

Resultado: no commit, um ciclo marcado sempre tem exatamente uma anulação coerente, e uma anulação sempre tem o ciclo marcado com o próprio `Id`. Ciclo pessoal ou sintético marcado, referência a anulação de outro ciclo ou empresa, marcador sem anulação e anulação sem marcador nunca confirmam. Os demais campos do ciclo continuam imutáveis.

### Migration e imutabilidade SQL

`AddCompanyPaidCycleAdministration`, posterior à última migration integrada no momento da composição. A ordem segue a coordenação: uma migration por vez; quem integra por último recria só a própria migration e compõe o `ModelSnapshot`. Conteúdo:

1. Coluna `SubscriptionPaidCycles.AnnulmentId`, nula e sem default. Linhas existentes ficam não anuladas.
2. Tabelas `CompanyPaidCycleCommands` e `CompanyPaidCycleAnnulments`, com FKs, CHECKs e índices acima.
3. **Constraints existentes recriadas, com os mesmos nomes e apenas o predicado de não anulado.**
   - `excl_paid_cycle_company` vira `EXCLUDE USING gist ("CompanyId" WITH =, tstzrange("StartsAtUtc", "EndsAtUtc", '[)') WITH &&) WHERE ("CompanyId" IS NOT NULL AND "AnnulmentId" IS NULL)`.
   - `IX_SubscriptionPaidCycles_Origin_EvidenceReference` continua único, com filtro `"AnnulmentId" IS NULL` (EF `HasFilter`).
   - Como as linhas existentes têm `AnnulmentId` nulo, as duas valem para elas exatamente como hoje. `excl_paid_cycle_personal` não muda, porque ciclos pessoais nunca são anulados.
   - Não é desproteção: a não sobreposição continua obrigatória entre todos os ciclos válidos. Um ciclo só sai dela por anulação provada, conforme a tabela de coerência; sem isso, a correção exigida pela ADR-71 seria impossível.
   - Mudança em `EXCLUDE USING gist` cai no gate de ADR-25/27: disputa real no PostgreSQL e `/security-review`.
4. Triggers de coerência da tabela acima.
5. Função `reject_paid_cycle_fact_mutation()` e triggers `TR_CompanyPaidCycleCommand_Immutable` e `TR_CompanyPaidCycleAnnulment_Immutable` (`BEFORE UPDATE OR DELETE FOR EACH ROW`), sempre recusando, no padrão de `TR_CustomerDuplicateReview_Immutable`.
6. `CompanyPaidCycleCommand` e `CompanyPaidCycleAnnulment` recebem `SetAfterSaveBehavior(Throw)` em todas as propriedades.
7. `Down` lança `NotSupportedException`, como `20261005181534` e F2: a reversão removeria a proteção de fatos financeiros. Migrations já integradas não são editadas.

O `TRUNCATE` não aciona triggers de linha e continua possível para quem tem privilégio de dono da tabela. O fixture de testes (`PostgresFixture`: `TRUNCATE … CASCADE`) depende disso. A proteção cobre a aplicação e o SQL comum; privilégio de manutenção do banco é questão operacional fora deste contrato.

**Impacto obrigatório nos testes atuais.** Dois testes F1 alteram ciclo por SQL e falharão com a trigger: `ManualBookingReceiptTests.cs:270` (`ExecuteUpdateAsync` em `EndsAtUtc`) e o caso `"cycle"` de `ManualBookingReceiptSecurityTests.cs:314` (`UPDATE "SubscriptionPaidCycles"`).

- A PR de implementação reescreve esses testes sem afrouxar a asserção.
- O fim do ciclo passa a ser simulado pelo tempo: ciclo criado com `EndsAtUtc` no instante desejado e relógio de teste avançado.
- O caso de segurança passa a provar a mesma recusa quando o ciclo deixa de estar vigente, ou é anulado, entre a primeira leitura e o instante final.
- A PR lista esse ajuste explicitamente para revisão.

Nenhum outro UPDATE/DELETE em ciclos foi encontrado na base conferida (busca em `backend/`).

## Autorização e ordem de avaliação

Controlador `CompanyPaidCyclesAdminController`, `[ApiController, Authorize(Policy = "AccountManager"), RequestSizeLimit(8192), ResponseCache(NoStore = true, Location = None)]`. Todas as respostas, inclusive erros, levam `Cache-Control: no-store`. A credencial é `PersonalExportCredential.FromPrincipal(User)`. `ActorId` nunca é prova de autoridade: a autoridade é `CanManageUsers` lido do banco.

| Ordem | Verificação | Falha |
| --- | --- | --- |
| 1 | Autenticação (JWT ou sessão de navegador). `OnTokenValidated` confere conta habilitada, convite concluído, `SecurityStamp`, igualdade da claim `manageUsers` com o banco e sessão ativa. | 401 `NAO_AUTENTICADO` |
| 2 | Política `AccountManager` (claim `manageUsers=true`), antes do model binding. | 403 `ACESSO_NEGADO` |
| 3 | Entrada estrutural e semântica sem banco (seção HTTP). | 400 |
| 4 | Dentro da transação: `FOR SHARE` em `AspNetUsers` do ator e em `BrowserSessions` quando houver `sid`; `credential.VerifyAsync` com o relógio real. | 401 `NAO_AUTENTICADO` |
| 5 | Mesma linha travada: `CanManageUsers = true`, `AccessEnabled`, sem convite pendente. | 403 `ACESSO_NEGADO` |
| 6 | Empresa da rota. Só depois de 1–5. | 404 `RECURSO_NAO_ENCONTRADO` |
| 7 | Comando; na anulação, o ciclo da rota dentro da empresa (inexistente ou de outra empresa = 404); limites, duplicidade, sobreposição e estado do ciclo. | 404 / 409 / 400 |
| 8 | Checagem final fresca (seção abaixo), imediatamente antes do commit e da resposta. | 401 / 403 |

Consequências:

- Não administrador recebe sempre 403 em toda rota A2, para empresa existente ou não, com corpo válido ou não. Por isso não consegue enumerar empresas, comandos ou formato de entrada.
- Revogar `CanManageUsers` troca o `SecurityStamp` (`AccountAdministration.UpdateAsync`). A credencial antiga recebe 401 no passo 1, ou no passo 4/8 se a revogação confirmar depois da autenticação. Isso vale para registro, anulação, replay, reconciliação, listagem e `GET …/comandos/{commandId}`. O `FOR SHARE` na linha do ator faz a revogação concorrente esperar o commit da escrita A2 ou acontecer antes dela, nunca no meio. Credencial íntegra com flag falsa no banco recebe 403. Esse caso é teórico, porque a flag e o stamp mudam juntos, mas é verificado.
- Proprietário, profissional, grants financeiros (`FinanceiroPagamentosConfirmar`, `FinanceiroDespesasGerir`, `FinanceiroDashboardLer`, `FinanceiroRelatoriosExportar`) e propriedade histórica não concedem nada: só `CanManageUsers` atual conta.
- A CLI de piloto (`CompanyPilotAdministration`) não é reaproveitada nem ampliada.

### Credencial fresca e instante do fato

São dois valores distintos, que não se confundem:

- **Instante do fato** (`RecordedAtUtc` ou `AnnulledAtUtc`): `clock.GetUtcNow()` capturado uma vez, antes das validações de tempo e da escrita, truncado a microssegundo. Fica imutável e é a referência dos limites de intervalo.
- **Validade da credencial:** verificada sempre com o relógio real atual (`clock`), nunca com `FixedClock` do instante do fato. A janela F1 com `FixedClock(instant)` não é copiada como garantia.

Checagem final (passo 8), em contexto novo, depois de todas as leituras e escritas e imediatamente antes do `Commit`: `credential.VerifyAsync(fresh, clock, ct)` mais `CanManageUsers` atual. Falha gera 401/403, `DisposeAsync` da transação sem commit e nenhum fato novo. O mesmo vale antes de responder em replay, reconciliação, listagem e `GET …/comandos`: nenhuma resposta usa autorização inferida do claim inicial ou de uma checagem anterior ao IO. Se o JWT ou a sessão expirarem entre a primeira leitura e a checagem final, o resultado é 401 com rollback.

## HTTP

Base `api/v2/administracao/empresas/{companyId:guid}/ciclos-pagos`.

| Rota | Entrada | Sucesso |
| --- | --- | --- |
| `GET …/ciclos-pagos` | — | 200 `CompanyPaidCycleListDto` |
| `POST …/ciclos-pagos` | `RegisterCompanyPaidCycleInput` | 200 `CompanyPaidCycleDto`, idêntico na primeira vez e no replay |
| `POST …/ciclos-pagos/{cycleId:guid}/anulacao` | `AnnulCompanyPaidCycleInput` | 200 `CompanyPaidCycleDto` com `annulment`, idêntico na primeira vez e no replay |
| `GET …/ciclos-pagos/comandos/{commandId:guid}` | — | 200 `CompanyPaidCycleCommandDto` |

DTOs (JSON camelCase, instantes em ISO 8601 UTC com `Z` e 6 casas decimais):

- `RegisterCompanyPaidCycleInput { commandId, startsAtUtc, endsAtUtc, spaceLimit, evidenceReference }` com `[JsonUnmappedMemberHandling(Disallow)]`. `startsAtUtc` e `endsAtUtc` chegam como **string** para validação exata do formato.
- `AnnulCompanyPaidCycleInput { commandId, reason }` com `[JsonUnmappedMemberHandling(Disallow)]`.
- `CompanyPaidCycleDto { id, companyId, startsAtUtc, endsAtUtc, spaceLimit, origin, recordedAtUtc, annulment }`. `annulment` é `null` ou `{ annulledAtUtc, reason }`. Não inclui `evidenceReference`, `ActorId`, nome de administrador, preço ou dívida.
- `CompanyPaidCycleListDto { companyId, companyName, evaluatedAtUtc, activeCycleId, items, hasMore }`.
  - `items` contém até 100 ciclos da empresa, das duas origens, anulados ou não, ordenados por `StartsAtUtc` desc e `Id` desc.
  - `companyName` existe para o administrador confirmar a empresa antes de registrar ou anular.
  - `evaluatedAtUtc` é o instante do servidor no momento da leitura; é a referência temporal da UI.
  - `activeCycleId` usa `PlanEntitlementService.Active` sobre os ciclos não anulados no `evaluatedAtUtc`.
- `CompanyPaidCycleCommandDto { commandId, state, cycle }`, com `state` = `NotFound`, `Applied` (registro) ou `Annulled` (anulação). `cycle` é o estado corrente do ciclo, inclusive uma anulação posterior a um registro. O escopo é ator + empresa da rota, nas duas tabelas de comando: chave inexistente, chave de outro administrador ou chave do mesmo ator em outra empresa respondem igualmente 200 `NotFound`.

O GET de listagem lê com `IsolationLevel.RepeatableRead`, como `CompanyAuditService`, depois dos passos 1–6 e com a checagem final antes da resposta, sem travas de escrita.

### Validação de entrada (400, nada persistido)

`DADOS_INVALIDOS`:

- `commandId` ausente ou UUID vazio. Campo desconhecido: `origin`, `companyId`, `personalOwnerId`, `recordedAtUtc`, `price` e outros.
- Instante fora do formato `yyyy-MM-ddTHH:mm:ss[.f{1,6}]Z`: sem `Z`, com offset diferente, mais de 6 casas decimais (recusa em vez de truncar, para o hash ser igual ao valor persistido) ou ano fora de 2020–2099.
- `spaceLimit` ausente ou fora de {5, 10, 20}.
- `evidenceReference` ausente ou fora de `^[A-Za-z0-9][A-Za-z0-9._-]{0,149}$`. Assim ficam bloqueados espaço periférico, URL, e-mail, texto livre, quebra de linha e caracteres de controle. A comparação é ordinal e diferencia maiúsculas.
- `reason` (anulação) ausente, com caractere de controle (inclusive quebra de linha) ou com menos de 10 ou mais de 500 caracteres depois de aparado. O valor é gravado aparado, e o hash usa o valor aparado.

`CYCLE_INTERVAL_INVALID`: ver os limites abaixo. O passo 3 aplica a parte que não depende do relógio (`startsAtUtc < endsAtUtc`, duração). A parte relativa ao instante do fato é avaliada na transação, depois da busca do comando.

### Códigos

| Código | Quando |
| --- | --- |
| 401 `NAO_AUTENTICADO` | Credencial, conta, stamp ou sessão inválida, expirada ou revogada, inclusive revogação de `CanManageUsers` e expiração durante a operação. |
| 403 `ACESSO_NEGADO` | Credencial válida sem `CanManageUsers` atual. |
| 400 `DADOS_INVALIDOS` | Entrada estrutural inválida. |
| 400 `CYCLE_INTERVAL_INVALID` | Duração, retroatividade ou antecedência fora dos limites aprovados. |
| 404 `RECURSO_NAO_ENCONTRADO` | Empresa inexistente ou, na anulação, ciclo inexistente ou de outra empresa; somente para administrador autorizado. |
| 409 `PAID_CYCLE_COMMAND_MISMATCH` | Mesma chave do mesmo ator com hash, empresa, ciclo ou tipo de comando diferente (chave de registro usada em anulação e vice-versa). |
| 409 `PAID_CYCLE_EVIDENCE_DUPLICATE` | `EvidenceReference` já usada em ciclo `ApprovedPayment` não anulado, de qualquer empresa. |
| 409 `PAID_CYCLE_OVERLAP` | Período sobrepõe ciclo não anulado da empresa em `[)`. |
| 409 `PAID_CYCLE_FUTURE_START_NOT_ADJACENT` | Início futuro sem ciclo vigente ou diferente do fim exato do ciclo vigente. |
| 409 `PAID_CYCLE_ALREADY_ANNULLED` | Ciclo já anulado por outro comando. |
| 409 `PAID_CYCLE_NOT_ANNULLABLE` | Ciclo `SyntheticTest`. |
| 409 `PAID_CYCLE_CONCURRENCY_RETRY` | Conflito serializável sem comando próprio persistido; consultar o comando antes de repetir. |

As mensagens são em português, sem eco de `evidenceReference`, do motivo nem de dados de outra empresa.

## Vigência, sobreposição e limites de intervalo

Período UTC semiaberto `[StartsAtUtc, EndsAtUtc)`. Qualquer interseção com ciclo não anulado da mesma empresa é recusada; a GiST recriada é a garantia final. Ciclo anulado não ocupa período nem referência de evidência.

**Limites aprovados por Gabriel em 16/10/2026** ([ADR-71](../../../ADR.md#adr-71--correção-a2-conserva-histórico-e-limita-a-vigência-inicial), [regras §12.1](../../produto/regras-negocio-v2.md#121-registro-administrativo-a2)). Não são proposta técnica e não estão pendentes. São avaliados contra o instante do fato `now`:

| Regra | Condição exata |
| --- | --- |
| Duração | `1 dia ≤ EndsAtUtc − StartsAtUtc ≤ 366 dias` |
| Retroatividade | `StartsAtUtc ≥ now − 15 min` |
| Antecedência | `StartsAtUtc ≤ now + 90 dias` |
| Início futuro | Se `StartsAtUtc > now`, deve existir ciclo não anulado da empresa ativo em `now` e `StartsAtUtc = active.EndsAtUtc` **exatamente**. Lacuna de 1 µs é recusada. Sem ciclo vigente, só é aceito início em `[now − 15 min, now]`. |

O início futuro só como renovação exata também é consistente com o código atual. Em `PlanEntitlementPolicy.EnsureExistingCycleAllowsInvitationsAsync` e em `CanCreateInvitations`, qualquer ciclo existente sem operação vigente bloqueia convites. Isso explica o efeito, mas a fonte da regra é a decisão de Gabriel.

**Upgrade e downgrade dentro do período ficam fora da A2.** As regras §12 aprovadas não são revogadas. Este mecanismo não as implementa e não inventa encurtamento, ciclo paralelo ou crédito proporcional. Mudança de capacidade só acontece com um novo ciclo adjacente ao vigente. Se o novo ciclo reduzir a capacidade, a seleção de espaços existente (`NeedsSpaceSelection`) passa a valer no início dele. Anulação não é upgrade: corrige um registro errado e não cria crédito, proporcional ou reembolso.

## Anulação de ciclo

**Decisão de Gabriel, 16/10/2026 (ADR-71):** ciclo registrado errado é anulado por um novo fato e substituído pelo registro correto, preservando o histórico e os fatos originais. O ciclo original não é atualizado nem apagado, e SQL manual de produção não é fluxo de correção. Os direitos deixam de considerar o ciclo anulado.

Regras técnicas desta versão:

- Qualquer administrador com `CanManageUsers` atual pode anular, não só quem registrou. A autorização segue a mesma ordem da tabela acima.
- Anulável: ciclo da empresa da rota, `Origin = ApprovedPayment` e não anulado, **vigente, futuro ou já encerrado**. **Decisão de Gabriel, 17/10/2026** ([registro](https://github.com/OGabrielcm/app-agendamentos/pull/85#issuecomment-6235015921)): permitir anular também ciclos encerrados. A proposta técnica P-A2-1, que restringia a anulação a ciclos não encerrados, não foi adotada.
- Uma anulação por ciclo, irreversível nesta fatia. Não há "desfazer anulação"; um erro na anulação se corrige com um novo registro.
- A correção é anular e depois registrar o ciclo certo: dois comandos com chaves próprias, sem transação conjunta. A mesma `EvidenceReference` pode ser reutilizada, porque a unicidade vale só entre ciclos não anulados. O novo registro segue os limites aprovados: começa em `[now − 15 min, now]` ou como renovação adjacente exata. Dias anteriores não são recuperados, porque a retroatividade é limitada pela decisão.
- Fatos já gravados com base no ciclo enquanto ele valia não são desfeitos nem reescritos: snapshots e recebimentos F1, despesas F2, convites e atendimentos permanecem com a prova e a origem do instante em que foram feitos. Nada infere reembolso nem dívida. A anulação vale a partir do commit.

Payload canônico de anulação, nas mesmas convenções do registro:

```text
a2-paid-cycle-annulment-v1
{companyId em formato "D" minúsculo}
{cycleId em formato "D" minúsculo}
{reason aparado}
```

O motivo não admite caracteres de controle, então a separação não é ambígua.

Transação `Serializable`, contexto novo por tentativa:

1. Validar entrada (400) e montar a credencial (401).
2. `FOR SHARE` em `AspNetUsers`/`BrowserSessions`, `VerifyAsync` com relógio real (401) e `CanManageUsers` (403).
3. `Empresas … FOR NO KEY UPDATE` (404). Serializa com registros da mesma empresa.
4. Buscar `(ActorId, CommandId)` **nas duas tabelas de comando**. Anulação com mesmo hash, empresa e ciclo devolve o ciclo corrente, depois da checagem final fresca. Qualquer outro uso da chave é 409 `PAID_CYCLE_COMMAND_MISMATCH`.
5. `SELECT … FROM "SubscriptionPaidCycles" WHERE "Id" = @cycle AND "CompanyId" = @company FOR NO KEY UPDATE`, ignorando o filtro global (404). Depois, com `now` = instante do fato:
   - `SyntheticTest` → 409 `PAID_CYCLE_NOT_ANNULLABLE`;
   - `AnnulmentId` preenchido → 409 `PAID_CYCLE_ALREADY_ANNULLED`.

   Nenhuma recusa por `EndsAtUtc`: ciclo encerrado é anulável.

   A trava de linha espera confirmações F1 em andamento que seguram `FOR SHARE` no mesmo ciclo (`LockPaidProofAsync`). Assim, a confirmação termina antes da anulação ou relê a prova já sem o ciclo e recebe 403.
6. Inserir a anulação e o `AuditEvent` e chamar `SaveChanges`. Em seguida, `UPDATE "SubscriptionPaidCycles" SET "AnnulmentId" = @annulment WHERE "Id" = @cycle AND "AnnulmentId" IS NULL`, exigindo exatamente 1 linha afetada.
7. Recarregar o ciclo e a anulação e mapear a resposta.
8. Checagem final fresca, `Commit` (as triggers adiadas validam a coerência no commit) e resposta.

Reconciliação e falha no COMMIT seguem a [seção de transação](#transação-concorrência-e-commit-rejeitado), com a precedência:

1. comando próprio de anulação com mesmo hash → 200;
2. chave própria em uso divergente → `PAID_CYCLE_COMMAND_MISMATCH`;
3. ciclo já anulado → `PAID_CYCLE_ALREADY_ANNULLED`;
4. restante → `PAID_CYCLE_CONCURRENCY_RETRY`.

O commit incerto é consultado em `GET …/comandos/{commandId}`, com estado `Annulled` ou `NotFound`.

## Comando, hash canônico e idempotência

Payload canônico do registro, UTF-8, linhas separadas por `\n` e sem `\n` final:

```text
a2-paid-cycle-command-v1
{companyId em formato "D" minúsculo}
{startsAtUtc em yyyy-MM-ddTHH:mm:ss.ffffffZ}
{endsAtUtc em yyyy-MM-ddTHH:mm:ss.ffffffZ}
{spaceLimit em inteiro invariante}
{evidenceReference exata}
```

`PayloadHash = lower(hex(SHA-256(payload)))`. O conjunto de caracteres da referência exclui `\n`, então a separação não é ambígua. Os instantes já chegam com no máximo 6 casas e são formatados com exatamente 6; o valor persistido em `timestamptz`, com precisão de microssegundo, é igual ao do hash. O prefixo de versão permite outro formato futuro sem colisão.

Regras:

- Chave `(ActorId, CommandId)`. A mesma `commandId` de outro administrador é outro comando.
- Mesma chave, mesmo hash e mesma empresa: devolve o ciclo persistido, depois da autorização atual e da checagem final fresca, sem reavaliar limites de tempo. O fato já existe e não cria segundo ciclo, comando ou evento.
- Mesma chave com hash ou empresa diferente, ou já usada numa anulação: 409 `PAID_CYCLE_COMMAND_MISMATCH`, sem gravação. Registro e anulação leem as duas tabelas de comando na mesma transação Serializable, então o uso concorrente da mesma chave nos dois tipos também é detectado.
- Replay de registro cujo ciclo foi anulado depois devolve o estado corrente, com `annulment` preenchido; não registra de novo.
- `EvidenceReference` não é chave de replay. Só a duplicidade é recusada.

`RecordedAtUtc` e `AnnulledAtUtc` = `new DateTime(ticks - ticks % 10, Utc)` (ADR-61). A resposta é mapeada dos valores recarregados do banco na mesma transação, antes do commit. Assim, POST, replay, listagem e consulta de comando são iguais byte a byte para o mesmo estado.

## Transação, concorrência e COMMIT rejeitado

Registro com `IsolationLevel.Serializable` e contexto novo por tentativa:

1. Validar entrada (400) e montar a credencial (401).
2. `BeginTransaction(Serializable)`. `FOR SHARE` em `AspNetUsers`/`BrowserSessions`, `VerifyAsync` com relógio real (401) e `CanManageUsers` (403).
3. `SELECT 1 FROM "Empresas" WHERE "Id" = @company FOR NO KEY UPDATE` (404 se ausente). Serializa escritas A2 da mesma empresa e mudanças de piloto (que usam `FOR UPDATE`), sem bloquear inserções com FK para a empresa (`FOR KEY SHARE`).
4. Buscar o comando `(ActorId, CommandId)` nas duas tabelas: replay (com checagem final fresca) ou 409 de divergência.
5. Capturar o instante do fato `now`. Limites aprovados (400/409), inclusive a adjacência exata com o ciclo não anulado vigente.
6. Duplicidade de evidência em `ApprovedPayment` não anulado (409). Sobreposição com ciclo não anulado da empresa, `StartsAtUtc < @end AND EndsAtUtc > @start` (409). O filtro global já exclui os anulados.
7. Inserir ciclo, comando e `AuditEvent` em um `SaveChanges`. Recarregar o ciclo `AsNoTracking` e mapear.
8. Checagem final fresca, `Commit` e resposta.

**Erros reconhecidos** em toda a cadeia de `InnerException`: `40001`, `40P01`, `23505` e também `23P01` (`ExclusionViolation` da GiST, ausente do `Concurrent` do F1 e acrescentado aqui).

**Liberação segura antes de reconciliar.** O erro pode ocorrer antes do commit ou **no próprio `COMMIT`**: serialização detectada no commit ou constraint trigger adiada. No COMMIT, o Npgsql já encerrou a transação quando o `catch` executa. Por isso:

- o `catch` nunca chama `RollbackAsync`; faz `await transaction.DisposeAsync()` e descarta o contexto. Numa transação ainda aberta, `DisposeAsync` também desfaz;
- a reconciliação sempre usa um contexto e uma transação novos;
- não se copia o `catch` atual do F1, que chama rollback numa transação possivelmente encerrada e transforma o 409 em 500.

Esse é o padrão corrigido no M2 em `2860511`. Erros de trigger `23514` fora dessa lista nunca são esperados no caminho normal; também liberam com `DisposeAsync` e respondem 500 genérico, com log sem payload.

Precedência da reconciliação do registro, depois de repetir os passos 2–3 em contexto novo (401/403/404 continuam valendo) e antes da checagem final fresca:

1. comando próprio com mesmo hash e empresa → 200 com o ciclo persistido;
2. comando próprio divergente, inclusive chave usada em anulação → 409 `PAID_CYCLE_COMMAND_MISMATCH`;
3. evidência já usada → 409 `PAID_CYCLE_EVIDENCE_DUPLICATE`. Vem antes da sobreposição porque indica o mesmo pagamento já registrado;
4. sobreposição existente → 409 `PAID_CYCLE_OVERLAP`;
5. restante → 409 `PAID_CYCLE_CONCURRENCY_RETRY`.

Não há retry automático.

**Commit incerto.** Timeout, erro de rede, 5xx ou resposta ilegível podem significar commit. A UI conserva `commandId` e o payload em memória e bloqueia novo envio com outra chave até `GET …/comandos/{commandId}` responder. `Applied`/`Annulled` mostra o ciclo; `NotFound` permite reenviar **a mesma chave e o mesmo payload**. O `sessionStorage`, se usado, guarda só `companyId`, `commandId` e `PayloadHash`, nunca a referência de evidência nem o motivo.

## Auditoria atômica e visibilidade

Cada evento é gravado na mesma transação do seu fato: o registro, no mesmo `SaveChanges` do ciclo e do comando; a anulação, no mesmo `SaveChanges` da anulação, antes da marcação do ciclo. Falha antes do commit, inclusive no próprio COMMIT, desfaz tudo; replay não cria evento.

| Campo | `AssinaturaEmpresa.CicloPagoRegistrado` | `AssinaturaEmpresa.CicloPagoAnulado` |
| --- | --- | --- |
| `ActorId` | Administrador real. Não é substituído por "sistema" para ocultar autoria. | Administrador real que anulou. |
| `EmpresaId` | `CompanyId` | `CompanyId` |
| `ResourceId` | `SubscriptionPaidCycles.Id` | `SubscriptionPaidCycles.Id` do ciclo anulado |
| `OccurredAt` | `RecordedAtUtc` do ciclo | `AnnulledAtUtc` |
| `Reason` | `null`. A evidência nunca vai para a auditoria. | Motivo da anulação (como em `Empresa.PilotoAtivado`), visível só na auditoria global. |

| Superfície | Comportamento |
| --- | --- |
| `OperationsService.AuditAsync`, auditoria global, somente `AccountManager` | **Aparece**, com o nome do administrador e, na anulação, o motivo. É o público autorizado da ação. |
| `CompanyAuditService`, auditoria do proprietário | **Não aparece.** Exclusão nominal das duas ações por lista única (`CompanyPaidCycleAuditActions`) no `IQueryable` base, antes do cursor, da ordenação, do `Take` e da projeção. Assim não muda a paginação nem expõe nome do administrador ou motivo. |
| `ProfessionalAuditService`, `PersonalAuditService` | Não aparece. As allowlists atuais não incluem as ações e não são ampliadas. |
| Inventário de privacidade da empresa (`CompanyCountsAsync`) | **Sem exclusão.** As contagens agregadas `auditoria` e `autores_referenciados` incluem os eventos e o administrador como referência real e crescem legitimamente. O inventário não mostra nomes, motivos nem conteúdo. `financeiro`/`nao_integrada` e `FINANCEIRO_NAO_INTEGRADO` são preservados, sem declarar cobertura A2. |
| Inventário pessoal do administrador | Conta em `autoria_auditoria_empresa` (`EmpresaId != null && ActorId == actor`), que é a própria autoria dele. |
| Exportações pessoal e operacional da empresa | Não leem `AuditEvents`. Nenhuma mudança. |

Ocultar a linha do leitor de auditoria não autoriza ocultar contagens ou dependências reais. A inclusão das ações na auditoria do proprietário, com ou sem nome do administrador, só pode ser reaberta por contrato consumidor próprio aprovado. O piloto (`Empresa.PilotoAtivado`, sem `ActorId`) não é precedente, porque vem da CLI.

## Efeitos nos direitos e nas fatias F1/F2

Nenhuma mudança de lógica em `PlanEntitlementService` ou `PlanEntitlementPolicy`; a única mudança que eles herdam é o filtro global de não anulados. O ciclo novo é lido por `CompanyCyclesAsync`, com os efeitos que o código já produz:

- **Ciclo vigente:** `state` passa a `Paid`, ou `NeedsSpaceSelection` se houver espaços ativos acima de `SpaceLimit`. A capacidade passa a vir do ciclo, mesmo abaixo de `LimiteEspacos`. Com piloto ativo, `Paid` tem precedência na exibição, e o limite do ciclo rege `NeedsSpaceSelection`.
- **Renovação adjacente:** nada muda até o início. No instante `EndsAtUtc` do anterior, o novo assume sem lacuna.
- **Fim sem renovação:** `Expired` e `PAID_CYCLE_EXPIRED`, como hoje.
- **Benefício pessoal do proprietário (`PersonalAsync`):** ciclo empresarial vigente concede o direito financeiro pessoal. Com duas empresas, vale `OrderBy(CompanyId).First`, sem mudança.
- **F1:** o ciclo vira prova para `CompanyCash` e para o benefício do proprietário. `LockPaidProofAsync` (`FOR SHARE`) e a trigger se complementam.
- **F2 v0.3:** o benefício do proprietário habilita a criação de despesa pessoal.
- **Exportação operacional da empresa:** `CompanySpaceLimitAsync` e `CompanyOperationEnabledAsync` refletem o ciclo. Nenhum fato de ciclo é exportado.
- **Inalterados:** `DebtState = "Unknown"`, `PAYMENT_INTEGRATION_PENDING`, `DEBT_STATUS_UNKNOWN`, `PilotoAtivo`, `AssinaturaAtiva`, `LimiteEspacos`. `SYNTHETIC_PAYMENT_FACT` não aparece para `ApprovedPayment`.

Efeitos da anulação a partir do commit, todos derivados do filtro global:

- **Estado da empresa:** o ciclo some de `CompanyCyclesAsync`. Não é mais `Active` nem conta em `cycles.Length` ou em `Expired`. O estado volta ao que os ciclos restantes e o piloto produzem: outro ciclo vigente, `AdministrativePilot`, `Expired`, `Unverified` ou `Inactive`. Uma empresa cujo único ciclo foi anulado volta a `cycles.Length == 0`, sem o bloqueio de convites de `EnsureExistingCycleAllowsInvitationsAsync`.
- **Ciclo já encerrado anulado:** como sai de `CompanyCyclesAsync`, deixa de produzir `Expired`/`PAID_CYCLE_EXPIRED` e de contar em `cycles.Length`. O estado volta ao que os demais ciclos e o piloto produzem, por exemplo de `Expired` para `Unverified` ou `Inactive`. Se era o único ciclo, a empresa volta a `cycles.Length == 0`, sem bloqueio de convites. Isso não atinge fatos passados: confirmações F1, snapshots, recebimentos, despesas F2, convites e atendimentos feitos enquanto o ciclo valia continuam com a prova e a origem daquele instante.
- **Renovação órfã:** se restar uma renovação futura sem ciclo vigente, os convites ficam bloqueados até o início dela, pela política atual. O administrador anula também a renovação ou registra um ciclo "agora" que termine exatamente no início dela. É consequência documentada, não regra nova.
- **Benefício do proprietário:** deixa de vir desse ciclo. O direito F1/F2 do proprietário passa a depender de outro ciclo vigente.
- **F1:** novas confirmações que usariam o ciclo como prova recebem o 403 atual de direito pago ausente, porque `EnsurePaidProofAsync` relê a prova com o filtro. Confirmações, snapshots e despesas anteriores não mudam.
- **Proprietário:** `PlanEntitlementDto.PaidCycle` nunca mostra ciclo anulado. O proprietário vê só o efeito no estado, sem motivo nem autor.
- **Inalterados:** dívida, piloto, espaços, vínculos, atendimentos, recebimentos e despesas.

## Privacidade, inventário e exportação

- `EvidenceReference` é identificador administrativo opaco. Não pode conter comprovante, URL individual, contato, token, dado bancário ou texto livre, o que o padrão de caracteres reforça. Não é projetada em DTO, auditoria, log nem mensagem de erro. Logs da rota não registram o corpo da requisição.
- O motivo da anulação é texto livre administrativo. A UI orienta a descrever o erro do registro sem dados pessoais, bancários, contatos ou links. Ele aparece só na listagem administrativa e na auditoria global, nunca ao proprietário, em logs ou em mensagens de erro.
- A A2 não cria categoria nova de inventário nem exportação, e as contagens genéricas existentes continuam contando os eventos reais. `SubscriptionPaidCycles`, `CompanyPaidCycleCommands` e `CompanyPaidCycleAnnulments` não entram nas exportações gratuitas.
- As FKs Restrict de `ActorId` para `AspNetUsers` nas duas tabelas novas obrigam qualquer remoção futura de conta a tratar a autoria A2 explicitamente. Um consumidor de inventário/retenção dessa autoria fica pendente, fora desta fatia.
- O nome da empresa na listagem é dado já acessível a quem administra contas globais. Não expõe proprietário, membros, contatos nem agenda.

## Interface mínima

Estende o painel global existente em `App.tsx`, sem reimplementar `CanManageUsers`. Novo item de navegação "Ciclos pagos", visível sob a mesma condição de "Contas da equipe" e "Operação". O ocultamento na UI é só conveniência: o servidor é a autoridade.

**Referência temporal:** a UI não presume que o relógio do navegador está correto. "Agora", o ciclo vigente e a disponibilidade de início futuro vêm de `evaluatedAtUtc` e `activeCycleId` da listagem. Antes de preencher "Começar agora" e antes de abrir o resumo de confirmação, a UI refaz o `GET …/ciclos-pagos`. A validação temporal final é sempre do servidor, contra o instante do fato.

Página `CompanyPaidCyclesPage.tsx`:

1. **Consulta:** campo de ID da empresa (UUID) e botão "Consultar". Mostra nome da empresa, ciclo vigente e lista de ciclos com início, fim, capacidade, origem e, quando houver, "Anulado em … — motivo". Estados: carregando, vazio, 404 "Empresa não encontrada", 403 e erro.
2. **Formulário:**
   - início e fim em data e hora no fuso de agenda informado pela API, mostrando também o UTC enviado;
   - capacidade (5/10/20) e referência do pagamento aprovado;
   - "Começar agora" preenche o início com o `evaluatedAtUtc` recém-consultado;
   - "Renovar" só aparece com ciclo vigente e preenche o início com o fim exato dele, sem edição desse campo;
   - não há outro início futuro.
3. **Resumo de confirmação:** empresa (nome e ID), período local e UTC, duração em dias, capacidade e referência. Exige marcar "Confirmo que o pagamento foi aprovado fora do sistema. Estes dados não podem ser editados; um erro se corrige anulando o ciclo com motivo e registrando o correto". Não há campo de preço, valor ou provedor.
4. **Resultado:** ciclo registrado; 409 com a mensagem do código; ou estado incerto, com botão "Verificar registro" que consulta o comando.
5. **Anular:** ação disponível em todo ciclo `ApprovedPayment` não anulado, vigente, futuro ou encerrado; não há bloqueio por encerramento. Abre um `Modal` com:
   - o resumo do ciclo;
   - o efeito ("a empresa deixa de ter este ciclo a partir de agora; o histórico e os fatos já registrados são mantidos");
   - o campo de motivo (10–500 caracteres, com a orientação de privacidade);
   - a confirmação explícita.

   O resultado e a incerteza são tratados como no registro. Depois, a página oferece "Registrar ciclo correto".

Desktop e celular, com os componentes existentes (`ErrorBox`, `Modal`, `Spinner`) e tokens do [DESIGN](../../../DESIGN.md).

## Plano de testes

**PostgreSQL real** (infraestrutura de integração existente, sem mock de persistência):

1. **Autorização.**
   - Anônimo → 401.
   - Usuário comum, proprietário, profissional e cada grant financeiro → 403 nas quatro rotas, com empresa existente, inexistente e corpo inválido (sem enumeração).
   - Revogar `CanManageUsers` antes do POST → 401. Revogar concorrentemente com registro ou anulação → ou a escrita antes da revogação, ou 401; nunca escrita depois da revogação.
   - Admin revogado em replay, listagem e `GET comandos` → 401. Sessão revogada → 401.
2. **Credencial fresca.** JWT e sessão que expiram entre a primeira leitura e a checagem final, no registro e na anulação → 401, rollback e nenhum ciclo, anulação, comando ou evento. Mesma expiração em replay, reconciliação, listagem e `GET comandos` → 401. O relógio de teste avança durante o IO, e o instante do fato persistido é o capturado antes da escrita.
3. **Validação.** Cada caso de `DADOS_INVALIDOS` e `CYCLE_INTERVAL_INVALID`: instante sem `Z`, 7 casas decimais, ano 2019/2100, capacidade 7, referência com espaço, `@`, `://` ou 151 caracteres, campo `origin` extra. Nada persistido em nenhum caso.
4. **Limites aprovados.**
   - Duração: 1 dia e 366 dias aceitas; 1 dia − 1 µs e 366 dias + 1 µs recusadas.
   - Retroatividade: `now − 15 min` aceito; 1 µs antes recusado.
   - Renovação: início igual ao fim do vigente aceito, inclusive em `now + 90 dias`; 1 µs depois do fim (lacuna) e `now + 90 dias + 1 µs` recusados.
   - `now + 1 µs` sem ciclo vigente → 409 `PAID_CYCLE_FUTURE_START_NOT_ADJACENT`.
   - Replay depois de vencida a tolerância → 200 idêntico.
5. **Sobreposição:** adjacente aceito; interseção de 1 µs → 409 `PAID_CYCLE_OVERLAP`; empresas diferentes no mesmo período aceitas.
6. **Evidência:** mesma referência em outra empresa → 409 `PAID_CYCLE_EVIDENCE_DUPLICATE`; referência existente só como `SyntheticTest` → aceita.
7. **Idempotência.**
   - Mesmo comando → mesma linha, mesmo JSON, um comando e um evento.
   - Hash diferente ou outra empresa → 409 `PAID_CYCLE_COMMAND_MISMATCH`.
   - Mesma `commandId` por outro administrador → ciclo independente.
   - Consulta de comando alheio ou de outra empresa → 200 `NotFound`.
   - Vetores fixos dos dois hashes documentados no teste.
8. **Concorrência real.**
   - Dois POST simultâneos sobrepostos com chaves diferentes → um ciclo e um 409 (`OVERLAP` ou `CONCURRENCY_RETRY`).
   - Mesma chave simultânea → um ciclo e dois 200 iguais.
   - Mesma evidência em empresas diferentes → um ciclo e 409 `EVIDENCE_DUPLICATE`.
   - Precedência de `COMMAND_MISMATCH` na reconciliação. A GiST (`23P01`) é reconhecida na cadeia de exceções.
9. **COMMIT rejeitado** (padrão `2860511`). Constraint trigger de teste `DEFERRABLE INITIALLY DEFERRED` que lança `40001` no COMMIT, para registro e anulação:
   - resposta contratada da reconciliação (409 `CONCURRENCY_RETRY`, nunca 500);
   - nenhum ciclo, comando, anulação, marcador ou evento parcial;
   - repetição com a mesma chave e o mesmo payload depois de remover a trigger → 200 com um único fato.

   Commit incerto simulado → a consulta de comando reconcilia.
10. **Imutabilidade SQL**, por SQL direto e por EF, sempre recusada com o nome do objeto e sem efeito parcial:
    - `DELETE` em ciclos (pessoal, empresarial e sintético), comandos e anulações; `UPDATE` em comandos e anulações.
    - `UPDATE` de ciclo que altera qualquer coluna original, muda `AnnulmentId` já preenchido, grava `AnnulmentId` sem anulação, com anulação de outro ciclo ou de outra empresa, ou junta a marcação com outra alteração.
    - **`INSERT` de ciclo com `AnnulmentId` não nulo**: empresarial, pessoal ou sintético, apontando para anulação existente ou inexistente, inclusive tentando reaproveitar período ou evidência ocupados.
    - Marcação em ciclo pessoal ou sintético.
    - `INSERT` de comando incoerente (outra empresa, `SyntheticTest`, instante diferente).
    - `INSERT` de anulação incoerente (outra empresa, ciclo pessoal ou sintético, já anulado). Anulação de ciclo encerrado é **aceita** pela trigger.
    - Anulação sem marcação → recusada no commit pela trigger adiada.

    `Down` → `NotSupportedException`. Modelo EF sem drift, incluindo o filtro do índice único.
11. **Atomicidade:** falha forçada na inserção do evento ou na marcação (interceptor de teste) → nenhum fato persistido.
12. **Precisão:** relógio com submicrossegundo → instantes iguais em POST, replay, listagem e comando.
13. **Auditoria.**
    - Os dois eventos têm os campos da tabela e aparecem em `/api/operacao/auditoria`.
    - Ficam ausentes da auditoria empresarial, inclusive com paginação completa por cursor ao redor deles, sem lacuna nem duplicata, e das auditorias profissional e pessoal.
    - Inventário da empresa: `auditoria` e `autores_referenciados` **crescem**, sem nomes nem motivos; `financeiro`/`nao_integrada` e `FINANCEIRO_NAO_INTEGRADO` são preservados.
    - Inventário pessoal do administrador incrementado.
14. **Direitos:**
    - ciclo vigente → `Paid` e capacidade do ciclo; capacidade menor que os espaços ativos → `NeedsSpaceSelection`;
    - piloto ativo + ciclo → `Paid`;
    - renovação adjacente sem lacuna no instante de troca; fim → `Expired`;
    - benefício do proprietário com duas empresas;
    - dívida e piloto inalterados;
    - prova F1 `CompanyCash` aceita com ciclo A2.
15. **Anulação, caminho feliz e validação.**
    - Ciclo vigente anulado → 200 com `annulment`, linha original intacta (todas as colunas iguais), uma anulação e um evento.
    - Motivo com 9 ou 501 caracteres, só espaços ou quebra de linha → 400.
    - Ciclo de outra empresa ou inexistente → 404.
    - `SyntheticTest` → 409 `NOT_ANNULLABLE`.
    - Ciclo vigente, futuro e encerrado → 200 nos três casos, com a linha original intacta salvo o marcador único.
    - Segunda anulação com outra chave → 409 `ALREADY_ANNULLED`.
    - Anulação por administrador diferente de quem registrou → 200.
16. **Anulação, idempotência e concorrência.**
    - Mesma chave → mesma resposta e nenhuma segunda linha.
    - Chave de registro reutilizada na anulação e vice-versa → 409 `COMMAND_MISMATCH`, inclusive com as duas operações simultâneas.
    - Duas anulações simultâneas do mesmo ciclo com chaves diferentes → uma anulação e um 409 (`ALREADY_ANNULLED` ou `CONCURRENCY_RETRY`).
    - Anulação concorrente com confirmação F1 que usa o ciclo como prova → ou a confirmação termina antes, ou recebe 403; nunca uma confirmação com prova anulada depois do commit da anulação.
    - Anulação concorrente com registro correto do mesmo período → serializados pela trava em `Empresas`; o registro só é aceito depois do commit da anulação.
17. **Anulação, efeitos.**
    - Direitos da empresa antes e depois: `Paid` → estado restante, `cycles.Length` sem o anulado, convites desbloqueados quando não sobra ciclo.
    - Benefício do proprietário removido; F1 `CompanyCash` → 403 depois da anulação.
    - Ciclo correto no mesmo período e com a mesma `EvidenceReference` → aceito (GiST e índice único parciais).
    - O anulado continua na listagem administrativa e em `GET comandos` do registro original, com `annulment`.
    - `PlanEntitlementDto` nunca mostra o anulado. Todos os leitores listados no filtro global ignoram o anulado.
    - Anulação de ciclo **encerrado**: `Expired` some quando era o único ciclo encerrado, `cycles.Length` diminui e os convites são desbloqueados quando não sobra ciclo; a listagem administrativa mostra o ciclo com `annulment`.
    - Snapshots e recebimentos F1 e despesas F2 anteriores ficam idênticos, inclusive os feitos durante um ciclo encerrado e depois anulado.
18. **Regressões:** F1 e planos completos, incluindo os dois testes reescritos pela trigger, sem afrouxar asserções. Disputa real das constraints recriadas (ADR-25/27) comparada com o baseline.

**Jornada real** (runner isolado, desktop e celular, banco sintético, administrador e empresa sintéticos exclusivos por viewport, referências com prefixo `SINT-`):

- Administrador: login → "Ciclos pagos" → consultar empresa → "Começar agora" com o instante do servidor → resumo e confirmação → ciclo na lista após reload → "Renovar" com início travado no fim → tentativa sobreposta mostra 409 → anular a renovação com motivo → aparece como anulada → registrar o ciclo correto no mesmo período.
- Proprietário: o item não aparece, a URL direta da API dá 403 e a auditoria da empresa não mostra os eventos.
- Mocks só para apresentação (estado incerto).

Baseline antes da mudança, `/code-review` e `/security-review` (autorização e constraints), CI da fonte composta. A evidência vale para o SHA verificado, não para produção.

## Decisões de produto e propostas técnicas

Decididas por Gabriel em 16/10/2026 (ADR-70, ADR-71, regras §12.1):

| ID | Tema | Decisão aplicada |
| --- | --- | --- |
| Autoridade | Quem registra e corrige | Somente `CanManageUsers` atual. |
| D-A2-1 | Correção de ciclo errado | Anular por novo fato e registrar o correto, preservando o histórico. Especificada em [Anulação](#anulação-de-ciclo). |
| D-A2-3 | Limites iniciais | 1–366 dias; início até −15 min ou +90 dias; futuro somente adjacente, com início igual ao fim do vigente. Especificados em [Vigência](#vigência-sobreposição-e-limites-de-intervalo). |

Decidida por Gabriel em 17/10/2026 ([registro](https://github.com/OGabrielcm/app-agendamentos/pull/85#issuecomment-6235015921)):

| ID | Tema | Decisão aplicada |
| --- | --- | --- |
| D-A2-7 | Anulação de ciclo encerrado | Permitida. A proposta técnica P-A2-1 (anular só ciclo não encerrado) não foi adotada: não existe `PAID_CYCLE_ANNULMENT_ENDED` nem condição sobre `EndsAtUtc` no serviço, na trigger ou na UI. |

Fora desta fatia, não decididas aqui:

| ID | Tema | Estado |
| --- | --- | --- |
| D-A2-2 | Upgrade/downgrade dentro do período (§12: proporcional, crédito, falha de cobrança) | Exige preço, cobrança e provedor. Só renovação adjacente com nova capacidade. |
| D-A2-4 | Preço, valor, moeda, cobrança, provedor, fatura e dívida | Nenhum campo nem padrão fictício. |
| D-A2-5 | Como o administrador recebe o ID da empresa e a referência do pagamento aprovado | Fluxo operacional fora do sistema; a UI só recebe os valores. |
| D-A2-6 | Consumidor de inventário/retenção da autoria A2 e eventual exibição ao proprietário | Pendente de contrato consumidor. |

**Gate histórico:** a implementação aguardava aprovação técnica explícita do orquestrador no SHA deste contrato. Esse gate foi satisfeito na PR #85 e o contrato foi integrado na main acima. A implementação #91 e seus CI/pós-merge estão registrados no [relatório do marco](../../evidencias/relatorio-parada-obrigatoria-2026-10-17.md). Aprovação de contrato não equivale a implementação integrada ou publicada.

## Produção e parada

Contrato, aprovação e CI não autorizam registro em produção, migration ou startup manual, credenciais, custos, dados reais ou publicação. O CD automático espera a parada obrigatória. Parar antes de IA real, e-mail externo e QA global.

## Verificação desta versão

Somente documentação: validador documental e testes do validador. Nenhum teste de aplicação foi executado. Leituras de código na base conferida e no M2 `2860511`.

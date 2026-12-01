# Inventário do código congelado — 30/11/2026

Pedido por Gabriel no chat de 30/11/2026 como insumo da seção 4 do [plano de ação das pendências](plano-acao-pendencias-limpeza-2026-11-30.md). Levantamento somente leitura sobre a main `63ea844`, feito por três agentes de reconhecimento (backend, frontend, e testes/schema/docs) e conferido pelo orquestrador nos pontos citados como "confirmado". É diagnóstico: não decide produto, não altera a [ADR-79](../../ADR.md#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) e não autoriza remoção.

Classificação usada: **exclusivo** (só fluxos congelados usam), **compartilhado** (o MVP do autônomo também usa) e **acoplado** (código do MVP ramifica em conceitos de empresa).

## Resumo em números

| Medida | Valor |
| --- | --- |
| Backend exclusivo de empresa em `Features/` | ~6.700 de 20.551 linhas (~33%), mais 307 linhas de SQL em `Data/Migrations/CompanyBookingExceptionSchema.cs` |
| Frontend inalcançável com `VITE_PROFESSIONAL_MODE=true` | ~13.000 de 25.791 linhas `.ts/.tsx` (~50%). Inclui empresa **e** a interface legada de contexto pessoal |
| Testes de integração só de empresa | 27 classes, ~33% dos métodos (estimativa: ~400 dos 1.217 casos, ~5 min dos ~16 min) |
| Testes de interface | `e2e` e `e2e-mocked` (56 specs) rodam sem a flag, ou seja, testam a interface legada. Só `e2e-professional` (14 specs, 1.346 linhas) cobre a interface do MVP |
| Schema | 11 tabelas só de empresa; 10 tabelas do autônomo com `CompanyId` anulável; 5 constraints `EXCLUDE USING gist` com colunas de empresa; 11 de 42 migrations com nome de empresa |
| Workers sempre ligados | `MembershipExitWorker` (1 min, transação serializável) e `CompanyBookingExceptionExpiryWorker` (30 s), registrados sem flag |

A interface congelada é maior do que "empresa": o modo não profissional inteiro (calendário de contexto, criação de atendimento por contexto, espaço de atuação, planos e recebimentos manuais da interface antiga, comunicação) só aparece com a flag desligada. O staging usa a flag ligada; a produção ainda não serve interface (só a API, conforme o [PROGRESS](../../PROGRESS.md)).

## Backend

Caminhos relativos a `backend/Agendamentos.Api`.

| Área | Linhas | Rotas | Classe |
| --- | --- | --- | --- |
| `Features/Empresas/*` (empresa, convites, saída de vínculo, onboarding, exportação operacional, prévia de fechamento, piloto) | 2.265 | `api/v2/empresas`, `/convites-empresa`, `/saidas-vinculo`, `/fechamentos`, `/exportacao-operacional` | Exclusivo, exceto `CompanyService` (abaixo) |
| `Features/Agenda/ExcecoesEmpresa/*` (M2 escrita) | 1.501 | `empresas/{id}/agendamentos/excecoes` | Exclusivo |
| `ProfessionalAuditService` + `.M2.cs` | 993 | `empresas/{id}/auditoria-profissional` | Exclusivo, apesar do nome |
| `CompanyBookingService` | 639 | `empresas/{id}/agendamentos` | Compartilhado: `SeriesCancellationService` o injeta |
| `CompanyPaidCycleService` e afins | 594 | `administracao/empresas/{id}/ciclos-pagos` | Exclusivo; os triggers da migration também guardam ciclos pessoais |
| `FinancialTerms*` | 639 | `empresas/{id}/vinculos/{m}/termos-financeiros`, `financeiro/avisos`, `financeiro/meus-acordos` | Compartilhado via `BookingFinancialSnapshotService` → `ContextBookingService` |
| `CompanyAuditService` | 91 | `empresas/{id}/auditoria` | Exclusivo |
| Comunicação | 720 | `particular/comunicacao` e `empresas/{id}/comunicacao` | Compartilhado e acoplado |
| Séries (proposta e cancelamento) | 463 | pessoais e de empresa | Acoplado: `Guid? companyId` em todo o fluxo |
| `PlanEntitlement*` | 177 | `particular/direitos`, `empresas/{id}/direitos` | Acoplado; injeta `CompanyService` |

**Onde o MVP depende de empresa:**
- `CompanyService` (`GetAsync`, `HasPermissionAsync`) é injetado por 8 serviços do autônomo: `ContextCustomerService`, `ContextServiceService`, `CustomerDuplicateReviewService`, `CustomerBookingLinkService`, `BookingChangeProposalService`, `SeriesCancellationService`, `NotificationManagementService` e `PlanEntitlementService`.
- Acesso direto a tabelas de empresa a partir do MVP:
  - `ContextBookingService` recusa atendimento particular que colida com período contratado de vínculo ativo;
  - `MyContextCalendarService` e `AgendaAssistantService` leem empresas, vínculos e períodos;
  - `ManualBookingReceiptService` trata recebedor de empresa e ciclo de benefício;
  - `AccountErasureService` bloqueia a exclusão se houver empresa, vínculo ou convite;
  - `PrivacyInventoryService`, `PersonalDataExportService`, `CustomerMergeOperations` e `CustomerMergePreview` também consultam dados de empresa.
- O contexto é o par anulável `PersonalOwnerId`/`CompanyId`, com uma CHECK `num_nonnulls(...) = 1`. Não existe um tipo de contexto separado.

**Ponto de decisão (confirmado no código):** `POST api/v2/empresas` (`Features/Empresas/CompaniesController.cs:18` → `CompanyService.CreateAsync`) continua aberto a qualquer conta com acesso habilitado. O congelamento da ADR-79 vale só na interface. Operar a agenda da empresa ainda exige piloto ou assinatura ativa, mas criar empresa e configurá-la, não. Não há interruptor no servidor para as rotas de empresa: `appsettings*.json` não tem chave de empresa, e o piloto é um dado por empresa (`set-company-pilot`), não uma flag global.

**Schema:**
- **Tabelas só de empresa:** `Empresas`, `EspacosEmpresa`, `VinculosEmpresa`, `ConvitesEmpresa`, `PeriodosContratados`, `SolicitacoesSaidaVinculo`, `PropostasExcecaoAgenda`, `DecisoesExcecaoAgenda`, `CompanyPaidCycleAnnulments`, `CompanyPaidCycleCommands` e `FinancialTermsVersions`.
- **Tabelas do MVP com `CompanyId` anulável** (FK Restrict): `AgendamentosContextuais` (também `SpaceId`), `ClientesContextuais`, `ServicosContextuais`, `PropostasMudancaAtendimento`, `NotificationJobs`, `RevisoesClientesSemelhantes`, `BookingFinancialSnapshots` (também `MembershipId`), `ManualBookingReceipts`, `SubscriptionPaidCycles`; e `AccountLinks.CompanyInvitationId`.
- **Constraints de concorrência com empresa:** `excl_v2_cliente_empresa`, `excl_proposta_cliente_empresa`, `excl_v2_espaco`, `excl_proposta_espaco` e `excl_paid_cycle_company`. Alterá-las cai no gate de concorrência do AGENTS (PostgreSQL real e disputa).

## Frontend

Alcance com `VITE_PROFESSIONAL_MODE=true` rastreado em `src/app/App.tsx`. As rotas `empresas`, `comunicacao` e `ciclos-pagos` ficam ocultas, e uma rota oculta cai na agenda.

| Grupo | Arquivos (linhas) | Alcançável no MVP? | Classe |
| --- | --- | --- | --- |
| `features/empresas/` | 8 telas, 2.419 | Não | Exclusivo |
| `features/empresas/CompanyOnboardingPage` | 121 | **Sim**, via `#/convite-empresa` antes do login | Exclusivo, mas alcançável |
| Agenda de empresa (`CompanyBooking*`, `CompanyAgreementExceptionPreview`, `companyBookingExceptions.ts`, `Series*Control`) | 3.523 | Não; só via `ContextCalendarPage` | Exclusivo |
| Agenda legada de contexto (`ContextCalendarPage`, `PersonalBookingCreate`, `BookingOutcome`, `AgendaAssistant`, `recurrence.ts`) | ~1.460 | Não | Exclusivo da interface legada (pessoal, não empresa) |
| Financeiro de empresa e legado (`CompanyFinancialTerms`, `MyFinancialAgreements`, `PlanRightsPanel`, `MonetaryTerms*`, `FinancePlansPage`, `ManualReceiptsPanel`, `manualReceipts.ts`, `FinancialNoticesPanel`, `BookingFinancialSnapshot`) | ~2.450 | Não | Exclusivo da interface legada |
| `admin/CompanyPaidCyclesPage` | 761 | Não | Exclusivo |
| `admin/companyPaidCycles.ts`, `PersonalPaidCyclesModal` | 636 | Sim, para administradores | Compartilhado |
| Clientes legado (`ContextWorkspacePage`, revisão de duplicados, prévia de mesclagem) | ~1.940 | Não | Exclusivo da interface legada |
| `comunicacao/CommunicationPage`, `privacidade/ProfessionalAudit` | 471 | Não | Exclusivo |
| `privacidade/PrivacyInventoryPreview`, `shared/auditLabels.ts` | 385 | Sim | Compartilhado, com rótulos de empresa |

**Acoplados no MVP:**
- `BookingChangeProposalControl` (usado pela agenda profissional) carrega um caminho com `companyId` que nunca recebe.
- `AccountAccessPage` manda o usuário abrir "Empresas → Convites recebidos", mas esse menu fica oculto no modo profissional (texto inconsistente).
- A landing page tem a seção "Para empresas" e `companyTiers`.
- Há ramos `professionalMode` mortos em `PersonalBookingCreate`, `ContextWorkspacePage` e `MyAccountPage`: essas telas só renderizam com a flag desligada.

**CSS:**
- Cerca de 80 regras de `styles.css` (~9%) são só da interface legada: `context-calendar-*`, `exception-*`, `series-*`, `paid-cycle*` e `company-*`.
- `agenda-week-*` (52 regras) é da agenda do MVP (`WeekGrid`), assim como `erasure*`. Não são código congelado.

**Bundle:** não há `lazy()` nem `import()`, então as ~13 mil linhas inalcançáveis vão no mesmo pacote único (~525 KB) que o MVP baixa.

## Testes e outras dependências

- **Backend, só de empresa:** 27 classes de integração e 1 unitária. As maiores são `CompanyBookingExceptionPreviewTests` (1.299 linhas), `CompanyOperationalDataExportTests` (1.124) e `CompanyBookingExceptionSchemaTests` (840).
- **Backend, classes mistas** que montam empresa e teriam de ser divididas, não apagadas: `PrivacyInventoryTests`, `ProfessionalAuditTests`, `ManualBookingReceiptTests`, `StagingSyntheticSeedTests`, `PlanEntitlementTests`, `BookingChangeProposalTests`, `PersonalAuditTests`, `PersonalDataExportTests` e `SchemaTests`, entre outras.
- **Frontend:** 15 specs `e2e` e 8 `e2e-mocked` só de empresa, e 2 testes node (`companyBookingExceptions`, `companyPaidCycles`). As outras specs dessas pastas testam a interface legada pessoal.
- **Seeds e scripts:**
  - `StagingSyntheticSeed.cs` (861 linhas) monta os kits de gestor com `CompanyService` e `CompanyBookingService`.
  - `scripts/start-ui-qa.py` cria empresa, espaço e piloto.
  - `PresentationDemoSeed` e `PersonalDemoAgenda` não dependem de empresa.
- **Documentos:** 7 SDDs em `docs/contratos/empresas/`, a seção de empresa das [regras v2](../produto/regras-negocio-v2.md), propostas M3 e de transferência e evidências datadas.
- **PRs:** a #97 segue congelada. As #103–#106 já foram descongeladas pela ADR-89.

## Como deixar o código mais limpo

As etapas vão da menor para a maior exigência de decisão. Cada uma pede a anterior e segue as regras de [refatoração](../../padroes/refatoracao.md).

### Etapa 0: limpeza sem mudança de comportamento dentro do congelado

Aplica os helpers que a PR #209 já criou nos arquivos congelados. A ADR-79 preserva o código, e essas trocas também preservam o comportamento, mas precisam do aval de Gabriel para mexer em arquivo congelado.

| Duplicação | Onde | Troca por |
| --- | --- | --- |
| `failure` / ternário de resultado incerto (≥13 sites) | `CompanyWorkspaceSettings`, `CompanyInvitations`, `CompanyMembershipExit`, `CompanyFinancialTerms`, `CompaniesPage`, `CompanyMembers`, `ManualReceiptsPanel`, `CompanyBookingCreate`, `PersonalBookingCreate`, `BookingOutcome`, `MyFinancialAgreements`; e, no MVP, `BookingChangeProposalControl`, `CustomerBookingPage`, `PersonalExpensesPanel` | `failureMessage` |
| `money` local (5) | `CompanyClosurePreview`, `CompanyAgreementExceptionPreview`, `CompanyBookingExceptionProposals`, `Series*Control` | `reais` |
| `.slice(0, 5)` e `time` local (≥14) | arquivos de empresa e séries; `CompanyOnboardingPage` é alcançável no MVP | `clock` |
| data e hora curtas com fuso (5) | `CompanyBookingExceptionProposals`, `SeriesProposalControl`, `CompanyAudit`, `CompanyClosurePreview`, `CompanyAgreementExceptionPreview` | `instantLabel` |
| `statusText` idêntico | `SeriesProposalControl` e `BookingChangeProposalControl` (MVP) | um export compartilhado |
| Backend: `Conflict` privado (2), decodificadores de cursor à mão (2) | `CompanyPaidCycleService`, `CompanyBookingExceptionProposalService`; `CompanyAuditService`, `CompanyBookingExceptionProposalList` | `BusinessException.Conflict`, `OpaqueCursor` |

Ganho estimado: algumas centenas de linhas e uma fonte única por comportamento (E10). Risco baixo, com as mesmas baterias da #209. O helper de SQLSTATE e as checagens de vínculo continuam gated (seção 3 do plano).

**Estado da etapa 0 (30/11/2026, liberada por Gabriel):** aplicada em `26e0429` (frontend) e `cd5cd1d` (backend), na PR #212.
- Frontend: −92 linhas em 18 arquivos, contando o novo `proposalStatus.ts`.
  - 19 trocas por `failureMessage` e 9 chamadas de `reais` (em 6 arquivos);
  - `clock` e `instantLabel` nos arquivos de empresa e séries;
  - `statusText` em `features/agenda/proposalStatus.ts`;
  - nomes curtos dos dias a partir de `dayNames`.
- Backend:
  - `BusinessException.Conflict` em `CompanyPaidCycleService`;
  - `OpaqueCursor` nos cursores da auditoria de empresa e da lista de propostas M2, com strings idênticas.
- Verificação:
  - frontend: node 47/47, professional 35/35, mock 199/201 com as 2 falhas da main;
  - backend: integração 366/366 nas classes de empresa.

Ficaram de fora:
- `ManualReceiptsPanel` e `PersonalExpensesPanel`: outras sessões estavam editando; entram depois que essas frentes integrarem.
- `CompanyFinancialTerms` (`failure` local): a edição foi negada pela checagem de permissões da sessão e aguarda Gabriel.
- O `Conflict` de um argumento em `CompanyBookingExceptionProposalService`: tem mensagem fixa, então não é a mesma função.
- Os `weekdays` longos de `CompanyAgreementExceptionPreview` e as datas montadas com `split/reverse` em `CompanyMembershipExit` e `CompanyInvitations`: a implementação difere do helper.

### Etapa 1: interruptor no servidor (pede ADR, porque muda comportamento)

- Um middleware por prefixo de rota, no molde do `AccountFeatureGuard`, que desliga `api/v2/empresas*`, `/convites-empresa` e `/administracao/empresas` quando o módulo de empresa está desligado. Fecha o `POST api/v2/empresas` no MVP.
- Registrar `MembershipExitWorker` e `CompanyBookingExceptionExpiryWorker` só com o módulo ligado.
- Decidir o destino de `#/convite-empresa` e do texto "Abra Empresas → Convites recebidos" no modo profissional.

**Estado da etapa 1 (30/11/2026, liberada por Gabriel):** decisão registrada na [ADR-100](../../ADR.md#adr-100--módulo-de-empresa-desligado-no-servidor-por-padrão). O interruptor `Companies:Enabled` vem desligado por padrão e fecha as rotas próprias do módulo e o worker de expiração M2. O worker de saída de vínculo segue ligado, porque libera a agenda pessoal de quem já saiu, e os serviços seguem registrados. Rotas compartilhadas que ainda alcançam atendimentos de empresa existentes (recebimentos, retrato financeiro, links do cliente) ficam para a etapa 2. Ainda aguardam Gabriel: o destino de `#/convite-empresa` e o texto "Abra Empresas → Convites recebidos".

### Etapa 2: isolar sem apagar (opção B do plano)

- **Frontend:**
  - Mover a interface legada para uma pasta própria, carregada com `React.lazy` a partir de um único ponto em `App.tsx`. O MVP deixa de baixar ~13 mil linhas.
  - Remover os ramos `professionalMode` mortos.
  - Antes disso, escrever jornadas mockadas do MVP para cobrir o que hoje só a interface legada testa (recebimentos, revisão de clientes, séries, auditoria pessoal), porque `e2e-mocked` deixaria de ser a rede de segurança da interface real.
- **Backend:**
  - Extrair uma interface estreita (por exemplo `ICompanyAccess`) para os 8 serviços do MVP que injetam `CompanyService`, com uma implementação nula quando o módulo estiver desligado.
  - Desacoplar `SeriesCancellationService` de `CompanyBookingService`.
  - Registrar o módulo de empresa por flag.
  - O schema não muda.
- É uma reestruturação grande: pede auditoria e blueprint aprovados antes de fatiar, seguindo o strangler da R4.

**Estado da etapa 2 (01/12/2026):** auditoria e blueprint em [blueprint da etapa 2](blueprint-etapa2-isolamento-2026-12-01.md), na [PR #224](https://github.com/OGabrielcm/app-agendamentos/pull/224), aguardando o portão do dono. A auditoria corrige este inventário em quatro pontos: o pacote do MVP, `MyAccountPage`, o peso real dos 8 serviços e as rotas compartilhadas.

### Etapa 3: remover (opção C do plano)

Só com decisão de produto e ADR nova. Exige:
- migrations para frente que derrubem as 11 tabelas e as colunas e constraints de empresa nas 10 tabelas do MVP, passando pelo gate de concorrência;
- dividir as classes de teste mistas e retirar os kits de gestor do seed de staging;
- arquivar os SDDs de empresa;
- conferir antes se a produção tem linhas de empresa, o que não foi verificado aqui.

## Recomendação

1. **Etapa 0 já**, se Gabriel liberar a troca de helpers em arquivos congelados. Não muda comportamento e reduz duplicação.
2. **Etapa 1 antes do lançamento.** O `POST api/v2/empresas` aberto e os workers ligados são superfície e custo sem uso no MVP.
3. **Jornadas mockadas do MVP antes de qualquer isolamento**, porque hoje a maior parte da suíte de interface testa a interface legada.
4. **Etapa 2 depois do lançamento.** A etapa 3 fica condicionada a uma decisão de produto sobre empresas.

## Incertezas

- Contagem de testes por número de métodos (`[Theory]` não expandido); o tempo é uma estimativa proporcional.
- Alcance no frontend e classificação de CSS feitos por script e busca de nomes; podem ter desvio de poucas linhas.
- Não verificado: se a produção tem empresas ou vínculos; se `AuditEvent.EmpresaId` tem FK; se cada rota de configuração de empresa confere `OperacaoHabilitada`.

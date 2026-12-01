# Auditoria e blueprint da etapa 2: isolar sem apagar — 01/12/2026

Pedido por Gabriel como portão da etapa 2 do [inventário do código congelado](inventario-codigo-congelado-2026-11-30.md#etapa-2-isolar-sem-apagar-opção-b-do-plano) (opção B da [seção 4 do plano](plano-acao-pendencias-limpeza-2026-11-30.md#4-código-congelado-que-não-representa-o-mvp)). É a dupla auditoria + blueprint que a R4 de [refatoração](../../padroes/refatoracao.md) exige antes de fatiar. Levantamento somente leitura sobre a main `69e1965`, depois da [ADR-100](../../ADR.md#adr-100--módulo-de-empresa-desligado-no-servidor-por-padrão) (#219) e das jornadas mockadas do MVP (#220). Não altera código, não decide produto e não autoriza fatia: cada uma espera o [portão do dono](#4-portão-do-dono).

Caminhos do backend relativos a `backend/Agendamentos.Api`; do frontend, a `frontend/src`.

## 1. Auditoria

### Medições na `69e1965`

| Medida | Valor | Como |
| --- | --- | --- |
| JS com `VITE_PROFESSIONAL_MODE=false` (padrão do `Dockerfile:7`) | 523,36 KB (gzip 145,87) | `npm run build` |
| JS com a flag ligada (staging) | 467,30 KB (gzip 134,33) | `VITE_PROFESSIONAL_MODE=true npx vite build --outDir <tmp>` |
| Flag ligada + `!professionalMode` nas rotas `empresas` e `comunicacao` | 400,93 KB (gzip 118,10), −66 KB | mesma build sobre cópia de `src` com a troca |
| Flag ligada + `React.lazy` nas 6 telas legadas de `App.tsx` | principal 405,77 KB + 8 chunks (~184 KB) gerados e nunca baixados | idem |
| Flag desligada + `React.lazy` nas mesmas 6 telas | principal 323,68 KB + chunks sob demanda | idem |
| CSS | 94,36 KB em todas as variantes (folha única) | idem |
| Arquivos `.ts/.tsx` só da interface legada | 12.759 de 25.766 linhas | soma de 37 arquivos (árvores de `ContextCalendarPage`, `ContextWorkspacePage`, `FinancePlansPage`, `CompaniesPage`, `CommunicationPage`, `CompanyPaidCyclesPage`) |

A presença de cada tela no pacote foi estimada por amostra de literais de texto de cada arquivo procurados no JS gerado (ver [Incertezas](#6-incertezas)).

### O que falhou e por quê

1. **O contexto é genérico por desenho.** Um único `ContextBooking` com o par anulável `PersonalOwnerId`/`CompanyId` levou os serviços a receber `Guid? companyId` e ramificar dentro do mesmo método (`SeriesCancellationService.cs:26-97`, `BookingChangeProposalService.cs:380-394`, `NotificationManagementService.cs:135-148`). Quando a [ADR-79](../../ADR.md#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) congelou empresa, o código já era compartilhado, e o congelamento foi aplicado na borda (menu, depois prefixo de rota), não nas costuras.
2. **O modo profissional nasceu como ramo, não como substituto.** A ADR-79 manteve a interface legada como padrão (`shared/mode.ts:1-2`, `Dockerfile:7`). O MVP cresceu em ternários dentro de `App.tsx` (linhas 553-601) e de telas compartilhadas.
3. **Ocultar no menu não é ocultar no código.** `empresas` e `comunicacao` saem só da navegação (`App.tsx:48-52` e `:454`); `ciclos-pagos` já tem guarda estática (`!professionalMode`, `App.tsx:599`). Em execução, uma rota oculta cai na agenda (`App.tsx:464-466`), mas os ramos `empresas` e `comunicacao` do `switch` (`:553`, `:576`) não dependem da constante de build. Por isso `CompaniesPage` e `CommunicationPage` entram no pacote do MVP.
4. **Não há uma costura única de permissão de empresa.** Além dos 8 serviços que injetam `CompanyService`, 14 arquivos do MVP leem tabelas de empresa direto pelo EF (49 ocorrências), com cópias da regra de permissão (`ManualBookingReceiptService.cs:224-233`, `BookingFinancialSnapshotService.cs:196-197`, `MyContextCalendarService.cs:26-45`). Uma interface estreita cobre só a dependência de construtor.
5. **A configuração de produção quase não é testada.** `TestApi.cs:36` liga `Companies:Enabled` em toda a integração; só os 4 testes de `CompanyModuleGuardTests` rodam com o módulo desligado. No frontend, `e2e-mocked` roda sem a flag (`playwright.mock.config.ts`), isto é, sobre a interface legada.

### Onde o inventário errou ou envelheceu

| Afirmação do inventário (`63ea844`) | Situação na `69e1965` |
| --- | --- |
| "As ~13 mil linhas inalcançáveis vão no mesmo pacote único (~525 KB) que o MVP baixa" | **Errada para o MVP.** A build com a flag ligada já elimina os ramos mortos da constante: as árvores de `ContextCalendarPage`, `ContextWorkspacePage`, `FinancePlansPage` e `CompanyPaidCyclesPage` não estão no JS. Sobram `CompaniesPage` (com `CompanyFinancialTerms`, `PlanRightsPanel`, `ProfessionalAudit`, `MonetaryTerms*`) e `CommunicationPage`: ~66 KB |
| Ramos `professionalMode` mortos em `MyAccountPage` | **Errada.** `MyAccountPage` renderiza nos dois modos (`App.tsx:567`); o `if (professionalMode)` de `MyAccountPage.tsx:20` é o despacho vivo para `ProfessionalAccountPage`. Os ramos mortos estão só em `PersonalBookingCreate` (5) e `ContextWorkspacePage` (16) |
| Etapa 2 usa `React.lazy` para o MVP deixar de baixar o legado | **Mecanismo errado.** A constante de build já separa os dois apps; `lazy` só reduz a build legada e gera chunks sem uso na do MVP |
| Escrever antes jornadas do MVP para recebimentos, revisão de clientes, séries e auditoria pessoal | **Em parte sem objeto.** Revisão de clientes e séries não têm tela no MVP (nenhuma chamada `serie` fora dos arquivos legados). Recebimentos e auditoria pessoal ficaram cobertos pela #220 (`payment-price`, `finance-overview`, `privacy-data`) |
| `e2e-professional`: 14 specs; `e2e` + `e2e-mocked`: 56 | Hoje 27 specs (141 chamadas `test(`); `e2e` 36 e `e2e-mocked` 21 specs |
| "Não há interruptor no servidor para as rotas de empresa" | Superada pela ADR-100 (`Program.cs:95-96`, `:133`, `:232`; `Features/Empresas/CompanyModuleGuard.cs:7-14`) |
| Os 8 serviços são "onde o MVP depende de empresa" | **Superestimado.** Nos 8, toda chamada a `CompanyService` está num ramo com `companyId` preenchido, alcançado só por rotas `api/v2/empresas/{id}/...`, já bloqueadas pelo guard. A dependência em tempo de execução do MVP é a leitura direta (item 4 acima), como `ContextBookingService.cs:188-193` e `:412` |
| Rotas compartilhadas que alcançam empresa: recebimentos, retrato, links do cliente (ADR-100) | **Incompleta.** `api/v2/minha-agenda` (`MyContextCalendarService.cs:26-45`) e `api/v2/assistente/minha-agenda` (`AgendaAssistantService.cs:70-73`) também devolvem atendimentos e vínculos de empresa. Hoje só a interface legada as chama |

### Acoplamento do backend, por serviço

Todos os métodos chamados são `CompanyService.GetAsync` (`CompanyService.cs:107-124`, lança `NotFound`) e `HasPermissionAsync` (`:272-285`). Campos de `EmpresaDto` usados: `Id`, `ProprietarioId`, `OperacaoHabilitada`, `ModoCatalogo`.

| Serviço | Chamadas | Rota que alcança o ramo de empresa |
| --- | --- | --- |
| `ContextCustomerService` | `:113-115`, `:143-144`, `:206-207` | `api/v2/empresas/{id}/clientes` |
| `ContextServiceService` | `:64-150` (6 métodos) | `api/v2/empresas/{id}/servicos` |
| `CustomerDuplicateReviewService` | `:162-163` | `api/v2/empresas/{id}/clientes/revisoes` |
| `CustomerBookingLinkService` | `:38`, `:42` (só `IssueCompanyAsync`) | `api/v2/empresas/{id}/agendamentos/{b}/link-cliente` |
| `BookingChangeProposalService` | `:298`, `:389-390` | `api/v2/empresas/{id}/agendamentos/{b}/propostas` e séries de empresa |
| `SeriesCancellationService` | `:66`; `CompanyBookingService` em `:50`, `:76`, `:90` | `api/v2/empresas/{id}/agendamentos/{b}/serie/...` |
| `NotificationManagementService` | `:30`, `:80`, `:146-147` | `api/v2/empresas/{id}/comunicacao` |
| `PlanEntitlementService` | `:43-58` | `api/v2/empresas/{id}/direitos` |

Os caminhos anônimos do cliente (`api/v2/cliente/atendimento/*`, `.../proposta/aceitar|recusar`) não chamam `CompanyService`, mas leem empresa direto (`CustomerBookingLinkService.cs:67-68`). `StagingSyntheticSeed` (`:93-96`) usa `CompanyBookingService`, que usa `CompanyService` concreto (`CompanyBookingService.cs:46`). `MembershipExitService` não depende de nenhum dos dois.

### O que cada suíte protege

| Suíte | Roda sobre | Protege na etapa 2 |
| --- | --- | --- |
| `e2e-professional` (27 specs, mock, `npm run dev:mock`) | MVP com a flag | Jornadas do MVP. Não roda sobre a build de produção, então não prova o que entra no pacote. Nenhuma spec abre `#/empresas`, `#/comunicacao` ou `#/convite-empresa` |
| `e2e-mocked` (21 specs) | Legado, sem flag | Telas legadas e as compartilhadas que aparecem nele (`auth-entry`, `personal-expenses`, `personal-data-export`, `monetary-input`). Base conhecida: 2 falhas da main ([plano, seção 1](plano-acao-pendencias-limpeza-2026-11-30.md#1-integração-do-loop)) |
| `e2e` (36 specs, real) | Legado, API real | Fluxos de empresa e legados ponta a ponta; pede ambiente de QA |
| Node (`tests/*.test.mjs`, 47 casos) | Funções puras | `recurrence`, `customerDuplicates`, `companyBookingExceptions`, `financialTerms` etc.; não tocados pelas fatias |
| .NET integração (93 arquivos, 637 atributos de teste) | PostgreSQL real, módulo **ligado** | Permissões de empresa e concorrência (por exemplo `SeriesCancellationTests`, 10 testes com disputa). Só `CompanyModuleGuardTests` cobre o módulo desligado |
| .NET unidade (71 atributos) | Sem banco | Opções, guards e roteadores; inclui `CompanyModuleGuardTests` de unidade |

### Riscos

- **Comportamento sem rede:** com o módulo desligado, nada exercita os 8 serviços. Uma implementação nula entraria em produção sem teste dedicado.
- **Seed e comandos administrativos:** rodam com a configuração do ambiente (`Program.cs:23-24`). Tirar `CompanyService` ou `CompanyBookingService` do DI quando desligado quebra `seed-staging` e `set-company-pilot` (`Program.cs:177`, `:182`).
- **Gates do AGENTS:** a costura de permissão cai em autenticação e direitos; séries caem em criação/cancelamento contextual e transação serializável (`SeriesCancellationService.cs:42`). O fingerprint da prévia inclui `companyId` (`:115-124`) e não pode mudar.
- **Interface:** `React.lazy` traz estado de carregamento e falha de chunk após deploy, ou seja, texto e comportamento novos.
- **Frentes abertas:** #221 (draft) mexe em `AgendaPanels` e `ProfessionalAgendaPage`; mover arquivos agora gera conflito.

## 2. Blueprint: o estado final da etapa 2

- **Frontend.** A build do MVP não contém tela de empresa nem tela legada, exceto o que é compartilhado por decisão (`CompanyOnboardingPage` em `#/convite-empresa`, `PrivacyInventoryPreview`, `auditLabels`, `companyPaidCycles.ts` do administrador, a seção "Para empresas" da landing). O isolamento vem de um único mecanismo: a constante `professionalMode` decidindo em `App.tsx` quais telas existem, conferido por um teste de pacote. A build legada continua funcionando com a flag desligada.
- **Backend.** Os 8 serviços do MVP dependem de uma interface estreita de acesso a empresa, e não de `CompanyService`. Os serviços que só servem a controllers de empresa são registrados só com `Companies:Enabled`. O caminho pessoal de cancelamento de série não depende de `CompanyBookingService`. Continuam como estão: o guard da ADR-100, o `MembershipExitWorker` sempre ligado, `CompanyService` e `CompanyBookingService` registrados para seed e comandos.
- **Intocado:** schema, migrations e as 5 constraints `EXCLUDE` com colunas de empresa; rotas, DTOs, códigos de erro e textos; `ContextBookingService` e suas leituras de vínculo; as cópias inline de permissão (seção 3 do plano); seeds; contratos e SDDs de empresa; a PR #97.

## 3. Fatias em strangler

Cada fatia é uma PR própria, sem schema, revertida com `git revert` do merge. Baseline (R1/R2): rodar a mesma verificação na main e na branch e comparar no bilhete. Comandos-base:
- **Frontend** (em `frontend/`): `npm run build`, `npm run format:check`, `npm test`, `npm run test:professional` e `npm run test:mock`.
- **Pacote:** `VITE_PROFESSIONAL_MODE=true npx vite build --outDir <tmp>` mais a checagem de sentinelas da F1.
- **Backend** (na raiz, com Docker): `dotnet build Agendamentos.slnx -c Release`; `dotnet test Agendamentos.slnx -c Release --no-build --filter "FullyQualifiedName~<Classe>"`, uma classe por vez.

**F1. Guarda estática das rotas ocultas (frontend).**
- Objetivo: `active === "empresas"` e `active === "comunicacao"` passam a exigir `!professionalMode` em `App.tsx`. Medido: −66 KB no JS do MVP. Sem chunk novo nem texto novo.
- Arquivos: `app/App.tsx`, spec nova em `e2e-professional/`, script de sentinelas em `frontend/scripts/` (Node puro, sem dependência).
- Fora: `CompanyOnboardingPage` e `#/convite-empresa`, landing, `AccountAccessPage`, CSS, flag desligada.
- Caracterização primeiro: (a) spec profissional mostrando que `#/empresas`, `#/comunicacao` e `#/ciclos-pagos` caem na agenda sem chamar `/api/v2/empresas`, e que `#/convite-empresa` ainda abre o onboarding; (b) script que, na build com a flag, exige a ausência de textos de `CompaniesPage`/`CommunicationPage` e a presença de textos do MVP. Ele falha na main em (b) e passa na branch.
- Revisão: `/code-review`.

**F2. Ramos `professionalMode` mortos (frontend).**
- Objetivo: apagar (R9) os ramos verdadeiros em `PersonalBookingCreate.tsx` (5) e `ContextWorkspacePage.tsx` (16), que só renderizam com a flag desligada. `MyAccountPage` fica: o ramo é vivo.
- Fora: textos do ramo legado, outras telas, `MyAccountPage`.
- Caracterização: `e2e-mocked` não afirma esses textos legados (só `e2e/series-count-real.spec.ts:118`). Antes, acrescentar uma asserção por tela em `e2e-mocked` com o texto do ramo vivo.
- Verificação: `test:mock` igual à base (mesmas 2 falhas); build com a flag desligada sem diferença funcional.
- Revisão: `/code-review`.

**F3. `React.lazy` num ponto único (frontend), só se Gabriel escolher B no item 1 do portão.**
- Objetivo: um módulo `LegacyWorkspace` importado com `lazy()` em `App.tsx`, reunindo as 6 telas legadas, com `Suspense`.
- Ganho medido: só na build legada (−200 KB no principal). No MVP fica 5 KB acima da F1 e gera ~184 KB de chunks mortos.
- Exige texto de carregamento e de falha de chunk (aprovar redação), e uma spec de falha de import.
- Revisão: `/code-review`. Recomendação: descartar por ora.

**F4. Pasta `legado/` (frontend): depois, não agora.**
- Mover os 37 arquivos só melhora a leitura e prepara a etapa 3 (apagar uma pasta). Não muda o pacote depois da F1.
- Gera diff grande enquanto há frentes abertas. Fazer junto da etapa 3, ou quando não houver PR aberta no frontend.
- Usar `git mv` e um teste Node que proíba import de `legado/` a partir de arquivos do MVP.

**B1. Interface estreita de acesso a empresa (backend).**
- Objetivo: `ICompanyAccess` com `GetAsync` e `HasPermissionAsync`, assinaturas e `EmpresaDto` idênticos, implementada pelo próprio `CompanyService`. Os 8 serviços passam a injetá-la. Registro: `AddScoped<ICompanyAccess>(sp => sp.GetRequiredService<CompanyService>())`, mesma instância por escopo.
- Arquivos: os 8 serviços, `CompanyService.cs` (só o `: ICompanyAccess`), `Program.cs`.
- Fora: `CompanyBookingService`, `ExcecoesEmpresa/*` (`new CompanyService` em 4 arquivos, um deles com `new(db, clock)` em `CompanyBookingExceptionPreviewService.cs:68`), seed, lógica de permissão, implementação nula.
- Caracterização: as classes de integração dos 8 (`BookingChangeProposalTests`, `SeriesCancellationTests`, `SeriesProposalTests`, `PlanEntitlementTests`, `ServiceCatalogLifecycleTests`, revisões, links e comunicação) como base. Mais um teste em `CompanyModuleGuardTests` com as rotas pessoais desses serviços dando o mesmo status com o módulo ligado e desligado.
- Revisão: `/security-review` e revisor da [ADR-95](../../ADR.md#adr-95--revisão-sem-codex-por-agente-revisor-independente) (gate de direitos).

**B2. Implementação nula com o módulo desligado, só se Gabriel disser sim no item 2.**
- Objetivo: `NullCompanyAccess` (`GetAsync` lança `NotFound`, `HasPermissionAsync` devolve `false`) registrada quando `Companies:Enabled=false`.
- Preserva o comportamento HTTP, porque toda rota que alcança esses ramos já responde 404 no guard. Muda o resultado de chamadas internas com `companyId`, e hoje não há nenhuma.
- Não protege as rotas compartilhadas da ADR-100, que leem empresa sem passar por `CompanyService`.
- Caracterização: testes com `settings: Disabled` que resolvem os 8 serviços e cobrem os fluxos pessoais. Teste de que `seed-staging` resolve com o módulo desligado.
- Revisão: `/security-review` e ADR-95.

**B3. Serviços só de empresa registrados por flag (backend).**
- Objetivo: registrar só com o módulo ligado os serviços que só controllers de empresa consomem: `ProfessionalAuditService`, `CompanyPaidCycleService`, `CompanyOperationalDataExportService`, `CompanyInvitationService`, `CompanyOnboardingService`, `CompanyBookingExceptionPreviewService`, `CompanyBookingExceptionProposalService`, `CompanyClosurePreviewService` e `CompanyAuditService`.
- Continuam sempre registrados: `CompanyService`, `CompanyBookingService`, `MembershipExit*`, `FinancialTermsService`, `BookingFinancialSnapshotService` e `CompanyPilotAdministration` (este conforme o item 3).
- Caracterização: teste que enumera os endpoints e exige que todo controller com dependência de serviço só de empresa esteja sob `CompanyModuleGuard.Blocks`; teste que ativa todos os controllers fora do guard com o módulo desligado; `StagingSyntheticSeedGuardTests` como base.
- Risco: um controller fora dos prefixos daria 500 em vez de 404.
- Revisa a frase "os serviços continuam registrados" da [ADR-100](../../ADR.md#adr-100--módulo-de-empresa-desligado-no-servidor-por-padrão): exige entrada nova no ADR (item 9 do portão).
- Revisão: `/code-review` e ADR-95.

**B4. Séries sem `CompanyBookingService` (backend), conforme o item 4.**
- Objetivo: o ramo de empresa de `SeriesCancellationService` (`:50`, `:66`, `:75-76`, `:87-93`) passa para uma interface (`ICompanySeriesBookings`: `EnsureCanManage` e `CancelAsync`) implementada pelo `CompanyBookingService`, no mesmo `DbContext` e na mesma transação serializável.
- Fora: fingerprint, ordem de leitura, isolamento, mensagens, `SeriesProposalService`.
- Caracterização: teste que fixa os campos e a ordem do fingerprint; `SeriesCancellationTests` (10, com disputa) e `SeriesProposalTests` em PostgreSQL real, antes e depois.
- Revisão: `/code-review`, ADR-95 e o gate de concorrência e ContextBooking do [AGENTS](../../AGENTS.md#gates-de-comportamento-e-autorização).
- Sem tela no MVP: o ganho é só estrutural.

**L1. Rotas compartilhadas por contexto (depois, conforme os itens 6 e 7).**
- Objetivo: com o módulo desligado, decidir por grupo se atendimento de empresa já existente continua visível ou responde 404:
  - recebimentos (`ManualBookingReceiptService.cs:48-63`, que inclui atendimentos de empresa na lista pessoal) e retrato (`BookingFinancialSnapshotController.cs:11`);
  - links do cliente (`api/v2/cliente/atendimento/*`, inclusive aceitar e recusar proposta);
  - `minha-agenda` e `assistente/minha-agenda`.
- Muda respostas: exige ADR nova, `/security-review` e ADR-95, e testes de integração com o módulo desligado por rota.

Ordem proposta: F1 → F2 → B1 → B3 → (B2) → (B4) → L1. As fatias de frontend e backend são independentes entre si.

## 4. Portão do dono

1. Mecanismo do frontend: **A)** guarda estática da F1 (recomendado) ou **B)** `React.lazy` da F3?
2. Implementação nula (B2) com o módulo desligado: sim ou não? Recomendado: não nesta etapa.
3. `set-company-pilot` com o módulo desligado: **A)** segue funcionando como hoje (recomendado) ou **B)** passa a recusar?
4. Séries (B4): **A)** fazer na etapa 2 ou **B)** deixar para a etapa 3 (recomendado, sem tela no MVP e sob gate)?
5. Pasta `legado/` (F4): **A)** agora ou **B)** junto da etapa 3 (recomendado)?
6. Autorizar uma contagem somente leitura de `Empresas`, `VinculosEmpresa` e atendimentos com `CompanyId` em produção, para dimensionar a L1: sim ou não?
7. Para cada grupo da L1 (recebimentos e retrato; links do cliente; `minha-agenda`), com o módulo desligado: **A)** mantém o atendimento de empresa visível, como hoje, ou **B)** responde 404?
8. F1, F2 e B1 não mudam comportamento. Podem entrar antes do lançamento, revendo a recomendação 4 do inventário: sim ou não?
9. B3 registra 9 serviços só com o módulo ligado, o que revisa a ADR-100: sim (com ADR nova) ou não?

## 5. Fora de escopo

- Etapa 3 (remoção, opção C) e qualquer migration, constraint ou coluna de empresa.
- Seção 3 do plano: SQLSTATE, `sub`/`FromPrincipal`, `AuthorizeAsync`/`FinalCheckAsync` e checagens inline de vínculo, inclusive as cópias em `ManualBookingReceiptService` e `BookingFinancialSnapshotService`.
- Destino de `#/convite-empresa` e o texto "Abra Empresas → Convites recebidos" (pendentes na ADR-100); seção "Para empresas" da landing.
- Divisão do CSS legado; código exclusivo de empresa (`ExcecoesEmpresa/*`, `Features/Empresas/*`); a PR #97 congelada.

## 6. Incertezas

- A presença de telas no pacote foi estimada por amostra de literais, não por source map; pode errar em arquivos com poucos textos próprios. Os tamanhos são os do relatório do Vite; a transferência real depende da compressão do servidor.
- O impacto de `React.lazy` e da F1 foi medido em cópia de `src`, com as trocas mínimas descritas, e não como PR.
- Testes .NET, `e2e` e as suítes Playwright não foram rodados nesta rodada. As contagens de testes vêm de busca textual (`test(`, `[Fact`/`[Theory`), sem expandir laços nem `[Theory]`.
- Não verificado: o valor de `Companies__Enabled` no staging; se a produção tem linhas de empresa; se todo controller de empresa está sob os prefixos do guard (a caracterização da B3 responde); se o CSS importado por módulo eliminado também sai do pacote.

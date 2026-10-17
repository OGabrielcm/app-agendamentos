# Arquitetura do app-agendamentos

Snapshot de 17/10/2026: main 689842c, F2 #83 em composição e M2/A2 ainda não integradas. Fontes: [regras](docs/produto/regras-negocio-v2.md), [ADR](ADR.md), [índice](docs/README.md), [histórico](docs/historico/continuidade/2026-10-08/ARCHITECTURE.md).

Integrações e gates estão em [PROGRESS](PROGRESS.md); CI/merge não comprovam publicação de API/schema. O [checkpoint](docs/planejamento/checkpoint-orquestracao-2026-10-05.md) preserva evidências anteriores.

## Estrutura e dependências

Monorepo: SPA `frontend/`, API `backend/Agendamentos.Api/`, testes e scripts QA/operação. A API é um monólito organizado por módulos/pastas, com um host ASP.NET Core, uma composição de DI e um banco compartilhado. Os módulos não são unidades independentes de implantação.

```mermaid
flowchart LR
  UI["SPA React + Vite"] --> Proxy["/api — Vercel ou proxy local"]
  Proxy --> API["ASP.NET Core — controllers, serviços e workers"]
  API --> EF["EF Core / Npgsql — AppDbContext"]
  EF --> DB[("PostgreSQL compartilhado")]
  API -. "IA opcional em loopback" .-> Ollama["Ollama local"]
```

O fluxo é **Controller → serviço contextual → EF Core/Npgsql**. Controllers adaptam HTTP/DTOs e identidade; serviços usam `AppDbContext` diretamente e conduzem regras, autorização e transações. Contratos, entidades e configurações ficam na API, sem camada Repository ativa ou projetos Domain/Application/Infrastructure. Há interfaces específicas para autenticação e IA.

| Módulo/pasta da API | Responsabilidade implementada |
| --------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------- |
| `Accounts/`, `Services/` | Identidade, sessões, provisionamento/recuperação, administração global, exportação e auditoria particular. |
| [Companies](backend/Agendamentos.Api/Companies) | Empresas/espaços, vínculos/permissões, acordos versionados/saída, prévias, exportação operacional e auditorias. |
| [Contexts](backend/Agendamentos.Api/Contexts) | Clientes/catálogos por contexto, agenda, séries, propostas/transferências, links do cliente, revisão de duplicidades e prévias. |
| [Finance](backend/Agendamentos.Api/Finance) | Direitos por ciclo pago, termos aceitos/versionados, capturas financeiras e primeiro recebimento manual F1. |
| [Communications](backend/Agendamentos.Api/Communications) | Planejamento de fila durável, revalidação, captura em caixa local e gestão dos avisos. |
| [Privacy](backend/Agendamentos.Api/Privacy) | Inventário e prévia de encerramento/exclusão, somente leitura e com elegibilidade indeterminada. |
| [AI](backend/Agendamentos.Api/AI) | Resumo da própria agenda e explicação de períodos livres, com modelo local opcional. |
| `Operations/`, `Health/`, `Configuration/` | Estado operacional, auditoria global, contadores, saúde, autenticação, validação e comandos administrativos. |

[Program.cs](backend/Agendamentos.Api/Program.cs) registra serviços e workers. Agenda e empresas reutilizam políticas financeiras; exportações e auditorias compartilham verificações de credencial. Essas dependências são chamadas internas, com possibilidade de uma transação comum.

## Banco compartilhado e isolamento por contexto

[AppDbContext](backend/Agendamentos.Api/Data/AppDbContext.cs) deriva de `IdentityDbContext<Usuario, IdentityRole<Guid>, Guid>`, aplica as configurações do assembly e declara `btree_gist`. A configuração usa `AddDbContextFactory`: serviços podem receber o contexto scoped ou criar contextos separados para snapshots, revalidação e workers. Financeiro também é mapeado por configurações e acessado por `Set<T>()`, sem outro banco.

Contas, sessões, links, auditoria, operação e módulos de negócio compartilham o schema. Clientes/serviços particulares pertencem a `Usuario.Id`; recursos empresariais, a `Empresa.Id`. `AgendamentosContextuais` reúne os contextos e exige um dono, `PersonalOwnerId` ou `CompanyId`, profissional, cliente/serviço contextual e espaço quando empresarial.

O isolamento depende de autorização/filtros explícitos por ator, empresa e recurso; o checkout não configura Row-Level Security ou filtros globais EF. Funções efetivas delimitam o acesso do vínculo ativo; profissional sem função geral recebe apenas recursos relacionados à própria atuação. Uma conta atua em vários contextos com a mesma identidade.

Na main há 28 migrations; a candidata de identidade acrescenta a 29ª às [migrations versionadas](backend/Agendamentos.Api/Data/Migrations) incluem a história da v1 e sua retirada. `RetireLegacyPrototype` remove tabelas/colunas do protótipo, preservando contas e componentes compartilhados; o banco novo percorre essa história. `AppDbContextDesignFactory` serve ao CLI do EF. O startup HTTP não migra o banco: a aplicação só chama `MigrateAsync` no modo explícito `dotnet Agendamentos.Api.dll migrate`.

## Identidade, sessão e autorização

[AuthenticationSetup](backend/Agendamentos.Api/Configuration/AuthenticationSetup.cs) usa ASP.NET Core Identity e escolhe Bearer quando o header está presente; caso contrário, usa a sessão de navegador. A política padrão exige autenticação, com exceções explícitas para login, acesso por links e saúde. Login aplica lockout e limitação por IP; JWT valida assinatura HS256, emissor, destinatário e expiração.

[BrowserSessions](backend/Agendamentos.Api/Accounts/BrowserSessions.cs) usa cookie opaco HttpOnly, SameSite Strict, Secure por padrão, path `/api` e SHA-256 no banco. JWT usa `sub` e provas de credencial/sessão. Conta, SecurityStamp e sessão são reconsultados; `manageUsers`/AccountManager limita-se à administração global.

A autorização empresarial reconsulta `Empresa.ProprietarioId`, `VinculoEmpresa` ativo e funções efetivas em `PermissaoVinculo`. Financeiro possui funções e direitos próprios: permissão de agenda não abre valores financeiros. [BrowserRequestGuard](backend/Agendamentos.Api/Accounts/BrowserRequestGuard.cs) exige `X-Agenda-Request: 1` nas mutações de navegador e verifica Origin quando presente; CORS aceita origens exatas configuradas. Respostas autenticadas e rotas sensíveis aplicam no-store, inclusive antes da autenticação nos middlewares específicos.

No cadastro por convite, conta pendente, acordo e link de acesso são criados atomicamente. Definir a senha ativa a conta, mas não aceita o vínculo empresarial; o aceite autenticado revalida os períodos. Links públicos individuais do atendimento armazenam somente o hash do segredo e têm limitação por IP. [Contrato de autenticação](docs/contratos/auth.md) e [cadastro pelo convite](docs/contratos/empresas/sdd-v2-cadastro-pelo-convite.md).

## Agenda, transações e concorrência

[ContextBooking](backend/Agendamentos.Api/Contexts/ContextBooking.cs) guarda data/horários, intervalo UTC, estado e snapshots de serviço, duração e preço. `AgendaClock` converte no fuso configurado e valida horários. Criação, séries e alterações sensíveis revalidam contexto, cota/direito, cliente, catálogo, vínculo, acordo, espaço e conflitos em transações Serializable.

Exclusões PostgreSQL GiST `excl_v2_profissional`, `excl_v2_espaco` e `excl_v2_cliente_empresa` protegem sobreposições nas condições de cada constraint. Propostas têm exclusões próprias; operações Serializable conferem ambas as tabelas. Tokens EF em estado, intervalo e link protegem transições obsoletas. Exclusão/serialização/deadlock conhecidos recebem erro de negócio, geralmente 409; pré-validação não substitui o banco.

`BookingChangeProposal` conserva o atendimento original e reserva uma alternativa, incluindo profissional/espaço de destino nas transferências. Aceite revalida as regras e move o mesmo atendimento; recusa, revogação e expiração liberam a alternativa. Remarcação direta antiga responde 409. Séries possuem prévia e criação integral; cancelamento/propostas em lote preservam a resolução individual e atomicidade de auditoria/fila. [Propostas](docs/contratos/agenda/sdd-v2-propostas-atendimento.md), [transferência](docs/contratos/agenda/sdd-v2-transferencia-atendimento.md) e ADR-43/44/50.

`CompanyInvitation` versiona períodos semanais via `ReplacesInvitationId`; o vínculo conserva a versão anterior até o aceite, após resolver reservas incompatíveis. Propriedade não cria acordo profissional. Saída aprovada bloqueia novas marcações/destinos na data ou depois, conservando vínculo para resolver compromissos. Proposta pendente ou horário passado não resolve atendimento Agendado. [Acordos](docs/contratos/empresas/sdd-v2-alteracao-acordo-horarios.md), [saída](docs/contratos/empresas/sdd-v2-saida-vinculo.md) e ADR-45/47.

## Financeiro, snapshots e consultas de leitura

`SubscriptionPaidCycles` registra direitos com contexto, vigência e origem/evidência; piloto e flag legada não provam pagamento. Políticas de direito distinguem consulta/resolução de novas operações, capacidade e funções financeiras. `FinancialTermsVersions` registra condições futuras aceitas; `BookingFinancialSnapshots` conserva preço, origem, profissional original, raiz do acordo e versão aplicável pela data do atendimento. Ausência de dados legados permanece desconhecida, sem backfill inferido. [Fundação](docs/contratos/financeiro/contrato-paralelo-financeiro-planos-2026-10-05.md), [capturas](docs/contratos/financeiro/contrato-termos-monetarios-snapshot-2026-10-05.md) e ADR-55/57.

**F1 implementado:** primeira declaração manual integral positiva após Concluido, com recebedor explícito, expectativas verificadas e autoria. `ManualBookingReceiptService` grava evento e auditoria na mesma transação Serializable, trava provas mutáveis com FOR SHARE e revalida credencial/direito no instante final. Unicidade por atendimento e por ator/comando permite replay idêntico e rejeita payload diferente. Não altera o atendimento nem recalcula catálogo/termos; não processa pagamento em provedor. LegacyUnknown, transferência profissional e preço zero permanecem fora desta primeira escrita. Correção/devolução e demais lançamentos continuam recortes próprios. [Contrato F1](docs/contratos/financeiro/contrato-f1-recebimento-manual-2026-10-07.md) e ADR-59.

**F2 candidata:** despesa e pagamento único imutáveis, FK composta de titularidade, guardas PostgreSQL e comandos/auditoria atômicos Serializable. Criar exige direito pago; ler e marcar paga continuam após o fim do ciclo, só pelo titular. UI conserva metadados opacos do comando incerto, sem valores/textos em storage. Ações F2 ficam fora das auditorias; exclusões global/empresarial antecedem paginação. Inventário/exportação financeira seguem não integrados. [Contrato F2](docs/contratos/financeiro/contrato-f2-despesa-unica-2026-10-14-v0.3.md); gates em [PROGRESS](PROGRESS.md).

Exportações pessoal/empresarial e auditorias usam DTOs explícitos, validação de associações, limites e snapshots de leitura; os fluxos sensíveis revalidam credencial e autoridade em contexto/conexão novos antes de entregar. Há serviços com RepeatableRead e PostgreSQL READ ONLY explícito; esse padrão não deve ser atribuído indistintamente a todo GET. Auditoria profissional é parcial, exige prova da raiz atual e não deduz história por ActorId ou profissional atual; saída retira acesso empresarial, reentrada inicia outra raiz. [Auditoria profissional](docs/contratos/auditoria/contrato-auditoria-profissional-2026-10-07.md) e ADR-58.

**M2 integrado readonly:** opções/prévia em RepeatableRead/READ ONLY revalidam autoridade e fatos, sem proposta, hold, reserva, aviso ou auditoria. #82 prepara escrita, aceites/efetivação e expiração; faltam consumidor profissional e UI. [Contrato atual](docs/contratos/agenda/contrato-m2-excecao-pontual-2026-10-14-v0.4.md), ADR-60 e [gates](PROGRESS.md).

A unificação persistente de clientes, composta da PR #62 e integrada pela #64, grava uma decisão `Merged` com sobrevivente e origens explícitas, conserva os IDs históricos e resolve novas operações pela identidade corrente. `CustomerIdentityMergeMember` e projeções `IdentityCustomerId` preservam referências F1, propostas, links e comunicação; triggers protegem contexto/decisão terminal e o Down recusa eliminar decisões persistidas. A confirmação recarrega valores persistidos na transação; data/fingerprint coincidem com GET/replay. Exportações pessoal/empresarial usam schemas 3/2 na fonte integrada. [Contrato v0.4](docs/contratos/agenda/contrato-unificacao-identidade-cliente-2026-10-08.md), ADR-61 e [evidências/gates](PROGRESS.md). O [consumidor F1](docs/contratos/privacidade/contrato-consumidor-f1-inventario-2026-10-08.md) conta recebimentos por FKs próprias/CompanyId exato, sem detalhes financeiros; mantém schema 1, READ ONLY, no-store e revalidação. Inventário de privacidade não executa exclusão/encerramento nem declara elegibilidade. Dívida desconhecida não é dívida zero. Prévia de fechamento de uma data não implementa ausência integral. M3 e transferência de propriedade permanecem propostas documentais. [Prévia de unificação](docs/contratos/agenda/contrato-paralelo-agenda-2026-10-05.md), [privacidade](docs/contratos/privacidade/contrato-paralelo-privacidade-2026-10-05.md) e ADR-52/53.

## Workers e comunicação

Os workers registrados em `Program.cs` executam no processo da API, criando seus próprios contextos. São eles:

- `CompanyBookingExceptionExpiryWorker` (candidata #82): lotes de 100, Serializable/SKIP LOCKED; causa no início e registro no processamento, sem avisos.
- `BookingProposalExpiryWorker`: expira propostas vencidas, invalida aviso e audita em transação; seleciona linhas com FOR UPDATE SKIP LOCKED.
- `MembershipExitWorker`: conclui saída aprovada na data ou depois somente sem atendimentos pendentes; filtra elegíveis antes do limite e revalida sob Serializable/FOR UPDATE SKIP LOCKED. Pedido sem resposta não encerra vínculo.
- `LocalNotificationWorker`: despacha jobs vencidos após revalidar sua relevância; `DatabaseLocalNotificationSink` captura em `LocalInboxEntries`, com estado concorrente, bloqueio de linha e chave única.

`NotificationPlanner` insere jobs junto da escrita de agenda/proposta; gestão da caixa filtra por contexto/permissão e audita reenvio/correção. **Não existe transporte de e-mail externo implementado.** Fila/caixa local não comprovam mensagem entregue ao cliente. [Comunicação local](docs/contratos/agenda/sdd-v2-comunicacao-local.md), ADR-42.

## Interface, estado e integração HTTP

React 19/TypeScript/Vite 8, com `src/app` (entrada e rotas), `src/shared` (cliente HTTP, utilitários, UI genérica e CSS) e `src/features/<funcionalidade>` (páginas, componentes e regras de cada área). [App.tsx](frontend/src/app/App.tsx) controla sessão e rotas por hash: Agenda, Atuação, Empresas, Comunicação, Financeiro, Minha conta e áreas globais Contas/Operação. `#/agenda-v2` é alias; ativação/convite/atendimento por segredo têm fluxos públicos.

[api.ts](frontend/src/shared/api.ts) centraliza fetch, cookie (`credentials: include`), Bearer, header de navegador, erros e expiração. Estado usa hooks/props; `useQuery` identifica/cancela consultas com AbortController. A seleção particular/empresa muda a rota contextual; capacidades da UI não autorizam acesso. Reload restaura `/api/auth/session`, sem JWT persistido em storage.

Painéis sensíveis descartam respostas obsoletas. F1 guarda em sessionStorage metadados de comando/digest por ator, sem payload financeiro; resposta incerta exige consulta pela chave antes de outra declaração. Reenvio após reload é explícito e exige payload coincidente. `ManualReceiptsPanel` não exige grants de agenda/dashboard do confirmador autorizado.

A SPA usa `/api`: Vercel declara rewrite HTTPS e Vite oferece proxy no desenvolvimento padrão. `VITE_API_BASE_URL` permite outra origem; o QA real isolado usa essa opção para chamar sua API local diretamente.

## IA local opcional

`AgendaAssistantService` consulta a própria agenda em snapshot RepeatableRead, calcula fatos determinísticos e reconsulta credencial/fatos após inferência. O modelo recebe agregados e horários sem nomes, clientes, contatos, preços, notas ou IDs de domínio. Apenas ordena referências/classificações verificadas; o texto final é produzido pela aplicação. Não grava no domínio.

`OllamaAgendaAssistantModel` usa loopback HTTP `127.0.0.1`/`qwen3:4b`, sem proxy/redirecionamento e com limites de tempo, entrada/saída e concorrência. Desligada por padrão/QA; inferência real e produção não comprovadas aqui. Consulta empresarial geral e avaliação humana são recortes separados. [Contrato](docs/contratos/agenda/sdd-v2-assistente-agenda-local.md) e [limites operacionais](docs/historico/v1/assistente-ia.md).

## QA, CI e infraestrutura declarada

Ferramentas: SDK .NET 10.0.400/net10.0, ASP.NET/EF 10.0.11, Npgsql EF 10.0.3 e Node 22, com lockfiles. xUnit usa Testcontainers PostgreSQL 18.6; scripts criam API/banco/UI isolados e dados fictícios. Playwright separa mocks de API real, esta com um worker e zero retries.

[CI](.github/workflows/ci.yml) declara formatter/build Release, testes Python/xUnit, artefatos TRX e verificação EF sem mudanças pendentes. Job frontend declara Prettier, testes Node, build, Chromium/mocks, avaliador sintético e jornadas reais via scripts QA. Seus filtros de caminhos não incluem alterações exclusivamente Markdown. O workflow verifica código; não possui etapa de deploy. A [CI documental](.github/workflows/docs.yml) valida inventário, links, budgets e proveniência em PR/push sem filtro. Resultados, skips e SHAs pertencem às fontes/runs registrados em [PROGRESS](PROGRESS.md) e nas evidências; um commit somente documental não recebe testes de aplicação por extensão.

[Dockerfile](Dockerfile) publica a API e executa como usuário não root; [Compose](docker-compose.yml) oferece PostgreSQL 18.6 local com volume e extensão. [.railway/railway.ts](.railway/railway.ts) declara build Docker, healthcheck e reinício por falha, sem comando preDeploy de migration. [Vercel](frontend/vercel.json) declara build estático, rewrite e headers de segurança/no-store da API.

`/health/live` verifica vida do host; `/health/ready` verifica conexão e migrations pendentes, sem aplicá-las. Scripts fornecem monitoramento, backup e ensaio de restore; a execução externa depende de computador ligado/conectado e não é comprovada pela existência dos scripts. [Operação](docs/operacao/operacao.md), [automação](docs/operacao/operacao-automatizada.md) e [guia de QA](docs/qualidade/qa-real-isolado-2026-10-05.md).

## Publicação e limites de evidência

Os [registros operacionais de 06/10](docs/evidencias/revisao-pr42-2026-10-05.md) e a [revisão da #44](docs/evidencias/revisao-pr44-2026-10-05.md) documentam Railway/Vercel sem vínculo/triggers/hooks Git nas instalações consultadas, deployment da API de 29/09 e schema de produção com 22 migrations. Esses fatos são datados; não houve inspeção atual de provedores ou banco nesta revisão. O checkout com 28 migrations e CI/QA conhecida não prova aplicação delas em produção.

Publicação exige janela própria: capacidade de deploy, backup final/ensaio, delta da imagem, `migrate` antes do startup e verificação de schema/readiness/versão. Não iniciar API incompatível nem apagar história protegida por Down; reversão depende do contrato/backup. Integração e organização documental não autorizam deploy, migration de produção, custos ou dados reais.

Mudanças em autenticação/permissões, escrita da agenda ou constraints exigem revisão e verificação proporcionais com PostgreSQL/concorrência reais, conforme [orientações para agentes](AGENTS.md). A reorganização destes documentos preserva esses gates.

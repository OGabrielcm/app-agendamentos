Fonte histórica: [a92f7ff / docs/arquitetura-historica-v1.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/docs/arquitetura-historica-v1.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# Arquitetura histórica da construção do MVP à PR #17

Este é o conteúdo anterior de `ARCHITECTURE.md`, arquivado durante o corte v1 autorizado em 28/09/2026. As seções abaixo registram o estado e os recortes no momento em que foram escritos; a [arquitetura atual](../../../ARCHITECTURE.md) está no arquivo principal.

**Snapshot em:** 2026-09-23 — a `main` reúne o MVP funcional, a evolução E1–E5 e as regras de produto v2. Nesta branch de desenvolvimento, a fundação aditiva de empresas está em revisão; ela ainda não foi publicada. A hospedagem descrita abaixo corresponde ao aplicativo anterior; ver docs/operacao.md.

**Convenção:** divergências entre este arquivo e SDD.md são reconciliadas no próprio SDD (que reflete intenção); toda mudança estrutural real atualiza este arquivo junto com o ADR.md.

**Contrato técnico novo:** [SDD da fundação v2](../../contratos/empresas/sdd-v2-fundacao.md). O SDD antigo continua descrevendo a operação legada até cada área ser migrada.

---

## 1. Visão física publicada (SDD §2)

```
+---------------------------------------------------------------+
|                          Vercel                                |
|          Frontend React + Vite + TypeScript                |
+---------------------------------------------------------------+
                          |
                          |  HTTPS + JWT (Authorization: Bearer)
                          v
+---------------------------------------------------------------+
|                          Railway                                |
|   ASP.NET Core Web API . Controller -> Service -> Repository   |
|   EF Core (Npgsql) . ASP.NET Core Identity (JWT)                |
+---------------------------------------------------------------+
                          |
                          |  EF Core (LINQ + SQL bruto na constraint)
                          v
+---------------------------------------------------------------+
|                    PostgreSQL (Railway)                         |
|   Extensao btree_gist . EXCLUDE USING gist (SDD §6)             |
+---------------------------------------------------------------+
```

## 2. Stack real

- Solution Agendamentos.slnx: uma Web API, testes unitários e testes de integração.
- SDK 10.0.400 em global.json; EF Core/Identity 10.0.11, provider Npgsql 10.0.3; versões transitivas em packages.lock.json.
- PostgreSQL 18.6 no Compose e Testcontainers 4.15.0. btree_gist instalado de forma idempotente pelo init local e migration via provider.
- Schema InitialCreate: entidades do SDD, Identity, FKs restritivas de domínio, CHECKs e janela única. Status persistido como texto; preço numeric(12,2). Migration PreventBookingOverlap adiciona coluna calculada tsrange e exclusões GiST por profissional/grupo global.
- Program configura DbContextFactory, valida fuso/JWT, instala autenticação/policies/rate limit e expõe Controllers. Não migra banco automaticamente. Rotas de infraestrutura continuam anônimas; login é o único endpoint de negócio anônimo.
- Controllers → Services → IRepository/UnitOfWork → DbContext. Cada escrita de cadastro recebe contexto/transação Serializable próprios e retry integral limitado; leituras também descartam seu contexto ao terminar.
- Migration UniqueUserEmail adiciona unicidade do e-mail normalizado. AccountProvisioner usa Identity; CLI não inicia HTTP nem publica senha.
- AgendaService aplica escopo de prestador; CatalogService protege inativação/exclusão/alteração e executa cascata de disponibilidade. BookingService implementa comandos de reserva e usa AvailabilityCalculator para cálculo/validação da grade; o frontend consome os contratos HTTP pela SPA React.
- CI localmente reproduzível em GitHub Actions, sem deploy automático. API e PostgreSQL em Railway; SPA em Vercel. Publicação operacional separada, com migration pré-deploy e health check.

## 3. Quando atualizar este arquivo

A cada etapa do RoadMap que gerar código de verdade, reconciliar esta seção com o estado real: dependências instaladas, endpoints implementados, migrations aplicadas. Não descrever intenção aqui — isso é papel do SDD.md.


## 4. Núcleo de reservas

IBookingService/BookingService atendem AgendamentosController e HorariosController. IRepository.BusyAsync consulta intervalos relevantes por data e prestador (incluindo null como grupo global). AvailabilityCalculator usa ticks sem wrap de meia-noite e verifica início/fim locais. Cancelar/concluir atualizam status; reagendar faz flush do cancelamento e insere substituta antes do commit único de IUnitOfWork.

A coluna FaixaHorario é shadow property calculada no banco, fora dos DTOs. A nova migration contém o SQL manual das exclusões e as remove antes de excluir a coluna no Down. UnitOfWork traduz exclusivamente as duas constraints conhecidas para conflito 409.


## Interface e hospedagem — fases 5–7

React/Vite/TypeScript em frontend; token somente em memória, hash routes e UI responsiva com diálogos nativos. API recebe PORT e origens CORS exatas; respostas Location são relativas para preservar HTTPS sob proxy. Docker multistage não root; migrate é comando de manutenção separado.

Hospedagem real: Vercel em app-agendamentos-alpha.vercel.app, API em api-production-ef992.up.railway.app, PostgreSQL privado Railway com volume. SDK de infraestrutura na raiz e configuração parcial .railway/railway.ts. Backup/restauração exercitados sem alterar a base ativa. Não confundir essa validação com alta disponibilidade ou teste de carga, fora do escopo do MVP.


## Assistente local (E1 da evolução)

Na instalação local, AssistantController/AssistantService usam IIntentInterpreter com adaptador Ollama via loopback, sem SDK externo. Saída estruturada é validada e nomes são resolvidos por CatalogService; horários vêm do BookingService existente. O modelo não recebe ferramentas de escrita nem catálogo. A interface preenche o formulário existente e exige confirmação. IA remota foi adiada por Gabriel; a publicação continua utilizável sem modelo local. Ver docs/assistente-ia.md.


## Gestão de contas e sessão (E2)

AccountAdministration executa cada tentativa com Identity/DbContext compartilhados e uma transação Serializable nova. Migração adiciona flags de conta, AccountLinks, BrowserSessions e AuditEvents. Links e cookies possuem só hash no banco. PolicyScheme distingue JWT de sessão opaca; JWT de navegador vincula sid. Requisições mutáveis por cookie passam por BrowserRequestGuard. Frontend adiciona Contas da equipe, primeiro acesso e Minha conta, preservando catálogo/agenda. Encaminhamento Vercel sob /api preparado para publicação, ainda sem prova remota desta versão.

## Organização dos modelos — 09/09/2026

As classes de domínio e enums anteriormente em `Entities` ficam em `backend/Agendamentos.Api/Models`, namespace `Agendamentos.Api.Models`. Contratos de entrada/saída continuam em `DTOs`. A renomeação não altera o schema nem as regras de negócio.

## Link do atendimento para o cliente — fase 4 em revisão

`CustomerBookingLinkService` valida o escopo do operador ao emitir um token aleatório por atendimento e persiste apenas seu SHA-256 em `AgendamentosContextuais`. A migração `AddCustomerBookingLinks` acrescenta esse hash, a origem do cancelamento e a mensagem opcional, sem alterar registros anteriores. Rotas públicas aceitam o token somente no corpo da requisição, têm limite por IP e devolvem dados mínimos de um único atendimento até seu término. O cancelamento só ocorre antes do início e usa os tokens de concorrência da reserva. A auditoria registra o cliente como ação pública sem `ActorId`; a agenda autorizada mostra a mensagem. A SPA tem página sem login e botão de compartilhamento manual. Não existe ainda transporte de e-mail, lembrete ou central de notificações. Ver [SDD do recorte](../../contratos/agenda/sdd-v2-link-cliente.md).

## Fundação de empresas nesta branch — 23/09/2026

`Companies/CompanyEntities.cs` acrescenta `Empresa`, `EspacoEmpresa`, `VinculoEmpresa` e `PermissaoVinculo`. A empresa nasce com assinatura inativa e limite nominal de cinco espaços para configuração, sem liberar operação paga. `CompanyService` e `CompaniesController` atendem `/api/v2/empresas`; todo acesso passa por proprietário ou vínculo ativo do contexto solicitado. O atendente recebe por padrão funções de agenda e clientes da empresa, revogáveis individualmente; o profissional não recebe funções gerais por padrão. `PermissaoVinculo.Permitida` guarda concessões e revogações explícitas, enquanto a API retorna as funções efetivas. `EspacosGerir` autoriza o membro a criar espaços dentro do limite. Funções financeiras são desligadas por padrão; mudanças de permissão ficam auditadas em `AuditEvents` com `EmpresaId`. `AddCompanyFoundation` adiciona tabelas e coluna opcional; `AddMembershipPermissionOverrides` acrescenta a coluna booleana com valor verdadeiro para permissões preexistentes.

O frontend da branch tem uma página **Empresas** para listar contextos visíveis, criar rascunho e cadastrar espaço. Ela não troca o contexto da agenda; isso só ocorrerá quando clientes e reservas carregarem o contexto no banco e na API.

O código legado de clientes, reservas, papéis globais e duas exclusões GiST permanece intacto. Ele ainda não usa empresas, espaços ou permissões v2; logo, a aplicação publicada e os endpoints anteriores não são uma implementação da agenda multicontexto. A ponte e a migração de dados legados são etapas posteriores do [plano](plano-implementacao-v2.md).

## Clientes por contexto nesta branch empilhada — 23/09/2026

`Contexts/ContextCustomer.cs` acrescenta a tabela `ClientesContextuais`, com uma única propriedade obrigatória: usuário da atuação particular ou empresa. `RegisteredById` identifica quem cadastrou. A migração `AddContextCustomers` é aditiva e não atribui clientes antigos a contextos presumidos. A API `/api/v2/particular/clientes` e `/api/v2/empresas/{id}/clientes` lê e escreve apenas o contexto autorizado; o caminho legado `/api/clientes` continua na tabela anterior. `ContextCustomerService` usa o vínculo empresarial e a função `ClientesGerir` atual no banco; sem ela, o profissional só lê clientes dos próprios atendimentos ou cadastros ainda sem atendimento que criou para agendar. As alterações ficam auditadas.

A página **Atuação v2** deixa escolher o contexto e cadastrar/listar contatos com nome, e-mail e celular. Empresa sem assinatura ativa não aceita cadastro novo. Nenhuma reserva ou disponibilidade usa ainda essa tabela; a tela explicita essa fronteira. Contratos e limitações em [SDD dos clientes por contexto](../../contratos/agenda/sdd-v2-clientes-contextuais.md).

## Serviços por contexto nesta branch empilhada — 23/09/2026

`Contexts/ContextService.cs` acrescenta `ServicosContextuais`, com dono particular ou empresarial, e dono profissional quando o catálogo da empresa é individual. `Empresas.ModoCatalogo` escolhe `Centralizado` ou `PorProfissional`. A migração `AddContextServices` adiciona somente a tabela e essa coluna, sem copiar `Servicos` antigos. `ContextServiceService` e as rotas `/api/v2/.../servicos` verificam propriedade, vínculo e `CatalogoGerir` em cada operação; o endpoint `/servicos/acesso` oferece as permissões da tela. Mudar o modo após qualquer serviço exige um futuro fluxo de migração e por ora é bloqueado.

Na **Atuação v2**, o contexto selecionado filtra também os serviços, com criação e edição conforme a permissão. A agenda do MVP continua separada; nenhum serviço contextual é usado em reserva antiga. Contratos e limites em [SDD dos serviços por contexto](../../contratos/agenda/sdd-v2-servicos-contextuais.md).

## Agenda particular contextual nesta branch empilhada — 23/09/2026

`Contexts/ContextBooking.cs` e a migração `AddContextBookings` acrescentam reservas v2 com dono explícito, profissional, espaço opcional, cliente/serviço contextuais, preço/duração congelados e intervalo UTC calculado. Exclusões GiST protegem profissional e espaço entre reservas v2 ativas. `ContextBookingService` atende as rotas `/api/v2/particular/agendamentos` com cota gratuita de 30 por mês em transação serializável e transições explícitas. `ConfiguracoesAgendaParticular` guarda o prazo personalizado de cancelamento; sem registro, valem 12 horas.

Esta entrega ainda não abre a agenda v2 na interface, não envia e-mails e não integra horários contratados da empresa. A agenda anterior permanece separada e suas exclusões continuam. Contas vinculadas a `PrestadorId` do MVP não criam reserva particular v2 até reconciliação. Ver [SDD da agenda particular](../v2/primeiros-recortes/sdd-v2-agenda-particular.md).

## Convites e horários contratados nesta branch empilhada — 23/09/2026

`Companies/CompanyInvitation.cs` e a migração `AddCompanyInvitations` adicionam `ConvitesEmpresa` e `PeriodosContratados`. O vínculo empresarial aponta opcionalmente o convite aceito; registros legados ou criados antes deste fluxo continuam sem esse apontamento. `CompanyInvitationService` cria, lista, aceita, recusa e revoga propostas para contas existentes por transação serializável. `ContextBookingService` consulta períodos de convites aceitos com vínculo ativo antes de criar ou remarcar atendimento particular. Ainda não há interface nem transporte de e-mail para esses convites. Contratos e riscos constam no [SDD de convites](../../contratos/empresas/sdd-v2-convites-horarios.md).

## Agenda empresarial nesta branch empilhada — 23/09/2026

`CompanyBookingService` passa a criar e transicionar atendimentos empresariais na tabela contextual compartilhada. O acesso usa empresa e vínculo ativos, com visibilidade completa por permissão ou apenas os próprios atendimentos do profissional. Criação e remarcação validam assinatura, cliente/serviço da empresa, profissional, espaço e período semanal de convite aceito. `BookingSlotValidator` compartilha a validação de tempo entre agenda particular e empresarial. `AddCompanyBookings` adiciona configuração empresarial de simultaneidade/prazo, marcação explícita da exceção e exclusão GiST do cliente empresarial. As exclusões já existentes continuam impedindo choque de profissional e espaço. A agenda do MVP e a v2 ainda não compartilham proteção de conflito; a ponte de dados permanece obrigatória antes de uso real. Ver [SDD da agenda empresarial](../v2/primeiros-recortes/sdd-v2-agenda-empresa.md).

## Calendário de leitura v2 nesta branch empilhada — 23/09/2026

`MyContextCalendarService` consulta atendimentos da pessoa em seus contextos particulares e vínculos profissionais ativos, além de expandir os períodos do convite atualmente aceito. `MyContextCalendarController` publica `/api/v2/minha-agenda`; `ContextTimeZoneController` fornece o fuso do servidor. A consulta empresarial existente inclui nome do profissional/espaço sem ampliar o acesso. O frontend adiciona **Calendário v2** com leitura diária/semanal pessoal ou empresarial e deixa de depender do endpoint legado da agenda para abrir as páginas v2. Não há nova tabela nem migração neste recorte. Ver [SDD do calendário](../../contratos/agenda/sdd-v2-calendario.md).

## Operação particular inicial no calendário v2 — 24/09/2026

`PersonalBookingCreate` consulta clientes e serviços particulares ativos em paralelo e envia a nova marcação à API contextual já existente. `PersonalBookingOutcome` registra conclusão ou falta após confirmação, apenas em atendimento particular iniciado; o calendário recarrega após as ações. Erros de resultado incerto exigem conferência antes de uma nova tentativa. Não há endpoint, tabela ou migração novos. Remarcação/cancelamento na interface aguardam comunicação ao cliente. Ver [SDD da operação particular](../v2/primeiros-recortes/sdd-v2-operacao-particular.md).

## Opções de agendamento empresarial — 24/09/2026

`CompanyBookingService.OptionsAsync` lê vínculos profissionais ativos e períodos do convite aceito do dia solicitado, filtrando pela permissão `AgendaGerir` ou pela própria identidade. `GET /api/v2/empresas/{id}/agendamentos/opcoes` fornece nomes, espaços e intervalos contratados à tela de marcação; não expõe clientes nem disponibilidades garantidas. A escrita empresarial existente continua sendo a autoridade final. Não há alteração de banco. Ver [SDD das opções](../../contratos/agenda/sdd-v2-opcoes-agenda-empresa.md).

## Marcação empresarial inicial no calendário v2 — 24/09/2026

`CompanyBookingCreate` combina a consulta de opções por data com clientes, serviços e política empresarial lidos em paralelo. O formulário só mostra serviços compatíveis com o modelo de catálogo e o profissional escolhido, e confere duração dentro da janela contratada. `AgendaGerir` permite ler os serviços dos colegas para marcar, sem conceder edição. `POST /api/v2/empresas/{id}/agendamentos` mantém a validação final; a exceção de simultaneidade do cliente só pode ser confirmada após a recusa específica e quando a empresa a permite. A agenda empresarial recarrega após criar; escrita de resultado incerto exige conferência. Não há alteração de banco neste recorte. Ver [SDD da marcação empresarial](../../contratos/agenda/sdd-v2-marcacao-empresa.md).

## Resultado empresarial no calendário v2 — 24/09/2026

`CompanyBookingService` projeta `canManage` na leitura de cada atendimento segundo `AgendaGerir` ou identidade do profissional; `AgendaCompletaLer` sem gestão continua somente leitura. O componente `BookingOutcome` atende aos contextos particular e empresarial, com confirmação antes da transição e recarga da agenda. A visão pessoal unificada encaminha o próprio atendimento empresarial à mesma rota de escrita protegida que a visão da empresa. Nenhuma alteração de banco; pagamento e comunicação continuam separados. Ver [SDD do resultado empresarial](../v2/primeiros-recortes/sdd-v2-resultado-empresa.md).

## Série particular inicial — 24/09/2026

`ContextBookingService` recebe uma lista explícita de ocorrências particulares para prévia e criação atômica. A prévia consulta catálogo, cota mensal, períodos contratados e ocupações do profissional nos contextos v2; a criação revalida na transação serializável antes de persistir todas as linhas. `AddBookingSeries` acrescenta `SeriesId`/`SeriesIndex` opcionais e índice único filtrado em `AgendamentosContextuais`, preservando linhas antigas. `PersonalBookingCreate` gera as frequências na interface, permite editar/retirar/adicionar datas e exige nova prévia depois de qualquer mudança. Edição da sequência e e-mail automático continuam pendentes. Ver [SDD da série particular](../../contratos/agenda/sdd-v2-recorrencia-particular.md).

## Série empresarial — 24/09/2026

`CompanyBookingService` recebe a lista explícita de datas para prévia e criação integral. Cada ocorrência verifica o mesmo espaço e profissional contra o período aceito daquele dia, ocupações globais do profissional, ocupações da cadeira e simultaneidade do cliente na empresa. A exceção de cliente simultâneo é confirmada por ocorrência; o servidor mantém a verificação final em transação serializável e grava `SeriesId`/`SeriesIndex` já existentes. `CompanyBookingCreate` usa as mesmas frequências da agenda particular e exige revisão após mudanças ou conflito. Não há migração nova, edição em lote nem e-mail automático. Ver [SDD da série empresarial](../../contratos/agenda/sdd-v2-recorrencia-empresa.md).

## Concorrência de transições e links — revisão de 24/09/2026

`ContextBooking` usa status, hash do link e início/fim UTC como tokens de concorrência EF. Assim, cancelamento ou resultado validado sobre um horário anterior não sobrescreve uma remarcação concorrente. `TrackBookingScheduleConcurrency` atualiza somente os metadados do modelo e o histórico de migrations, sem DDL. Uma remarcação efetiva invalida o link compartilhado; a equipe precisa emitir outro. Detalhes e limites no [SDD do link](../../contratos/agenda/sdd-v2-link-cliente.md) e na [revisão da PR #17](revisao-integracao-v2.md).

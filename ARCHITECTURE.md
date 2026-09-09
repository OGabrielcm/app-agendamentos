# ARCHITECTURE.md — Como o sistema É hoje

**Snapshot em:** 2026-09-08 — MVP publicado e validado. API ASP.NET Core com autenticação, cadastros, disponibilidade e operações de agendamento, além da base de schema/health checks. A hospedagem abaixo está ativa; ver docs/operacao.md.

**Convenção:** divergências entre este arquivo e SDD.md são reconciliadas no próprio SDD (que reflete intenção); toda mudança estrutural real atualiza este arquivo junto com o ADR.md.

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

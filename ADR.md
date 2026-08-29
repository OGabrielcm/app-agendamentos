# ADR.md — Architecture Decision Record

**Convenção:** cada decisão nova entra como uma nova entrada (append-only). Decisão descartada NÃO é apagada — vira histórico com status `superseded by ADR-N`. Todas as entradas abaixo foram decididas ao vivo durante a sessão de brainstorming de 2026-08-29 (não são reconstruções).

---

## ADR-01 · Backend em C# / .NET 8 com arquitetura em camadas

**Data:** 2026-08-29
**Contexto:** Projeto de treinamento; o time vai apresentar o projeto e responder perguntas sobre services/repositories/interfaces. O PRD é agnóstico de stack.
**Decisão:** ASP.NET Core Web API, projeto único, camadas Controller → Service → Repository, com interfaces em cada camada e injeção de dependência nativa do .NET.
**Alternativas descartadas:**
- Clean Architecture completa (Domain/Application/Infrastructure/API separados) — mais boilerplate do que o valor de aprendizado justifica para este MVP.
**Impacto:** Estrutura fácil de explicar em apresentação/entrevista; todo código novo segue o mesmo padrão de dependência unidirecional.

---

## ADR-02 · Entity Framework Core como ORM

**Data:** 2026-08-29
**Contexto:** Time queria "Postgres cru" mas também não queria gerenciar conexão/abertura de banco manualmente. Avaliadas 3 opções: Dapper, Npgsql puro (ADO.NET), EF Core.
**Decisão:** EF Core (provider Npgsql) para todo o CRUD via LINQ; SQL bruto só na migration manual da constraint de concorrência (ADR-04).
**Alternativas descartadas:**
- Dapper — exigiria escrever SQL manual em todo Repository; o time preferiu o ORM completo.
- Npgsql puro — exigiria mapeamento manual linha a linha; descartado pelo mesmo motivo.
**Impacto:** Migrations automáticas para 90% do schema; a query de conflito de horário fica em LINQ (Etapa 4), só a constraint de exclusão (Etapa 5) usa SQL bruto.

---

## ADR-03 · Hospedagem: Railway (backend + Postgres) + Vercel (frontend)

**Data:** 2026-08-29
**Contexto:** Vercel não hospeda nativamente aplicações ASP.NET Core (sem runtime oficial para C#/.NET rodando como servidor).
**Decisão:** Backend + Postgres no Railway (suporta Docker/.NET nativamente, Postgres gerenciado no mesmo painel). Frontend (quando decidido) na Vercel, independente do framework escolhido.
**Alternativas descartadas:**
- Render — equivalente ao Railway, mas Railway foi a preferência do usuário.
- Azure App Service — ambiente "nativo" para .NET, mas free tier mais limitado/complexo para um projeto de treinamento.
**Impacto:** Dois provedores de hospedagem em vez de um só (trade-off aceito pela limitação técnica do Vercel com C#).

---

## ADR-04 · Concorrência via constraint de exclusão no Postgres (`EXCLUDE USING gist`)

**Data:** 2026-08-29
**Contexto:** PRD exige que dois agendamentos conflitantes nunca sejam salvos, mesmo sob concorrência real (duas pessoas agendando o mesmo horário ao mesmo tempo). É o núcleo técnico do projeto.
**Decisão:** Duas constraints `EXCLUDE USING gist` (extensão `btree_gist`) — uma por prestador, uma global para serviços sem prestador — como garantia definitiva a nível de banco. Pré-checagem no Service só para mensagem de erro amigável.
**Alternativas descartadas:**
- Lock + verificação em transação (`SELECT ... FOR UPDATE`) — depende de todo caminho de código usar o lock certo; mais fácil de ter uma brecha.
- Verificação otimista com retry — menos previsível, mais complexo de explicar e testar.
**Impacto:** A garantia não depende do código da aplicação, só do banco — ponto forte para a apresentação técnica do projeto. Detalhe completo em SDD §6.

---

## ADR-05 · Autenticação: JWT próprio via ASP.NET Core Identity

**Data:** 2026-08-29
**Contexto:** RF09 do PRD exige login simples para atendente/prestador. Ninguém do time trabalhou com JWT antes.
**Decisão:** ASP.NET Core Identity para gerenciar usuários/senha + emissão de JWT próprio no login, sem refresh token no MVP.
**Alternativas descartadas:**
- Cookie session — mais simples, mas complica se front (Vercel) e back (Railway) ficarem em domínios diferentes (CORS + cookie cross-site).
- Auth0/serviço externo — menos código, mas terceiriza exatamente a parte que o time quer entender para a apresentação.
**Impacto:** RoadMap Etapa 2 inclui documentação didática (`docs/auth.md`) explicando JWT para o time antes de implementar.

---

## ADR-06 · Monorepo

**Data:** 2026-08-29
**Contexto:** Time de 3 pessoas, backend e frontend vivem juntos por enquanto.
**Decisão:** Um repositório só, pastas `/backend` e `/frontend`.
**Alternativas descartadas:**
- Dois repositórios separados — mais overhead de coordenação para um time desse tamanho.
**Impacto:** Revisão cruzada mais fácil; PRs podem tocar as duas pastas quando necessário.

---

## ADR-07 · Vínculo opcional entre Usuário e Prestador

**Data:** 2026-08-29
**Contexto:** PRD tem `Usuario` (login) e `Prestador` (cadastro do profissional) como entidades separadas, mas um usuário pode ser também um prestador.
**Decisão:** `Usuario.PrestadorId` é uma FK opcional para `Prestador.Id`. Um usuário com papel Prestador precisa também existir como registro `Prestador` para aparecer na agenda.
**Alternativas descartadas:**
- Usuário e Prestador totalmente desligados — mais simples, mas impede filtrar "minha agenda" automaticamente para um prestador logado.
**Impacto:** Ver SDD §4.2.

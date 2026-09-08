# CLAUDE.md — Cache do projeto

**Regra deste arquivo:** cache que carrega em toda sessão. Mantenha **< 200 linhas**. Sem histórico, sem duplicar valores de outros docs. Se uma regra precisa valer 100% das vezes, transforme em hook, não em texto. Teste de poda por linha: "remover isto causaria erro do agente?"

---

## Sobre este projeto

**app-agendamentos.** Sistema interno de agendamento de serviços (ex: barbearia, clínica), operado por um atendente que cadastra prestadores, serviços e agenda em nome do cliente. Projeto técnico/de treinamento em equipe de 3 pessoas (2 backend, 1 frontend) — o objetivo é aprender a modelar corretamente disponibilidade de agenda e conflito de horário sob concorrência real, não validar um modelo de negócio.

**Stack curta:** C# / .NET 10 (LTS) + ASP.NET Core Web API (camadas Controller→Service→Repository) + Entity Framework Core (Npgsql) + PostgreSQL + JWT (ASP.NET Core Identity) + xUnit/Testcontainers. Backend + Postgres no Railway. Frontend **a decidir** (fase 5 do RoadMap), hospedado na Vercel. Monorepo (`/backend`, `/frontend`).

---

## Áreas sensíveis (peça-assinatura deste projeto)

- **Constraint de concorrência** (`EXCLUDE USING gist`, SDD §6, RoadMap fase 4) — é o motivo do projeto existir. Qualquer mudança aqui exige teste de concorrência real (`Task.WhenAll`) antes e depois.
- **Fluxo de criação/cancelamento de Agendamento** (SDD §7, RoadMap fase 4) — onde todas as regras de negócio convergem.
- **Autenticação JWT** (SDD §8, RoadMap fase 3) — segurança tolera pouco erro; ninguém do time trabalhou com JWT antes.

Mudanças nessas três áreas passam pelo gate de review (`/code-review` ou `/security-review`) antes de fechar.

---

## Docs deste projeto (contratos e memória)

| Arquivo | Papel | Carregue quando |
|---|---|---|
| PRD original (externo, não versionado) | Fonte original de produto | Não presumir acesso; usar REQUISITOS.md + decisões aprovadas do ADR como base disponível |
| `REQUISITOS.md` | Levantamento formal de Requisitos Funcionais (RF) e Não Funcionais (RNF) | Entrega acadêmica de requisitos; conferir cobertura antes de implementar |
| `SDD.md` | Contrato técnico — schema, endpoints, regras de negócio, estratégia de concorrência | Implementar/revisar código de qualquer feature |
| `ADR.md` | Log append-only de decisões arquiteturais | Antes de propor mudança que contraria decisão existente |
| `ARCHITECTURE.md` | Snapshot de como o sistema É hoje | Entender o estado atual sem inferir do código |
| `KNOWLEDGE.md` | HD append-only — histórico, glossário, tentativas que falharam | Antes de propor solução parecida com algo já tentado |
| `RoadMap.md` | Plano de entregas por resultado e dependência | Localizar em qual etapa estamos |
| `PROGRESS.md` | Plano ativo da rodada atual | Ao iniciar/retomar/fechar qualquer task da rodada |
| `docs/auth.md` | Notas de auth (JWT, claims, decisões) | Mexer em autenticação (fase 3) |
| `docs/fluxo-telas.md` | Mapa de navegação e fluxos de decisão das telas | Base para prototipação no Figma (fase 5) ou ao discutir UX de qualquer tela |
| `docs/smoke-test.md` | Procedimento de smoke test | Verificar produção após deploy (fase 7) |
| `DESIGN.md` | Fonte única de marca/tom visual | Placeholder até a fase 5, quando o frontend for decidido |

---

## Padrões (carregar sob demanda — NÃO estão neste arquivo)

| Arquivo | Carregue quando |
|---|---|
| `padroes/refatoracao.md` | for tocar código que já existe e funciona |
| `padroes/documentos.md` | for criar/editar qualquer .md de contrato ou memória |
| `padroes/engenharia.md` | for escrever ou revisar código |
| `padroes/verificacao.md` | for marcar qualquer coisa como concluída |
| `padroes/agentes.md` | for delegar, paralelizar ou escolher modelo |
| `padroes/git.md` | for commitar ou abrir PR |
| Referência antiga a `padroes/proibicoes.md` | Arquivo ausente; não presumir instruções que não estão disponíveis |
| `padroes/contexto.md` | quando a sessão ficar longa ou o agente repetir erro |
| `skills/INDEX.md` | antes de tarefa que tenha skill dedicada |

---

## Skills do projeto (`.claude/skills/`)

Instaladas, carregam automaticamente quando o padrão de trigger casa:

- `agendamentos-conventions` — arquitetura em camadas, templates de Controller/Service/Repository, regras de negócio RN da SDD §7
- `ef-core-migrations` — workflow de nova migration EF Core (criar → revisar SQL gerado → aplicar → testar → commit), incluindo a exceção da migration manual da constraint de concorrência
- `pr-checks` — gate ordenado pré-PR (git → build → format → unit → integração → migration check → publish)
- `cicd-infra-helper` — CI/CD e infra (GitHub Actions, Docker, Railway/Vercel)
- `business-analyst-po-helper` — discovery estruturado antes de qualquer feature nova além do PRD

Ver `skills/INDEX.md` para as skills globais relevantes já instaladas nesta máquina.

---

## Ambiente

- **Repo:** https://github.com/emmanuelulb/app-agendamentos (privado, branch `main`)
- **Railway:** provisionamento não verificado nesta revisão — previsto na fase 7
- **Vercel:** publicação prevista na fase 7 após escolha de frontend na fase 5
- **Time:** 3 pessoas — 2 dedicadas ao backend (C#), 1 ao frontend, divididos por camada

---

## Onde o projeto está (2026-09-08)

**Fase 2 implementada e verificada localmente.** Solution .NET, schema/Identity, Compose e testes de infraestrutura existem. API só expõe health checks; login, CRUD, agenda e constraints de overlap ainda são fases posteriores. Estado e evidências em PROGRESS.md; execução local em README.md.

### O que fazer a seguir

1. Consultar docs/fase-2-validacao.md: 24 testes aprovados, build/schema/HTTP verificados.
2. Aguardar liberação de Gabriel antes da fase 3 (autenticação e cadastros).
3. Seguir RoadMap; não confundir schema inicial com regras de negócio ou concorrência implementadas.

ADR-10 contém decisões de produto, ADR-11 o contrato técnico, ADR-13 a base real. Etapas 0–13 são a numeração histórica; roteiro vigente por fases em RoadMap. REQUISITOS.pdf continua na versão anterior. Nenhum deploy autorizado.

### Atenção na continuidade

Repositories e Services de negócio ainda não existem. Respeitar transação compartilhada e tradução de erros do SDD ao implementá-los; templates antigos não são implementação pronta. Usar manifesto local dotnet-ef e `--configuration Release` (a opção `-c` do EF seleciona DbContext).

---

**Fim.** Se este arquivo cresceu acima de 200 linhas, aplique o teste de poda por linha e mova o excesso para o doc apropriado.

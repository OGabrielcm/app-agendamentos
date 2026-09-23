# CLAUDE.md — Cache do projeto

**Regra deste arquivo:** cache que carrega em toda sessão. Mantenha **< 200 linhas**. Sem histórico, sem duplicar valores de outros docs. Se uma regra precisa valer 100% das vezes, transforme em hook, não em texto. Teste de poda por linha: "remover isto causaria erro do agente?"

---

## Sobre este projeto

**app-agendamentos.** O MVP original é uma operação interna de agendamento. O produto v2 aprovado acrescenta atuação particular, empresas e permissões por contexto, por etapas. Fonte de produto: `PRD-v2.md` e `docs/regras-negocio-v2.md`; estado: `PROGRESS.md`. Não tratar fluxos v2 planejados como já publicados.

**Stack curta:** C# / .NET 10 (LTS) + ASP.NET Core Web API (camadas Controller→Service→Repository) + Entity Framework Core (Npgsql) + PostgreSQL + JWT (ASP.NET Core Identity) + xUnit/Testcontainers. Backend + Postgres no Railway. Frontend React + Vite + TypeScript, hospedado na Vercel. Monorepo (`/backend`, `/frontend`).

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
| `DESIGN.md` | Fonte única de marca/tom visual | Tokens e comportamento da interface implementada |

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
- **Railway:** API e PostgreSQL publicados; operação em docs/operacao.md
- **Vercel:** interface publicada; acesso em README.md
- **Time:** 3 pessoas — 2 dedicadas ao backend (C#), 1 ao frontend, divididos por camada

---

## Onde o projeto está (2026-09-23)

MVP original e evolução E1–E5 integrados à `main` com as regras v2 aprovadas. Fundação 1A em revisão; primeiro recorte 1B de clientes por contexto em branch empilhada. Ver `docs/plano-implementacao-v2.md`, `docs/sdd-v2-fundacao.md`, `docs/sdd-v2-clientes-contextuais.md` e `PROGRESS.md`. A IA atual não serve de referência para o fluxo futuro e será redesenhada depois dos fluxos principais.

### Continuidade

Não reiniciar fases concluídas. A `main` já contém o aplicativo e a descoberta v2; novas alterações entram por PR. Credenciais não entram em Git, logs ou relatório.

### Atenção na continuidade

Repositories/Services atuais implementam transação compartilhada e tradução de erros; reutilizá-los. Reconhecer SQLSTATE em toda a cadeia de exceções do provider. Templates históricos não substituem o código atual. Usar manifesto local dotnet-ef e `--configuration Release` (a opção `-c` do EF seleciona DbContext).

---

**Fim.** Se este arquivo cresceu acima de 200 linhas, aplique o teste de poda por linha e mova o excesso para o doc apropriado.

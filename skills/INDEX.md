# skills/INDEX.md

Índice das skills disponíveis para este projeto. Skills instaladas em `.claude/skills/` do projeto disparam automaticamente pelo `description` do frontmatter quando o padrão bate; skills globais (já instaladas nesta máquina) também disparam normalmente — listadas aqui só as relevantes para este projeto.

---

## 1. Skills locais do projeto (`.claude/skills/`)

| Skill | Dispara quando |
|-------|----------------|
| `agendamentos-conventions` | Trabalho em qualquer código do backend — templates de Controller/Service/Repository, regras de negócio da SDD §7 |
| `ef-core-migrations` | Criar/aplicar migration EF Core (nova entidade, coluna, índice, ou a constraint de concorrência) |
| `pr-checks` | Preparar PR ou merge — gate ordenado (git → build → format → unit → integração → migration check → publish) |
| `cicd-infra-helper` | Configurar GitHub Actions, Dockerfile, deploy Railway/Vercel |
| `business-analyst-po-helper` | Antes de implementar qualquer feature nova além do que já está no PRD/SDD — discovery estruturado |

Versionadas no repo do projeto — quem clonar recebe.

---

## 2. Skills globais relevantes já instaladas nesta máquina

| Skill | Dispara quando |
|-------|----------------|
| `karpathy-guidelines` | Guardrail para implementar/corrigir/revisar/refatorar — simplicidade, mudança cirúrgica, verificação |
| `git-commit` | "commita isso", "salva no git", "faz o commit" — Conventional Commits pt-BR |
| `technical-documentation-delivery` | README, changelog, runbook, docs de API — proporcionais e verificáveis |
| `rest-api-design-delivery` | Desenhar/revisar a API REST do backend, contratos HTTP |
| `product-threat-modeling` | Threat modeling — auth JWT, dados de cliente, APIs |
| `security-review` | Revisão de segurança antes do merge em área intocável (auth, constraint de concorrência) |
| `code-review` | Revisão de diff/PR antes do merge |
| `agentic-implementation-orchestration` | Delegar/paralelizar subagents ao executar o RoadMap |
| `playwright-e2e-workflow` | Depois que o frontend existir — cobertura E2E do fluxo de agendamento |
| `superpowers:systematic-debugging` | Investigar bug sem causa óbvia |
| `superpowers:test-driven-development` | Escrever teste antes da implementação (xUnit) |
| `ecc:dotnet-patterns` | Padrões idiomáticos de C#/.NET |
| `ecc:postgres-patterns` | Escrever/revisar queries e schema Postgres |
| `ecc:database-migrations` | Estratégia de migrations em geral |
| `ecc:docker-patterns` | Dockerfile do backend para o Railway |
| `ecc:deployment-patterns` | Estratégia de deploy Railway/Vercel |
| `ecc:architecture-decision-records` | Formato/disciplina de ADRs |
| `ecc:api-design` | Design de contratos de API |
| `ecc:backend-patterns` | Padrões gerais de backend |
| `ecc:coding-standards` | Padrões de código gerais |
| `ecc:error-handling` | Tratamento de erro/exceção consistente |
| `ecc:contract-first` | Desenhar contrato (API) antes da implementação |
| `ecc:hexagonal-architecture` | Referência caso a arquitetura em camadas precise evoluir |

---

**Regra:** se existe skill para a tarefa, ela dispara automaticamente. Se suspeitar que deveria ter disparado e não disparou, aumente a especificidade do pedido ou invoque pelo nome direto.

# skills/INDEX.md

Índice dos guias versionados em `.claude/skills/`. O cliente pode usar o `description` do frontmatter para selecionar uma skill; carregamento automático e skills globais dependem das ferramentas disponíveis na sessão. [Entrada para agentes](../AGENTS.md), [arquitetura atual](../ARCHITECTURE.md) e [índice documental](../docs/README.md) prevalecem sobre exemplos históricos.

---

## 1. Skills locais do projeto (`.claude/skills/`)

| Skill | Dispara quando |
|-------|----------------|
| [agendamentos-conventions](../.claude/skills/agendamentos-conventions/SKILL.md) | Backend v2: Controller → serviços por domínio/contexto → EF Core; autorização atual e contratos aprovados |
| [ef-core-migrations](../.claude/skills/ef-core-migrations/SKILL.md) | Migration EF Core e constraints: modelo/configurações atuais, ADR e contratos v2; preservar migrations aplicadas |
| [pr-checks](../.claude/skills/pr-checks/SKILL.md) | PR/merge: checks documentais ou CI backend/frontend conforme impacto, revisão e evidência da fonte exata |
| `cicd-infra-helper` | Configurar GitHub Actions, Dockerfile, deploy Railway/Vercel |
| `business-analyst-po-helper` | Discovery de escopo novo além de PRD-v2/regras aprovadas; propostas não autorizam implementação por si só |

Versionadas no repo do projeto — quem clonar recebe.

---

## 2. Catálogo de skills globais — disponibilidade a conferir na sessão

| Skill | Dispara quando |
|-------|----------------|
| `karpathy-guidelines` | Guardrail para implementar/corrigir/revisar/refatorar — simplicidade, mudança cirúrgica, verificação |
| `git-commit` | "commita isso", "salva no git", "faz o commit" — Conventional Commits em inglês conforme preferência vigente |
| `technical-documentation-delivery` | README, changelog, runbook, docs de API — proporcionais e verificáveis |
| `rest-api-design-delivery` | Desenhar/revisar a API REST do backend, contratos HTTP |
| `product-threat-modeling` | Threat modeling — auth JWT, dados de cliente, APIs |
| `security-review` | Revisão de segurança antes do merge em área intocável (auth, constraint de concorrência) |
| `code-review` | Revisão de diff/PR antes do merge |
| `agentic-implementation-orchestration` | Delegar/paralelizar subagents ao executar o RoadMap |
| `playwright-e2e-workflow` | Frontend React/Vite existente: mocks e jornadas com API real pelo runner QA isolado |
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

**Regra:** consulte o guia aplicável e verifique a disponibilidade antes de invocar uma ferramenta. Preferências atuais de usuário, commits em inglês e limites de Git/produção prevalecem sobre o catálogo histórico. [Versão integral anterior](../docs/historico/continuidade/2026-10-08/skills/INDEX.md).

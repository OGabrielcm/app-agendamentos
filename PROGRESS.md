# PROGRESS.md — Rodada 1: Fundamentos (Etapas 0-2 do RoadMap)

**Status geral:** 🟡 **NÃO INICIADA** — SDD e RoadMap concluídos em 2026-08-29; nenhuma task desta rodada foi começada.

> **Se você está chegando agora:** ver "Onde o projeto está" no `CLAUDE.md`. O plano macro está no `RoadMap.md`; este arquivo só existe para rastrear o progresso da rodada ativa.

---

## Time e divisão de trabalho (combinado em 2026-09-01)

Baseado na trilha de paralelização do `RoadMap.md`. Ajustável a qualquer momento — se alguém quiser trocar de etapa (ex: por afinidade com SQL na Etapa 5), é só atualizar esta seção.

**Trilha A — Emmanuel (backend):**
Etapa 0 (setup) → Etapa 1 (entidades) → Etapa 3a (define o padrão Controller/Service/Repository) → Etapa 3b (CRUD repetido) → Etapa 5 (constraint de concorrência) → Etapa 6 (criação/cancelamento de agendamento)

**Trilha B — Gabriel (backend):**
Etapa 2 (autenticação JWT, assim que as entidades da Etapa 1 existirem) → Etapa 4 (cálculo de horários disponíveis, em paralelo com a Etapa 3b)

**Junção — Emmanuel + Gabriel:**
Etapa 7 (testes de integração) — dividem os cenários entre os dois.

**Marcela (frontend):**
Etapa 8 (decisão de framework, pode começar assim que a Etapa 2 definir o formato do JWT) → Etapa 9 (setup + auth) → Etapa 10 (CRUD) → Etapa 11 (tela de agendamento).

**Todos:**
Etapa 12 (deploy) e Etapa 13 (hardening/revisão final), no fim da rodada correspondente.

## Fluxo de Git combinado (2026-09-01)

`main` (produção) + `staging` (bancada de testes descartável, avisar no grupo antes de subir algo) + `feat/<nome>-<tarefa>` (uma branch por tarefa, curta duração). Sem branch protection paga — depende de disciplina + CI + review. Fluxo completo e o porquê de cada escolha: `padroes/git.md` e `ADR-08`.

---

## Etapa 0 — Setup do ambiente e infraestrutura
⚪ Pendente. Ver `RoadMap.md` para os entregáveis.

## Etapa 1 — Modelagem de entidades e primeira migration
⚪ Pendente.

## Etapa 2 — Autenticação (Identity + JWT)
⚪ Pendente.

---

## Descoberta paralela — regras de negócio v2

🟡 **Pacote de revisão preparado em 23/09/2026.** Decisões já aprovadas em `docs/regras-negocio-v2.md`; cinco propostas pendentes, impacto no código existente e sequência para voltar à implementação em `docs/revisao-final-regras-v2.md`. Cenários iniciais de aceite em `docs/criterios-aceite-v2-fundacao.md`. Retomada entre máquinas em `docs/handoff-regras-negocio.md`. Nenhum código ou contrato técnico foi alterado nesta branch; a reconciliação com PRD, requisitos, ADR, SDD e arquitetura depende da revisão do pacote. A aplicação funcional mais avançada está em `feat/gabriel-evolucao-ia`, não em `main`.

---

**Ao concluir cada task:** marcar 🟢, anotar 1 linha de evidência (comando rodado + resultado) e commitar. Ao concluir a Etapa 2, arquivar esta rodada e abrir "Rodada 2" com as Etapas 3-7 (ver `padroes/documentos.md` — PROGRESS.md > ~300 linhas arquiva em `PROGRESS-archive.md`).

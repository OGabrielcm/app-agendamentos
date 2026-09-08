# app-agendamentos

Sistema interno de agendamento de serviços (ex: barbearia, clínica), operado por um atendente que cadastra prestadores, serviços e agenda em nome do cliente. Projeto técnico/de treinamento em equipe de 3 pessoas — o objetivo é aprender a modelar corretamente disponibilidade de agenda e conflito de horário sob concorrência real, não validar um modelo de negócio.

## Status atual

**Contratos revisados em 2026-09-05 — aplicação ainda não implementada.** A fase 1 documental incorporou as decisões aprovadas por Gabriel. Próximo passo proposto: **fase 2** do [RoadMap](RoadMap.md), base executável, após autorização para implementação. Detalhes em [PROGRESS.md](PROGRESS.md).

## Setup local

*(Ainda não aplicável.) Esta seção será preenchida na fase 2 do RoadMap com os passos reais: clonar, restaurar a solution .NET, subir o Postgres local via docker-compose, configurar variáveis de ambiente.*

## Estrutura de pastas (pretendida)

```
backend/     # C# / ASP.NET Core Web API (Controller -> Service -> Repository)
frontend/    # Framework a decidir (RoadMap fase 5)
docs/        # Notas de auth, smoke-test
padroes/     # Padrões de engenharia, git, verificação, agentes
skills/      # Índice de skills do projeto
.claude/     # Skills do Claude Code específicas deste projeto
```

## Documentação

**Comece por aqui:**

- **[CLAUDE.md](./CLAUDE.md)** — 👉 **"Onde o projeto está"**: retrato do momento e próximos passos
- **[RoadMap.md](./RoadMap.md)** — Plano vigente em sete fases por resultado; roteiro anterior preservado como histórico

**Contratos:**

- **[SDD.md](./SDD.md)** — Contrato técnico: schema, endpoints, regras de negócio, estratégia de concorrência
- **[docs/api.md](./docs/api.md)** — Payloads, respostas e permissões por rota
- **[docs/criterios-aceite.md](./docs/criterios-aceite.md)** — Matriz de testes planejados, ainda não executados
- **[ADR.md](./ADR.md)** — Decisões arquiteturais e o porquê de cada uma (log append-only)
- **[ARCHITECTURE.md](./ARCHITECTURE.md)** — Como o sistema É hoje (placeholder até haver código)

**Memória e operação:**

- **[KNOWLEDGE.md](./KNOWLEDGE.md)** — Histórico, glossário do domínio e tentativas que falharam
- **[PROGRESS.md](./PROGRESS.md)** — Estado da rodada ativa
- **[docs/auth.md](./docs/auth.md)** · **[docs/smoke-test.md](./docs/smoke-test.md)**

O PRD original está em posse do dono do projeto (fora deste repositório). `REQUISITOS.md` é o contrato vigente; `REQUISITOS.pdf` preserva a versão anterior à revisão de 2026-09-05 e ainda não foi reemitido.

## Stack

- **Backend:** C# / .NET 10 (LTS) + ASP.NET Core Web API (Controller → Service → Repository) + Entity Framework Core (Npgsql)
- **Banco:** PostgreSQL, com a extensão `btree_gist` para a constraint de concorrência (SDD §6)
- **Auth:** ASP.NET Core Identity + JWT
- **Testes:** xUnit + Testcontainers
- **Frontend:** a decidir (RoadMap fase 5)
- **Deploy:** Railway (backend + Postgres) + Vercel (frontend)

## Time

3 pessoas — 2 dedicadas ao backend, 1 ao frontend, divididos por camada.

## Licença

Projeto de treinamento — uso interno.

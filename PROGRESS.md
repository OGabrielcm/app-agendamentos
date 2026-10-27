# Continuidade do app-agendamentos

O estado de execução, as revisões, os SHAs, os testes e os bilhetes de passagem ficam nas PRs. Este arquivo aponta para as fontes, conforme a etapa 0 confirmada por Gabriel em 21/10/2026 no chat; registro na [PR de documentação #121](https://github.com/OGabrielcm/app-agendamentos/pull/121).

## Foco atual

Profissional autônomo: [ADR-79](ADR.md#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge), [AGENTS](AGENTS.md) e [nota de escopo](docs/produto/regras-negocio-v2.md#nota-de-escopo--21102026). [Índice das decisões](ADR.md#índice-de-decisões), [contratos e evidências](docs/README.md).

## PRs abertas e sequência

| Frente | Fonte de estado e próximo passo |
| --- | --- |
| Backend Agenda | [PR #116](https://github.com/OGabrielcm/app-agendamentos/pull/116), [revisão do orquestrador](https://github.com/OGabrielcm/app-agendamentos/pull/116#pullrequestreview-5604411655) |
| Interface Agenda, após #116 | [PR #117](https://github.com/OGabrielcm/app-agendamentos/pull/117) |
| Organização documental | [PR #121](https://github.com/OGabrielcm/app-agendamentos/pull/121); retirada dos atalhos em PR posterior do Claude |
| Plano das 2 sprints até o MVP | [Avaliação e estado](docs/planejamento/avaliacao-plano-mvp-2026-10-27.md#execução-em-27102026); remarcação direta [#138](https://github.com/OGabrielcm/app-agendamentos/pull/138) e MCP [#140](https://github.com/OGabrielcm/app-agendamentos/pull/140) → [#141](https://github.com/OGabrielcm/app-agendamentos/pull/141) → [#144](https://github.com/OGabrielcm/app-agendamentos/pull/144) aguardam Codex |

Frentes congeladas pela [ADR-79](ADR.md#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge): [#97](https://github.com/OGabrielcm/app-agendamentos/pull/97), [#103](https://github.com/OGabrielcm/app-agendamentos/pull/103), [#104](https://github.com/OGabrielcm/app-agendamentos/pull/104), [#105](https://github.com/OGabrielcm/app-agendamentos/pull/105) e [#106](https://github.com/OGabrielcm/app-agendamentos/pull/106). Não retomar sem pedido explícito de Gabriel. [Lista atual de PRs abertas](https://github.com/OGabrielcm/app-agendamentos/pulls?q=is%3Apr+is%3Aopen).

## Bloqueios e limites

- Agenda: pendências e critérios de integração na [revisão da #116](https://github.com/OGabrielcm/app-agendamentos/pull/116#pullrequestreview-5604411655); ordem #116 → #117.
- Staging sintético: [abrir ambiente](https://app-agendamento-staging.up.railway.app). Publicação: acompanhar o [bilhete da #107](https://github.com/OGabrielcm/app-agendamentos/pull/107#issuecomment-6323872327); configuração não comprova deployment ou seed publicados.
- Produção, patch de produção, e-mail externo, IA real, QA global e custo novo continuam fechados conforme [AGENTS](AGENTS.md), [ADR-79](ADR.md#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) e [operação](docs/operacao/operacao.md).
- Decisões de produto e dependências preservadas no [roadmap](docs/planejamento/roadmap-execucao-v2.md) e no [relatório da parada](docs/evidencias/relatorio-parada-obrigatoria-2026-10-17.md).

## Marcos e histórico

- [QA móvel do modo profissional — PR #125](https://github.com/OGabrielcm/app-agendamentos/pull/125).
- [Ciclo pago sintético do autônomo — PR #126](https://github.com/OGabrielcm/app-agendamentos/pull/126), [ciclo sintético do gestor — PR #127](https://github.com/OGabrielcm/app-agendamentos/pull/127) e [demonstração congelada do gestor — PR #128](https://github.com/OGabrielcm/app-agendamentos/pull/128). Gabriel dispensou a revisão Codex dessas três PRs; evidências e bilhetes permanecem nas fontes.
- [Retirada da Vercel e novo domínio do staging — PR #129](https://github.com/OGabrielcm/app-agendamentos/pull/129); [decisão de hospedagem e limite do corte — ADR-81](ADR.md#adr-81--retirada-da-vercel-e-centralização-da-hospedagem-no-railway).

- [Documentação dos merges de interface, dispensa pontual da revisão #114 e ADR-80 — PR #118](https://github.com/OGabrielcm/app-agendamentos/pull/118).
- [Correção pós-merge do Financeiro e evidências — PR #119](https://github.com/OGabrielcm/app-agendamentos/pull/119).
- [Catálogo documental — PR #120](https://github.com/OGabrielcm/app-agendamentos/pull/120).
- [Marco M2/F2/A2](docs/evidencias/relatorio-parada-obrigatoria-2026-10-17.md).
- [Checkpoint integral anterior à simplificação](https://github.com/OGabrielcm/app-agendamentos/blob/1c1ca0f0f8a5a6a68644c39043e1a733dd68e4b2/PROGRESS.md).
- [Handoff #71](https://github.com/OGabrielcm/app-agendamentos/pull/71), [fila histórica #67](https://github.com/OGabrielcm/app-agendamentos/pull/67) e [mapa do vault](vault-app-agendamentos/00%20Inicio.md).

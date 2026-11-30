# Continuidade do app-agendamentos

O estado de execução, as revisões, os SHAs, os testes e os bilhetes de passagem ficam nas PRs. Este arquivo aponta para as fontes, conforme a etapa 0 confirmada por Gabriel em 21/10/2026 no chat; registro na [PR de documentação #121](https://github.com/OGabrielcm/app-agendamentos/pull/121).

## Foco atual

Profissional autônomo: [ADR-79](ADR.md#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge), [AGENTS](AGENTS.md) e [nota de escopo](docs/produto/regras-negocio-v2.md#nota-de-escopo--21102026). [Índice das decisões](ADR.md#índice-de-decisões), [contratos e evidências](docs/README.md).

## PRs abertas e sequência

Estado em 10/11/2026, depois de integrar as frentes 3 a 7 do plano ([#156](https://github.com/OGabrielcm/app-agendamentos/pull/156), [#159](https://github.com/OGabrielcm/app-agendamentos/pull/159), [#160](https://github.com/OGabrielcm/app-agendamentos/pull/160), [#181](https://github.com/OGabrielcm/app-agendamentos/pull/181), [#141](https://github.com/OGabrielcm/app-agendamentos/pull/141), [#144](https://github.com/OGabrielcm/app-agendamentos/pull/144) e [#182](https://github.com/OGabrielcm/app-agendamentos/pull/182)). A revisão segue a [ADR-95](ADR.md#adr-95--revisão-sem-codex-por-agente-revisor-independente).

Próximas fases e decisões pendentes: [plano de lançamento](docs/planejamento/plano-lancamento-2026-11-10.md). Fases 1 e 2 integradas em 10/11 ([#185](https://github.com/OGabrielcm/app-agendamentos/pull/185), [#187](https://github.com/OGabrielcm/app-agendamentos/pull/187)); a suíte real de navegador voltou a passar inteira. Próxima: Fase 3 (e-mail real), que depende dos textos legais em revisão. Gateway: [#186](https://github.com/OGabrielcm/app-agendamentos/pull/186).

| Ordem | Frente | Fonte de estado e próximo passo |
| --- | --- | --- |
| 1 | Envio de e-mail real | Fase 3 do [plano de lançamento](docs/planejamento/plano-lancamento-2026-11-10.md): transporte Resend da #179 recomposto ([ADR-92](ADR.md#adr-92--remetente-subdomínio-e-transporte-provider-do-resend) a [ADR-94](ADR.md#adr-94--textos-legais-por-rascunho-revisado-por-gabriel)), desligado por padrão; textos legais 1.0 aprovados na [#189](https://github.com/OGabrielcm/app-agendamentos/pull/189). Limpeza de 90 dias, páginas legais 1.0 e exclusão de conta pelo administrador implementadas. Falta autorização para o ensaio com destinatários reais |
| 2 | Roteador Haiku do assistente | [#151](https://github.com/OGabrielcm/app-agendamentos/pull/151): decisão de Gabriel sobre a dependência nova (SDK da Anthropic) e o custo de IA real; sem ela, a conversa usa o roteador local |
| 3 | Vários serviços, foto e planos | [#143](https://github.com/OGabrielcm/app-agendamentos/pull/143): três propostas aguardando as decisões abertas de Gabriel |
| 4 | Produção | Corte, regra de promoção do staging e domínios em atendaly.com (ver Bloqueios) |

Pendências do loop de limpeza ([#209](https://github.com/OGabrielcm/app-agendamentos/pull/209)): [plano de ação](docs/planejamento/plano-acao-pendencias-limpeza-2026-11-30.md), com bugs pré-existentes priorizados, itens gated e a decisão pendente sobre o código congelado de empresa.

Frente congelada pela [ADR-79](ADR.md#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge): [#97](https://github.com/OGabrielcm/app-agendamentos/pull/97). Não retomar sem pedido explícito de Gabriel. [Lista atual de PRs abertas](https://github.com/OGabrielcm/app-agendamentos/pulls?q=is%3Apr+is%3Aopen).

## Bloqueios e limites

- Runner self-hosted offline desde antes de 04/11/2026. A checagem local da [ADR-79](ADR.md#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) segue no container da sessão cloud, com a imagem `mcr.microsoft.com/dotnet/sdk:10.0` e o PostgreSQL do Testcontainers; o comando e o resultado ficam no comentário de cada PR. [Religar o runner](docs/operacao/ci-runner-self-hosted.md).
- Produção sem caminho de publicação (conferido no Railway em 05/11/2026): o projeto `app-agendamentos` tem só `api` e `Postgres`, com último deploy manual em 14/10, sem Git e sem interface desde a retirada da Vercel. Faltam o corte autorizado ([plano](docs/operacao/migracao-vercel-railway-2026-10-15.md)), a regra de promoção do staging para a produção, os domínios em atendaly.com e a configuração própria de produção. Retomar depois do domínio.
- Staging sintético: [abrir ambiente](https://app-agendamento-staging.up.railway.app). Configuração não comprova deployment ou seed publicados.
- E-mail externo: domínio atendaly.com verificado no Resend ([ADR-92](ADR.md#adr-92--remetente-subdomínio-e-transporte-provider-do-resend)); transporte `provider` integrado e desligado (`Email__Transport=local`). Textos legais 1.0 publicados em `/legal/` e exclusão de conta disponível em Contas. O envio a destinatários reais continua fechado até autorização própria de Gabriel.
- Produção, patch de produção, IA real, QA global e custo novo continuam fechados conforme [AGENTS](AGENTS.md), [ADR-79](ADR.md#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) e [operação](docs/operacao/operacao.md).
- Decisões de produto e dependências preservadas no [roadmap](docs/planejamento/roadmap-execucao-v2.md) e no [relatório da parada](docs/evidencias/relatorio-parada-obrigatoria-2026-10-17.md).

## Marcos e histórico

- Loop de limpeza sem mudança de comportamento em 30/11/2026 ([PR #209](https://github.com/OGabrielcm/app-agendamentos/pull/209), draft): CSS morto, helpers de formatação compartilhados, middleware no-store único, `AgendaClock.DayRangeUtc`, `OpaqueCursor`, builder único dos seeds de demo e hook de paginação das auditorias. Baseline e resultado final comparados na PR; bugs pré-existentes achados ficaram registrados, sem correção junto (R7).
- Frentes 3 a 7 do plano em 10/11/2026: data de pagamento da despesa ([#156](https://github.com/OGabrielcm/app-agendamentos/pull/156), [#159](https://github.com/OGabrielcm/app-agendamentos/pull/159)), teste de 30 dias do Financeiro ([#160](https://github.com/OGabrielcm/app-agendamentos/pull/160)), período livre ([#181](https://github.com/OGabrielcm/app-agendamentos/pull/181), [ADR-91](ADR.md#adr-91--período-personalizado-do-financeiro-sem-limite-de-31-dias)), assistente com confirmação ([#141](https://github.com/OGabrielcm/app-agendamentos/pull/141), [#144](https://github.com/OGabrielcm/app-agendamentos/pull/144)) e tela do chat com painel flutuante ([#182](https://github.com/OGabrielcm/app-agendamentos/pull/182)). Migrations `AddPersonalExpensePaymentPaidOn` e `AddUserCreatedAt` com data nova. Evidências nos comentários de cada PR.
- Entrada pública e autenticação em 04/11/2026: landing page ([#176](https://github.com/OGabrielcm/app-agendamentos/pull/176)), marca Atendaly ([#177](https://github.com/OGabrielcm/app-agendamentos/pull/177), [ADR-90](ADR.md#adr-90--nome-do-produto-atendaly)) e a cadeia de cadastro, verificação e recuperação ([#103](https://github.com/OGabrielcm/app-agendamentos/pull/103) → [#106](https://github.com/OGabrielcm/app-agendamentos/pull/106), [ADR-78](ADR.md#adr-78--cadastro-confirmado-e-implementação-sintética-de-autenticação)). Migrations `AddAccountMessageQueue` e `AddPendingSignup` com data nova; recursos desligados por padrão e transporte local. Evidências nos comentários de cada PR.
- Base estabilizada em 04/11/2026: testes de exceção sem dependência da hora do dia ([#164](https://github.com/OGabrielcm/app-agendamentos/pull/164)) nem da lista de migrations ([#161](https://github.com/OGabrielcm/app-agendamentos/pull/161)), e retenção de artefatos do CI ([#145](https://github.com/OGabrielcm/app-agendamentos/pull/145)).
- Plano das 2 sprints até o MVP: [avaliação e estado](docs/planejamento/avaliacao-plano-mvp-2026-10-27.md#execução-em-27102026). Integradas entre 27 e 28/10 a Agenda ([#116](https://github.com/OGabrielcm/app-agendamentos/pull/116), [#117](https://github.com/OGabrielcm/app-agendamentos/pull/117)), a remarcação direta ([#138](https://github.com/OGabrielcm/app-agendamentos/pull/138)), as ferramentas MCP de leitura ([#140](https://github.com/OGabrielcm/app-agendamentos/pull/140)), a ADR-88 ([#154](https://github.com/OGabrielcm/app-agendamentos/pull/154)) e as PRs de interface até [#173](https://github.com/OGabrielcm/app-agendamentos/pull/173).
- [QA móvel do modo profissional — PR #125](https://github.com/OGabrielcm/app-agendamentos/pull/125).
- [Ciclo pago sintético do autônomo — PR #126](https://github.com/OGabrielcm/app-agendamentos/pull/126), [ciclo sintético do gestor — PR #127](https://github.com/OGabrielcm/app-agendamentos/pull/127) e [demonstração congelada do gestor — PR #128](https://github.com/OGabrielcm/app-agendamentos/pull/128). Gabriel dispensou a revisão Codex dessas três PRs; evidências e bilhetes permanecem nas fontes.
- [Retirada da Vercel e novo domínio do staging — PR #129](https://github.com/OGabrielcm/app-agendamentos/pull/129); [decisão de hospedagem e limite do corte — ADR-81](ADR.md#adr-81--retirada-da-vercel-e-centralização-da-hospedagem-no-railway).

- [Documentação dos merges de interface, dispensa pontual da revisão #114 e ADR-80 — PR #118](https://github.com/OGabrielcm/app-agendamentos/pull/118).
- [Correção pós-merge do Financeiro e evidências — PR #119](https://github.com/OGabrielcm/app-agendamentos/pull/119).
- [Catálogo documental — PR #120](https://github.com/OGabrielcm/app-agendamentos/pull/120).
- [Marco M2/F2/A2](docs/evidencias/relatorio-parada-obrigatoria-2026-10-17.md).
- [Checkpoint integral anterior à simplificação](https://github.com/OGabrielcm/app-agendamentos/blob/1c1ca0f0f8a5a6a68644c39043e1a733dd68e4b2/PROGRESS.md).
- [Handoff #71](https://github.com/OGabrielcm/app-agendamentos/pull/71), [fila histórica #67](https://github.com/OGabrielcm/app-agendamentos/pull/67) e [mapa do vault](vault-app-agendamentos/00%20Inicio.md).

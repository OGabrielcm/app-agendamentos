# Continuidade do app-agendamentos

O estado de execução, as revisões, os SHAs, os testes e os bilhetes de passagem ficam nas PRs. Este arquivo aponta para as fontes, conforme a etapa 0 confirmada por Gabriel em 21/10/2026 no chat; registro na [PR de documentação #121](https://github.com/OGabrielcm/app-agendamentos/pull/121).

## Foco atual

Profissional autônomo: [ADR-79](ADR.md#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge), [AGENTS](AGENTS.md) e [nota de escopo](docs/produto/regras-negocio-v2.md#nota-de-escopo--21102026). [Índice das decisões](ADR.md#índice-de-decisões), [contratos e evidências](docs/README.md).

## PRs abertas e sequência

Estado em 04/11/2026, após a integração de [#164](https://github.com/OGabrielcm/app-agendamentos/pull/164), [#161](https://github.com/OGabrielcm/app-agendamentos/pull/161) e [#145](https://github.com/OGabrielcm/app-agendamentos/pull/145). Ordem combinada com Gabriel no chat:

| Ordem | Frente | Fonte de estado e próximo passo |
| --- | --- | --- |
| 1 | Data de pagamento da despesa | Proposta [#156](https://github.com/OGabrielcm/app-agendamentos/pull/156) → implementação [#159](https://github.com/OGabrielcm/app-agendamentos/pull/159); a #159 precisa decidir o `PaidOn` das despesas já pagas antes da migration ([#161](https://github.com/OGabrielcm/app-agendamentos/pull/161)) |
| 2 | Teste de 30 dias do Financeiro | [#160](https://github.com/OGabrielcm/app-agendamentos/pull/160), implementa a [ADR-88](ADR.md#adr-88--avisos-da-cota-e-teste-do-financeiro-no-plano-grátis) |
| 3 | Período personalizado livre no Financeiro | PR nova, [ADR-91](ADR.md#adr-91--período-personalizado-do-financeiro-sem-limite-de-31-dias): remover o limite de 31 dias na tela e em `/api/v2/financeiro/resumo` |
| 4 | Envio de e-mail real | atendaly.com comprado e verificado no Resend em 05/11/2026; adaptador `provider` na [#179](https://github.com/OGabrielcm/app-agendamentos/pull/179) ([ADR-92](ADR.md#adr-92--remetente-subdomínio-e-transporte-provider-do-resend)), com envio externo desligado. D-3 e D-4 decididas na [ADR-93](ADR.md#adr-93--retenção-de-90-dias-e-só-e-mails-de-conta-no-envio-externo); D-C4 em rascunho para revisão de Gabriel ([ADR-94](ADR.md#adr-94--textos-legais-por-rascunho-revisado-por-gabriel)); ligar o cadastro com dados reais exige ainda a limpeza da retenção e a aprovação dos textos ([ADR-89](ADR.md#adr-89--entrada-pública-cadastro-e-conversa-com-a-ia-no-mvp)) |
| 5 | Propostas de vários serviços, foto e planos | [#143](https://github.com/OGabrielcm/app-agendamentos/pull/143), decisão de Gabriel |
| 6 | Assistente sobre MCP | [#141](https://github.com/OGabrielcm/app-agendamentos/pull/141) → [#144](https://github.com/OGabrielcm/app-agendamentos/pull/144) → [#151](https://github.com/OGabrielcm/app-agendamentos/pull/151), aguardam Codex; IA só no staging sintético. Depois, tela de conversa e painel flutuante (ADR-89) |

Frente congelada pela [ADR-79](ADR.md#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge): [#97](https://github.com/OGabrielcm/app-agendamentos/pull/97). Não retomar sem pedido explícito de Gabriel. [Lista atual de PRs abertas](https://github.com/OGabrielcm/app-agendamentos/pulls?q=is%3Apr+is%3Aopen).

## Bloqueios e limites

- Runner self-hosted offline desde antes de 04/11/2026. A checagem local da [ADR-79](ADR.md#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) segue no container da sessão cloud, com a imagem `mcr.microsoft.com/dotnet/sdk:10.0` e o PostgreSQL do Testcontainers; o comando e o resultado ficam no comentário de cada PR. [Religar o runner](docs/operacao/ci-runner-self-hosted.md).
- Produção sem caminho de publicação (conferido no Railway em 05/11/2026): o projeto `app-agendamentos` tem só `api` e `Postgres`, com último deploy manual em 14/10, sem Git e sem interface desde a retirada da Vercel. Faltam o corte autorizado ([plano](docs/operacao/migracao-vercel-railway-2026-10-15.md)), a regra de promoção do staging para a produção, os domínios em atendaly.com e a configuração própria de produção. Retomar depois do domínio.
- Staging sintético: [abrir ambiente](https://app-agendamento-staging.up.railway.app). Configuração não comprova deployment ou seed publicados.
- E-mail externo: Resend e o domínio atendaly.com foram decididos na [ADR-89](ADR.md#adr-89--entrada-pública-cadastro-e-conversa-com-a-ia-no-mvp); domínio, SPF/DKIM/DMARC e remetente na [ADR-92](ADR.md#adr-92--remetente-subdomínio-e-transporte-provider-do-resend). D-3 (90 dias) e D-4 (só e-mails de conta) na [ADR-93](ADR.md#adr-93--retenção-de-90-dias-e-só-e-mails-de-conta-no-envio-externo). Textos legais (D-C4) em rascunho na [ADR-94](ADR.md#adr-94--textos-legais-por-rascunho-revisado-por-gabriel). O envio fica fechado até a limpeza da retenção, a aprovação dos textos e autorização própria para destinatários reais.
- Produção, patch de produção, IA real, QA global e custo novo continuam fechados conforme [AGENTS](AGENTS.md), [ADR-79](ADR.md#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) e [operação](docs/operacao/operacao.md).
- Decisões de produto e dependências preservadas no [roadmap](docs/planejamento/roadmap-execucao-v2.md) e no [relatório da parada](docs/evidencias/relatorio-parada-obrigatoria-2026-10-17.md).

## Marcos e histórico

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

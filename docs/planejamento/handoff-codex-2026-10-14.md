# Continuidade para Codex na nuvem — Orquestrador e Revisor

Checkpoint de 14/10/2026, America/Fortaleza. Gabriel pediu que o Codex na nuvem continue o trabalho de Claude Opus 5.5, cujo limite de uso está acabando. Este documento relata fontes, estado e fila. As instruções atuais do usuário prevalecem. Ele não prova a configuração do modelo nem transforma propostas em produto aprovado. O handoff anterior, com o histórico detalhado da identidade, está em [handoff Claude](handoff-claude-opus-5-5-2026-10-14.md).

## Prompt para iniciar

Assuma como Orquestrador e Revisor de `OGabrielcm/app-agendamentos`. Leia primeiro este documento na branch `docs/codex-handoff-2026-10-14`. Depois leia AGENTS, PROGRESS, ADR, as [regras v2](../produto/regras-negocio-v2.md), o [roadmap](roadmap-execucao-v2.md) e os contratos citados. Siga a fila abaixo, integrando uma PR por vez. Gabriel já autorizou revisão, correções, commits, push, PRs, merges e fechamento justificado neste repositório. Produção, custos, credenciais, dados reais e dependências de produção mantêm os limites do AGENTS. Pare antes de IA real, e-mail externo e QA global.

## Estado verificado em 14/10

| Fonte | Estado |
| --- | --- |
| main | `574255db102b21dc549de4e56b15cf8351f68f70`, merge da #66 (árvore idêntica à ponta aprovada `47637b7`). O CI pós-merge estava na fila do runner no momento deste registro: conferir o resultado. |
| #66 runner self-hosted | Integrada. ADR-64 e `docs/operacao/ci-runner-self-hosted.md` chegaram à main por ela, não por esta branch. Os 4 checks da ponta passaram no runner. |
| #64 identidade | Draft, ponta `3716167`, código igual a `63a3fcf`. Runner real integral **59/0/4**, mocks 156/156, `npm test` 26/26 e avaliador offline 3/3 em executor Linux equivalente ([comentário](https://github.com/OGabrielcm/app-agendamentos/pull/64#issuecomment-6177419780)). Backend 751 PostgreSQL/30 unitários vem do executor anterior. Ainda não tem a main nova nem CI no runner. |
| #65 regras M2/F2 | Draft sobre a #64, ponta `2bdd1d4`: compõe `3716167` por merge. Gate documental 42/42 e zero erros. |
| Contrato M2 v0.3 | Branch `docs/m2-write-contract-v03-2026-10-14`, `6126d9c`, sobre a #65. PR draft aberta junto com este handoff. Ainda não foi revisado pelo orquestrador. |
| Contrato F2 v0.2 | Branch `docs/f2-expense-contract-v02-2026-10-14`, `a8eeaac`, sobre a #65. PR draft. Não revisado. |
| Fatos de auditoria M2/F2 v0.1 | Branch `docs/m2-f2-audit-facts-contract-2026-10-14`, `b25c086`, sobre a #65. PR draft. Não revisado. |
| #58, #59, #60, #61, #62, #63 | Inalteradas desde o [handoff Claude](handoff-claude-opus-5-5-2026-10-14.md). |

Os três contratos novos editam `docs/documentation-contract.json` e `docs/README.md`: compor um por vez. Eles não editam PROGRESS/ADR; os ADRs propostos estão no corpo das PRs, e o orquestrador atribui os números.

## CI: runner self-hosted

A franquia Actions continua esgotada. A CI roda no runner `gabriel-pc-linux` (rótulo `agendamentos-ci`), um container Linux no PC do Gabriel. Ele só executa com o PC ligado e o Docker aberto. Com o PC desligado, os jobs ficam `queued`: isso não é falha do código, e verde não deve ser presumido. Um job por vez. Os workflows `ci` e `docs` exigem esse runner desde a #66. Uma branch sem a main nova ainda aponta para `ubuntu-latest` e falha por cobrança: antes de esperar checks, faça merge da main nela.

O ambiente do Codex na nuvem não alcança o runner nem o Docker do PC. Testes locais no ambiente Codex servem como evidência própria, desde que comandos, contagens e exit codes estejam registrados. Eles não substituem o check remoto exigido por AGENTS. Se o runner parar de responder, peça ao Gabriel que confira `docker ps` e `docker logs agendamentos-ci-runner` no PC, conforme o procedimento.

## Fila

1. Conferir o CI pós-merge da main `574255d`.
2. **#64**: fazer merge da main na branch (merge commit, sem force), resolvendo ADR e PROGRESS de forma append-only: ADR-61 antes do ADR-64 e PROGRESS dentro de 20 000 bytes. Esperar `verify`/`frontend`/`documentation` verdes no runner. Conferir efeitos de provedores (em 14/10: 0 webhooks, 0 deployments, 0 environments e só `github-actions` nos checks). Merge com `--match-head-commit`, depois pós-merge. Fechar a #62 como incorporada, preservando a branch do Dev.
3. **#65**: atualizar com a main, CI documental e merge.
4. Revisar os contratos M2 v0.3, F2 v0.2 e auditoria v0.1 contra as regras aprovadas (não reabrir as decisões de produto de 14/10). Pedir correções, atribuir ADRs, compor e integrar.
5. **#58 → #60 → #61** (financeiro, documentos). A #60 continua proposta. Depois recompor a **#59** com a identidade, conforme o handoff Claude, e integrar a **#63** como prova.
6. **Fase 2** (código, depois dos contratos aprovados): escrita M2, primeira despesa F2, produtores/consumidores de auditoria. Cada uma com PostgreSQL real, jornada real e `/code-review` mais `/security-review` quando tocar concorrência ou permissões.
7. **Administração**, escopo definido por Gabriel em 14/10, nesta ordem: assinatura/planos da empresa (reusar `Finance/PlanEntitlementService` e `SubscriptionPaidCycle`; cobrança e provedor reais continuam pendentes), permissões e funções do vínculo (reusar `MembershipPermissionOverrides`), painel admin global por `CanManageUsers`. Cada recorte começa por inventário de lacunas e contrato aprovado.
8. Decisões que só Gabriel toma, perguntadas quando bloquearem: F1 preço zero, correção/devolução e reconfirmação; dias de corte, cobrança e provedor da F2; M3, M4.2–4 e transferência de propriedade; retenção e exclusão.

A parada obrigatória é atingida quando M2, F2, auditoria e administração estiverem integrados com CI verde e restarem só IA real, e-mail externo, QA global e decisões listadas. Só então liberar o teste manual do Gabriel.

## Lições do executor Windows de 14/10

- **autocrlf**: o `core.autocrlf=true` global gera CRLF. Isso quebra o Prettier (112 avisos falsos), os digests dos snapshots documentais e o tamanho dos entrypoints. Validar só em cópia LF. No Linux da nuvem isso não ocorre.
- **TEMP curto**: no Windows, o TEMP curto `GABRIE~1` faz 7 testes do validador documental falharem. Não é defeito.
- **Docker-in-Docker**: exige volume dedicado em `/var/lib/docker`. Sem ele, a extração de imagem falha com `failed to convert whiteout file`.
- **Filtro RTK**: o filtro RTK do PC pode mostrar o segundo pai em `git log`. Decidir ponteiros lendo `.git/refs`.

## Limites

Sem worktrees, reset, force-push ou descarte de trabalho alheio. Commits em inglês. Sem comentários novos em código nem dependências de produção sem autorização. Não expor tokens, manifestos QA, dumps ou dados reais. Não inventar CI verde, publicação ou estado de agentes. As sessões Claude auxiliares de 14/10 não continuam: o trabalho delas está nas branches acima.

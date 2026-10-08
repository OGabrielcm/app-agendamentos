# Entrega Dev #03 — auditoria profissional temporal

07/10/2026. [PR #51](https://github.com/OGabrielcm/app-agendamentos/pull/51), branch `feat/cloud-auditoria-profissional-2026-10-07`. Base buscada `f56c94dafd2b0c6ad6466cf32d6d6f5c2df5e8b8`; contrato cedo `dea96b0c529dc351a9e44757345d0bf516efa387`. #42 integrada em `e87bdaa337eed71342d9615d0720722a65787ebd`, #44 integrada em f56c94d, fonte final `b9cb16d8821fa6a90a9cd0211bddc67ac6a77c4f`. CI pós-merge `37614417598` verify/frontend aprovados conferidos por consulta remota. Não se usa HOLD histórico de merge como bloqueio atual; publicação/schema de produção continuam HOLD próprio, sem consulta/execução de produção nesta frente.

## Resultado e contratos

[Contrato v1/matriz](../contratos/auditoria/contrato-auditoria-profissional-2026-10-07.md): endpoint e painel funcionais de consulta parcial por titular/empresa/raiz atual. Convites/alterações e criação de atendimento ancorada no snapshot imutável, inclusive ação de terceiro; autoria própria em recurso alheio não entra. A→B→A conserva criação original; transferências sem raiz temporal própria ficam excluídas, sem alegar histórico completo. Saída retira acesso; reentrada nova raiz; Atendente/dono sem atuação profissional não recebem a consulta.

DTO explícito sem valores financeiros, motivos, contatos, corpos de mensagens ou identidade de terceiros. Snapshot RR/READ ONLY e revalidação final de credencial/vínculo/papel/raiz; no-store em sucesso/erros; cursor limitado/contextual. Sem novo schema, migration, produtor ou dependência. Financeiro é consumido da main integrada apenas como prova de associação; não abre exportação/dashboard/recebimento nem aplica migration de produção.

Contratos lidos: privacidade v1 (#37/706fd355), auditoria particular v1 (#39/dec0c027), exportação empresarial v1 (#45/9dce9c8), financeiro v0.2 (#42/e87bdaa), termos/snapshot v1 (#44/f56c94d), protocolo/checkpoint da main efetiva. Notificações/fixtures corrigidas preservadas. Conexões compartilhadas em commit próprio: Program DI/middleware, CompaniesPage painel e auditLabels; sem DbContext/model snapshot/migrations. Branches/worktrees anteriores preservadas; nenhuma nova worktree, reset, force-push ou merge.

## Evidência observada

Baseline f56c94d: Release zero warnings/erros, 494 PostgreSQL e 30 unitários, 25 Node, todos aprovados. Logs/TRXs em `work/qa/professional-audit/baseline/`.

Implementação focada final: 71 HTTP/PostgreSQL aprovados, zero falhas/skips, `backend-focused-reviewed.log` e `final/professional-audit-focused.trx`. Casos incluem produtores HTTP reais, A→B→A, duas empresas/pessoas, reentrada/papel/grants, legado/enum/ref/cursor/tempos inválidos, empates/paginação e mutações de credencial/vínculo/raiz após snapshot. O observador SQL confirma RR/READ ONLY em ambas conexões, apenas SELECT/SET e inventário integral idêntico.

UI focada após review: 23 Chromium simulados aprovados (15 novos e oito existentes do dono), sem retries, `mock-focused-after400-rename.log`. Duas jornadas reais desktop/mobile com API/PostgreSQL aprovadas pelo runner isolado integrado: summary `work/qa/ui-real-isolated/20261007T133846Z-147a7815/summary.json`, sem retries/skips/flaky/notRun. Fontes posteriores alteraram somente validação de renovação impossível e tratamento/etiqueta UI; gate completo final em andamento.

Review independente configurado GPT-6.1 Sol/Ultra: dois achados corrigidos — cursor HTTP400 após reentrada limpa página antiga e renovação posterior à decisão retorna409. Regressões reais/simuladas adicionadas; revisão final sem bugs confirmados pendentes. O identificador efetivo do modelo raiz não está exposto; somente opções das ferramentas de colaboração são verificáveis. Nenhuma inferência IA do produto executada.

Falhas iniciais preservadas: fixture de reentrada encontrou conflito real de reserva futura; corrigiu somente preparação resolvendo o atendimento antes de aceitar novo acordo. Gate Python primeiro sem SDK no PATH, depois cache NuGet somente leitura; repetir após corrigir ambiente aprovou 12 testes com restauração sintética. Formatter/Prettier encontraram apenas estilo novo, corrigido. Primeiro gate mock completo: 108 aprovados/três falhos (colisão de rótulo com painel do dono, corrigida sem mudar assertions existentes; dois timeouts de navegação antigos sem causa conclusiva). Runner sandbox recusou leitura `/proc` mesmo com permissão adicional; execução fora desse isolamento manteve guard de processo e passou. Não ocultar essas tentativas com retries ou contagens somadas.

## Entrega e retomada

Gates finais completos, SHA de fonte/conexões, CI remota e comentários finais serão registrados após conclusão. Consultar comentários gerais/reviews/linhas da #51 antes/depois de cada push. Nenhum comentário sozinho retoma chat inativo. Merge/fechamento somente pelo orquestrador. IA real, e-mail externo, QA global e publicação continuam para fechamento coordenado.

Próximo recorte: revisar contrato para produtores temporais de propostas/transferências antes de novos metadados; somente após publicar esta consulta e consumir feedback, preparar contrato futuro de transferência de propriedade. Execução destrutiva aguarda resolução da agenda, retenção por finalidade e backups; Unknown não vira dívida zero.

## Gate completo final — fonte publicada ccf09c2

Fonte `ec48398bc113684da12257eea54e49493c02379f`; conexões compartilhadas `ccf09c2870ffc7d4d6d2c34357f1855eda32cdc6`. Main novamente buscada: f56c94d, sem mudança de base, merge/rebase/reset/force-push. [Manifesto sanitizado com contagens e SHA256 dos artefatos primários](auditoria-profissional-2026-10-07.json).

Gates locais aprovados: restore locked, Release zero warnings/erros, formatter completo, modelo EF sem drift e publish **somente local**; 565 PostgreSQL +30 unitários; 12 Python incluindo backup/restore sintético; 25 Node +três avaliador IA sintético; frontend Prettier/build; 112 mocks e 53 jornadas reais, quatro skips condicionais existentes, zero falhas/flaky/notRun finais. Os 71 focados fazem parte dos 565; as duas jornadas novas fazem parte das 53, sem somar repetições. QA real final executou 29 arquivos pelo runner isolado, summary `work/qa/ui-real-isolated/20261007T134230Z-01e5bd62/summary.json`; capturas reais desktop/mobile em seu grupo `25-professional-audit-spec-ts` foram inspecionadas.

O segundo gate mock completo teve 109 aprovados/três falhos: bootstrap antigo com tela vazia; dois diagnósticos primários registraram `env.mjs`/`ERR_NETWORK_CHANGED`, sem chamadas à API ou erro JS. Arquivos preservados em `work/qa/professional-audit/mocked-gate-failed-preserved/`. Após terminar as operações Docker, nova execução única completa da mesma fonte passou 112/112 em 2,1min, zero retries/flaky; JSON/log `final/mocks-stable.*`. Não modificar assertions/timeouts/limiter nem atribuir esses passes à tentativa falha. Retorno anterior do formatter com include não aplicou estilo; formatter do projeto/verify completo corrigiu somente o novo arquivo de testes, sem drift de runtime.

Review independente final de código/segurança e documentos sem bugs confirmados pendentes; caso dedicado de HTTP400/reentrada e negative de renovação após decisão conferidos. Produtores/tabelas/migrations/notificações/fixtures anteriores têm diff vazio. Consultas remotas da PR após pushes não trouxeram pedido técnico externo até a última consulta; CI `37631298377` ainda em andamento ao gerar este registro. Resultado final será registrado em nova consulta; aprovação local não é CI.

[Contrato futuro de propriedade v1](../propostas/contrato-transferencia-propriedade-2026-10-07.md) preparado **após** publicação da consulta/consumo dos comentários, revisto independentemente contra regras §13–14; nenhuma implementação. Diferencia dívida vencida/Unknown/ausência comprovada, assinatura encerrada e instrumento antes da renovação. O [apêndice de producers M2/F1](../contratos/auditoria/contrato-auditoria-profissional-2026-10-07.md) exige contrato/PR revistos antes de metadados novos; não consome branches não revisadas.

## CI final conferida — 07/10/2026, 14:02 UTC

[CI 37631298377](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37631298377) integral **aprovada**: verify `112825951681`, frontend `112825951397`. Logs primários obtidos pelo conector e preservados em `final/ci-verify-primary.log`/`ci-frontend-primary.log`, hashes no manifesto. Conferidos nos logs: 565 PostgreSQL/30 unitários/12 Python, 25 Node/três avaliador sintético, 112 mocks, 53 reais/quatro skips condicionais, zero falhas/flaky/notRun. Não somar locais/remotos ou recortes sobrepostos.

Ambos jobs executaram `57739e4daee1ec74613d3e005ae1b4b87b49c0fe`, parents main f56c94d + fonte ccf09c2. Fetch real de `refs/pull/51/merge` comprovou árvore `91f35241afb3aa267cbb1233988fc2d9f9cf5eff`, igual à árvore da fonte ccf09c2. O fechamento seguinte muda somente docs/manifesto/contrato futuro; nenhum input executável do workflow mudou, conferido por diff. Paths documentais não acionam novo CI e não representam novo teste de código.

QA próprio `work/ui-qa-professional-audit` encerrado após guards de PID/executável/grupo e identidade do container; somente API/UI/container próprios parados. Banco/container e artefatos preservados; confirmação sanitizada `final/qa-stop.json`. Não reutilizar manifesto parado sem guard/retomada explícita; criar nova sessão isolada para futuros testes.

Ponto seguro de entrega: consulta funcional parcial, revisão independente e todos gates obrigatórios aprovados; PR em rascunho para revisão/composição do orquestrador, **sem merge, publicação ou migration de produção**. Retomar lendo main efetiva, contratos e todos comentários/reviews/linhas da #51; aplicar ajustes técnicos autorizados e renovar apenas checks afetados. Transferências/propostas históricas aguardam prova temporal/contrato de producer revisado; propriedade tem contrato v1 preparado, sem execução. Preservação mínima não reabre consulta empresarial após saída; Unknown não significa dívida zero. IA real/e-mail externo/QA global permanecem no fechamento coordenado.

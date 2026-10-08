# Revisão da auditoria profissional — orquestrador, 07/10/2026

A PR #51 foi revisada no HEAD `585e9d6c213186cbe89ed4a8d64c80f1b40396cd`, sobre a main `f56c94dafd2b0c6ad6466cf32d6d6f5c2df5e8b8`. A API confirmou #42/#44 integradas; estados antigos de MERGE HOLD não são o gate atual. A autorização vigente permite ao orquestrador corrigir integrações e efetuar merges neste repositório. As três tasks externas foram preservadas; esta revisão auxiliar não as substitui nem comprova que estejam ativas.

## Achado, correção e prova

A consulta recusava uma cadeia válida de raiz mais 128 alterações aceitas, com HTTP 409 `AUDITORIA_DADOS_INCONSISTENTES`. O produtor permite as alterações e o contrato v1 não estabelece esse teto. O commit `190fbe8897e2a4908d7d301a1ef96f1573bf4a02` remove somente o limite arbitrário; conjunto visitado, rejeição de ciclos, referências e validações temporais permanecem. Não há alteração de schema, producer, finalidade, autorização, dependência ou contrato de produto.

Regressão HTTP/PostgreSQL real: a consulta com 128 convites passa; com 129, o teste novo falhou antes da correção. Após a correção, toda a classe passou **72/72**, sem falhas ou skips, incluindo ciclos, referências inconsistentes, revogação, reentrada, cursor e raiz. A regressão pagina 258 fatos em três páginas, sem duplicação. Baseline anterior da classe: 71/71; são execuções distintas, não contagens somadas.

As **duas jornadas reais desktop/celular** passaram com a API corrigida, PostgreSQL isolado e runner #47, zero retries/falhas/skips/flaky/notRun. Summary local: `work/qa/ui-real-isolated/20261007T143402Z-1d2ac68e/summary.json`. Release, frontend build/Prettier, formato C# afetado e diff-check passaram. Logs/TRXs privados ficam em `work/orchestrator-20261007/pr51-fix/`, fora do Git.

## Fonte, CI e composição

A CI anterior `37634234280` passou no HEAD 585e9d6: 565 PostgreSQL/30 unitários, 12 Python, 112 mocks e 53 jornadas reais; quatro skips condicionais existentes separados. Logs primários e commit de checkout `2dbb30a5aeaa8ca238c820535d1d2bfecf641b90` conferidos; sua árvore é idêntica à candidata. Esse resultado pertence à fonte anterior e não aprova automaticamente a correção. A nova ponta precisa de CI própria, rechecagem de HEAD e confirmação de CI pós-merge.

Revisão independente não encontrou outros bugs confirmados em autorização atual, raiz temporal, A→B→A, RR/READ ONLY, credencial, whitelist/paginação, projeção privada ou UI. Auxiliares configurados explicitamente em `gpt-6.1-sol` / `ultra`; a identidade interna do modelo raiz não foi inferida. O GitHub não permite review formal da própria PR pela identidade autenticada; achado e resultado são registrados como comentários vinculados ao SHA.

Os novos producers M2/F1 não estão incorporados à whitelist operacional. A #49 é readonly; a #50 tem finalidade financeira própria. Ao compor, preservar todas inscrições DI/middleware e documentos, sem aceitar arquivos/snapshots inteiros mecanicamente. A cobertura permanece parcial e saída continua encerrando acesso empresarial.

## Acesso e produção

Neste ambiente, configuração observada e rascunho indicam `unrestricted`; Git e API do repositório/PRs/CI funcionaram com a autenticação existente. Scripts salvos e demais campos foram preservados; nenhum token foi exibido ou solicitado. O conflito `stale_base` do handoff pertence ao ambiente anterior.

As revisões finais #42/#44 documentam ausência de acionamento Git nas instalações consultadas e HOLD de publicação/schema. Esses registros são datados, não uma nova inspeção de produção. O workflow atual executa CI sem deploy. A autenticação deste ambiente não autorizou a leitura de hooks/deployments pela API; não se inventa seu estado atual. Nenhuma migration, configuração ou publicação manual de produção foi executada. Integração, CI e publicação são estados distintos.

## Integração e CI pós-merge — 07/10/2026

Fonte revisada `1d09110221f0238b5e1ff595d659377ff9c588b9`, integrada em `c078a1391c45c2ea4ddda9c20bd0aa77e61b5b67`. CI exata [PR 37638178050](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37638178050) aprovada; push da mesma ponta também aprovado. Checkout sintético `6287f0bfea4bed6c29978a8f53088dbcc16667d3`, árvore `a94407b73c069be0873dab83fbc326b100da11aa` idêntica à fonte e à main integrada. Pós-merge [37640803876](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37640803876) aprovada, logs primários conferidos. Contagens primárias da CI exata: **566 PostgreSQL/30 unitários, 112 mocks, 53 reais/quatro skips existentes**, sem falhas/flaky/não executados; 12 Python, 25 Node e EF sem drift aprovados. Nos pós-merges já aprovados, checkout efetivo é o próprio SHA da main e as contagens foram confirmadas novamente; recortes não são somados. [Checkpoint de integração](../planejamento/checkpoint-orquestracao-2026-10-05.md) reúne as três frentes, configuração, QA e pendências. Branch/histórico preservados; nenhuma publicação/migration manual de produção. Os checkpoints anteriores conservam seus estados datados.

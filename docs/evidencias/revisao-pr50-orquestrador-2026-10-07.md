# Revisão F1 — orquestrador, 07/10/2026

Fonte revisada: PR #50, HEAD `d166b0a9c759ce81e8d224d72163e8a06e5b61b0`, contrato F1 v1.2, main `f56c94d` com #42/#44 integradas. As tasks externas e suas branches foram preservadas. O orquestrador corrigiu somente a recuperação de erro do painel de recebimentos; não implementou devolução, despesas, preço zero, repasses ou regras novas.

## Rejeição definitiva e resultado incerto

Um POST com rejeição definitiva `RECEIPT_EXPECTATION_MISMATCH/409` era guardado como incerto. Renomear o cliente após a prévia deixa o comando sem persistência; a reconciliação NotFound consulta prévia com hash diferente e a pendência bloqueava todos os recebimentos do ator, inclusive após reload.

O commit `bd8957bb490c3a5d81db821879664023f76f1712` limpa somente a primeira tentativa comprovadamente rejeitada (`ApiError.uncertain=false`, sem comando incerto anterior), fecha a prévia obsoleta e exige nova consulta/confirmação explícita com chave nova. Rede, 5xx, resposta ilegível e rejeição de reenvio de comando anteriormente incerto continuam preservando a chave e o bloqueio até reconciliação segura. Valor, recebedor, expectativas, contexto e idempotência continuam sendo validados no servidor.

Regressão: o novo caso de 409 por renomeação falhou antes pela chave indevidamente conservada; após a correção, o arquivo financeiro inteiro passou **22/22**, sem retries/falhas. Inclui recuperação após reload e os guards existentes para rede/5xx/resposta inválida/hash alterado/resposta atrasada. Logs anteriores e finais preservados em `work/orchestrator-20261007/pr50-before.log` e `pr50-after.log`; não somar execuções.

Release, frontend typecheck/build/Prettier, 25 Node e diff-check passaram. As **duas jornadas reais selecionadas** do arquivo `finance-manual-receipts-real.spec.ts` passaram em PostgreSQL/API isolados, desktop/celular, zero falhas/skips/flaky/notRun. Summary: `work/qa/ui-real-isolated/20261007T144115Z-653dc4bc/summary.json`. Relatos locais antigos de oito jornadas pertencem às execuções do Dev; o orquestrador atribui a si somente essas duas executadas e verificadas.

## Revisão, schema e composição

A inspeção independente não encontrou outros bugs concretos em preço capturado/proveniência, Unknown, autoria/delegação financeira exata, direitos, revogação concorrente, locks, replay, evento/auditoria atômicos ou migration. Auxiliares foram configurados explicitamente em `gpt-6.1-sol` / `ultra`, sem inferir a identidade interna da raiz. O GitHub recusou review formal da própria PR pela identidade autenticada; achado/correção são registrados por comentário com SHA e evidência.

CI anterior `37634103231` aprovada no HEAD d166b0a, logs primários conferidos: 567 PostgreSQL/30 unitários, 12 Python, 118 mocks, 53 jornadas reais e quatro skips condicionais separados. Checkout sintético `58568b73de3e60e6393a881e2e9f12376862aca8` tem árvore idêntica à fonte. A correção exige nova CI exata, rechecagem do HEAD e CI pós-merge; resultados anteriores não são automaticamente transferidos.

A migration aditiva `20261007133522_AddManualBookingReceipts` e o model snapshot da fonte revisada foram preservados; a correção não muda schema. A base tem 27 migrations e F1 acrescenta a 28ª; o QA novo migrou somente seu banco sintético. Composição com a #51 precisa preservar suas inscrições DI/middleware e consulta operacional, que exclui recebimentos. M2 readonly não produz eventos. Whitelist/producers temporais novos continuam exigindo contrato próprio. Não substituir snapshots ou arquivos compartilhados inteiros mecanicamente.

## Continuidade e limites

Nova CI/integração ainda pendentes neste registro. Contrato positivo F1 permanece distinto de atendimento concluído, dívida, cálculo ou liquidação externa. Preço zero, correção/devolução e F2 conservam seus recortes/decisões. Registros antigos de MERGE HOLD de #42/#44 são históricos; publicação/schema seguem separados conforme revisões finais datadas. Nenhuma migration/deploy de produção, alteração de credenciais, custo, dependência de produção ou dado real foi realizada.

## Composição com a main da auditoria

A main `c078a1391c45c2ea4ddda9c20bd0aa77e61b5b67` integra a #51/`1d09110` após CI `37638178050` aprovada; CI pós-merge `37640803876` ainda em execução neste checkpoint. Merge local normal preserva as duas inscrições e middleware em Program.cs, toda a implementação/testes da auditoria e o schema financeiro da fonte a331991. Seis conflitos exclusivamente documentais foram compostos preservando ambas as frentes e o histórico. ADR-58 continua sendo auditoria; F1 passa a ADR-59 com referência da entrega atualizada. Nenhum snapshot/migration foi substituído e nenhum consumer temporal de recebimentos foi acrescentado. A composição exige build/format/drift e nova CI integral na ponta publicada antes do merge.

Gates locais da composição: Release aprovado com zero warnings/errors; dotnet format integral e migrations has-pending-model-changes aprovados. Logs `pr50-compose-build.log`, `pr50-compose-format.log`, `pr50-compose-drift.log` em `work/orchestrator-20261007`. Schema e serviço financeiro idênticos a a331991; serviço/controller/cache e whitelist da auditoria idênticos a c078. Inspeção auxiliar readonly confirmou composição e YAML, e a referência F1 em ARCHITECTURE foi corrigida para ADR-59. CI exata da ponta composta ainda pendente.

## Integração e CI pós-merge — 07/10/2026

Fonte revisada `b6d3f87bbf3bf6d5fdbf8f5a346e657b6a4ac3d0`, integrada em `3007222d32818d74f6fde9dac500005ead930465`. CI exata [PR 37642084343](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37642084343) aprovada; push da mesma ponta também aprovado. Checkout sintético `6eb1d89515f01f6219ebe76821e7ade89f626ade`, árvore `d68c45f777ca1be476c7089d6a0ce9e190a21665` idêntica à fonte e à main integrada. Pós-merge [37643388744](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37643388744) aprovada, logs primários conferidos. Contagens primárias da CI exata: **639 PostgreSQL/30 unitários, 134 mocks, 55 reais/quatro skips existentes**, sem falhas/flaky/não executados; 12 Python, 25 Node e EF sem drift aprovados. Nos pós-merges já aprovados, checkout efetivo é o próprio SHA da main e as contagens foram confirmadas novamente; recortes não são somados. [Checkpoint de integração](../planejamento/checkpoint-orquestracao-2026-10-05.md) reúne as três frentes, configuração, QA e pendências. Branch/histórico preservados; nenhuma publicação/migration manual de produção. Os checkpoints anteriores conservam seus estados datados.

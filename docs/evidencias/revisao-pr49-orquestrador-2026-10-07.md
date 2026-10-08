# Revisão da PR #49 — orquestrador — 07/10/2026

A prévia M2 continua somente leitura. A revisão da fonte inicial `682b6a1f3bdd16ed0d349ac1e7ee69643bfeed3b` encontrou uma corrida de atualização do acordo e uma colisão do botão de opções com a jornada existente do calendário. Ambas tiveram correções locais e evidência de antes/depois; o responsável publicou depois uma correção própria mais completa. Este checkpoint distingue essas fontes e não declara a CI da composição aprovada.

## Fontes e composição

Base inicial `f56c94dafd2b0c6ad6466cf32d6d6f5c2df5e8b8`, com fundação financeira #42, termos/capturas #44, catálogo #46 e séries #41 integrados. Correção local do acordo: `ea2671543c59b50192df508424a4265f4c62c76a`; label M2: `29ae1c1f7f649d7c4db9581608d9a9c2b67c3d1a`.

Nova fonte remota do Dev #01: `ddb169b5488043acfc7e1f948f081eb087f81468`, formada por seletor exato em `d70bfbb3a28e131e2fba2e1652de2ff86963f583`, validação mais completa em `dddac3133c2083299bebec2a76eb9677cbc96ff4` e documentação/M3 proposto em `ddb169b`. A revisão do delta não encontrou novo bloqueador de código. A incorporação usa merge normal para preservar o trabalho publicado pelo responsável.

Na resolução dos dois conflitos, o serviço backend M2 ficou idêntico ao remoto `ddb169b`: somente `CurrentAgreementAsync`, com suas duas chamadas, sem helper ou SELECT redundante da correção local. O arquivo de testes conserva os dois casos locais, os quatro remotos e ambos os gatilhos determinísticos; o recorte composto tem **105 casos aprovados**, zero falhas/skips, no gate da nova composição. Mantêm-se a label M2 `Recarregar opções da exceção` e o seletor exato publicado pelo autor; nenhuma assertion, retry ou timeout foi afrouxado. SHA final, CI renovada e integração ainda precisam de registro próprio.

## Achados corrigidos e evidência

**P2 — acordo antigo durante a revalidação final.** A emenda semanal conserva a raiz financeira. Antes da correção, o leitor materializava o vínculo antigo, o resolvedor relia o vínculo novo e o DTO ainda usava o convite antigo; dados iguais no restante permitiam HTTP 200 com acordo desatualizado. A validação corrente exige vínculo/profissional/conta atuais, o mesmo ponteiro de convite materializado e convite `Accepted` da mesma empresa/profissional. Falha na releitura final retorna `PREVIA_EXCECAO_DESATUALIZADA`, sem o DTO antigo.

A regressão local aceita uma emenda real entre a materialização do vínculo e a releitura pelo resolvedor, nos endpoints de opções e prévia, preservando a raiz. O interceptor seleciona a query final sem transação por tabela e parâmetro do ID do vínculo; SQL observado, snapshot RR/READ ONLY, contexto final distinto, privacidade e inventário são obrigatórios. O delta remoto adiciona os casos de troca de espaço na mesma janela e referência corrompida para convite `Superseded`.

| Evidência local conferida | Resultado | Limite |
| --- | --- | --- |
| `work/orchestrator-20261007/pr49-fix/before.trx` | 2 executados, 2 falhos, zero skips; HTTP 200 em vez de 409 nos dois endpoints | Fonte original com somente as novas regressões; não é a suíte inteira |
| `work/orchestrator-20261007/pr49-fix/after.trx` | 101 executados/aprovados, zero falhas/skips | Recorte M2 local após `ea26715`; anterior à composição com `ddb169b` |
| `work/qa/ui-real-isolated/20261007T145204Z-262de944/summary.json` | 5 aprovados, zero falhas/skips/flaky/não executados, retry 0 | Fonte local com as duas correções; anterior à composição remota |

Os cinco testes de interface são exatamente os **dois M2 com API/PostgreSQL reais em 1440/390px** e os **três de `contexts.spec.ts`**: consulta/cancelamento pelo link, link individual/WhatsApp manual e separação dos contextos/calendário. Os contextos existentes combinam APIs reais e rotas mocked próprias; a execução pelo runner real não transforma todos os trechos em chamadas reais. Relatórios por grupo conferidos no diretório do summary; os recortes sobrepostos não são somados.

**CI frontend — colisão de nome acessível.** Na fonte `682b6a1`, runs de PR `37635759516` e push `37635752940` falharam no frontend; `verify` passou. O artefato primário de `contexts.spec.ts:819` identifica strict mode: `Atualizar` encontra o botão do calendário e `Atualizar opções da exceção` do novo painel. Relatório original: 52 aprovados/uma falha/quatro skips condicionais no runner isolado; no grupo afetado, dois aprovados/uma falha, retry 0. Screenshot/snapshot conferidos mostram calendário normal, sem evidência de falha de bootstrap/rede. A label local foi distinguida e a jornada antiga passou sem alterar seu seletor naquele gate; o autor depois apertou o seletor para nome exato. Os logs falhos permanecem preservados em `work/orchestrator-20261007/pr49-ci-artifacts/`.

## Documentação e limites

O ADR M2 da branch usa inicialmente o número 58, já ocupado pela #51 integrada. Na composição, identificar M2 como **ADR-60**, preservando as decisões 58/59 existentes e atualizando somente o heading M2 em `ADR.md` e texto/âncora do link M2 em `ARCHITECTURE.md`. As duas notas do vault conferidas nas fontes `29ae1c1`, `ddb169b` e main `c078a1391c45c2ea4ddda9c20bd0aa77e61b5b67` começam com frontmatter válido. Novos checkpoints devem permanecer depois do fechamento YAML; nenhum reparo de fonte M2 é necessário.

A API/painel não registra proposta, aceite, reserva, hold, aviso ou auditoria e não altera acordo, catálogo, preço capturado ou snapshot financeiro. `canPrepareException` permanece consultivo, `reservationCreated=false` e os dois aceites seguem necessários/não recebidos. Valores, versão financeira e condição de ausência não são expostos por `AgendaGerir`; conflitos de outros contextos são genéricos. A escrita M2 continua condicionada à revisão e às decisões de expiração, desistência após um aceite e eventual hold; não herda as 24 horas de outro fluxo.

O novo [contrato M3 v0.1](../propostas/contrato-m3-ausencias-2026-10-07.md) é proposta documental, sem implementação de ausência, aprovação ou bloqueio. Known da condição de ausência é distinto de Known monetário, inclusive no legado; este contrato não implementa nem aprova decisões pendentes. M4 conserva as decisões do seu plano; G2.2 permanece readonly e G3 inteiro não é declarado concluído. Produção, publicação e migrations permanecem fora desta revisão.

## Gate pendente deste checkpoint

As correções locais verificadas não aprovam automaticamente a ponta externa `ddb169b` ou a composição final. Exigir os checks da ponta exata depois da composição das frentes, consultar novamente reviews/comentários e CI renovada e registrar o resultado/merge efetivo. Nenhum deploy, migration de produção, custo, credencial ou configuração de provedor foi alterado por esta revisão.

## Gate da composição remota

A nova execução M2 aprovou **105/105 PostgreSQL**, zero falhas/skips; conserva os dois casos locais e os quatro novos casos remotos. TRX `work/orchestrator-20261007/pr49-remote-compose/_5ffbe02d307a_2026-10-07_15_07_17_net10.0.trx`, build Release com zero warnings/errors e frontend build/Prettier aprovados. As **cinco jornadas selecionadas** (dois M2 + três contextos) passaram novamente na composição, zero falhas/skips/flaky/não executados, summary `work/qa/ui-real-isolated/20261007T150752Z-429c1734/summary.json`. Serviço backend M2 idêntico a ddb169b; teste composto adiciona os dois casos locais sem remover os do autor. Não somar esta execução aos gates sobrepostos anteriores. CI final e composição com a main financeira continuam pendentes.

Formatação C# dos dois arquivos compostos aprovada; `git diff --check` sem erros. Logs da composição remota em `work/orchestrator-20261007/pr49-remote-compose-*`.

## Composição com a main financeira efetiva

Após #51/c078 e sua CI pós-merge 37640803876 aprovada, a #50/b6d3f87 foi integrada em `3007222d32818d74f6fde9dac500005ead930465`, CI exata 37642084343 aprovada: 639 PostgreSQL/30 unitários, 134 mocks e 55 jornadas reais/quatro skips condicionais. Checkout sintético 6eb1d89515f01f6219ebe76821e7ade89f626ade tem árvore idêntica à fonte revisada. CI pós-merge 37643388744 em execução neste checkpoint.

A #49 incorpora essa main por merge normal. Program preserva auditoria, serviço de recebimentos e suas políticas de cache, além da prévia M2. Migration `20261007133522_AddManualBookingReceipts` e model snapshot financeiros não são alterados por M2; nenhum schema próprio M2/auditoria. Sete conflitos documentais foram compostos aditivamente. Auditoria permanece ADR-58, F1 ADR-59, M2 passa a ADR-60 com seu link arquitetural atualizado. Entregas/contratos propostos e trabalho externo preservados; nenhum fato F1 é incluído por inferência na whitelist profissional. Build/format/drift e nova CI integral da ponta composta são necessários antes do merge; a CI pós-merge F1 precisa terminar aprovada.

Gates locais da composição com main300: build Release zero warnings/errors, dotnet format integral, EF sem drift e frontend build/Prettier aprovados; logs `pr49-main-compose-*` em `work/orchestrator-20261007`. Inspeção auxiliar readonly confirmou 28 migrations/model snapshot financeiros idênticos à main300, serviço backend M2 idêntico a ddb169b e auditoria/resolvedor financeiro preservados. Nenhum achado funcional de integração. CI exata final ainda necessária.

O Dev publicou ainda `8192c8d888efcfca005bcdc6ba6eeb99e4059c84` durante a composição. Delta contra ddb169b limitado a AGENTS.md, PROGRESS.md e entrega M2, com evidências finais e retomada; incorporado por merge normal sem conflitos. Inputs executáveis permanecem os mesmos da composição f0eb392, portanto os gates locais acima continuam atribuídos a esses inputs. A nova ponta composta exige sua própria CI antes do merge; relatos anteriores de 597/103 do Dev não são somados aos 105 locais nem aos gates das outras frentes.

## Integração e CI pós-merge — 07/10/2026

Fonte revisada `bc302d76f7ad6d99854324593462dd9436ead7b7`, integrada em `a06938567466d0b11daa0e560e58a12a7cb123eb`. CI exata [PR 37643969557](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37643969557) aprovada; push da mesma ponta também aprovado. Checkout sintético `d30523c3fbb92a34f69b7ed146bda01a8e9dd26a`, árvore `71b1fa4fce7b327000975324d2b71291ceafc9eb` idêntica à fonte e à main integrada. Pós-merge [37646462722](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37646462722) aprovado na tentativa 2 às 16:21:25 UTC, checkout da própria main a069385 confirmado. Contagens primárias da CI exata: **744 PostgreSQL/30 unitários, 150 mocks, 57 reais/quatro skips existentes**, sem falhas/flaky/não executados; 12 Python, 25 Node e EF sem drift aprovados. Nos pós-merges já aprovados, checkout efetivo é o próprio SHA da main e as contagens foram confirmadas novamente; recortes não são somados. [Checkpoint de integração](../planejamento/checkpoint-orquestracao-2026-10-05.md) reúne as três frentes, configuração, QA e pendências. Branch/histórico preservados; nenhuma publicação/migration manual de produção. Os checkpoints anteriores conservam seus estados datados.

A tentativa 1 do pós-merge `37646462722` teve verify aprovado (744 PostgreSQL/30 unitários, 12 Python e EF sem drift), mas frontend cancelado pelo limite global do job de 20 minutos; instalação do Chromium consumiu 4m30. Os 150 mocks passaram e o log parcial tinha 48 jornadas aprovadas/quatro skips, sem resumo final do runner: esse resultado não aprova a execução inteira. A tentativa 2 reexecutou somente frontend sobre a mesma main a069385 e terminou success: **150 mocks/57 jornadas reais/quatro skips existentes**, `exitCode=0`, zero unexpected/flaky e `notRun=[]`, sem alteração de código/assertions/retries/timeouts de teste. Verify original foi preservado (não reexecutado); os dois registros têm checkout a069385. Logs primários separados: `work/orchestrator-20261007/main49-verify.log` e `work/orchestrator-20261007/ci-37646462722-attempt2.log`; nenhuma contagem parcial é somada. O gate pós-merge completo está confirmado.

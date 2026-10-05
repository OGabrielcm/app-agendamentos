# Entrega G3 — catálogo histórico e snapshots — 05/10/2026

Branch `feat/cloud-agenda-g3-catalog-2026-10-05`, base `3278a454ea9ff4697d19d16b86faa011a02bb3a9`. Contrato antes do código publicado em `4695183cff6de8bba0c1cd6c9aa9c6f9933886d7`. Fonte de aplicação/testes verificada localmente: `7ba4f1c1c031bd058b5273d35674191f0ebca441`; consolidação documental posterior não altera esses fontes. Push/PR e CI da ponta documental ficam registrados na resposta de entrega e na própria PR, sem presumir integração ou publicação de produção.

## Resultado e limites

Correção restrita à elegibilidade de edição em `ContextServiceService.cs`: proprietário histórico de serviço `PorProfissional` que aceita retorno como atendente sem `CatalogoGerir` recebe `canEdit:false` em lista/detalhe e PUT 404. Profissional ativo continua editando seus serviços; proprietário da empresa e concessão explícita mantêm os direitos anteriores. Não altera papéis, concessões, vínculos, esquema, contratos de convite ou rotas.

O lifecycle conserva os snapshots combinados de nome, preço e duração de confirmados e terminais após edição/inativação do catálogo. Propostas para o mesmo profissional usam os dados da reserva, mantêm o original até aceite individual revalidado e não abrem remarcação direta. Transferência centralizada continua exigindo serviço ativo compatível no destino no aceite; catálogo por profissional não permite trocar profissional por inferência.

## Baseline e reprodução

Restore pelos lockfiles, Release zero avisos/erros, frontend build/Prettier e 29 testes PostgreSQL de serviços/reservas/propostas aprovados na base. Evidência: `work/qa/g3-catalog/baseline/*.trx`.

A nova regressão de retorno por convite falhou antes da correção: PUT esperado 404 retornou 200. O teste verifica o aceite HTTP do convite `Atendente`, vínculo atual ativo, referência ao convite aceito e remoção durável das concessões anteriores antes da tentativa. Log `work/qa/g3-catalog/repro.log`; TRX `work/qa/g3-catalog/repro/_11410d167af0_2026-10-05_21_54_56_net10.0.trx`. O encerramento anterior do vínculo é fixture sintética persistida; esta regressão não revalida o worker de saída.

## Evidências locais

Somente dados sintéticos. Os resultados focados se sobrepõem à suíte completa; não são somados como casos únicos adicionais.

| Critério                                                                                                | Evidência                                                                                      | Resultado                                                                                                                                                                 |
| ------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Autorização atual, retorno por convite, grant/revogação, isolamento/colega                              | `ContextServiceTests`; `work/qa/g3-catalog/permission/*.trx`                                   | 6/6 PostgreSQL, zero falhas/ignorados                                                                                                                                     |
| Lifecycle nos três catálogos antes/entre proposta e aceite; série/irmão, três terminais, links e avisos | `ServiceCatalogLifecycleTests`; `work/qa/g3-catalog/lifecycle-final/*.trx`                     | 9/9 PostgreSQL, zero falhas/ignorados; novas leituras e contagens preservadas                                                                                             |
| Unitários                                                                                               | `work/qa/g3-catalog/final/unit/*.trx`                                                          | 30/30, zero falhas/ignorados                                                                                                                                              |
| Suíte completa PostgreSQL, incluindo concorrência real                                                  | `work/qa/g3-catalog/final/postgres/*.trx`                                                      | 371/371 aprovados em 6 min 14 s, zero falhas/ignorados; 10 casos novos incluídos e 18 resultados de concorrência aprovados                                                |
| Frontend existente                                                                                      | Build, Prettier completo e `node --experimental-strip-types tests/customerDuplicates.test.mjs` | Build/format aprovados e 8/8 casos individuais                                                                                                                            |
| Catálogo particular + empresa por profissional, 1440/390 px                                             | `catalog-lifecycle-real.spec.ts`; `work/qa/g3-catalog-ui/playwright-results.json`              | 2/2 Chromium/API/PostgreSQL reais em 23,7 s, zero ignorados/flaky/retries; oito PNG e dois attachments JSON no report                                                     |
| Backup/restauração                                                                                      | `python3 -m unittest discover -s scripts/tests -v`; `work/qa/g3-catalog/backup-restore.log`    | 1/1 aprovado, fases legacy/coexistência/retirado/piloto/v2; 25 migrations, 27 tabelas, três constraints e nove registros sintéticos na v2, inventário restaurado idêntico |
| Build/formatter/modelo/publish local                                                                    | Logs em `work/qa/g3-catalog/final/`                                                            | Build Release zero avisos/erros, formatter completo, EF sem drift e publish local aprovados; nenhum deployment                                                            |
| Inspeção independente em contexto limpo                                                                 | Fonte de autorização, testes HTTP/PostgreSQL e Chromium, incluindo reparos relidos             | Nenhum gap concreto pendente; inspetor não executou testes/builds                                                                                                         |

A primeira matriz parou porque o helper de criação esperava 201 também na emissão de link (rota retorna 200). Foi acrescentado helper específico estrito de 200. A segunda passou 7/9; os dois particulares enviavam campos empresariais vedados pela entrada estrita e responderam 400. Payload corrigido por contexto, sem alterar a API; execução final 9/9. As asserções de contagens de históricos, jobs e inbox foram reforçadas. Nenhum defeito de snapshot foi encontrado ou corrigido na aplicação.

Quatro execuções preparatórias do harness Chromium não foram aprovadas: tipo textual de `pgPort` no manifesto, interface sem recarga após fixture (execução interrompida), status ambíguo e consulta maior que o limite de 31 dias. Ajustes ficaram no spec e a quinta execução concluiu os dois cenários; não contar falhas/repetições como novos cenários. Não houve interceptação, retries, alteração de UI, produção ou afrouxamento das assertions. A API da jornada usou DLL SHA-256 `1633177333442dcd96afde61a6fb3180991a415f25f909e48d80c13299c8c56a`, igual ao build Release final.

O primeiro ensaio de backup foi bloqueado pelo sandbox no socket Docker; a execução autorizada no socket local passou, sem mudar configuração/ACL do host. Os artefatos privados/segredos de QA permanecem ignorados pelo Git.

## Composição e continuidade

#39 auditoria particular integrada em `dec0c027f96d53b4d4c008bb86f1098dab50a075`; #40 G2.2 integrada em `1e3df0dfa6b0340ef82f09d80d814bda3589ed69`. Ambas são ancestrais da base. #41 estava aberta na consulta de 21:55 UTC, ponta `27b8c7c4735e9793ea4af4b7bcd950400b7e135b`; [tentativa 3 de CI](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37363714026) concluiu verify/frontend com sucesso após as tentativas anteriores sem runner. O fetch seguinte confirmou merge pelo orquestrador às 21:58:54 UTC, main `367c9fafa3d1ed6c5e8d3ab92e798e2451544783`. Nenhum código dessa PR foi consumido ou reaplicado nesta branch: base local `3278a454` preservada, sem merge/rebase. A composição atual deve ser revalidada pelo orquestrador; suas inserções em documentos centrais não sobrepõem as desta fatia na inspeção local. #42 não é dependência e mantém MERGE HOLD no checkpoint consumido.

Esta fatia não encerra G3: variantes/seleção de novo serviço/preço e migração de modelo de catálogo exigem contrato próprio. G2.2 continua readonly; unificação durável requer representação, revalidação, concorrência e preservação das referências financeiras reais. M2/M3 exigem acordo/condições versionadas; ausência de versão é desconhecida. M4 escrita conserva as quatro decisões pendentes do plano.

Merge/fechamento são exclusivos do orquestrador. IA real, e-mail externo e campanha global de QA ficam para o fechamento coordenado. Sem publicação, migration de produção, custos, dependências de produção, comentários novos no código ou eliminação de dados reais. Comentários não retomam chats inativos; consultar main, protocolo e todos os tipos de revisão ao retomar.

## Ponto seguro de retomada

Fonte verificada `7ba4f1c`, contrato v0.2 e árvore da fatia preservados. Consultar HEAD/revisões gerais, reviews, comentários de linha e CI da PR deste ramo antes de qualquer nova alteração. Conferir a main atual e a composição com #41 já integrada; não reaplicar o parser ou fazer merge/fechamento pela frente Dev. Se houver pedido técnico dentro deste escopo, ajustar, testar proporcionalmente, push e responder com SHA/evidência. Sem retorno técnico, a próxima decisão de integração pertence ao orquestrador; variantes/migração de catálogo continuam recorte próprio. Não presumir retomada automática por comentários.

## Ambiente e modelo

.NET 10.0.400, Node 22.23.3, Docker 28.4.0 e PostgreSQL 18.6 descartável. QA próprio `work/ui-qa-g3-catalog-20261005/environment.json`, API/UI loopback e IA desligada; somente dados sintéticos. Chromium instalado 151.0.7922.173, lançamento alternativo em configuração ignorada de `work/qa`. Não houve download de navegador gerenciado ou contorno de política de rede.

Implementação e inspeção independente configuradas com `gpt-6.1-sol`, reasoning `ultra`, conforme pedido. Metadados independentes da identidade/effort efetivos do runtime não são expostos; configuração selecionada não é prova desses metadados. O coordenador desta execução é descrito pela sessão como Codex baseado em GPT-6.

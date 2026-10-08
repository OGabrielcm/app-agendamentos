# Contrato G3 — quantidade e variantes de séries — 05/10/2026

Versão **0.2**. Maturidade: **implementada e verificada localmente, em revisão**. O contrato v0.1 anterior ao código está em `4619973`. Branch `feat/cloud-agenda-g3-series-2026-10-05`, baseada em `c21acd7ce9ee2aa2532d5130eca4051c0d56641e`. A PR #36 está integrada e seu [CI pós-merge](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37324840962) passou; publicação e schema de produção não foram verificados. Configuração selecionada desta fatia: GPT-6.1 Sol, reasoning Ultra; a identidade efetiva do runtime não é exposta independentemente pelas ferramentas.

## Comportamento e aceite

A quantidade informada no gerador de séries particulares e empresariais precisa ser um inteiro entre 2 e 120. Quantidades fracionárias, vazias, não finitas ou fora do intervalo não montam datas nem habilitam o botão **Montar datas**. Não arredondar nem reduzir a quantidade silenciosamente. A API existente continua recebendo uma lista explícita de 1–120 ocorrências escolhidas; retirada/reposição e aceite explícito da redução continuam preservados.

Usar uma única validação para o gerador e os dois formulários. Preservar semanal, vários dias da semana, duas semanas no mesmo dia, quinze dias corridos e mensal, inclusive último dia versus pular o mês e reposição após fevereiro. Não mudar escolhas por ocorrência, G1.2, estados, permissões, cota ou acordos. Esta fatia não troca serviço/profissional coletivamente nem habilita transições incompatíveis do catálogo.

## Evidência de partida e limites de G3

No baseline, `recurrenceDates("2027-01-31", 2.5, "weekly", [], "last")` gera duas datas; a validação atual do gerador e dos dois botões verifica apenas limites. O defeito está restrito à quantidade da interface; não comprova criação de reserva inválida na API.

Preço, duração e nome já são snapshots em `ContextBookingService` e `CompanyBookingService`; alterações de confirmados usam propostas, e transferência entre profissionais permanece limitada ao catálogo centralizado ativo. `ContextBookingTests` e `CompanyBookingTests` verificam preservação após atualização; `SeriesProposalTests` rejeita fatos de catálogo alterados sem escrita parcial; `continuity-real.spec.ts` cobre catálogo particular inativo com reserva/exportação preservadas. Cobertura completa do lifecycle por profissional, histórico terminal e proposta após mudanças de catálogo continua para recorte próprio, sem declarar G3 inteiro concluído.

## Verificação proporcional

- Registrar antes/depois do caso fracionário e das frequências aprovadas, usando o mesmo gerador de produção.
- Testes Node: quantidade inteira/limites, frações, não finitos e todas as frequências, mês inexistente, ano bissexto e contagem final.
- Jornada Chromium desktop/celular com API/PostgreSQL reais: quantidade fracionária bloqueada sem POST, quantidade corrigida monta datas, prévia real e confirmação gravam a lista integral com IDs/snapshots/série estáveis. Dados exclusivamente sintéticos, manifesto privado via `QA_ENV_FILE`, IA desligada, zero interceptação de respostas/retries.
- Build frontend, Prettier e revisão independente antes da PR; conexão Chromium do ambiente somente em configuração temporária ignorada. Não alterar ferramentas de produção, dependências, migrations ou backend.

Arquivos compartilhados: documentos centrais afetados pelo registro final; sem AppDbContext, DI, snapshot, migration, navegação ou CSS. Autorizado código/testes/docs, commit em inglês, push e PR própria em rascunho; merge/publicação permanecem fora desta rodada.

## Resultado verificado — 05/10/2026

`isValidRecurrenceCount` valida o helper e os dois botões; os inputs informam passo inteiro. O import `.ts` do helper permite executar o código de produção diretamente nos testes Node, com a opção `allowImportingTsExtensions` já existente. Nenhuma dependência foi acrescentada.

- Baseline Node: 14 testes aprovados e um fracionário falhou com `2.5` retornando duas datas. Depois da correção, **15/15 Node**, build frontend e Prettier completo aprovados.
- API existente: restore congelado e build Release aprovados, zero avisos/erros. QA próprio iniciado com PostgreSQL 18.6 descartável e IA desligada; não compartilha processos, banco, portas ou CORS da outra fatia.
- **4/4 jornadas Chromium reais aprovadas em 14,0 s**, zero retries/ignorados: particular e empresa, desktop 1440 px e celular 390 px. Entradas `2.5`, `119.5`, vazia, `1` e `121` não montam datas nem enviam POST de série. Quantidade 3 gera a lista semanal exata, prévia HTTP 200, confirmação 201 e leitura HTTP 200 de cada ID com snapshots/índices preservados. Capturas desktop e celular inspecionadas; sem overflow horizontal.
- Consulta SQL direta do banco sintético confirma oito séries/três ocorrências por série, 24 reservas, índices `[1,2,3]`, duração 30/preço 55/status Agendado coerentes. Inclui quatro séries da rodada que chegou à persistência antes de corrigir uma expectativa de formato do teste e quatro da passagem final.

As duas falhas iniciais foram do teste: seletor exato de label com opções e expectativa `HH:mm:ss` versus resposta real `HH:mm`. Corrigidos usando combos por papel/nome e horário `HH:mm`, sem modificar a aplicação, suprimir asserções ou habilitar retries. O fixture procura horários livres nas três datas e pode ser reexecutado sem apagar registros. Evidência local preservada em `work/qa/g3-series/`, resultado final `playwright-results-verified.json`; manifesto privado em `work/ui-qa-agenda-g3-20261005/environment.json`.

Comandos principais: `npm test`, `npm run build`, `npm run format:check`; jornada `QA_ENV_FILE=<manifesto-local> QA_RESULTS_FILE=<resultado-local> npx playwright test --config ../work/qa/g3-series/playwright-real.config.ts series-count-real.spec.ts`. O wrapper temporário usa `/usr/bin/chromium`; não altera ferramentas de produção. Revisão independente do guard/formulários sem defeito confirmado, informada pelo coordenador; revisão final/CI/PR e SHA final são completados pelo coordenador. Não há alegação de G3 completo, integração financeira ou publicação.

Fonte de aplicação/testes verificada: `58e6e0e31923fe17f1bcf342682df3fa6dd4246f`; commit documental posterior preserva esses fontes. Revisão independente em contexto limpo concluiu sem gap confirmado pendente. Documentação central/SDDs/vault em commit separado; conexões de formulário restritas aos dois criadores existentes, sem navegação ou CSS.

A main avançou para `80c9c20d735a47c73dc0d20898acc14efe58d6e6` pela PR #38 documental. O protocolo publicado foi lido no remoto; base original/branch preservadas, sem merge/rebase. Composição dos documentos compartilhados e merge permanecem com o orquestrador; PR/CI e revisões remotas são registrados na descrição da PR e resposta de entrega. Esta fatia G3 não consome endpoints financeiros nem depende de contratos financeiros simulados.

## Correção de precisão apontada na revisão da PR #41

Na exportação de partida `2dadf5c61d6c660467b4d21ff7375a266575efc9`, o P2 foi reproduzido: `Number` converte `2.0000000000000001`, `120.00000000000000001` e `119.99999999999999999` em inteiros aceitos pelo guard. Os dois formulários agora conservam o texto informado; `parseRecurrenceCount` verifica exatamente os dígitos decimais e o expoente antes de converter a quantidade. Frações são rejeitadas, inteiros decimais/científicos compatíveis são preservados e qualquer mudança no texto invalida datas e prévia anteriores. A conversão final fica limitada a três dígitos; não há dependência, comentário de código ou mudança de calendário/API/backend.

Verificação desta correção local: **18/18 testes Node individuais**, incluindo os sete casos de calendário existentes, build frontend e Prettier completo aprovados. A execução direta dos dois módulos com `node --experimental-strip-types --input-type=module -e 'await import("./tests/customerDuplicates.test.mjs"); await import("./tests/recurrence.test.mjs");'` apresenta os casos individuais; `npm test` neste ambiente agrega o resultado por arquivo.

**4/4 verificações Chromium dos componentes aprovadas**, particular/empresa em 1440/390 px, com callback de API simulado em memória, sem serviço nem API real: frações de precisão bloqueadas, texto preservado, inteiros decimais/científicos montando a quantidade exata, invalidação após edição e ausência de POST. Harness temporário ignorado: `frontend/test-results/count-precision-smoke.mjs`. O teste real `series-count-real.spec.ts` recebeu os casos de precisão, mas não foi executado nesta exportação; o resultado real anterior não comprova esta correção. Integração na branch, revisão independente final, QA composto e publicação permanecem com o coordenador.

### Composição e jornadas reais pelo orquestrador

O candidato `921a2c3ecaff404cc1efdd1f4a9e5ada62e388e9` compõe a fonte G3 `2dadf5c` com agenda, inventário e auditoria revisados (`a4600c2`). Os seis arquivos do ajuste correspondem exatamente ao export aprovado pelo revisor independente. Probe adicional comparou 66.009 entradas decimais/científicas com aritmética BigInt exata, sem divergências. Backend/schema não mudaram neste ajuste.

No candidato composto, 18 casos Node individuais, build TypeScript/Vite e Prettier completo passaram. Quatro jornadas Chromium reais, particular/empresa em 1440/390 px, passaram em 13,1s, sem falhas, ignorados ou retries: precisão inválida não monta ocorrências nem envia série; quantidade três é conferida e persistida com datas, índices e snapshots. Resultados em `work/qa/orchestrator/series-real/results.json`, manifesto privado `work/ui-qa-orchestrator-series/environment.json`. Foi usado `/usr/bin/chromium`, já instalado, com lançador ESM ignorado pelo Git; tentativas iniciais de configuração não chegaram a executar a jornada e não contam como aprovação.

Revisão e QA não comprovam produção. Publicar esta composição e aguardar CI na ponta final antes de integrar a PR #41. G3 completo e confirmação persistente de unificação continuam pendentes.

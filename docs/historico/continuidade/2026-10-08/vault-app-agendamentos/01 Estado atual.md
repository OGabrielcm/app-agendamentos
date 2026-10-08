---
tags: [agenda, estado]
atualizado_em: 2026-10-07
---

**07/10 — organização planejada:** [demanda #53](https://github.com/OGabrielcm/app-agendamentos/issues/53); avaliação e três propostas registradas, sem limpeza/refatoração executada. Continuidade canônica em [PROGRESS](../PROGRESS.md).

**07/10 — três frentes integradas:** main funcional a069385, #51/c078a13 → #50/3007222 → #49/a069385. CIs exatas e pós-merges das três aprovados; CI final `37646462722` success na tentativa 2, preservando verify e reexecutando somente frontend após limite total do job. [Checkpoint atual](../docs/checkpoint-orquestracao-2026-10-05.md): fonte bc302d7/744 PostgreSQL/150mocks/57reais, quatro skips separados; M2 readonly/F1positivo/auditoria parcial e contratos pendentes preservados. Setup/draft2 mantidos, QA local200/28migrations, startupwarm preservado; produção/schema separados. Os registros seguintes são históricos.


**07/10 — composição das três frentes:** #51 integrada c078a13 com CI pós-merge aprovada; #50 integrada 3007222, CI pós-merge 37643388744 em execução. #49 compõe a main atual preservando schema financeiro e auditoria; ADR58/59/60 distintos. [Revisão M2](../docs/revisao-pr49-orquestrador-2026-10-07.md), 105 PostgreSQL/cinco jornadas locais aprovados; CI final/merge M2 pendentes. Histórico abaixo datado; produção/schema separados.

**07/10 — composição atual:** #51 integrada em `c078a13` após CI `37638178050` aprovada; CI pós-merge `37640803876` em execução. F1 incorpora a main com schema financeiro preservado e ADR-59, mantendo auditoria/ADR-58. CI exata e merge F1 pendentes. [Revisão F1](../docs/revisao-pr50-orquestrador-2026-10-07.md). Registros abaixo são checkpoints datados.

**07/10 — revisão do orquestrador:** [correção/evidências da #51](../docs/revisao-pr51-orquestrador-2026-10-07.md), commit `190fbe8`: fronteira 128/129 corrigida, 72 PostgreSQL e duas jornadas reais aprovados. Nova CI/integração pendentes; produção não alterada. As frentes #49/#50 seguem em revisão, preservando seus responsáveis e trabalho.

**07/10 — auditoria profissional em revisão:** [PR #51](https://github.com/OGabrielcm/app-agendamentos/pull/51), [matriz v1](../docs/contrato-auditoria-profissional-2026-10-07.md), [evidências/retomada](../docs/entrega-auditoria-profissional-2026-10-07.md). Base f56c94d integra #42/#44; publicação/schema HOLD. Cobertura parcial comprovada por raiz atual; sem acesso empresarial após saída.

**07/10 — revisão F1 pelo orquestrador:** [correção/evidências da #50](../docs/revisao-pr50-orquestrador-2026-10-07.md), commit `bd8957b`: rejeição definitiva não conserva comando incerto; 22 mocks financeiros e duas jornadas reais aprovados. Nova CI/integração pendentes; schema e produção não alterados por esta correção.

**07/10 — revisão/composição M2:** [evidências da #49](../docs/revisao-pr49-orquestrador-2026-10-07.md): nova fonte externa ddb169b e correções locais preservadas; 105 PostgreSQL/cinco jornadas selecionadas aprovados. CI/composição com main financeira pendentes; M2 readonly, M3 somente proposta documental. Registros abaixo mantêm suas datas.

## Agenda M2 — em revisão — 07/10/2026

[PR #49](https://github.com/OGabrielcm/app-agendamentos/pull/49), [contrato v0.1](../docs/contrato-m2-excecao-pontual-2026-10-07.md), [entrega/retomada](../docs/entrega-m2-excecao-pontual-2026-10-07.md). Prévia de exceção fora do acordo implementada e verificada localmente, sem reserva/proposta/hold/aviso. Base efetiva `f56c94d` confirma #42/#44 integradas; produção/schema continuam separados. Escrita M2 aguarda revisão e decisões críticas; [M3 v0.1](../docs/contrato-m3-ausencias-2026-10-07.md) é contrato proposto, inspecionado e sem implementação; M4 conserva decisões do plano. Blocos seguintes históricos; comentários não retomam chats.

## PR #44 — integração e publicação separadas — 06/10/2026

[Revisão atual](../docs/revisao-pr44-2026-10-05.md): Gabriel solicitou finalizar após #42 integrada na main `e87bdaa`. Composição documental preserva inputs executáveis de #44/`b33a665`, cuja CI `37401851156` está aprovada. Três conflitos de inserção reconciliados; testes/assertions/dependências/schema preservados. Integração no GitHub não aciona as instalações verificadas; **publicação/schema permanecem em HOLD**, exigindo migration monetária antes do startup em janela própria. Fonte final, review e CI da composição devem ser conferidos no registro remoto. Blocos abaixo conservam os checkpoints anteriores.

## Revisão isolada da PR #44 — 05/10/2026

[Revisão e retomada atuais](../docs/revisao-pr44-2026-10-05.md): Fonte `1a9b84d` revisada; fundação atual `7cb4872` composta somente em documentação, com oito conflitos reconciliados e aplicação/testes/schema/scripts preservados. CI primária do push/PR anterior e TRXs conferidos: 30 unitários, 494 PostgreSQL, 25 Node, 97 mocks e 51 jornadas reais; quatro skips condicionais separados. Nenhum novo bloqueador de código. #42 continua aberta; Railway retornou `Not Authorized` ao consultar o serviço com o acesso existente. **MERGE HOLD mantido**, sem produção/merge; nova ponta exige consulta própria de CI. Blocos anteriores conservam seus checkpoints.

## Orquestração ativa — 06/10/2026 UTC (05/10 em Fortaleza)

O ciclo dos três Devs foi entregue; os chats estão `completed/idle`. O [checkpoint de coordenação](../docs/checkpoint-orquestracao-2026-10-05.md) registra #47/#46/#45 integradas e main `9dce9c8`, com CI das pontas finais e gate pós-merge da main final `37387488590` aprovados. #42/`cd96d85` e #44/`1a9b84d` estão publicadas em rascunho, sem merge, com CI final da PR e do push de ambas aprovada; #42/#44 mantêm **MERGE HOLD** enquanto o comando real de pre-deploy/migration no Railway não estiver confirmado. Consumir main/protocolo/SHAs efetivos; comentários não retomam chats. Blocos datados abaixo preservam consultas anteriores; CI/merge não comprovam produção.

## Termos monetários e snapshot — 05/10/2026

[PR #44 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/44), branch `feat/cloud-finance-terms-snapshot-2026-10-05`, dependente da fundação v0.2 da #42 no SHA `468651a`. Main consultada inicialmente `3278a45`/checkpoint #43; fetch final `367c9fa`, sem merge/rebase; fundação não integrada, **MERGE HOLD** por processo de migration antes do startup de produção não verificado. Recusa histórica já corrigida preservada, sem reaplicar P2. [Contrato v1](../docs/contrato-termos-monetarios-snapshot-2026-10-05.md) publicado em `9c636d3`; [entrega e retomada](../docs/entrega-termos-monetarios-snapshot-2026-10-05.md). Código `96c0c2e` implementado e verificado localmente; revisão/CI remotos pendentes. F1/F2 seguem em entregas separadas. Sem migration de produção, cobrança, custos ou merge próprio.

## Exportação empresarial operacional básica — 05/10/2026

Fatia independente Dev #03 na [PR #45 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/45), base `3278a454ea9ff4697d19d16b86faa011a02bb3a9`, com GPT-6.1 Sol / Ultra. [Contrato v1](../docs/contrato-exportacao-empresarial-operacional-2026-10-05.md) publicado cedo em `049e217`; [resultado, SHAs, verificações e retomada](../docs/entrega-exportacao-empresarial-operacional-2026-10-05.md) distinguem implementação local, revisão/CI e integração. A base consome #37/`706fd355` e #39/`dec0c027`, preservando a correção dos testes de notificações. Financeiro #42 em HOLD não foi consumido; exportação financeira e auditoria profissional temporal permanecem recortes próprios. Sem schema novo ou produção; merge/fechamento ficam com o orquestrador.

## Administração e privacidade — 05/10/2026

Base atual `c21acd7` confirma PR #36 integrada e [CI pós-merge aprovado](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37324840962); descrições antigas de PR aberta são históricas. Primeira fatia readonly de inventário/prévia da conta e encerramento empresarial definitivo na [PR #37 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/37), sem migration/escrita/destruição. Financeiro desconhecido, resolução de agenda e política/estratégia de retenção impedem declarar elegibilidade. [Contrato](../docs/contrato-paralelo-privacidade-2026-10-05.md), [comportamento, evidências e pendências](../docs/entrega-privacidade-inventario-2026-10-05.md). Sem merge/publicação desta fatia; produção não verificada.

# Estado atual

## PR #42 — integrar sem publicar — 06/10/2026

[Autorização atual e prova operacional](../docs/revisao-pr42-2026-10-05.md): Gabriel pediu seguir até merge; Railway e Vercel consultados sem conexão Git/triggers/hooks. CI `37450980073` aprovada em `f6e3de9`; backup privado atual restaurado e migrate 22→26/reaplicação aprovados, dados existentes preservados. Integração no GitHub não equivale a startup ou publicação. HOLD permanece na publicação/schema, com produção em 22 migrations e nenhum deploy/configuração alterado. Ponta final/merge consultáveis na #42; branch-base preservada para o responsável pela #44 retargetear/revalidar. Históricos anteriores mantidos.

## Acesso Railway restabelecido — 06/10/2026

[Consulta operacional atual da #42](../docs/revisao-pr42-2026-10-05.md): login oficial renovado, preDeploy vazio e nenhum trigger GitHub na API production; deployment ativo ainda de 29/09. CI final `37401360183` aprovada, sem alteração de código/testes. HOLD de migration antes do startup permanece e a janela operacional precisa de autorização própria. Nenhuma configuração/migration/deploy alterado; #44 preservada. Negativas de acesso nos blocos anteriores são históricas.

## Revisão isolada da PR #42 — 05/10/2026

[Fonte, evidências e gate atual](../docs/revisao-pr42-2026-10-05.md): `cd96d858` composto com a documentação da main `84d52dd`, sem alteração de aplicação/testes/schema/scripts. CI primária conferida, nenhum novo bloqueador de código. Railway atual não comprovado após 403/bloqueio de consulta de credencial; MERGE HOLD permanece. Sem merge ou operação de produção. Preservar branch-base para o responsável pela #44 retargetear e revalidar após integração segura.

## Dev #01 — lifecycle G3 — retomada de 05/10/2026

Fatia independente na branch `feat/cloud-agenda-g3-catalog-2026-10-05`, base `3278a454` preservada: dono histórico de serviço que retorna como atendente sem gestão não pode editar; snapshots, série/histórico e propostas conservam o contrato após alteração/inativação de catálogo. [Contrato](../docs/contrato-agenda-g3-catalogo-2026-10-05.md), [evidências/SHAs/gates e retomada](../docs/entrega-agenda-g3-catalogo-2026-10-05.md). Nova consulta confirma #41 integrada na main `367c9fa`, com CI verify/frontend aprovado na ponta27b8; parser não consumido/reaplicado nesta base local. G3 inteiro, unificação durável e M2/M3/M4 permanecem abertos; merge/fechamento desta fatia ficam com o orquestrador. Nenhuma publicação/schema de produção verificado. As notas abaixo são consultas históricas.

## G2.2 — prévia de unificação — 05/10/2026

A base `c21acd7ce9ee2aa2532d5130eca4051c0d56641e` integra a PR #36, com [CI pós-merge aprovado](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37324840962); registros anteriores aberta/sem merge são históricos. Na branch `feat/cloud-agenda-2026-10-05`, o [contrato paralelo v0.1](../docs/contrato-paralelo-agenda-2026-10-05.md) define prévia autorizada com sobrevivente e origem explícita de cada campo, associações e conflitos, sem escrita. Implementada e verificada localmente; confirmação persistente e integração financeira permanecem pendentes. Nenhum merge/publicação/schema de produção foi executado nesta frente. [Entrega, SHA, testes e composição](../docs/entrega-agenda-g22-2026-10-05.md).

## V1.3 particular — 05/10/2026

Código verificado `f8ee4f0`, [PR #39 draft](https://github.com/OGabrielcm/app-agendamentos/pull/39), base `c21acd7`: 83 PostgreSQL selecionados/54 novos, 30 unitários e quatro Chromium reais aprovados, revisão independente sem bugs pendentes. [Evidências e limites](../docs/entrega-auditoria-particular-2026-10-05.md); CI/composição pendentes, QA próprio encerrado. Inventário/PR #37 separado; auditoria profissional/exportação empresarial/políticas abertos. PR #36 integrada com CI pós-merge aprovado; histórico abaixo não representa estado atual de integração. Sem publicação/schema de produção verificado.

## G3 — quantidade de séries — 05/10/2026

**Em revisão:** branch própria `feat/cloud-agenda-g3-series-2026-10-05`, base `c21acd7` com PR #36 integrada e CI pós-merge aprovado; referências anteriores à PR aberta são históricas. Contrato antes do código `4619973`; [comportamento e evidências G3](../docs/contrato-agenda-g3-series-2026-10-05.md). Quantidade do gerador particular/empresarial passa a exigir inteiro de 2–120 sem arredondamento, preservando variantes e escolhas da lista. **15 Node e quatro jornadas reais desktop/celular particular/empresa aprovados**, zero retries, com confirmação SQL no banco descartável; build/Prettier aprovados. Sem publicação ou schema novo. G3 completo, unificação e M2/M3/M4 continuam recortes distintos pendentes.

## Frente financeira — 05/10/2026

Base integrada `c21acd7`, árvore inicial limpa, branch `feat/cloud-financeiro-2026-10-05`; contrato publicado em `3877533`. Primeira fundação P1/P2/F3 verificada localmente com direitos distintos, piloto separado de pagamento, condições futuras de ausência e histórico mínimo próprio. Baseline isolado 268/268 PostgreSQL; ponta 280/280 PostgreSQL, 30/30 unitários, duas jornadas reais e restauração aprovados, revisão independente sem bloqueador. [Entrega e retomada](../docs/entrega-financeiro-planos-fundacao-2026-10-05.md). [Contrato](../docs/contrato-paralelo-financeiro-planos-2026-10-05.md), [progresso/evidências](../PROGRESS.md). Precisão/arredondamento/seleção temporal aprovados; dias de corte de acertos pendentes, sem cobrança processada, merge ou publicação desta frente.

[PR #42 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/42); código verificado `eaf8597`, conexões compartilhadas separadas. Composição de documentos concorrentes/revisão/merge ficam com o orquestrador; CI remoto não comprovado. Reconsultar PR e contratos na retomada.

## Revisão da PR #36 — 05/10/2026

Gabriel solicitou integrar a PR antes das novas frentes. Revisões sem bloqueantes confirmados e regressão PostgreSQL de proposta individual concorrente com lote aprovada 1/1, sem modificar produção/schema. Ele confirmou publicação automática ativa; merge depende de pausa ou publicação autorizada/preparada. [Revisão e limites atuais](../docs/revisao-pr36-2026-10-05.md), [resultado final da PR](https://github.com/OGabrielcm/app-agendamentos/pull/36). Após integração confirmada, as três frentes partem da main resultante; estados seguintes são históricos.

## Continuidade cloud — 02/10/2026

Main `66df678` integra PR #35, com merge e CI pós-merge confirmados por API; a branch de continuidade acrescenta G1.2 propostas futuras, correção de cancelamento concorrente, G2.1 revisão durável/pessoas diferentes e exportação pessoal de formato 2. [Entrega/matriz/evidências atuais](../docs/entrega-retomada-cloud-2026-10-02.md), [demo](../docs/roteiro-demo-academica-v2.md), [decisões de hospedagem/IA](../docs/decisoes-hospedagem-ia-2026-10-02.md). [PR #36 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/36) aberta; CI/evidências na entrega. Sem merge/publicação desta rodada; IA real e aceite humano sem comprovação. Unificação/backfill, M3, M4 escrita/resolução/reabertura e demais pacotes continuam abertos. [Contratos G1](../docs/plano-retomada-cloud-2026-10-02.md) e [G2](../docs/plano-g2-pendencias-clientes-2026-10-02.md), ADR-50/51. Estados abaixo preservam o histórico; “somente local” de PR #35 foi superado quanto à integração e ao CI pós-merge, sem comprovar publicação.

**PR #35 em revisão:** código/QA `dfc3021` publicado na branch após autorização posterior de Gabriel; `main 78891ef` preservada. Três revisões Sol/high sem bloqueantes; CI atualizado em execução, resultado final ainda não presumido. Merge aguarda esclarecimento de impacto Railway. [PR](https://github.com/emmanuelulb/app-agendamentos/pull/35), [evidências/gates](../docs/revisao-pr35-2026-10-01.md). Sem integração/deploy/IA real/aceite UX ou acadêmico. Os estados exclusivamente locais abaixo são históricos.

**Demonstração multicontexto local:** plano `565ed84`; Alfa/Beta com as duas contas QA existentes, papéis/acordos aceitos, aviso de dados fictícios/IA desligada e guarda readonly da sessão. Quatro jornadas reais finais e segunda sessão1/1 aprovados; recusas de reuso/pós-stop comprovadas. [Roteiro/evidências](../docs/demo-multicontexto-local.md). Sem integração/publicação, IA real/UX/AV2 ou roadmap concluídos.

**Ensaio operacional v2 atual local:** plano `b45642b`; restauração aprovada com 24 migrations/26 tabelas/cinco registros sintéticos e três exclusões/inventário idêntico. UTF-8 do teste corrigido no Windows; revisão independente sem bloqueador. [Entrega/evidências](../docs/ensaio-restauracao-v2-atual.md). Aplicação `2470624` preservada, sem novo push/PR/publicação. IA real/UX e restante do programa continuam abertos.

**Retomada com motor saudável:** Gabriel abriu Docker; código `2470624` verificado localmente com **222 PostgreSQL/oito jornadas API real/backup e EF sem drift aprovados**. QA próprio encerrado, sem reparo de IPC ou produção. CI novo/aceite humano/integração/publicação e IA real permanecem pendentes. [Resultados](../docs/validacao-retomada-docker-2026-10-01.md), [plano N0.3/A3 antes do código](../docs/plano-ensaio-restauracao-v2-atual.md). Registros seguintes históricos.

**Reinício normal autorizado após `543baf5`:** comandos restart/stop limitados não recuperaram Docker; stop retornou Failed to stop Docker Desktop, motor sem resposta/WSL Stopped. Código `2470624` preservado, EF já aprovado; 222 PostgreSQL/oito jornadas reais/backup pendentes. Encerramento forçado não autorizado/executado. [Estado e próximo passo](../docs/reinicio-docker-autorizado-2026-10-01.md).

**Retomada Docker posterior a `e56630b`:** aplicativo aberto, motor indisponível/WSL docker-desktop Stopped; tentativas normais limitadas encerradas. Modelo EF aprovado por API existente (sem conexão/instalação); PostgreSQL/jornadas reais/backup ainda pendentes. Autorização para reiniciar somente Docker Desktop solicitada, não presumida. Aplicação `2470624` permanece em validação. [Relatório](../docs/recuperacao-docker-2026-10-01.md).

**Fonte de aplicação local da manhã:** `2470624`, em validação; plano `18b1500`, correções `d53db83`. [Relatório final](../docs/relatorio-manha-2026-10-01.md); remoto conserva apenas madrugada `3e0d22b`. Fechamento documental seguinte sem mudanças de aplicação.

**V1.2 em validação local:** plano `18b1500`, correções `d53db83`; proprietário consulta auditoria empresarial paginada sem escrita. Oito Chromium novos aprovados; 15 PostgreSQL e duas jornadas reais pendentes por Docker, DoD aberto. Novos commits somente locais. [Entrega](../docs/entrega-auditoria-empresa.md), [revisão/push/CI](../docs/revisao-rodada-noturna-2026-10-01.md). Sem novo PR/integração/publicação.

**Revisão da manhã:** madrugada enviada à branch `feat/gabriel-rodada-noturna` em `3e0d22b`, main `78891ef`; sem PR/integração/publicação. CI remoto verify aprovado/frontend falho. Correções de CI/manifesto e contexto profissional M4.1 somente locais, PostgreSQL novo pendente por Docker indisponível. [QA](../docs/qa-ui-windows.md), [prévia corrigida](../docs/entrega-previa-fechamento-data.md). Registros seguintes históricos.

**Versão local M4.1 verificada:** `6683bbb`, sem PR/integração/publicação; referência final em commit documental seguinte. [Relatório](../docs/relatorio-consolidado-rodada-noturna-2026-10-01.md).

**M4.1 local posterior a `3772ec9`:** plano `7abab93`, [prévia readonly de uma data empresarial](../docs/entrega-previa-fechamento-data.md) implementada/testada; final 30 unitários/203 PostgreSQL/8 Node/23 Chromium simulados/6 reais/3 avaliador sintético. Sem PR/integração/publicação. QA próprio encerrado; M4.2-4, IA real e restante do programa continuam abertos. [Commits/contratos/decisões atuais](../docs/relatorio-consolidado-rodada-noturna-2026-10-01.md). Registros seguintes são históricos.

**Versão G1.1 verificada:** `45a0d16`, somente local, sem PR/integração/publicação.

**G1.1 local:** plano `0270fcf`, [cancelamento futuro](../docs/entrega-cancelamento-series.md) implementado/testado, 30 unitários/186 integrações PostgreSQL, oito frontend, 17 Chromium simulados/quatro UI/API reais, três avaliador sintético. Prévia/permissões/confirmação atômica; sem publicação/inferência real. Edição/unificação/ausência/fechamento e demais recortes abertos. [Versão atual](../docs/retomada-rodada-noturna-2026-10-01.md); registros seguintes históricos.

**Versão local da retomada:** código/testes/QA `99d0a4e`, sem PR, integração ou publicação; [evidência e limites](../docs/retomada-rodada-noturna-2026-10-01.md).

**Retomada local verificada de 01/10:** mesma branch em cópia gravável `2026-10-01/task/app-agendamentos-noite`, sobre checkpoint `9ab1aaf`; original/alterações preservados. Exportação pessoal gratuita e QA Windows implementados/testados: 30 unitários, 173 integrações PostgreSQL, 8 testes frontend, 12 jornadas Chromium mockadas, 2 jornadas com API/PostgreSQL reais e 3 testes do avaliador aprovados. Sem integração/publicação ou inferência real. [Relatório atual e commits](../docs/retomada-rodada-noturna-2026-10-01.md). O registro seguinte é a primeira rodada.

**Rodada local de 01/10:** branch `feat/gabriel-rodada-noturna` sobre `main 78891ef`, checkout isolado `app-agendamentos-noite`. Aviso parcial de clientes semelhantes e API/UI da IA somente de leitura implementados; 30 unitários, 161 integrações PostgreSQL, 8 testes frontend, 8 jornadas Chromium mockadas e 3 testes do avaliador aprovados. Inferência real não comprovada: Ollama ausente, feature desabilitada por padrão. Sem push, PR, merge ou publicação. [Fechamento e fontes](../docs/fechamento-rodada-noturna-2026-10-01.md); [roadmap completo](../docs/plano-rodada-noturna-2026-10-01.md). O relato operacional abaixo mantém sua data histórica.

O estado operacional abaixo é o último verificado em 29/09/2026. O registro da integração em 30/09 não inclui nova inspeção de produção nem publicação.

**No ar:** a agenda contextual v2. O protótipo v1 e seu assistente foram retirados. A migração preservou contas, sessões, auditoria e dados contextuais; eliminou somente os dados fictícios do protótipo. [Entrega da base](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-v2-interna.md).

**Piloto empresarial publicado e verificado:** a PR #19 foi integrada à `main` em `5aefd41`. API, interface, migração, backup e jornada pública com duas contas QA foram aprovados. A ativação é manual, auditada e não representa pagamento.

**Gestão empresarial publicada e verificada:** PR #21 integrada em `a705e08`. O dono propõe e aceita sua própria atuação profissional; espaços e configurações são mantidos com permissões e proteção de compromissos. CI, jornada pública com conta sintética e backups pré/pós-publicação passaram. [Entrega e demonstração](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-gestao-empresarial.md).

**Decisões já tomadas:** merges autônomos permitidos somente neste repositório após revisão e verificações; sem serviços novos contratados, gasto pago de IA ou exclusão de dados reais. E-mails começam em caixa de testes local. A nova IA local deve resumir a agenda e explicar períodos livres, sem gravar atendimentos. O vault deve acompanhar o crescimento do projeto.

**Aceite humano:** Gabriel confirmou o alerta do Mac. Uso em aparelho físico ainda não foi confirmado, apesar da verificação automatizada de layout móvel.

**Cadastro por convite publicado e verificado:** PR #23 integrada em `681e9e5`. O dono gera link manual para pessoa sem conta; ela confere o acordo, define senha e aceita separadamente. CI, jornada pública sintética, migration 17→18 e backups pré/pós-publicação passaram. O e-mail não é verificado; `EmailConfirmed=false`. [Entrega e demonstração](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-cadastro-pelo-convite.md).

**Comunicação local publicada e verificada:** PR #25 integrada em `bb28b1f`. Confirmações, lembretes e avisos de alteração/cancelamento ficam em fila durável e caixa de testes autorizada. CI, migração 18→19 ensaiada e aplicada, jornada pública sintética, backup pós-publicação e monitor passaram. Nenhum e-mail sai do sistema. [Entrega](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-comunicacao-local.md).

**Primeira fatia de mudanças publicada:** PR #27 integrada em `07e4298`. A equipe propõe outro horário e o cliente aceita/recusa pelo link; o original segue confirmado até o aceite. A rota direta antiga responde 409 e a proposta gera aviso só na caixa local. CI, migrações 19→21, smoke público, backup pós-corte e monitor recuperado passaram. [Entrega](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-propostas-atendimento.md).

**Transferência publicada e verificada:** PR #29 integrada em `7fad2e3`. A equipe pode propor profissional/espaço de destino na mesma empresa; o cliente compara e aceita pelo link, preservando ID, origem histórica, preço e duração. Trocar profissional exige catálogo centralizado e `AgendaGerir`; espaço do mesmo profissional respeita o acordo. CI aprovou 11 unitários, 133 integrações e 12 jornadas de navegador. Migração 21→22 ensaiada no backup final e aplicada; smoke público com SQL, backup pós-publicação e monitor passaram. [Entrega](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-transferencia-atendimento.md).

**Escala integrada, ainda não publicada:** PR #31 em `main c4f7328`. A proposta de nova escala semanal preserva o acordo anterior até aceite e resolução explícita de reservas incompatíveis; termos financeiros seguem futuros; a saída foi integrada separadamente na PR #33. CI aprovou 11 unitários, 138 integrações e 13 jornadas. Backup final restaurado e ensaiado 22→23, mas o Railway recusou o upload (`Deploys have been paused temporarily`) antes de aplicar a migration. API anterior recuperada como `463de0e5`; Vercel continua `dpl_A5o8…`, banco com 22 migrations e monitor sem pendências. [Checkpoint e retomada](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/publicacao-acordo-horarios-pendente.md).

**Saída do vínculo integrada, ainda não publicada:** merge `fc7eb0b` da [PR #33](https://github.com/emmanuelulb/app-agendamentos/pull/33) em 30/09/2026. O recorte integrado registra pedido/data, exige decisão do dono e bloqueia novas reservas a partir da data aprovada sem cancelar as existentes. Gabriel confirmou a conclusão automática pelo worker na data ou depois, apenas com todos os atendimentos afetados explicitamente resolvidos (ADR-47). Atendimento `Agendado` a partir da saída continua pendente mesmo após seu horário; proposta pendente não basta, e transferência aceita para destino compatível resolve. Pedido sem resposta por sete dias não encerra vínculo. Termos financeiros permanecem manuais/futuros. A rodada local de 29/09 aprovou 11 unitários, 150 integrações, 14 jornadas Chromium sem retries, um teste de backup/restauração, formatação, modelo EF sem drift e build/publish Release local. Ensaio sintético 22→23→24 aprovado em PostgreSQL 18.6: 25→26 tabelas, 24 tabelas de dados e cinco reservas preservadas, três exclusões, duas FKs, índice único parcial e reaplicação idempotente. A [revisão independente](https://github.com/emmanuelulb/app-agendamentos/pull/33#pullrequestreview-5365011404) não identificou bloqueios no SHA `edde01a`; [CI final 36661854676](https://github.com/emmanuelulb/app-agendamentos/actions/runs/36661854676) passou verify/frontend. Merge concluído; publicação fora desta rodada. [Contrato no commit validado](https://github.com/emmanuelulb/app-agendamentos/blob/1d11cae6e9e3684c5ffa1cd99583536375acac9e/docs/sdd-v2-saida-vinculo.md).

**Próximo passo:** manter a publicação da escala e da saída como pendência separada. Antes de qualquer janela, confirmar que o Railway voltou a aceitar deploys; não interromper a API enquanto houver pausa. Depois seguem ausência e fechamento, manutenção da agenda, financeiro, privacidade e IA local. O pacote “Mudanças e resolução” ainda está aberto. Ver [[08 Roadmap]] e [estado detalhado](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/roadmap-execucao-v2.md).

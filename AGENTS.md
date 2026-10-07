# Instruções para agentes neste repositório

## Integração das três frentes — 07/10/2026

Main funcional `a06938567466d0b11daa0e560e58a12a7cb123eb`: #51/c078a13, #50/3007222 e #49/a069385 integradas nesta ordem. CIs exatas e pós-merges das três aprovadas. CI final `37646462722` success na tentativa 2, com verify original aprovado e frontend reexecutado na mesma main após limite total do job. Fonte composta #49 bc302d7 passou 744 PostgreSQL/30 unitários, 150 mocks e 57 reais/quatro skips existentes; logs/árvore conferidos. [Checkpoint corrente](docs/checkpoint-orquestracao-2026-10-05.md) e revisões próprias distinguem execução, integração e produção.

ADR-58 (auditoria), ADR-59 (F1) e ADR-60 (M2) reconciliados; schema financeiro com 28 migrations preservado. M2 readonly, primeiro recebimento positivo F1 e auditoria parcial; escrita M2, preço zero/correção/devolução/F2 e nova whitelist mantêm seus contratos/decisões. M3/propriedade somente propostas documentais.

Setup conectado/unrestricted e rascunho revision 2 preservado; QA local com HTTP 200 e 28 migrations e IA desligada, startup reutiliza sua sessão. Sem produção manual ou campanha global adicional; auxiliares configurados explicitamente em gpt-6.1-sol/ultra, trabalho dos Devs externos preservado. Checkpoints abaixo conservam sua data; comentários não retomam chats e nenhum monitoramento futuro é prometido.

## Composição M2 com a main financeira — 07/10/2026

#51 integrada em `c078a13`, CI pós-merge `37640803876` aprovada; #50 integrada em `3007222d32818d74f6fde9dac500005ead930465` após CI exata `37642084343` aprovada (639 PostgreSQL/30 unitários, 134 mocks, 55 reais/quatro skips existentes). CI pós-merge financeira `37643388744` em execução. #49 incorpora essa main e preserva migration/model snapshot financeiro, runtime de auditoria e o helper M2 de ddb169b com regressões de ambos os autores. Program mantém os três serviços/middlewares; conflitos documentais compostos aditivamente. ADR-58 auditoria, ADR-59 F1, ADR-60 M2, com referências reconciliadas. [Revisão M2](docs/revisao-pr49-orquestrador-2026-10-07.md): 105 PostgreSQL/cinco jornadas selecionadas locais aprovados; nova CI da composição e merge ainda pendentes. M2 segue readonly/M3 somente proposta; produção/schema continuam separados. Checkpoints abaixo conservam seu estado datado.

## Composição F1 com auditoria integrada — 07/10/2026

A #51 foi integrada em `c078a1391c45c2ea4ddda9c20bd0aa77e61b5b67`, HEAD revisado `1d09110`, CI da PR `37638178050` aprovada (566 PostgreSQL/30 unitários, 112 mocks, 53 reais/quatro skips existentes). CI pós-merge `37640803876` em execução neste registro. A #50 incorpora essa main preservando DI/middleware da auditoria, migration F1 e model snapshot; conflitos documentais compostos aditivamente. Auditoria conserva ADR-58; F1 passa a ADR-59. [Revisão F1](docs/revisao-pr50-orquestrador-2026-10-07.md) documenta a correção e os gates locais. Nova CI da composição e merge F1 ainda pendentes; os checkpoints abaixo preservam seu estado datado. Publicação/schema de produção continuam separados.

## Orquestrador sucessor — revisão da auditoria, 07/10/2026

[Revisão atual da #51](docs/revisao-pr51-orquestrador-2026-10-07.md): fonte `585e9d6` revisada; correção `190fbe8` remove teto indevido de 128 convites, preservando ciclos e prova temporal. Regressão real falhou antes; 72 PostgreSQL e duas jornadas reais desktop/celular passaram após a correção. Nova CI/merge ainda pendentes; CI anterior não aprova a nova ponta. #42/#44 estão integradas na main `f56c94d`; HOLD histórico de merge superado, publicação/schema continuam separados. Tasks externas e trabalho preservados; comentários não retomam chats.

## Auditoria profissional temporal — 07/10/2026

Dev #03 na [PR #51 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/51), branch `feat/cloud-auditoria-profissional-2026-10-07`, base efetiva `f56c94d` (#44 integrada). [Contrato/matriz v1](docs/contrato-auditoria-profissional-2026-10-07.md) publicado cedo em `dea96b0`; [entrega, evidências e retomada](docs/entrega-auditoria-profissional-2026-10-07.md). Consulta profissional readonly parcial por raiz atual, sem ActorId/profissional atual como prova histórica. Gates locais aprovados: 565 PostgreSQL/30 unitários, 112 mocks e 53 reais, quatro skips existentes separados; CI integral da PR `37631298377` aprovada na fonte `ccf09c2`, árvore sintética idêntica. Saída retira acesso, reentrada inicia outra raiz. Sem schema/producers novos, produção ou merge pelo Dev; HOLD de publicação permanece separado da integração financeira. Blocos seguintes preservam consultas históricas.

## Orquestrador sucessor — revisão F1, 07/10/2026

[Revisão atual da #50](docs/revisao-pr50-orquestrador-2026-10-07.md): fonte `d166b0a`, correção `bd8957b` libera primeira tentativa definitivamente rejeitada sem remover o guard de comandos já incertos. Regressões 22/22 e duas jornadas financeiras reais passaram; nova CI/composição/merge ainda pendentes. Schema F1 da fonte preservado. #42/#44 integradas na main `f56c94d`; publicação/schema de produção permanecem separados. Tasks externas preservadas, merge com o orquestrador.

## F1 — recebimento manual integral — 07/10/2026

Main efetiva `f56c94dafd2b0c6ad6466cf32d6d6f5c2df5e8b8` buscada e conferida: #42/#44 integradas, revisão final/CI pós-merge #44 aprovadas no registro remoto. MERGE HOLD antigo é histórico; publicação/schema de produção continuam pendentes. Retomada explícita de Gabriel autoriza a primeira confirmação manual F1 na branch `feat/cloud-financeiro-f1-2026-10-07`, checkout existente, sem reset/worktree/force-push ou branches alheias. [Contrato F1 v1.2](docs/contrato-f1-recebimento-manual-2026-10-07.md) publicado cedo na [PR #50](https://github.com/OGabrielcm/app-agendamentos/pull/50). Primeira confirmação implementada em `5817b7c`, revisão estática e gates locais aprovados: 567 PostgreSQL (73 F1), 30 unitários, 118 mocks e oito jornadas reais; restore pré/pós-F1, sem drift. [Entrega/limites/retomada](docs/entrega-f1-recebimento-manual-2026-10-07.md); CI final/merge são estados remotos próprios. Baseline 36 PostgreSQL e duas jornadas reais aprovada; [inventário efetivo de coleção/FKs](docs/inventario-f1-recebimentos-manuais-2026-10-07.md) e [preparação das próximas fatias](docs/preparacao-f1-correcao-devolucao-f2-2026-10-07.md). Profissional recebedor direto empresarial usa financeiro pessoal pago, decisão aprovada nesta retomada; preço zero ainda pendente. Implementação/inspeção configuradas `gpt-6.1-sol`/`ultra`, somente configuração verificável. Merge/fechamento exclusivos do orquestrador; sem produção manual/custos/dependências/comentários novos. Correção/devolução e F2 ficam nas fatias seguintes.

## Orquestrador sucessor — composição M2, 07/10/2026

[Revisão da #49](docs/revisao-pr49-orquestrador-2026-10-07.md): fonte inicial `682b6a1`, correções locais `ea26715`/`29ae1c1` reconciliadas por merge normal com nova fonte externa `ddb169b`. Runtime conserva o helper mais completo do Dev; regressões de ambos preservadas, **105 PostgreSQL e cinco jornadas M2/contextos aprovados**, zero falhas/skips. Seletor exato e label distinta mantidos sem afrouxar assertions. CI final e composição com a main financeira pendentes; #51 já integrada em `c078a13`, CI pós-merge em execução. M2 continua readonly; M3 é somente proposta documental. Históricos abaixo conservam sua data; produção/schema seguem separados.

## Dev #01 — M2 readonly — 07/10/2026

[PR #49 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/49): [contrato v0.1](docs/contrato-m2-excecao-pontual-2026-10-07.md) publicado cedo; [entrega/SHAs/gates/retomada](docs/entrega-m2-excecao-pontual-2026-10-07.md) registra prévia real sem reserva/proposta/hold/aviso, verificada localmente; 597 PostgreSQL/30 unitários aprovados após correção P2 localmente; CI verify/frontend da fonte `ddb169b` aprovada, fechamento posterior somente documental. Base efetiva `f56c94d` confirma #42/#44 integradas e CI pós-merge aprovada; blocos antigos de #44 aberta/MERGE HOLD são históricos. Integração não comprova produção/schema. Escrita M2 aguarda revisão do contrato e decisões de expiração/desistência/hold; [M3 v0.1](docs/contrato-m3-ausencias-2026-10-07.md) preparado após publicação funcional, somente contrato proposto; M4 conserva decisões pendentes. Consultar geral/reviews/linhas/CI ao retomar e após pushes; merge/fechamento do orquestrador. Configuração verificável dos subagentes GPT-6.1 Sol/Ultra, sem nova branch alheia/worktree/reset/force-push.

## PR #44 — integração e publicação separadas — 06/10/2026

[Revisão atual](docs/revisao-pr44-2026-10-05.md): Gabriel solicitou finalizar após #42 integrada na main `e87bdaa`. Composição documental preserva inputs executáveis de #44/`b33a665`, cuja CI `37401851156` está aprovada. Três conflitos de inserção reconciliados; testes/assertions/dependências/schema preservados. Integração no GitHub não aciona as instalações verificadas; **publicação/schema permanecem em HOLD**, exigindo migration monetária antes do startup em janela própria. Fonte final, review e CI da composição devem ser conferidos no registro remoto. Blocos abaixo conservam os checkpoints anteriores.

## PR #42 — integração sem publicação — 06/10/2026

Gabriel autorizou seguir até o merge após conhecer o gate operacional; [revisão atual](docs/revisao-pr42-2026-10-05.md) comprova Railway/Vercel sem ligação Git/triggers/hooks nas instalações consultadas, CI e ensaio real do comando migrate sobre backup restaurado. A integração no GitHub não inicia API. O HOLD passa para publicação/schema: produção em 22 migrations, preDeploy vazio, sem mudança de provedor ou migration/deploy real. Antes de publicar, conferir imagem/delta/backup final e migration antes do startup. Preservar a branch-base da #44 após merge; seu responsável retargeteia e revalida. Os blocos datados anteriores preservam limites históricos.

## Revisão isolada da PR #44 — 05/10/2026

[Revisão e retomada atuais](docs/revisao-pr44-2026-10-05.md): Fonte `1a9b84d` revisada; fundação atual `7cb4872` composta somente em documentação, com oito conflitos reconciliados e aplicação/testes/schema/scripts preservados. CI primária do push/PR anterior e TRXs conferidos: 30 unitários, 494 PostgreSQL, 25 Node, 97 mocks e 51 jornadas reais; quatro skips condicionais separados. Nenhum novo bloqueador de código. #42 continua aberta; Railway retornou `Not Authorized` ao consultar o serviço com o acesso existente. **MERGE HOLD mantido**, sem produção/merge; nova ponta exige consulta própria de CI. Blocos anteriores conservam seus checkpoints.

## Checkpoint atual de coordenação — 06/10/2026 UTC (05/10 em Fortaleza)

O ciclo dos três Devs foi entregue; os chats estão `completed/idle`. O [checkpoint de coordenação](docs/checkpoint-orquestracao-2026-10-05.md) registra #47/#46/#45 integradas e main `9dce9c8`, com CI das pontas finais e gate pós-merge da main final `37387488590` aprovados. #42/`cd96d85` e #44/`1a9b84d` estão publicadas em rascunho, sem merge, com CI final da PR e do push de ambas aprovada; #42/#44 mantêm **MERGE HOLD** enquanto o comando real de pre-deploy/migration no Railway não estiver confirmado. Consumir main/protocolo/SHAs efetivos; comentários não retomam chats. Blocos datados abaixo preservam consultas anteriores; CI/merge não comprovam produção.

## Termos monetários e snapshot — 05/10/2026

[PR #44 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/44), branch `feat/cloud-finance-terms-snapshot-2026-10-05`, dependente da fundação v0.2 da #42 no SHA `468651a`. Main consultada inicialmente `3278a45`/checkpoint #43; fetch final `367c9fa`, sem merge/rebase; fundação não integrada, **MERGE HOLD** por processo de migration antes do startup de produção não verificado. Recusa histórica já corrigida preservada, sem reaplicar P2. [Contrato v1](docs/contrato-termos-monetarios-snapshot-2026-10-05.md) publicado em `9c636d3`; [entrega e retomada](docs/entrega-termos-monetarios-snapshot-2026-10-05.md). Código `96c0c2e` implementado e verificado localmente; revisão/CI remotos pendentes. F1/F2 seguem em entregas separadas. Sem migration de produção, cobrança, custos ou merge próprio.

## Exportação empresarial operacional básica — 05/10/2026

Fatia independente Dev #03 na [PR #45 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/45), base `3278a454ea9ff4697d19d16b86faa011a02bb3a9`, com GPT-6.1 Sol / Ultra. [Contrato v1](docs/contrato-exportacao-empresarial-operacional-2026-10-05.md) publicado cedo em `049e217`; [resultado, SHAs, verificações e retomada](docs/entrega-exportacao-empresarial-operacional-2026-10-05.md) distinguem implementação local, revisão/CI e integração. A base consome #37/`706fd355` e #39/`dec0c027`, preservando a correção dos testes de notificações. Financeiro #42 em HOLD não foi consumido; exportação financeira e auditoria profissional temporal permanecem recortes próprios. Sem schema novo ou produção; merge/fechamento ficam com o orquestrador.

## Dev #01 retomado — lifecycle G3 — 05/10/2026

Retomada explícita neste chat, com implementação/inspeção configuradas em GPT-6.1 Sol/Ultra; comentários não foram tratados como acionamento. Base do recorte `3278a454`, preservada sem merge/rebase; nova consulta confirmou #41 integrada pelo orquestrador na main `367c9fafa3d1ed6c5e8d3ab92e798e2451544783`, sem consumir/reaplicar seu parser nesta branch. [Contrato G3 catálogo/snapshots](docs/contrato-agenda-g3-catalogo-2026-10-05.md) e [entrega/SHAs/gates/retomada](docs/entrega-agenda-g3-catalogo-2026-10-05.md) registram esta fatia independente. A correção aplica a permissão já aprovada; não concede direitos pela propriedade histórica. G3 completo e os demais limites do checkpoint permanecem abertos. Merge/fechamento continuam com o orquestrador; registros abaixo conservam as consultas anteriores.

## Orquestração ativada — 05/10/2026

Gabriel ativou **Cloud Agent - Orquestrador** para coordenar e revisar as três frentes, com autorização de merge e fechamento justificado de PRs em `OGabrielcm/app-agendamentos`, após revisão/evidências proporcionais. Esta autorização substitui as restrições anteriores de merge para o orquestrador; Dev #01/#02/#03 continuam responsáveis por implementar, testar e publicar suas PRs, sem merge próprio. Commits em inglês; demais limites de produção, custos, credenciais e dados reais permanecem. [Plano ativo](docs/orquestracao-cloud-2026-10-05.md) e [protocolo de consulta/retomada](docs/protocolo-revisao-cloud-2026-10-05.md).

A PR #36 foi integrada em `c21acd7ce9ee2aa2532d5130eca4051c0d56641e`, com [CI pós-merge aprovado](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37324840962). Publicação/schema de produção não foram verificados. Registros anteriores abaixo conservam suas datas.

Ao iniciar/retomar, antes de consumir dependência e depois de publicar uma fatia, consultar o protocolo, os contratos no Git e as revisões da própria PR. Comentários não acionam nem retomam chats automaticamente; um registro no repositório também não atualiza o contexto de uma execução que ainda não o leu.

## G2.2 — prévia de unificação — 05/10/2026

A base `c21acd7ce9ee2aa2532d5130eca4051c0d56641e` integra a PR #36, com [CI pós-merge aprovado](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37324840962); registros anteriores aberta/sem merge são históricos. Na branch `feat/cloud-agenda-2026-10-05`, o [contrato paralelo v0.1](docs/contrato-paralelo-agenda-2026-10-05.md) define prévia autorizada com sobrevivente e origem explícita de cada campo, associações e conflitos, sem escrita. Implementada e verificada localmente; confirmação persistente e integração financeira permanecem pendentes. Nenhum merge/publicação/schema de produção foi executado nesta frente. [Entrega, SHA, testes e composição](docs/entrega-agenda-g22-2026-10-05.md).

## Administração e privacidade — 05/10/2026

Base atual `c21acd7` confirma PR #36 integrada e [CI pós-merge aprovado](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37324840962); descrições antigas de PR aberta são históricas. Primeira fatia readonly de inventário/prévia da conta e encerramento empresarial definitivo na [PR #37 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/37), sem migration/escrita/destruição. Financeiro desconhecido, resolução de agenda e política/estratégia de retenção impedem declarar elegibilidade. [Contrato](docs/contrato-paralelo-privacidade-2026-10-05.md), [comportamento, evidências e pendências](docs/entrega-privacidade-inventario-2026-10-05.md). Sem merge/publicação desta fatia; produção não verificada.

## Auditoria particular suplementar — 05/10/2026

V1.3 verificada localmente na branch `feat/cloud-privacidade-auditoria-2026-10-05`, código `f8ee4f0`, base comum `c21acd7`, [PR #39 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/39). [Contrato v1](docs/contrato-auditoria-particular-2026-10-05.md), [evidências e composição](docs/entrega-auditoria-particular-2026-10-05.md): 54 novos/83 PostgreSQL selecionados, 30 unitários e quatro Chromium reais aprovados; revisão independente nesta execução Dev #03 sem bugs pendentes. CI/composição ficam pendentes para o orquestrador externo; Devs não fazem merge. PR #36 integrada com CI pós-merge aprovado; estados antigos abaixo são históricos. Inventário readonly/PR #37 independente. Sem publicação, migrations de produção, dados reais ou custos; não abrir acesso empresarial após saída por inferência de preservação mínima.

## Frente financeira — 05/10/2026

PR #36 integrada, base comum `c21acd7`; autorização de merge daquela PR não se transfere às frentes. Branch própria `feat/cloud-financeiro-2026-10-05`, [contrato financeiro/planos](docs/contrato-paralelo-financeiro-planos-2026-10-05.md). Implementação/testes/docs/vault/commits em inglês/push próprio/PR em rascunho autorizados; sem merge, publicação, migrations de produção ou custos. Regras de precisão/arredondamento/seleção temporal aprovadas; dias de corte de acertos ainda pendentes. Preservar G1.2/G2.1/exportação 2/auditoria. Estados abaixo são históricos.

Orquestrador ativado por Gabriel; Dev #02 continua sem merge próprio. Protocolo publicado lido na main `80c9c20` por fetch/leitura, sem trocar branch/merge/rebase; [regras de consulta e retomada](https://github.com/OGabrielcm/app-agendamentos/blob/80c9c20d735a47c73dc0d20898acc14efe58d6e6/docs/protocolo-revisao-cloud-2026-10-05.md). Consultar contrato/reviews/comentários gerais/linhas antes/depois de publicar e responder na própria PR com SHA/evidência. Precisão, arredondamento e seleção temporal aprovados no ADR-55; cortes dos acertos ainda pendentes.

## Integração da PR #36 — 05/10/2026

Gabriel solicitou corrigir e integrar a PR #36 antes das novas frentes; essa autorização substitui a restrição de merge desta PR no repositório atual. Ele confirmou publicação automática ativa em pelo menos um provedor: concluir revisão/CI primeiro e confirmar pausa do acionamento ou preparar uma publicação explicitamente autorizada antes do merge. Nenhuma publicação, migration de produção, custo ou alteração de configuração foi autorizada por esse pedido. [Revisão, regressão real, limites de acesso e continuidade](docs/revisao-pr36-2026-10-05.md); a descrição da [PR #36](https://github.com/OGabrielcm/app-agendamentos/pull/36) registra o resultado final. As autorizações e estados de 02/10 abaixo conservam sua data.

## Continuidade cloud — 02/10/2026

G1.2 reutiliza propostas individuais com escolha explícita/preview pura/lote serializável; cancelamentos incluem leituras e invalidação na transação. G2.1 persiste pares de contatos coincidentes por contexto e decisão pessoas diferentes sem unificar, com nova tabela/FKs Restrict e exportação 2. [Contratos, estado, testes e limites](docs/entrega-retomada-cloud-2026-10-02.md), ADR-50/51. Autorização atual: código/testes/docs/vault/commits/push/PR própria; sem merge, publicação ou migrations de produção. Commits em inglês, nenhum comentário novo no código ou dependência de produção sem aprovação. [PR #36 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/36) aberta; main `66df678`/PR #35 e CI pós-merge confirmados por API. A branch ainda aguarda integração à main/publicação; histórico abaixo mantém suas datas.

Estas orientações valem para todo o projeto, inclusive em novos chats. Leia `CLAUDE.md` para o contexto existente, `PROGRESS.md` para continuidade e os arquivos aplicáveis em `padroes/`. Preserve as instruções e decisões existentes; não reinicie etapas concluídas.

## Organização documental

Pedido de Gabriel registrado em 18/09/2026 e concluído no primeiro recorte v2: este arquivo concentra a entrada para agentes, o changelog existe e o README indexa instalação, ambiente e diagnóstico. O checklist abaixo continua valendo antes de cada commit.

- Consolidar neste `AGENTS.md` o ponto de entrada para agentes, referenciando os padrões existentes sem duplicar ou contradizer regras de `CLAUDE.md`.
- Criar `CHANGELOG.md`, com seção de mudanças ainda não lançadas e registros sustentados pelo Git e pela documentação. Não inventar versões, datas de publicação ou entregas concluídas.
- Incorporar o checklist abaixo ao fluxo documentado anterior aos commits e atualizar o índice de documentação no README.
- Manter as orientações de instalação, solução de problemas e variáveis de ambiente localizáveis por links claros. Reutilizar os documentos existentes; criar referências dedicadas somente se necessário. Nunca registrar valores secretos.
- Registrar a conclusão desta pendência em `PROGRESS.md`, com os arquivos alterados e as verificações realizadas.

## Checklist de documentação antes de preparar um commit

Quando a mudança de código afetar comportamento documentado, atualizar os arquivos correspondentes antes do commit. Avaliar:

- `README.md`;
- `AGENTS.md`;
- `CHANGELOG.md`;
- `DESIGN.md`;
- arquitetura (`ARCHITECTURE.md`, `SDD.md`);
- instalação e configuração;
- API (`docs/api.md`);
- solução de problemas;
- variáveis de ambiente;
- decisões (`ADR.md`, preservando o histórico);
- documentos específicos das funcionalidades afetadas.

Não editar todos os documentos mecanicamente: atualizar apenas os afetados e reconciliar referências. Conferir links locais e correspondência com o comportamento implementado. Alterações exclusivamente documentais não exigem repetir testes de aplicação sem motivo.

O usuário aprovou as regras v2 e a retomada do código em 23/09/2026. O estado e a sequência estão em `PROGRESS.md` e `docs/plano-implementacao-v2.md`. Esta orientação documental não autoriza por si só publicação na base de produção, contratação de serviços ou despesas.

## Ponto de entrada atual

Leia `README.md` para instalação e índice, `PRD-v2.md` e `docs/regras-negocio-v2.md` para produto, os SDDs v2 da fundação, clientes e serviços contextuais para os recortes em desenvolvimento, `ARCHITECTURE.md` para o estado implementado, `ADR.md` para decisões e `PROGRESS.md` para evidências. Os arquivos em `padroes/` continuam sendo a referência por tipo de trabalho; `CLAUDE.md` é um cache curto e não substitui esses contratos. Antes de cada commit de código, aplique o checklist acima e confira links e comportamento afetado.

## Autonomia autorizada neste projeto — 28/09/2026

Gabriel autorizou continuar o roadmap e efetuar merges autonomamente **somente em emmanuelulb/app-agendamentos**. Esta decisão substitui a exigência anterior de pedir autorização a cada merge deste projeto. Manter branch própria, revisão verificável, CI e testes proporcionais; nunca usar essa autorização em outro repositório. Não contratar serviços, aumentar planos ou consumir IA paga; não apagar dados reais. Decisões indispensáveis de produto/custo continuam sendo perguntadas, avançando nas partes independentes.

E-mails começam em caixa de testes local. A nova IA local deve resumir a agenda e explicar períodos livres a partir dos dados autorizados, sem alterar atendimentos. O vault Obsidian portátil está em `vault-app-agendamentos/` e deve ser atualizado enquanto o projeto cresce. Leia `00 Inicio.md` e `01 Estado atual.md` ao retomar uma tarefa. Antes do commit, reconcilie as notas afetadas com os documentos normativos; marque publicado, em revisão e planejado com commit/PR. Não registre segredos, tokens, dumps nem dados reais de clientes. Estado de execução em docs/roadmap-execucao-v2.md.

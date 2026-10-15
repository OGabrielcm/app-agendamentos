# Estado de trabalho do app-agendamentos

Atualização de composição em **15/10/2026, America/Fortaleza**. Esta é a síntese corrente; evidências datadas, contratos e checkpoints conservam suas fontes. Não há promessa de acompanhamento fora da execução ativa.

## Continuação preservada da main #57

A documentação de retomada integrada na #57 permanece em [plano cloud](docs/planejamento/orquestracao-cloud-2026-10-05.md) e [primeira rodada](docs/planejamento/roadmap-execucao-v2.md#primeira-rodada-de-continuação): Luna/Max nos três chats externos/auxiliares, root XHigh solicitado, React vigente e refatoração por recorte. A observação de três chats ativos de 08/10 é datada. A fonte documental `7959ef7` passou nos runs `37846418597`/`37846483914`; main agora `574255d` (#66), sucessora de `1de69af` (#57).

A branch própria do orquestrador compõe a main sem alterar branches externas. A #66 muda o executor de CI e acrescenta seu procedimento; backend, frontend e scripts conservam as árvores testadas da candidata. ADR e PROGRESS foram reconciliados preservando decisões e fontes.

## Organização documental #53 — concluída e integrada

[PR #55](https://github.com/OGabrielcm/app-agendamentos/pull/55), fonte `7b7c897ac1255edd2275a205498a95717fb15fd7`, integrada em `f43bbd9fbb38fc56a51276fb82d35c24f64f2974` com árvore idêntica/CI completo pós-merge. Entradas 88,2% menores, 140 fontes organizadas, 42 testes/269 Markdown/zero defeitos/18 snapshots comprovados. [Evidências completas](docs/evidencias/organizacao-repositorio-2026-10-08.md) e Git conservam fontes/runs; ADR/KNOWLEDGE e 396 arquivos não Markdown preservados. Sem aplicação/produção alterada.

## Base funcional integrada — evidência de 07/10/2026

Main funcional `a06938567466d0b11daa0e560e58a12a7cb123eb` integra #51 → #50 → #49: auditoria profissional readonly parcial, F1 integral manual e prévia M2 readonly. ADR-58/59/60 e o [checkpoint com fontes/runs](docs/planejamento/checkpoint-orquestracao-2026-10-05.md) preservam detalhes de cada merge e pós-merge. CI final da main `37646462722` passou na tentativa 2, sem alteração do verify original; fonte composta `bc302d76f7ad6d99854324593462dd9436ead7b7`: 744 PostgreSQL/30 unitários, 150 mocks, 57 reais e quatro skips existentes separados. #42/#44 já integradas; HOLD histórico superado para Git, sem comprovar publicação/schema. Não atribuir testes de aplicação a registros somente documentais.

## Identidade persistente — integração do orquestrador em revisão

A [PR #64](https://github.com/OGabrielcm/app-agendamentos/pull/64), ponta `678ca0975d72c3e797bfe04ea4791afe507e1624`, compõe #62 sem alterar sua branch `1395bb0`. [Contrato de identidade v0.4](docs/contratos/agenda/contrato-unificacao-identidade-cliente-2026-10-08.md), aprovado em `2e0648f`/CI `37850959660`; ADR-61. A candidata preserva fatos/IDs históricos, grava decisão/participantes/auditoria em Serializable e exporta schemas pessoal 3/empresa 2. Histórico completo de correções e evidências no [handoff Claude](docs/planejamento/handoff-claude-opus-5-5-2026-10-14.md), [checkpoint](docs/planejamento/checkpoint-orquestracao-2026-10-05.md) e [fonte anterior desta síntese](https://github.com/OGabrielcm/app-agendamentos/blob/d30abe42640d08e80f077db093fee160f4f2ade9/PROGRESS.md).

Evidência local da aplicação candidata: 751 PostgreSQL/30 unitários, 156 mocks, 26 Node, 54 Python e três offline; build, formato e EF sem drift. A [jornada Linux equivalente](https://github.com/OGabrielcm/app-agendamentos/pull/64#issuecomment-6177419780), `3716167`/código `63a3fcf`, passou 59 reais/zero falhas/quatro skips, sem retries/flaky/notRun. Os fixes preservam assertions, cobrem backfill/imutabilidade/Down e recarregam timestamps persistidos antes de mapear o fingerprint. Fontes históricas verdes não aprovam novo head; CI de `678ca09` continua obrigatório e aguardando runner. Sem integração ou produção inferida.

## Frentes externas e parada obrigatória — consulta de 14/10

| Dev / frente | Ponta e estado | Próximo passo |
| --- | --- | --- |
| #01 Agenda/identidade | #62 `1395bb0`, aberta; executor recuperado e diagnóstico local publicado. | Orquestrador fecha a composição própria e seus gates. M2 escrita consumirá as regras aprovadas e o contrato atualizado, sem alterar a branch do Dev. |
| #02 Financeiro | #58 `949f9c2`, #59 `6f0af85`, #60 `a9adb69`, #61 `2d815f2`, todas drafts; #61→#60→#58 preservada. | #58 validada localmente; #61 atual 42 testes/272 documentos/zero erros, árvore exata. Compor #59 com identidade: conservar seed terminal e helper transacional de `PrivacyInventoryTests.cs` junto dos cenários F1. F1 correção/devolução continua proposta; F2 recebe regras abaixo. |
| #03 Auditoria temporal | #63 `639665d`, draft; nenhum novo código/resultado observado. | Matriz não amplia whitelist nem cria prova histórica. Novos fatos M2/F2 exigem produtores/consumidores próprios e atomicidade. |

Gabriel aprovou em 14/10: **M2** expira no início do atendimento, não mantém vaga durante os dois aceites, permite desistência antes da efetivação e aprovação empresarial apenas pelo proprietário atual; **primeira F2** usa data de ocorrência e valor positivo, o próprio titular registra/marca paga, mantém histórico pessoal após saída sem ampliar acesso de terceiros. Registro normativo em ADR-62/63, regras §17 e contratos [M2 v0.2](docs/contratos/agenda/contrato-m2-excecao-pontual-2026-10-14-v0.2.md)/[F2 v0.1](docs/contratos/financeiro/contrato-f2-despesa-unica-2026-10-14-v0.1.md), em PR documental separada sobre a composição #64; contrato técnico ainda em revisão e escrita não implementada; essas respostas não aprovam correção/devolução F1 ou outras pendências. Auxiliares foram invocados explicitamente em `gpt-6-luna`/`max`; preferência do root é XHigh, runtime não exposto. Preferência vigente prevalece sobre tabela antiga de modelos.

Prioridade: agenda/unificação → financeiro/planos → administração. Teste manual do usuário só depois de chegar à parada. **Parar antes de IA real, e-mail externo e QA global.** CI padrão e testes proporcionais das PRs continuam exigidos e não são essa campanha global. Não declarar parada atingida enquanto faltar integração/evidência ou regra indispensável das demais trilhas. Comentários compartilham o protocolo, mas não retomam chats; sem promessa de monitoramento fora desta execução.

## Fila de contratos e decisões de produto

| Próximo recorte | Condições pendentes e fonte |
| --- | --- |
| Escrita M2 | As quatro regras aprovadas em 14/10 estão registradas no contrato v0.2 em revisão. Duplo consentimento explícito e revalidação serializável final permanecem necessários; a prévia não implementa escrita nem delegação. [Contrato M2](docs/contratos/agenda/contrato-m2-excecao-pontual-2026-10-07.md). |
| Preço zero, correção/reconfirmação e devolução F1 | Preço zero continua pendente. Decidir direitos sobre outro autor, saída/fim do ciclo, reconfirmação, valor/limite, parcialidade, titular/recebedor e autoridade após encerramento. F1 atual não libera estes fluxos; qualquer transferência aceita, inclusive A→B→A, bloqueia o recorte inicial conforme contrato. [Preparação F1/F2](docs/propostas/preparacao-f1-correcao-devolucao-f2-2026-10-07.md). |
| F2 e acertos | Primeira despesa única recebeu em 14/10 as regras de data/valor/titular/histórico acima; contrato v0.1 registrado em revisão, implementação pendente. Alteração/correção/recorrência/acertos são recortes separados. Previsão não reduz saldo realizado; dias de corte dos acertos continuam pendentes. Profissional recebedor direto empresarial usa financeiro pessoal pago, decisão já aprovada. [Contrato financeiro](docs/contratos/financeiro/contrato-paralelo-financeiro-planos-2026-10-05.md), preparação F1/F2. |
| Novos fatos de auditoria profissional | Whitelist atual não absorve M2/F1 automaticamente. Cada classe exige ação/recurso/contexto, pessoa afetada e raiz de cada participante no instante causal, prova imutável e atomicidade em contrato consumidor/produtor revisado; sem ActorId como prova isolada ou backfill inventado. Saída retira acesso; reentrada exige nova raiz. [Contrato de auditoria](docs/contratos/auditoria/contrato-auditoria-profissional-2026-10-07.md). |
| M3 e transferência de propriedade | Propostas documentais, sem implementação antecipada nem promoção a regra aprovada. [M3](docs/propostas/contrato-m3-ausencias-2026-10-07.md), [propriedade](docs/propostas/contrato-transferencia-propriedade-2026-10-07.md). |

Demais recortes, dependências e pendências ficam no [roadmap de execução v2](docs/planejamento/roadmap-execucao-v2.md), sem serem declarados encerrados por esta reorganização. Ausência de recebimento, financeiro desconhecido e assinatura encerrada não comprovam dívida zero.

## Ambiente e produção — fontes e limites

Inspeções históricas e QA estão no [checkpoint](docs/planejamento/checkpoint-orquestracao-2026-10-05.md) e [handoff Claude](docs/planejamento/handoff-claude-opus-5-5-2026-10-14.md); não provam schema/produção atuais. 403 de hooks/deployments não prova ausência de acionadores. [AGENTS](AGENTS.md) preserva janela/backup/migration, custos, credenciais e dados reais. Consulta atual na retomada abaixo.

## CI em runner self-hosted — 14/10

Franquia Actions esgotada; jobs hospedados falham antes dos steps. Gabriel aprovou runner próprio em container Linux na máquina dele ([ADR-64](ADR.md#adr-64--ci-usa-runner-self-hosted-enquanto-a-franquia-actions-estiver-bloqueada), [procedimento](docs/operacao/ci-runner-self-hosted.md)); workflows passam a `agendamentos-ci`, com os mesmos steps/gates. Sem custo, contratação ou mudança de plano.

## Evidências anteriores

O [snapshot integral de PROGRESS](docs/historico/continuidade/2026-10-08/PROGRESS.md) preserva todos os registros anteriores e suas autorizações datadas; o [índice documental](docs/README.md) organiza snapshots e evidências. Histórico das primeiras fases continua em [PROGRESS-historico-2026-09-08](docs/historico/v1/PROGRESS-historico-2026-09-08.md). ADR/KNOWLEDGE não são reescritos por esta reconciliação.

## Retomada orquestrador II e guarda de publicação — 14/10

Main `574255d` e #64 `4ef414c` conferidas; verify/frontend/documentation e CI pós-merge da main success. [Revisão/evidência #64](https://github.com/OGabrielcm/app-agendamentos/pull/64#issuecomment-6180379497): checkout `68740af` árvore idêntica a `4ef414c`, 751 PostgreSQL/30 unitários, jornadas 59/zero falhas/quatro skips, sem flaky/notRun, runner gabriel-pc-linux. Não atribuir esses checks ao novo HEAD composto; CI próprio e pós-merge continuam gates.

Imagens atuais: Vercel conectado ao repositório, main rastreada para Production Deployment a cada commit. Railway main/production, Auto deploy unavailable por falta de acesso GitHub de membro, Wait for CI ligado na última captura. [Guarda #76](https://github.com/OGabrielcm/app-agendamentos/pull/76)/[procedimento](docs/operacao/vercel-main-git-deploy-guard-2026-10-14.md)/ADR-68 acrescenta somente git.deploymentEnabled.main=false. A pendência do Root Directory foi resolvida pela captura posterior; correção na raiz descrita abaixo. Campos/build/headers/CSP/rewrites/domínios preservados. Composição incorpora a guarda sem mudar backend/scripts/código frontend; review/CI/merge da guarda precedem integração desta ponta. Sem deploy de teste ou produção manual.

Novo ambiente running/conectado, revisions 2/2; rede restricted/package_managers, enforcement unknown, distinta da preferência All; configuração preservada, ferramenta de edição não exposta. Git fetch/push funcionaram com permissão de rede do executor; gh API Forbidden, conector GitHub funcional. Chats externos idle preservados; títulos não comprovam modelo. Nenhum auxiliar invocado nesta retomada; Luna/Max e root XHigh seguem preferências solicitadas.

[Handoff #71](https://github.com/OGabrielcm/app-agendamentos/pull/71)/[fila #67](https://github.com/OGabrielcm/app-agendamentos/pull/67) conservam revisões/propostas anteriores. Pacote externo indisponível: #72 compõe regras de #65; #73/#74/#75 reconstruíram contratos de refs/revisões públicas, preservando drafts/ADR-65/66/67/vault. Sem implementação/integração. Fila documental #58→#60→#61, composição #59, matriz #63, implementação/administração mantidas. Parada antes de IA real, e-mail externo e QA global não atingida. Nenhum merge de aplicação nesta retomada.

## Retomada de 15/10 — root efetivo e nova ponta da guarda

Git/API: main `574255d`, #64 `6485495`, #76 `8bd9fad`; checks dessas fontes concluídos success, sem merge. Captura atual de Gabriel confirma Root Directory Vercel `/`, Project Settings Other e Production Overrides Vite. #76 corrigida: vercel.json raiz só com git.deploymentEnabled.main=false; frontend/configuração/painéis preservados. Filtros CI incluem o JSON raiz, sem alterar runner/steps/timeouts. ADR-69 complementa ADR-68; gates documentais/JSON e CI da nova ponta são exigidos antes do merge. Após guarda/pós-merge, compor #64 e validar sua ponta. #72–#75 CIs documentais verdes nas fontes publicadas; fila restante e parada obrigatória preservadas. Runtime agora spec/observed 22/22, observações atuais, rede restricted/package_managers enforced; sem alterar configuração. Sem deploy de teste ou produção manual.

A #64 compõe agora a correção raiz da #76, fonte `e64aab1`. Backend/scripts/código frontend idênticos à fonte `6485495`; apenas JSON raiz/filtros CI e documentação mudaram. Validação documental local: 42 testes/273 Markdown/zero erros/18 snapshots. Review proporcional confirma regra main=false e preservação dos demais campos/gates. CI da nova ponta e merge/pós-merge ainda pendentes; não confundir fila do runner com falha nem reutilizar verde antigo.

## Composição das regras atualizada — 15/10

#72 preserva integralmente regras/contratos de #65 `2bdd1d4` e compõe #64 `678ca09`/guarda #76 `e64aab1`. ADR-61/62/63/64/68/69 preservados; sem mudança de produto ou aplicação. Regras aprovadas continuam distintas dos contratos técnicos em revisão; CI novo próprio/pós-merge e ordem #76→#64→#72 permanecem gates. Validação local: 42 testes/275 Markdown/zero erros/18 snapshots; comparação de aplicação/configuração com #64 idêntica. Nenhum merge/produção executado.

## Contratos e fila recompostos — 15/10

#73 M2 v0.4, #74 F2 v0.3 e #75 auditoria v0.2 preservam os contratos corrigidos e três drafts originais byte a byte. Stack atualizado com #72 `bfe17ff`, #64 `678ca09` e guarda #76 `e64aab1`; ADR-61 a 69 existentes foram preservados integralmente na composição (65–67 propostas técnicas, 68–69 guarda). Aplicação/configuração idênticas à #64; sem implementação por extensão.

[Revisão da fila documental](docs/evidencias/revisao-fila-documental-2026-10-15.md) registra leitura das fontes/reviews #58/#60/#61/#63 e dependências de #59. Blobs F1 entidade/snapshot/migration idênticos aos inventariados; motivo/auditoria F1 e regras pessoais F2 já aprovadas não são perguntas novas. Pendências de correção/devolução/recorrência/contexto empresarial/retencão mantidas por recorte.

Gabriel informou desktop em casa desligado; CIs serão executáveis à tarde quando runner estiver ligado. Nenhuma dispensa de gates nem novo merge. Validação local desta composição: 42 testes, 282 Markdown/zero erros/18 snapshots; diff/JSON e preservação de fontes/ADRs. CI dos HEADs novos e pós-merge são etapas próprias. Vercel conectado/main automático, guarda raiz só preparada; Railway source conectado, autodeploy indisponível por acesso GitHub, Wait for CI ligado. Nenhum deploy de teste/produção, IA real, e-mail externo ou QA global executado.

## Composição documental F1 e privacidade — 15/10

Gabriel pediu continuar enquanto o runner do Windows fica para a tarde. API GitHub reconfirmou main `574255d`, #64 `678ca09`/CI queued e #77 `a26c6be`/CI pending/queued. A migração unificada permanece separada, domínio Railway existente escolhido, sem corte de produção; preservar patch staged e limites.

Branch própria `docs/orchestrator-f1-legacy-composition-2026-10-15`, sobre #75/`4241608`, compõe #58/#60/#61/#63. [Reconciliação, fontes e dependências](docs/evidencias/composicao-fila-f1-privacidade-2026-10-15.md): quatro documentos byte a byte, produtor atual #58, F1 v0.2 corrigida da #61, F2 antiga qualificada como histórica e matriz sem nova allowlist. Reviews/comentários/linhas das cinco PRs #58–#61/#63 consultados; nenhum merge/fechamento. Fontes F1 preservadas por hash. Regras F2 de 14/10 não são reabertas pelas perguntas antigas; implementação dos produtores continua após contratos aprovados/integrados.

Gate local documental: 42 testes, 287 Markdown, zero defeitos, 18 snapshots e diff sem whitespace incorreto. Aplicação/configuração/scripts permanecem idênticos à #75, sem testes novos de aplicação nesta etapa. A composição seguinte da #59 deve preservar testes da identidade, predicados F1, schema 3 da exportação pessoal testemunha, inventário schema 1 e bloqueadores/Unknown; exige suas próprias verificações PostgreSQL/navegador/CI. Fontes originais e os três chats externos preservados; nenhuma retomada por comentário.

PR documental publicada: [#78](https://github.com/OGabrielcm/app-agendamentos/pull/78), sobre #75, sem integração. Inventário de privacidade permanece schema 1; o schema 3 preservado é o da exportação pessoal usada no teste de ausência de escrita.

## Consumidor F1 composto com identidade — 15/10

Branch própria `feat/orchestrator-privacy-f1-composition-2026-10-15`, sobre #78/`6ff7d535e4ea448a259b54a93222998c6dfca643`. [Contrato consumidor](docs/contratos/privacidade/contrato-consumidor-f1-inventario-2026-10-08.md) copiado byte a byte da #59/`6f0af85`, revisão publicada antes da aplicação original e composição contratual em `cc38712` antes do patch de aplicação. [Evidência e revisão de segurança](docs/evidencias/composicao-consumidor-f1-2026-10-15.md): predicados F1 readonly preservados, sem valores/detalhes; schema 1 de inventário e schema 3 da exportação testemunha não se confundem. Mantidos seed terminal Merged, participantes/helpers e asserts dos autores; teste UI agora afirma literalmente financeiro parcial/sem saldo.

Validação local da aplicação: restore locked, Release sem erros/avisos, formato, 206 PostgreSQL (incluem 33 privacidade), 30 unitários, EF sem drift; baseline #78 passou os 28 testes anteriores de privacidade. Node 22.23.3: formato/26 testes/build, três offline sintéticos; Chromium real: cinco jornadas de privacidade em desktop/celular, zero falhas/skips/flaky/retries/notRun. Sessão descartável encerrada após conferir ownership. Gate documental: 42 testes/289 Markdown/zero defeitos/18 snapshots; diff sem erros. Sem migration ou dependência nova; fontes originais e chats preservados. CI completo remoto, merge e pós-merge pendentes do runner. Migração #77/produção continuam separados; parada antes de IA real, e-mail externo e QA global não atingida.

Publicadas e anexadas: [#78 documental](https://github.com/OGabrielcm/app-agendamentos/pull/78), ponta `6ff7d535e4ea448a259b54a93222998c6dfca643`, e [#79 consumidor F1](https://github.com/OGabrielcm/app-agendamentos/pull/79), aplicação `b0e325df658c6022008b39f52d4f97967e7d6831`. Ambas drafts, sem merge. O registro final seguinte altera somente documentação; testes de aplicação pertencem à árvore preservada de `b0e325d`. CI da ponta final continua pendente do runner; não houve fechamento de PR original.

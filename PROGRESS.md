# Estado de trabalho do app-agendamentos

Atualização de revisão em **14/10/2026**. Esta é a síntese corrente; evidências datadas, contratos e checkpoints conservam suas fontes. Não há promessa de acompanhamento fora da execução ativa.

## Continuação preservada da main #57

[Plano cloud](docs/planejamento/orquestracao-cloud-2026-10-05.md) e [roadmap](docs/planejamento/roadmap-execucao-v2.md#primeira-rodada-de-continuação) preservam responsabilidades, React vigente e preferências Luna/Max/XHigh, sem comprovar runtime. A #66 (`574255d`) mudou somente o executor; fontes e evidências completas permanecem no [checkpoint imutável](https://github.com/OGabrielcm/app-agendamentos/blob/424160864eaa41094da9d79be5b695576802f0ca/PROGRESS.md).

## Organização documental #53 — concluída e integrada

[PR #55](https://github.com/OGabrielcm/app-agendamentos/pull/55), fonte `7b7c897ac1255edd2275a205498a95717fb15fd7`, integrada em `f43bbd9fbb38fc56a51276fb82d35c24f64f2974` com árvore idêntica/CI completo pós-merge. Entradas 88,2% menores, 140 fontes organizadas, 42 testes/269 Markdown/zero defeitos/18 snapshots comprovados. [Evidências completas](docs/evidencias/organizacao-repositorio-2026-10-08.md) e Git conservam fontes/runs; ADR/KNOWLEDGE e 396 arquivos não Markdown preservados. Sem aplicação/produção alterada.

## Base funcional integrada — evidência de 07/10/2026

Main funcional `a06938567466d0b11daa0e560e58a12a7cb123eb`: as três frentes foram revisadas, corrigidas e integradas na ordem #51 → #50 → #49. O fechamento documental posterior não atribui novos testes ou publicação a commits somente documentais.

| Frente | Integração confirmada | Escopo e evidências |
| --- | --- | --- |
| Auditoria profissional #51 | `c078a1391c45c2ea4ddda9c20bd0aa77e61b5b67` | Consulta profissional readonly parcial pela raiz atual. Teto indevido 128/129 corrigido, sem remover proteção contra ciclos/referências incoerentes. [Contrato v1](docs/contratos/auditoria/contrato-auditoria-profissional-2026-10-07.md), [revisão](docs/evidencias/revisao-pr51-orquestrador-2026-10-07.md), [entrega](docs/evidencias/entrega-auditoria-profissional-2026-10-07.md). |
| F1 #50 | `3007222d32818d74f6fde9dac500005ead930465` | Primeiro recebimento manual integral, positivo e após conclusão; idempotência/reconciliação, snapshot monetário e auditoria atômica. Rejeição definitiva não conserva comando incerto. [Contrato v1.2](docs/contratos/financeiro/contrato-f1-recebimento-manual-2026-10-07.md), [revisão](docs/evidencias/revisao-pr50-orquestrador-2026-10-07.md), [entrega](docs/evidencias/entrega-f1-recebimento-manual-2026-10-07.md). |
| M2 #49 | `a06938567466d0b11daa0e560e58a12a7cb123eb` | Opções/prévia reais readonly, sem proposta, reserva, hold, aviso ou fato persistente. Composição preserva helper do Dev e regressões de ambos os autores. [Contrato v0.1](docs/contratos/agenda/contrato-m2-excecao-pontual-2026-10-07.md), [revisão](docs/evidencias/revisao-pr49-orquestrador-2026-10-07.md), [entrega](docs/evidencias/entrega-m2-excecao-pontual-2026-10-07.md). |

CIs exatas e pós-merges das três frentes aprovadas. CI final da main [37646462722](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37646462722) passou na tentativa 2: verify original preservado, somente frontend reexecutado na mesma fonte após limite total do job. Fonte composta `bc302d76f7ad6d99854324593462dd9436ead7b7`: **744 PostgreSQL/30 unitários, 150 mocks, 57 reais e quatro skips existentes separados**; árvores/artefatos conferidos. A íntegra de runs, fontes, correções e limites está no [checkpoint](docs/planejamento/checkpoint-orquestracao-2026-10-05.md) e nas revisões próprias.

ADR-58 auditoria, ADR-59 F1 e ADR-60 M2 conservam decisões distintas. As integrações anteriores #42/#44 e o HOLD histórico de merge estão superados quanto à integração; publicação/schema permanecem separados, sem nova autorização de produção.

## Identidade persistente — integração do orquestrador em revisão

Primeira revisão sobre main `1de69af` (#57); retomada sobre `574255d` (#66). PR #62 continua em `1395bb0312fc6fa2f4c96add8458e5cf0518045c`, aberta e sem merge, com branch e tasks externas preservadas. A composição própria `fix/customer-merge-integration-2026-10-14` foi publicada na [PR #64](https://github.com/OGabrielcm/app-agendamentos/pull/64), inicialmente `8245313`, depois `3716167` (fixture). Composição atual e gates estão na retomada abaixo.

[Contrato v0.4](docs/contratos/agenda/contrato-unificacao-identidade-cliente-2026-10-08.md) aprovado em `2e0648feb49a2131df4f7af2208e88a8fd0cf1f8`, CI documental `37850959660`; versões v0.2/v0.3 fecharam predicados completos das GiSTs, preservação histórica, digest, exports e escritores concorrentes. A implementação candidata grava decisões explícitas e terminais, participantes/projeções de identidade e auditoria atômica em Serializable. IDs históricos, propostas, links, avisos, recebimentos F1 e snapshots permanecem; exports pessoais/empresariais avançam aos schemas 3/2. Triggers/Down protegem a decisão persistida. Grupo acima de dois clientes, conflito de agenda e revisão pendente não são resolvidos automaticamente. ADR-61 e [arquitetura](ARCHITECTURE.md) descrevem o recorte, sem atribuí-lo à main.

O Dev #01 publicou diagnóstico local em [comentário da #62](https://github.com/OGabrielcm/app-agendamentos/pull/62#issuecomment-6171654301): 748 PostgreSQL/30 unitários passaram na fonte original; o runner real reproduziu 11 divergências de DTO/request. A composição do orquestrador corrige os cinco specs existentes mantendo allowlists, negações 404/no-store e assertions. Acrescenta jornada positiva real desktop/celular, backfill de banco preenchido, imutabilidade terminal por SQL e recusa de Down após merge efetivo. A jornada revelou um defeito adicional de precisão: o fingerprint do POST usava data anterior à truncagem PostgreSQL. A API agora recarrega os valores persistidos e mapeia a resposta antes do commit; relógio submicrossegundo prova igualdade exata POST/detalhe/lista/replay. Nenhuma nova dependência de produção ou comentário no código.

Evidências da candidata: **751 PostgreSQL/30 unitários**, zero falhas/skips; TRXs conferidos. Mocks **156/156**, Node **26/26**, Python **54/54**, offline **3/3**, build Release, formatos e EF sem drift. Regressão 17/17 é subconjunto. Jornada positiva usa titular sintético e ciclo exclusivos; fixture escolhe data desocupada mantendo 201. Falhas anteriores estão no [handoff Claude](docs/planejamento/handoff-claude-opus-5-5-2026-10-14.md). Em 14/10, Claude publicou [runner Linux equivalente](https://github.com/OGabrielcm/app-agendamentos/pull/64#issuecomment-6177419780), fonte `3716167`/código `63a3fcf`: **59 reais/zero falhas/quatro skips**, zero retries/flaky/notRun; 156 mocks/26 Node/3 offline. Evidência local não substitui CI da composição. Revisões estáticas cobriram transação/preservação; typecheck isolado E2E não configurado encontrou tipos Node ausentes, sem nova dependência.

CI original #62 e bloqueios hospedados antigos constam no [handoff Claude](docs/planejamento/handoff-claude-opus-5-5-2026-10-14.md); não certificam a composição atual. Preservar runner/gates vigentes.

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

## Retomada de 15/10 — root efetivo e guarda

Captura de Gabriel confirmou Root Directory Vercel `/`, Project Settings Other e Production Overrides Vite. #76 corrigiu somente git.deploymentEnabled.main=false na raiz e filtros CI; ADR-69 complementa ADR-68. Demais campos preservados, sem deploy de teste/manual. Composição #64 preservou aplicação da fonte revisada. [Checkpoint integral](https://github.com/OGabrielcm/app-agendamentos/blob/424160864eaa41094da9d79be5b695576802f0ca/PROGRESS.md) conserva SHAs, validação documental e observações do ambiente datadas. Nova retomada confirmou spec/observed 83/83, rede restricted/package_managers enforced; preferência All ainda não aplicada, sem ferramenta de edição exposta.

## Composição das regras atualizada — 15/10

#72 preserva integralmente regras/contratos de #65 `2bdd1d4` e compõe #64 `678ca09`/guarda #76 `e64aab1`. ADR-61/62/63/64/68/69 preservados; sem mudança de produto ou aplicação. Regras aprovadas continuam distintas dos contratos técnicos em revisão; CI novo próprio/pós-merge e ordem #76→#64→#72 permanecem gates. Validação local: 42 testes/275 Markdown/zero erros/18 snapshots; comparação de aplicação/configuração com #64 idêntica. Nenhum merge/produção executado.

## Contratos e fila recompostos — 15/10

#73 M2 v0.4, #74 F2 v0.3 e #75 auditoria v0.2 preservam os contratos corrigidos e três drafts originais byte a byte. Stack atualizado com #72 `bfe17ff`, #64 `678ca09` e guarda #76 `e64aab1`; ADR-61 a 69 existentes foram preservados integralmente na composição (65–67 propostas técnicas, 68–69 guarda). Aplicação/configuração idênticas à #64; sem implementação por extensão.

[Revisão da fila documental](docs/evidencias/revisao-fila-documental-2026-10-15.md) registra leitura das fontes/reviews #58/#60/#61/#63 e dependências de #59. Blobs F1 entidade/snapshot/migration idênticos aos inventariados; motivo/auditoria F1 e regras pessoais F2 já aprovadas não são perguntas novas. Pendências de correção/devolução/recorrência/contexto empresarial/retencão mantidas por recorte.

Checkpoint anterior: desktop estava desligado. Na retomada, #76/#64/#72/#73 integradas; pós-merge #73 Documentation CI 38816502712 success na main 2739338. Runner disponibilizado por Gabriel; novos CIs continuam obrigatórios. Validação local desta composição: 42 testes, 282 Markdown/zero erros/18 snapshots; diff/JSON e preservação de fontes/ADRs. CI dos HEADs novos e pós-merge são etapas próprias. Vercel conectado/main automático, guarda raiz só preparada; Railway source conectado, autodeploy indisponível por acesso GitHub, Wait for CI ligado. Nenhum deploy de teste/produção, IA real, e-mail externo ou QA global executado.

Revisão M2 de 15/10: §9.3 esclarece que coincidência integral reserva/snapshot é validada na efetivação. Remarcação/transferência posterior legítima não reescreve a origem M2; consultas/projeções verificam fatos imutáveis e campos estáveis. Regressão futura cobre alteração aceita e identidade posterior; consumidor #75 deve acompanhar. Sem nova regra/DTO/digest ou código nesta PR.

M2 também registra ObservedIdentityReviewId imutável somente em Create: compara a revisão observada na criação à corrente para detectar Source/Survivor posteriores, inclusive com timestamps iguais. Elimina dependência da ordenação do relógio sem alterar regra, DTO ou FactsDigest. SQL/testes futuros conferem a prova e o consumidor #75 acompanha; revisão/CI exigidos na nova ponta.

Auditoria v0.2 acompanha as duas correções M2: prova estrutural ObservedIdentityReviewId em Create e distinção entre origem integral na efetivação e campos estáveis posteriores. F2 permanece sem alteração. Aprovação anterior da parte M2 foi suspensa; nova revisão/CI exigidos antes de integrar #75.

# Estado de trabalho do app-agendamentos

Atualização de revisão em **15/10/2026**. Esta é a síntese corrente; evidências datadas, contratos e checkpoints conservam suas fontes. Não há promessa de acompanhamento fora da execução ativa.

## Continuidade e organização preservadas

A organização #55 e retomada #57/#66 conservam fontes nos [registros integrais anteriores](https://github.com/OGabrielcm/app-agendamentos/blob/de28171920c199f6436d732fc777082b07802c95/PROGRESS.md) e na [evidência documental](docs/evidencias/organizacao-repositorio-2026-10-08.md). Luna/Max nos Devs/auxiliares e XHigh no root são preferências; registrar somente configuração comprovada. A #66 mantém gates e scripts, migrando CI para agendamentos-ci.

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

CI da fonte original #62: verify e documentação success, frontend failure. CIs recentes de #58/#61/#63 e #59 não executam steps por limite/cobrança Actions; screenshot do usuário registra 2.000/2.000 minutos e US$ 0 faturável. Em 14/10, jobs 115925919581/115567858217 continuam failure antes dos steps, com anotação de billing/spending limit. Não houve rerun, mudança de custos/gates, merge ou publicação. Testes cloud locais foram autorizados; equivalência com gates remotos não foi presumida.

## Frentes externas e parada obrigatória — consulta de 14/10

| Dev / frente | Ponta e estado | Próximo passo |
| --- | --- | --- |
| #01 Agenda/identidade | #62 `1395bb0`, aberta; executor recuperado e diagnóstico local publicado. | Orquestrador fecha a composição própria e seus gates. M2 escrita consumirá as regras aprovadas e o contrato atualizado, sem alterar a branch do Dev. |
| #02 Financeiro | #58 `949f9c2`, #59 `6f0af85`, #60 `a9adb69`, #61 `2d815f2`, todas drafts; #61→#60→#58 preservada. | #58 validada localmente; #61 atual 42 testes/272 documentos/zero erros, árvore exata. Compor #59 com identidade: conservar seed terminal e helper transacional de `PrivacyInventoryTests.cs` junto dos cenários F1. F1 correção/devolução continua proposta; F2 recebe regras abaixo. |
| #03 Auditoria temporal | #63 `639665d`, draft; nenhum novo código/resultado observado. | Matriz não amplia whitelist nem cria prova histórica. Novos fatos M2/F2 exigem produtores/consumidores próprios e atomicidade. |

Gabriel aprovou em 14/10: **M2** expira no início do atendimento, não mantém vaga durante os dois aceites, permite desistência antes da efetivação e aprovação empresarial apenas pelo proprietário atual; **primeira F2** usa data de ocorrência e valor positivo, o próprio titular registra/marca paga, mantém histórico pessoal após saída sem ampliar acesso de terceiros. Registro normativo em mudança documental separada; essas respostas não aprovam correção/devolução F1 ou outras pendências. Auxiliares foram invocados explicitamente em `gpt-6-luna`/`max`; preferência do root é XHigh, runtime não exposto. Preferência vigente prevalece sobre tabela antiga de modelos.

Prioridade: agenda/unificação → financeiro/planos → administração. Teste manual do usuário só depois de chegar à parada. **Parar antes de IA real, e-mail externo e QA global.** CI padrão e testes proporcionais das PRs continuam exigidos e não são essa campanha global. Não declarar parada atingida enquanto faltar integração/evidência ou regra indispensável das demais trilhas. Comentários compartilham o protocolo, mas não retomam chats; sem promessa de monitoramento fora desta execução.

## Fila de contratos e decisões de produto

| Próximo recorte | Condições pendentes e fonte |
| --- | --- |
| Escrita M2 | As quatro regras foram aprovadas em 14/10 e serão registradas no contrato próprio. Duplo consentimento explícito e revalidação serializável final permanecem necessários; a prévia não implementa escrita nem delegação. [Contrato M2](docs/contratos/agenda/contrato-m2-excecao-pontual-2026-10-07.md). |
| Preço zero, correção/reconfirmação e devolução F1 | Preço zero continua pendente. Decidir direitos sobre outro autor, saída/fim do ciclo, reconfirmação, valor/limite, parcialidade, titular/recebedor e autoridade após encerramento. F1 atual não libera estes fluxos; qualquer transferência aceita, inclusive A→B→A, bloqueia o recorte inicial conforme contrato. [Preparação F1/F2](docs/propostas/preparacao-f1-correcao-devolucao-f2-2026-10-07.md). |
| F2 e acertos | Primeira despesa única recebeu em 14/10 as regras de data/valor/titular/histórico acima; falta publicar contrato e implementar. Alteração/correção/recorrência/acertos são recortes separados. Previsão não reduz saldo realizado; dias de corte dos acertos continuam pendentes. Profissional recebedor direto empresarial usa financeiro pessoal pago, decisão já aprovada. [Contrato financeiro](docs/contratos/financeiro/contrato-paralelo-financeiro-planos-2026-10-05.md), preparação F1/F2. |
| Novos fatos de auditoria profissional | Whitelist atual não absorve M2/F1 automaticamente. Cada classe exige ação/recurso/contexto, pessoa afetada e raiz de cada participante no instante causal, prova imutável e atomicidade em contrato consumidor/produtor revisado; sem ActorId como prova isolada ou backfill inventado. Saída retira acesso; reentrada exige nova raiz. [Contrato de auditoria](docs/contratos/auditoria/contrato-auditoria-profissional-2026-10-07.md). |
| M3 e transferência de propriedade | Propostas documentais, sem implementação antecipada nem promoção a regra aprovada. [M3](docs/propostas/contrato-m3-ausencias-2026-10-07.md), [propriedade](docs/propostas/contrato-transferencia-propriedade-2026-10-07.md). |

Demais recortes, dependências e pendências ficam no [roadmap de execução v2](docs/planejamento/roadmap-execucao-v2.md), sem serem declarados encerrados por esta reorganização. Ausência de recebimento, financeiro desconhecido e assinatura encerrada não comprovam dívida zero.

## Ambiente e produção — inspeção corrente e limites

Consulta de 14/10: runtime conectado/em execução, revisions 2/2 e observações atuais; unrestricted com enforcement unknown. Política de startup v1 unrestricted; Git read, API de repositório/permissões, PRs, reviews e CI funcionam com a autenticação existente. .NET 10.0.400, Node 22.23.3 e Docker local 28.4.0 funcionam. Configuração atual e scripts preservados, sem novo rascunho/salvamento stale. QA sintético próprio com API/UI saudáveis, IA/assistente false; runner reinicia somente sua API registrada. Nenhuma credencial ou dado real exposto.

O [checkpoint de 07/10](docs/planejamento/checkpoint-orquestracao-2026-10-05.md) registra runtime conectado/em execução, revisions spec/observed 2/2, observações atuais naquela consulta, modo unrestricted e enforcement unknown. Draft revision 2 preservado; Git/API funcionaram com autenticação existente, sem exposição/substituição de credenciais. Configuração salva e runtime observado são evidências distintas, não uma inspeção nova desta tarefa.

QA integrado sintético de fonte `bc302d7`, com árvore idêntica à main funcional, respondeu API/UI 200 e tinha **28 migrations**, última `20261007133522_AddManualBookingReceipts`; IA/assistente false. Manifesto privado em `work/ui-qa-orchestrator-integrated/environment.json`; startup reutilizou sessão saudável. Isso prova prontidão do bootstrap/schema observado, não uma campanha funcional global. QA global local continua adiado; CI padrão completa permanece exigida quando aplicável.

Hooks/deployments retornaram **403** novamente em 14/10: não existe prova nova de ausência/pausa de acionamento dos provedores. Constatações de instalações em #42/#44 são datadas; CI versionada não executa deploy. Produção/schema exigem janela própria, backup final, imagem/delta e migration antes do startup. Nenhum deploy/migration/startup manual de produção, custo, credencial, dependência de produção ou dado real foi alterado por esta organização.

Autorizações e restrições vigentes estão em [AGENTS](AGENTS.md); responsabilidades e retomada em [plano](docs/planejamento/orquestracao-cloud-2026-10-05.md) e [protocolo](docs/planejamento/protocolo-revisao-cloud-2026-10-05.md). Comentários não retomam chats; próxima rodada precisa de acionamento efetivo, sem monitoramento futuro prometido.

## CI em runner self-hosted — 14/10

Franquia Actions esgotada; jobs hospedados falham antes dos steps. Gabriel aprovou runner próprio em container Linux na máquina dele ([ADR-64](ADR.md#adr-64--ci-usa-runner-self-hosted-enquanto-a-franquia-actions-estiver-bloqueada), [procedimento](docs/operacao/ci-runner-self-hosted.md)); workflows passam a `agendamentos-ci`, com os mesmos steps/gates. Sem custo, contratação ou mudança de plano.

## Evidências anteriores

O [snapshot integral de PROGRESS](docs/historico/continuidade/2026-10-08/PROGRESS.md) preserva todos os registros anteriores e suas autorizações datadas; o [índice documental](docs/README.md) organiza snapshots e evidências. Histórico das primeiras fases continua em [PROGRESS-historico-2026-09-08](docs/historico/v1/PROGRESS-historico-2026-09-08.md). ADR/KNOWLEDGE não são reescritos por esta reconciliação.

## Retomada de 15/10 — integração e coordenação

API consultada em 15/10: main **de28171920c199f6436d732fc777082b07802c95**. A [versão integral anterior desta síntese](https://github.com/OGabrielcm/app-agendamentos/blob/de28171920c199f6436d732fc777082b07802c95/PROGRESS.md) preserva as observações de 14/10 e etapas da guarda, sem aplicá-las como estado corrente. Seções anteriores desta página são checkpoints datados; o estado reconciliado abaixo prevalece.

- **#76 integrada:** fonte e64aab1, merge ae53f376; guarda git.deploymentEnabled.main=false na raiz Vercel efetiva `/`, sem alterar demais campos. Pós-merge Backend 38799073578 e Docs 38799073581 success: 744 PostgreSQL/30 unitários/54 Python; Node25/mocks150/offline3/jornadas57 aprovadas, quatro skips existentes, zero falhas/flaky/notRun.
- **#64 integrada:** fonte f14d1501 recomposta sobre #76, árvore faa7412b idêntica à fonte 678ca097; merge de281719. Pré-merge Backend 38799228387 e Docs 38799228383/38799219945 success: 751 PostgreSQL/30 unitários/54 Python, Node26/mocks156/offline3/jornadas59, quatro skips existentes, zero falhas/flaky/notRun. **Pós-merge 38805093864/38805093857 em andamento**, sem aprovação antecipada. GitHub marcou #62 merged por ancestralidade; justificativa conclusiva aguarda pós-merge.
- **#72 recomposta:** da1a2085 sobre main de281719, árvore 0064783f idêntica à bfe17ff5; Docs 38805211834/38805203781 pendentes. Nenhum merge adicional antes do pós-merge #64 e CI próprio. Fila #72 → #73 → #74 → #75 → #78 → #79; #77 a26c6be4 separada. Reconsultar ponta, reviews/comentários, base e CI antes de cada merge, com proteção de SHA e pós-merge. Fontes externas/branches preservadas.

[Coordenação vigente](docs/planejamento/coordenacao-codex-claude-2026-10-15.md): Codex integrador principal, responsável por memória/contratos e implementação M2 escrita/auditoria; Claude em clones próprios implementa A1/UI grants, F2 v0.3 e A2 após contrato, somente drafts com CI verde e “Pronto para revisão do orquestrador”. CanManageUsers global já existe: conferir, sem reimplementar. Migrations uma por vez; último integrador recria somente sua migration não integrada/aplicada sobre nova main.

**F2 v0.3 aprovada tecnicamente na #74**, fonte c3877217/blob277264ec, sem mudança semântica planejada; aviso na PR antes de alterar. Tabelas PersonalExpenses/PersonalExpensePayments e exclusão nominal de DespesaPessoal.Criada/MarcadaPaga da auditoria global antes de ordenar/Take/projetar são gates de privacidade. Contratos M2 v0.4/auditoria v0.2 têm revisão técnica publicada, integração/implementação pendentes. **A2:** Gabriel decidiu somente administrador global CanManageUsers; [contrato técnico proposto](docs/contratos/financeiro/contrato-a2-ciclo-pago-empresa-2026-10-15.md), ADR-70; não implementado.

Railway lido antes de #64: configuração live sem source Git; patch staged 62fc9e15 preservado com repo/main/checkSuites, sem apply/deploy. Último deployment observado d3d74e83, sucesso/redeploy sem commitHash; isso não comprova publicação da main. Vercel root `/` informado em captura e guarda main=false versionada; sem inferir readback do painel não acessível. Sem ação de produção/teste de deploy. **CD automático só depois da parada.**

Somente gabriel-pc-linux tem atribuição comprovada nos jobs; instâncias -2/-3 são plano informado, ainda sem prova de execução. PC/Docker ligados são necessários. Ambiente cloud conserva rede restricted/package_managers, distinta da preferência All; sem ferramenta de edição vigente ou reaplicação stale_base. Baseline local M2 nesta fonte de aplicação: 208 PostgreSQL aprovados, zero falhas/skips (178 no recorte e 30 de unificação em TRXs distintos).

A parada antes de **IA real, e-mail externo e QA global** não foi atingida; CI padrão/jornadas proporcionais continuam obrigatórios. [Handoffs #71](https://github.com/OGabrielcm/app-agendamentos/pull/71)/[#67](https://github.com/OGabrielcm/app-agendamentos/pull/67) preservados. Comentários não retomam chats inativos; três Devs cloud externos permanecem preservados.

Continuidade adicional de Gabriel: commit/push por etapa funcional, draft desde o primeiro commit, bilhete na PR ao fim do turno. Claude é integrador reserva somente quando a janela do Codex se esgotar, com revisão explícita na ponta + CI verde, SHA esperado/providers/pós-merge e comentário “integrado como reserva”; sem aprovação de contratos/produto. Codex lê esses registros ao renovar. [Regras integrais](docs/planejamento/coordenacao-codex-claude-2026-10-15.md).

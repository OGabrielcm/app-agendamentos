# Estado de trabalho do app-agendamentos

Atualização de revisão em **14/10/2026**. Esta é a síntese corrente; evidências datadas, contratos e checkpoints conservam suas fontes. Não há promessa de acompanhamento fora da execução ativa.

## Continuação preservada da main #57

A documentação de retomada integrada na #57 permanece em [plano cloud](docs/planejamento/orquestracao-cloud-2026-10-05.md) e [primeira rodada](docs/planejamento/roadmap-execucao-v2.md#primeira-rodada-de-continuação): Luna/Max nos três chats externos/auxiliares, root XHigh solicitado, React vigente e refatoração por recorte. A observação de três chats ativos de 08/10 é datada. A fonte documental `7959ef7` passou nos runs `37846418597`/`37846483914`; main agora `574255d` (#66), sucessora de `1de69af` (#57).

A branch própria do orquestrador compõe a main sem alterar branches externas. A #66 muda o executor de CI e acrescenta seu procedimento; backend, frontend e scripts conservam as árvores testadas da candidata. ADR e PROGRESS foram reconciliados preservando decisões e fontes.

## Organização documental #53 — concluída e integrada

Gabriel autorizou planejar e aplicar a [demanda #53](https://github.com/OGabrielcm/app-agendamentos/issues/53). A [PR #55](https://github.com/OGabrielcm/app-agendamentos/pull/55), fonte `7b7c897ac1255edd2275a205498a95717fb15fd7`, foi integrada em `f43bbd9fbb38fc56a51276fb82d35c24f64f2974`, sobre a base documental `a92f7ff`. Pais e árvore do merge idêntica à fonte aprovada foram conferidos. O CI completo e documental pós-merge passaram; o fechamento documental registra essas fontes e a issue conserva o protocolo de encerramento.

| Ideia implementada | Resultado verificável |
| --- | --- |
| Entradas e continuidade | README/AGENTS/CLAUDE/PROGRESS/vault 00/01 têm papéis distintos; seis entradas 88,2% menores na fonte publicada, dentro dos budgets. Gates e autorizações preservados; 18 snapshots integrais com caminho/SHA/hash de origem. |
| Catálogo e navegação por finalidade/domínio | 140 documentos organizados com 69 atalhos e fragmentos conhecidos; propostas/contratos parciais conservam limites. [Índice](docs/README.md), [catálogo](docs/documentation-contract.json), [arquitetura](ARCHITECTURE.md) e [scripts](scripts/README.md). |
| Manutenção e CI documental | Validador stdlib com 42 testes e CI próprio em PR/push. 269 Markdown catalogados, zero defeitos correntes, baseline com 24 destinos ausentes/um fragmento inválido demonstrado. Guias locais reconciliados com v2. |

[Revisão e evidências](docs/evidencias/organizacao-repositorio-2026-10-08.md) registram fonte/runs/limites. CIs push/PR na ponta exata aprovadas: backend/frontend [37774878533](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37774878533)/[37774942411](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37774942411), documental [37774878675](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37774878675)/[37774942396](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37774942396). Pós-merge documental [37777086256](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37777086256) aprovado; backend/frontend [37777086220](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37777086220) aprovado.

ADR/KNOWLEDGE e os 396 arquivos originais não Markdown seguem byte a byte. Aplicação, testes de aplicação, schema/migrations, locks, executáveis operacionais e trabalho externo não foram alterados. O fechamento passa pelo gate documental da sua própria ponta; resultados pertencem às fontes indicadas e não comprovam produção, IA real, e-mail externo ou aceite humano.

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

## Ambiente e produção — inspeção corrente e limites

Executor anterior, consulta de 14/10: runtime em execução, revisions 2/2, unrestricted com enforcement unknown; Git/API/PRs/CI acessíveis com a autenticação existente; .NET 10.0.400, Node 22.23.3 e Docker 28.4.0 funcionavam. QA sintético próprio com IA/assistente false; runner reinicia somente sua API registrada. Nenhuma credencial ou dado real exposto.

Inspeções de runtime de 07/10 permanecem no [checkpoint](docs/planejamento/checkpoint-orquestracao-2026-10-05.md); configuração salva e runtime observado são evidências distintas, não inspeção nova.

QA integrado sintético de fonte `bc302d7`, com árvore idêntica à main funcional, respondeu API/UI 200 e tinha **28 migrations**, última `20261007133522_AddManualBookingReceipts`; IA/assistente false. Manifesto privado em `work/ui-qa-orchestrator-integrated/environment.json`; startup reutilizou sessão saudável. Isso prova prontidão do bootstrap/schema observado, não uma campanha funcional global. QA global local continua adiado; CI padrão completa permanece exigida quando aplicável.

Hooks/deployments retornaram **403** novamente em 14/10: não existe prova nova de ausência/pausa de acionamento dos provedores. Constatações de instalações em #42/#44 são datadas; CI versionada não executa deploy. Produção/schema exigem janela própria, backup final, imagem/delta e migration antes do startup. Nenhum deploy/migration/startup manual de produção, custo, credencial, dependência de produção ou dado real foi alterado por esta organização.

Autorizações e restrições vigentes estão em [AGENTS](AGENTS.md); responsabilidades e retomada em [plano](docs/planejamento/orquestracao-cloud-2026-10-05.md) e [protocolo](docs/planejamento/protocolo-revisao-cloud-2026-10-05.md). Comentários não retomam chats; próxima rodada precisa de acionamento efetivo, sem monitoramento futuro prometido.

## CI em runner self-hosted — 14/10

Franquia Actions esgotada; jobs hospedados falham antes dos steps. Gabriel aprovou runner próprio em container Linux na máquina dele ([ADR-64](ADR.md#adr-64--ci-usa-runner-self-hosted-enquanto-a-franquia-actions-estiver-bloqueada), [procedimento](docs/operacao/ci-runner-self-hosted.md)); workflows passam a `agendamentos-ci`, com os mesmos steps/gates. Sem custo, contratação ou mudança de plano.

## Evidências anteriores

O [snapshot integral de PROGRESS](docs/historico/continuidade/2026-10-08/PROGRESS.md) preserva todos os registros anteriores e suas autorizações datadas; o [índice documental](docs/README.md) organiza snapshots e evidências. Histórico das primeiras fases continua em [PROGRESS-historico-2026-09-08](docs/historico/v1/PROGRESS-historico-2026-09-08.md). ADR/KNOWLEDGE não são reescritos por esta reconciliação.

## Regras M2/F2 e transferência para Claude Opus 5.5 — 14/10

Registro normativo M2/F2: regras §17, ADR-62/63, contratos novos, índice/catálogo, roadmap e vault reconciliados na branch `docs/m2-f2-approved-rules-2026-10-14` ([PR #65](https://github.com/OGabrielcm/app-agendamentos/pull/65)), que compõe a ponta `3716167` da #64 por merge, sem reescrever branches nem mudar aplicação/schema/dependências. Regras de produto aprovadas; API/DTOs e composição temporal/identidade ainda exigem revisão técnica antes da escrita. GitHub CI permanece etapa distinta.

Gabriel pediu continuidade por limite da sessão. [Prompt e checkpoint](docs/planejamento/handoff-claude-opus-5-5-2026-10-14.md) registram #64/código `63a3fcf`, #65/regras `239f3f5`, evidências e dependências; ambas abertas/drafts, nenhuma integração. O QA preparado no executor anterior não é acessível ao novo executor Windows, onde o Docker local não inicia; runner integral, PostgreSQL e jornadas reais na fonte final seguem pendentes. Parada combinada mantida.

## Retomada Codex pela fila #67 — 14/10

Gabriel pediu seguir o handoff da #67, fonte `0dc526d`, e paralelizar Luna/Max. Main `574255d` integra #66; verify/frontend/documentation pós-merge passaram no runner próprio. Composição #64 mantém árvores backend/frontend/scripts, ADR-61/64 e snapshots; 42 testes documentais/272 Markdown passaram, zero erros. CI da nova ponta e pós-merge permanecem gates. API retorna 403 para runners/hooks/deployments; environments: zero. Runtime conectado, spec/observed 2/2, unrestricted com enforcement unknown, sem conexões Railway/Vercel disponíveis. Gabriel pediu ajuda na verificação dos painéis; deploy automático atual não confirmado. Nenhum merge de aplicação ou produção nesta retomada.

Três auxiliares invocados em `gpt-6-luna`/`max` revisaram #68 M2 (`6126d9c`), #69 F2 (`a8eeaac`) e #70 auditoria (`b25c086`), sobre #65 (`2bdd1d4`). Preparam propostas alinhadas: nomes/provas/relógios, terminalidade M2, proteção/privacidade F2. Regras aprovadas preservadas; sem escrita implementada. Dev01 Agenda/M2, Dev02 Financeiro/F2, Dev03 Auditoria; orquestrador compõe arquivos compartilhados. Comentários não retomam chats. Parada antes de IA real, e-mail externo e QA global mantida; administração segue o handoff #67.

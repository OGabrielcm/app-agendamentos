# Estado de trabalho do app-agendamentos

Atualização de revisão em **17/10/2026**. Não há promessa de acompanhamento fora da execução ativa.

## Continuação preservada da main #57

[Plano cloud](docs/planejamento/orquestracao-cloud-2026-10-05.md) e [roadmap](docs/planejamento/roadmap-execucao-v2.md#primeira-rodada-de-continuação) preservam responsabilidades, React e preferências de modelos; runtime não exposto. A #66 mudou somente o executor. [Checkpoint integral](https://github.com/OGabrielcm/app-agendamentos/blob/c3877217c50c630ff63c54f9facb0cb1dabc45de/PROGRESS.md) conserva fontes/evidências datadas.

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

## Identidade persistente — integrada pela #64

A composição própria preservou a branch do Dev #01 (#62) e integrou a identidade em de28171920c199f6436d732fc777082b07802c95. [Contrato v0.4](docs/contratos/agenda/contrato-unificacao-identidade-cliente-2026-10-08.md), ADR-61 e o [checkpoint integral](https://github.com/OGabrielcm/app-agendamentos/blob/3d2bf43320e1521f25f053905395c9b12bd02311/PROGRESS.md) conservam fontes/revisões/execuções. #62 incorporada por ancestralidade, autoria preservada.

Decisão Merged, escolhas explícitas e participantes resolvem identidade corrente, preservando IDs históricos, F1, propostas, links e comunicação. Triggers/Down protegem o histórico; exportações pessoal/empresarial usam schemas 3/2. Reload transacional assegura igualdade exata de datas/fingerprint de POST, detalhe, lista e replay em microssegundos. Fixture manteve assertions e acrescentou jornada positiva, backfill preenchido e ataques SQL. Pós-merge Backend 38805093864/Docs 38805093857 success; contagens no registro de integrações abaixo. CI não comprova produção.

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

## Integrações e retomada de 16/10

Os checkpoints detalhados de 14–15/10, revisões, fontes e estados datados permanecem no [registro imutável](https://github.com/OGabrielcm/app-agendamentos/blob/954169804c4045c7b086eace542ba6fbfdfa4563/PROGRESS.md) e nos handoffs [#71](https://github.com/OGabrielcm/app-agendamentos/pull/71)/[#67](https://github.com/OGabrielcm/app-agendamentos/pull/67). Não tomar campos históricos de providers ou runner por estado presente.

Main confirmada por API em 17/10: 284fe8481aaf40114a083fe6dc95e7bd82cbd813, integração A1 #84; pós-merge Backend 38953067403 success na tentativa 2 e Docs 38953067367 success. Verify: 756 PostgreSQL/30 unitários/54 Python e EF sem drift; frontend final: 26 Node/159 mocks/3 offline/59 reais, zero falhas/flaky/notRun, quatro skips existentes. Tentativa 1 teve 200 esperado/409 no cancelamento company-pilot; artefato 12070258521 preservado e reexecução só do job frontend passou, sem alteração de código e sem causa raiz comprovada. Ordem anterior concluída #76 → #64 → #72 → #73 → #74 → #75 → #78 → #79 → #80, com pós-merges aprovados e encerramentos justificados preservados nas respectivas PRs e no registro imutável acima.

M2 v0.4 aprovada: §9.3 distingue origem integral na efetivação de campos estáveis posteriores após remarcação/transferência legítima. Create.ObservedIdentityReviewId prova estruturalmente unificação Source/Survivor posterior, mesmo com timestamps iguais; não altera DTO/FactsDigest. Auditoria v0.2 na #75 acompanha ambos os ajustes e exige nova revisão/CI. F2 v0.3 aprovada na #74 mantém titularidade, dois fatos imutáveis, gate operacional e consulta de comando sem chave própria = 200 NotFound; detalhe/pagamento alheios = 404. Versões originais e ADRs preservados.

#75 integrada em d3353c2; pós-merge Documentation CI 38893337730 success, árvore idêntica à fonte 55139c2; #70 encerrada por composição. Sem aplicação alterada; ADR-65/66/67 acrescentadas ao fim do arquivo para preservar integralmente o prefixo já integrado. [Revisão documental](docs/evidencias/revisao-fila-documental-2026-10-15.md) conserva análise da fila #58/#60/#61/#63, dependências #59, blobs F1 e limites. Fila documental #75 → #78 → #79 concluída; #77 hosting Railway permanece separada, sem deploy/CD. Novo CI da ponta e pós-merge são gates próprios; não reutilizar verde de outra base.

A1 #84 integrada em 284fe848; #81 integrada por ancestralidade, original 85f4e29 preservado. Fonte aprovada 13b748a e checkout PR c5ceca7 com árvore 1e679c14 idêntica à main. Push 38946142765/PR 38946193830 e pós-merge success (tentativa 2). Por execução: 756 PostgreSQL/30 unitários/54 Python, 26 Node/159 mocks/3 offline/59 reais; zero falhas/flaky/notRun, quatro skips existentes. Ordem de 17/10: decisões #86 → F2 #83 → contrato A2 #85 → concluir M2 #82; relatório da parada após M2/F2/A2 integradas. #77 separada.

Guarda root vercel.json da #76 main=false integrada; Root Directory `/` comprovado em captura. Demais campos preservados; preview verde não mede produção. Último readback Railway separa configuração live sem source Git de patch source/main/Wait for CI staged não aplicado; não aceitar/deployar patch nem inferir normalização Git da inspeção histórica. Atualizar readback antes de mudança que possa publicar. Ambiente cloud spec/observed 146/146, rede restricted/package_managers enforced, preferência All ainda não aplicada; sem ferramenta de edição exposta. Três runners foram comprovados por atribuição de jobs; PC precisa permanecer acordado com Docker para novos CIs. Sem promessa de acompanhamento fora da execução ativa.

IA real, e-mail externo, QA global e CD continuam na parada obrigatória, ainda não atingida. Nenhuma publicação, migration/startup de produção ou dados reais nesta retomada. Regras de continuidade aprovadas pelo usuário: commit/push por etapa funcional, bilhete por PR e reserva Claude apenas sob janela Codex esgotada, revisão explícita no SHA atual, CI verde, conferência de providers e pós-merge, uma integração por vez. Ausência de atividade GitHub não comprova janela esgotada.

## Fila documental F1 composta — 16/10

#78 integrada em 3d2bf43, pós-merge Documentation CI 38894420378 success; #58/#60/#61/#63 encerradas por composição com fontes/branches preservadas. Preserva byte a byte quatro fontes #58/#61/#63 e as correções de #60 incorporadas pela #61. [Evidência datada](docs/evidencias/composicao-fila-f1-privacidade-2026-10-15.md) distingue proposta F1 de regras F2 aprovadas; matriz temporal não amplia allowlists. Inventário permanece schema 1; schema 3 é a exportação pessoal testemunha readonly. Aplicação/configuração/scripts idênticos à main. 42 testes documentais/validação zero erros, CI da nova ponta e pós-merge obrigatórios antes da #79. Fontes/branches/chats externos preservados. #77 separada, sem publicação.

## Consumidor de privacidade F1 — composição de 16/10

#79 integrada em aaa20bb pela fonte 05fd008; árvore 0d384dd94958be9b4b70f66d3efc2da7bd9d7c28 idêntica ao checkout testado f656db5. Aplicação preserva a fonte 0c52677 antes validada. Arquitetura reconciliada com identidade já integrada e ausência de hold M2. [Evidência](docs/evidencias/composicao-consumidor-f1-2026-10-15.md) preserva comparação baseline (28 testes de privacidade), 206 PostgreSQL (33 privacidade incluídos), 30 unitários e cinco jornadas reais selecionadas; não somar subconjuntos nem atribuir essas execuções ao novo CI. CI da ponta Backend 38895087617/Docs 38895087117/38895080225 success: 756 PostgreSQL, 30 unitários, 54 Python, 26 Node, 156 mocks, 3 offline e 59 reais, zero falhas/flaky/notRun, quatro skips existentes. Pós-merge Backend 38896877812/Docs 38896878015 success; mesmas contagens e limites confirmados nos logs. Mantidos READ ONLY/RepeatableRead, credencial/proprietário atuais, schema 1 e bloqueio financeiro indeterminado; sem valores monetários, migrations ou autorização nova. #59 encerrada por composição, branch/autoria preservadas.

## Coordenação reconciliada — 17/10

[Coordenação Codex/Claude](docs/planejamento/coordenacao-codex-claude-2026-10-15.md) conserva papéis, commits/bilhetes e reserva sob janela esgotada. Codex é o integrador ativo. F2 #83 4d4fb9aa6e6c158f1f93abd79996554a405979f1 compôs 284fe848 e tem novo Pronto 6223157108 e CI verde; correções de Paid e exclusão nominal empresarial preservadas. Após integrar #86, conferir composição/base e novos gates antes do merge F2. Não alterar branch Claude; composição própria anterior não publicada não substitui a ponta remota. Quem integrar migration por último recria somente a própria não integrada/aplicada sobre a main nova.

M2 #82 7d185065be4173b1d7486b0c790dac800459a80c compôs 284fe848. Dois achados Claude 6204229654 já tratados: testemunha estrutural ObservedIdentityReviewId e timestamptz/reload; não são defeitos novos ainda abertos. Fonte 3f22a49 tem 148 PostgreSQL/66 unitários locais aprovados, incluindo COMMIT, worker e aceites/efetivação; não atribuir essas contagens ao CI posterior sem logs. Consumidor profissional e UI/jornadas de escrita continuam pendentes; sem aprovação parcial. F1 COMMIT permanece correção separada.

A2 #85 8ae9ad7f844c3625a7f127131bef074281a8eb4a compôs main, mas conserva o contrato de d9aa6c6. Revisão 6225355777 pede preservar contagens reais do inventário, credencial com relógio atual, liberar transação concluída antes de reconciliar COMMIT, adjacência futura exata e prova SQL do marcador nos dois sentidos. Sem aprovação técnica/implementação. Anulação/revogação são o fato compensatório de correção aprovado, não cancelamento comercial, reembolso ou apagamento. Gabriel aprovou 1–366 dias, −15 minutos/+90 dias e futuro adjacente; não reapresentar esses limites como perguntas. Restrição adicional de revogar só antes do encerramento não foi aprovada por esses limites.

[ADR-71](ADR.md#adr-71--correção-a2-conserva-histórico-e-limita-a-vigência-inicial), PRD/regras §12.1, KNOWLEDGE e vault registram as decisões na #86. Autoridade exclusiva CanManageUsers mantida. Prévia/CI Vercel não comprova produção; #77/CD separados. Parada antes de IA real, e-mail externo e QA global ainda não atingida. Ambiente renovado: spec/observed 188/188, observations_current=true, rede restricted/package_managers enforced; preferência All não aplicada. Não reutilizar prontidão/configuração histórica como leitura atual.

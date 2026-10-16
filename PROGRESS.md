# Estado de trabalho do app-agendamentos

Atualização de revisão em **16/10/2026**. Não há promessa de acompanhamento fora da execução ativa.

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

A composição própria preservou a branch do Dev #01 (#62) e integrou a identidade em de28171920c199f6436d732fc777082b07802c95. [Contrato v0.4](docs/contratos/agenda/contrato-unificacao-identidade-cliente-2026-10-08.md), ADR-61 e o [checkpoint integral](https://github.com/OGabrielcm/app-agendamentos/blob/3d2bf43320e1521f25f053905395c9b12bd02311/PROGRESS.md) conservam fontes, revisões, execuções anteriores e limites. #62 foi incorporada por ancestralidade, sem descarte da autoria.

Decisão Merged, escolhas explícitas e participantes resolvem a identidade corrente, preservando IDs históricos, F1, propostas, links e comunicação. Triggers/Down protegem o histórico; exportações pessoal/empresarial usam schemas 3/2. Reload dentro da transação corrige igualdade exata de datas/fingerprint de POST, detalhe, lista e replay em microssegundos. Fixture manteve assertions e acrescentou jornada positiva real, backfill preenchido e ataques SQL. Pós-merge Backend 38805093864/Docs 38805093857 success; contagens completas estão no registro de integrações abaixo. Nenhuma evidência de CI comprova produção.

## Frentes externas, regras e parada obrigatória

Chats/trabalho dos Devs #01 Agenda/identidade, #02 Financeiro e #03 Auditoria preservados; comentários não retomam chats. Claude mantém clones próprios A1/F2/A2, Codex mantém M2 e integração. [Coordenação #80](https://github.com/OGabrielcm/app-agendamentos/pull/80) e instruções diretas de Gabriel prevalecem sobre checkpoints; [história integral](https://github.com/OGabrielcm/app-agendamentos/blob/9b5f52008ed69176c3015051ea60e83682e60f56/PROGRESS.md) conserva fontes/observações anteriores. Luna/Max e root XHigh são preferências, sem comprovar runtime não exposto.

Regras de 14/10 preservadas nos ADR-62/63 e contratos: M2 expira no início, sem hold, dois atos explícitos, desistência livre e aceite empresarial só pelo proprietário atual. F2 pessoal usa ocorrência/valor positivo, titular cria/marca paga e mantém histórico/resolução próprios após saída/fim de ciclo, sem direito a terceiros. Não ampliam correção/devolução F1 ou recortes empresariais futuros.

Parar antes de IA real, e-mail externo e QA global; CI padrão/testes proporcionais continuam obrigatórios. Parada ainda não atingida; teste manual de Gabriel e CD ficam depois dela. Produção, custos, credenciais e dados reais mantêm limites próprios. Sem promessa de monitoramento fora da execução ativa.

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

Main confirmada adebbc755de5d36f10946089fe663c48cfdac019, integração #80. Ordem concluída #76 → #64 → #72 → #73 → #74 → #75 → #78 → #79 → #80; CIs pós-merge success. Pós-merge #74 Documentation CI 38892920344 success; árvore 98525084165f8665c93c6c1420d2128ee8c66065 idêntica à fonte 39e21bb. #64 pós-merge Backend 38805093864/Docs 38805093857 success: 751 PostgreSQL, 30 unitários, 54 Python, 26 Node, 156 mocks, 3 offline e 59 jornadas reais, zero falhas/flaky/notRun, quatro skips existentes. #62 integrada por ancestralidade, #65/#68 encerradas por composição preservada; #69 encerrada por composição após o pós-merge #74.

M2 v0.4 aprovada: §9.3 distingue origem integral na efetivação de campos estáveis posteriores após remarcação/transferência legítima. Create.ObservedIdentityReviewId prova estruturalmente unificação Source/Survivor posterior, mesmo com timestamps iguais; não altera DTO/FactsDigest. Auditoria v0.2 na #75 acompanha ambos os ajustes e exige nova revisão/CI. F2 v0.3 aprovada na #74 mantém titularidade, dois fatos imutáveis, gate operacional e consulta de comando sem chave própria = 200 NotFound; detalhe/pagamento alheios = 404. Versões originais e ADRs preservados.

#75 integrada em d3353c2; pós-merge Documentation CI 38893337730 success, árvore idêntica à fonte 55139c2; #70 encerrada por composição. Sem aplicação alterada; ADR-65/66/67 acrescentadas ao fim do arquivo para preservar integralmente o prefixo já integrado. [Revisão documental](docs/evidencias/revisao-fila-documental-2026-10-15.md) conserva análise da fila #58/#60/#61/#63, dependências #59, blobs F1 e limites. Próximas #75 → #78 → #79; #77 hosting Railway permanece separada, sem deploy/CD. Novo CI da ponta e pós-merge são gates próprios; não reutilizar verde de outra base.

Claude: A1 #81 aguarda ajustes de rótulos/aviso e testes conforme revisão registrada. F2 #83 f397ff5 tem CI verde, mas revisão final pendente: comentário de 16/10 exige excluir eventos F2 também da auditoria empresarial antes de paginar, com regressão de contexto contaminado. Contagem genérica auditoria_conta pode crescer sem alegar cobertura financeira. Defeito F1 de rollback após falha de COMMIT relatado, a reproduzir/corrigir em PR própria. Quem integrar migration depois recompõe somente a sua, não integrada/aplicada, com CI novo. M2 #82 etapa inicial publicada; schema/guardas em desenvolvimento local, sem escrita completa integrada. #80 registra coordenação/A2: somente CanManageUsers atual registra pagamento aprovado de ciclo/plano; contrato técnico A2 ainda proposto.

Guarda root vercel.json da #76 main=false integrada; Root Directory `/` comprovado em captura. Demais campos preservados; preview verde não mede produção. Último readback Railway separa configuração live sem source Git de patch source/main/Wait for CI staged não aplicado; não aceitar/deployar patch nem inferir normalização Git da inspeção histórica. Atualizar readback antes de mudança que possa publicar. Ambiente cloud spec/observed 83/83, rede restricted/package_managers enforced, preferência All ainda não aplicada; sem ferramenta de edição exposta. Três runners foram comprovados por atribuição de jobs; PC precisa permanecer acordado com Docker para novos CIs. Sem promessa de acompanhamento fora da execução ativa.

IA real, e-mail externo, QA global e CD continuam na parada obrigatória, ainda não atingida. Nenhuma publicação, migration/startup de produção ou dados reais nesta retomada. Regras de continuidade aprovadas pelo usuário: commit/push por etapa funcional, bilhete por PR e reserva Claude apenas sob janela Codex esgotada, revisão explícita no SHA atual, CI verde, conferência de providers e pós-merge, uma integração por vez. Ausência de atividade GitHub não comprova janela esgotada.

## Fila documental F1 composta — 16/10

#78 recomposta sobre main d3353c2, preservando byte a byte quatro fontes #58/#61/#63 e as correções de #60 incorporadas pela #61. [Evidência datada](docs/evidencias/composicao-fila-f1-privacidade-2026-10-15.md) distingue proposta F1 de regras F2 aprovadas; matriz temporal não amplia allowlists. Inventário permanece schema 1; schema 3 é a exportação pessoal testemunha readonly. Aplicação/configuração/scripts idênticos à main. 42 testes documentais/validação zero erros, CI da nova ponta e pós-merge obrigatórios antes da #79. Fontes/branches/chats externos preservados. #77 separada, sem publicação.

## M2 #82 — schema e provas em desenvolvimento, 16/10

Etapa 1 publicada em 15222c9: tipos/DTOs estritos e FactsDigest canônico; 62 unitários/32 novos. Baseline anterior da aplicação de281719: 280 PostgreSQL em três TRXs disjuntos, sem falhas/skips (178 recorte, 30 unificação, 72 auditoria profissional). Não somar esse baseline à suíte da candidata.

Etapa 2 local acrescenta duas tabelas, FK de ObservedIdentityReviewId somente em Create, índices de comando/aceite/terminal, CHECKs e guardas SQL de contexto, imutabilidade, transições, duplo aceite/ligação à reserva e snapshot financeiro, projeção de identidade e Down recusado com histórico. Não cria GiST/hold M2 nem altera migration já integrada. Aplicação sobre baseline financeiro preenchido preserva os fatos; schema vazio permite remover somente os objetos novos. UTC explícito/reload recalcula o digest persistido.

Recorte atualizado: 33 PostgreSQL aprovados (31 schema e dois rollbacks existentes), sem falhas/skips; 66 unitários aprovados na compilação atual; Release sem erros/avisos, format e EF sem drift. A primeira suíte completa revelou teste F1 dependente da última migration; F1/identidade agora migram até a própria versão alvo, mantendo todas as assertions. Novas provas SQL cobrem efetivação nas duas ordens e recusa/rollback integral sem snapshot ou com estado/autor/preço financeiro incoerentes. Suíte backend completa desse checkpoint 9b5f520: 782 PostgreSQL e 66 unitários, zero falhas/skips, antes da composição posterior com a main.

Ainda faltam composição M2 na prévia/digest/escrita da unificação, endpoints Serializable/idempotência/credencial atual, worker, produtor/consumidor de auditoria, UI e jornadas reais. As provas SQL da reserva não substituem esses fluxos HTTP nem a regressão de remarcação aceita seguida de unificação. Migration somente em PostgreSQL efêmero sintético; nenhum deploy/produção. Base principal/CI novos serão compostos antes de integrar. Claude mantém A1/F2/A2; não tocar branches/migrations alheias.

## Consumidor de privacidade F1 — integrado em 16/10

#79 integrada em aaa20bb, árvore 0d384dd94958be9b4b70f66d3efc2da7bd9d7c28 idêntica à fonte 05fd008. Pós-merge Backend 38896877812/Docs 38896878015 success: 756 PostgreSQL,30 unitários,54 Python,26 Node,156 mocks,3 offline,59 reais, zero falhas/flaky/notRun, quatro skips existentes; #59 encerrada, branch/autoria preservadas. [Evidência anterior](docs/evidencias/composicao-consumidor-f1-2026-10-15.md) conserva baseline/limites, sem somar subconjuntos.

## Composição M2 com identidade — 16/10

Prévia/digest da unificação empresarial agora incluem propostas M2 em todos os estados e suas decisões ordenadas, sem expor seus snapshots no DTO. Contagem usa o campo Proposals já existente; M2 não entra no cálculo de holds/conflitos. Confirmação atualiza exclusivamente IdentityCustomerId das propostas Source na mesma transação; GET continua readonly e nenhuma transição/evento M2 é fabricado pelo merge. Parte pessoal não consulta entidades M2 empresariais.

76 PostgreSQL aprovados, zero falhas/skips: 45 M2 e 31 regressões de unificação/migration. Cobrem Source/Survivor com criação/unificação no mesmo microssegundo, terminais e consentimentos preservados, digest atualizado, pendentes sobrepostas sem hold e criação após unificação com testemunha obrigatória. Remarcação e transferência realmente aceitas pelo endpoint do cliente, seguidas de unificação, preservam a origem M2; novas guardas específicas rejeitam SQL alterando campos estáveis da reserva ou apagando/reescrevendo seu snapshot financeiro, sem bloquear mudança legítima de profissional/espaço/horário. As duas falhas iniciais da transferência eram token sintético emitido depois de avançar o relógio; preparação corrigida, assertions de autenticação preservadas.

Novo CI da ponta e revisão completa continuam obrigatórios. Esta etapa não entrega endpoints/worker/produtor/consumidor/UI M2. #80 coordenação integrada, com desenho A2 proposto; Claude corrige #81/#83. Sem produção/IA real/e-mail externo/QA global/CD.

Coordenação #80 integrada em adebbc7, árvore f56ce24ccd37645496f138d3e16aa08d1975ddc5 idêntica à fonte 8183a67; pós-merge Documentation CI 38900207967 success. [Protocolo](docs/planejamento/coordenacao-codex-claude-2026-10-15.md) conserva papéis, bilhetes e reserva só sob janela esgotada. ADR-70 A2 registra apenas autoridade CanManageUsers; contrato final/implementação pendentes, colisão com entrada nova #77 a renumerar ao compor. M2 #82 recomposta com essa main, exigindo CI novo; nenhuma autorização ampliada.

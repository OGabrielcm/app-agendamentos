# Estado de trabalho do app-agendamentos

Atualizado em **16/10/2026**. Síntese corrente da execução ativa; implementação, integração, CI e publicação são estados distintos.

## Continuidade, autorização e parada

[AGENTS](AGENTS.md), [coordenação Codex/Claude](docs/planejamento/coordenacao-codex-claude-2026-10-15.md) e instruções de Gabriel definem os papéis. Codex integra e aprova contratos; Claude implementa A1/F2/A2 em clones próprios, publica drafts e corrige na mesma branch após revisão. Preservar os chats externos Dev01 Agenda/identidade, Dev02 Financeiro e Dev03 Auditoria; comentários não retomam chats. Preferências Luna/Max e orquestrador XHigh não comprovam configuração interna não exposta.

Commit/push após etapa funcional, bilhete ao fim do turno e revisão explícita com SHA. Claude só integra como reserva quando a janela Codex realmente esgotar, com revisão já registrada, CI verde na ponta, proteção de SHA esperado, conferência de providers e CI pós-merge, uma PR por vez. Inatividade no GitHub não comprova esgotamento. Não usar worktrees/reset/force-push, editar branches alheias, adicionar comentários no código ou dependências de produção.

**Parar antes de IA real, e-mail externo e QA global. A parada ainda não foi atingida.** CI padrão e testes proporcionais sintéticos continuam obrigatórios. CD e teste manual de Gabriel ficam depois da parada. Nenhuma publicação, migration/startup manual de produção, alteração de credenciais/custos ou acesso a dados reais foi autorizado por esta continuidade.

## Main e integrações verificadas

Main confirmada **adebbc755de5d36f10946089fe663c48cfdac019**, integração #80. Ordem concluída #76 → #64 → #72 → #73 → #74 → #75 → #78 → #79 → #80, uma por vez; pós-merges aprovados. Revisões completas, árvores e fontes permanecem nas PRs e no [registro anterior integral](https://github.com/OGabrielcm/app-agendamentos/blob/4324a0954570d7fce296f9a33465cfc4e0aad5a4/PROGRESS.md).

| PR | Integração | Resultado e CI pós-merge |
| --- | --- | --- |
| #76 | ae53f376d131ce028731214ab854b89efa577996 | Guarda Vercel main=false. Backend 38799073578/Docs 38799073581 success. |
| #64 | de28171920c199f6436d732fc777082b07802c95 | Identidade persistente, precisão/reload e provas SQL. Backend 38805093864/Docs 38805093857 success; 751 PostgreSQL, 30 unitários, 54 Python, 26 Node, 156 mocks, 3 offline, 59 reais; zero falhas/flaky/notRun, quatro skips existentes. #62 incorporada por ancestralidade. |
| #72 | 2161a307c8489df69f98a6afd78864880abe2d28 | Regras aprovadas; Docs 38808321327 success. #65 encerrada por composição preservada. |
| #73 | 2739338a49f5b7632d62e01370adbcd7e9ddd2fb | M2 v0.4 corrigida, integrada por Claude como reserva e reconciliada. Docs 38816502712 success; #68 encerrada por composição preservada. |
| #74 | 6a85ecb8a28c7b24197010abe9154a4835364bf1 | F2 v0.3 aprovada; Docs 38892920344 success. #69 encerrada. |
| #75 | d3353c20f5b769aa0fbeafd3a9c634b82eac80fc | Auditoria v0.2 aprovada e alinhada à M2; Docs 38893337730 success. #70 encerrada. |
| #78 | 3d2bf43320e1521f25f053905395c9b12bd02311 | Fontes F1/privacidade preservadas byte a byte, matriz temporal sem ampliar allowlists. Docs 38894420378 success; #58/#60/#61/#63 encerradas justificadamente. |
| #79 | aaa20bbf59b6d6d0c51382e077241d1916df688c | Inventário F1 readonly composto com identidade, sem valores/IDs financeiros nem elegibilidade de exclusão. Backend 38896877812/Docs 38896878015 success; 756 PostgreSQL, 30 unitários, 54 Python, 26 Node, 156 mocks, 3 offline, 59 reais; zero falhas/flaky/notRun, quatro skips existentes. #59 encerrada. |
| #80 | adebbc755de5d36f10946089fe663c48cfdac019 | Coordenação, bilhetes e A2 proposto. Docs 38900207967 success; árvore f56ce24ccd37645496f138d3e16aa08d1975ddc5 idêntica à fonte 8183a674dc00a8232a14ee601913fe386ac8a366. |

Encerramentos preservaram branches, autoria e fontes. #67/#71 continuam checkpoints datados; não tomar seus campos históricos por estado presente. [Revisão documental](docs/evidencias/revisao-fila-documental-2026-10-15.md), [composição F1](docs/evidencias/composicao-fila-f1-privacidade-2026-10-15.md) e [consumidor F1](docs/evidencias/composicao-consumidor-f1-2026-10-15.md) conservam evidências e limites específicos. Nenhum CI comprova versão/schema de produção.

## Fila corrente e propriedade

| Frente | Estado, contrato e próximo passo |
| --- | --- |
| Codex — M2 #82 | Draft `feat/m2-exception-write-and-audit-2026-10-15`, composta com main #80. Schema/provas, composição de identidade e prévia com digest publicados. Criação/detail/comando publicados e CI verde; lista/paginação preparada. Completar decisões/efetivação, worker, consumidor de auditoria e UI/jornadas antes de revisão final/integração. Detalhes abaixo. |
| Claude — A1 #81 | Fonte 85f4e29fecd457356019d673ea63dca4a979b9cf, draft. Revisão pede manter quatro funções financeiras delegáveis visíveis, rótulo “Consultar resultados financeiros da empresa”, aviso “A gestão de despesas e a exportação de relatórios empresariais ainda estão em preparação.” e testes mock/reais em ambos os viewports. Sem aprovação final. |
| Claude — F2 #83 | Fonte f397ff588197f83a03477c7bd512b7d5d84da937, draft. CI original verde não resolve revisões: excluir DespesaPessoal.* também de CompanyAuditService antes da paginação/projeção, com regressão de contexto contaminado; reconciliação MarkPaid exige DTO Paid com paidAtUtc válido antes de apagar a chave recuperável. Corrigir na mesma branch, compor base e repetir CI. |
| Claude — A2 | Somente administrador global CanManageUsers atual registra pagamento aprovado e libera ciclo/plano, decisão de Gabriel registrada no ADR-70. [Contrato técnico](docs/contratos/financeiro/contrato-a2-ciclo-pago-empresa-2026-10-15.md) ainda proposto: SQL imutável, DTO/hash/códigos/schema, intervalos, retroatividade/correção e gate de auditoria exigem revisão final. Não implementar como aprovado nem usar SQL manual de produção como correção. Painel admin global já existe; conferir sem reimplementar. |
| #77 hosting | Separada, fonte a26c6be4e18a273dacaa3a9e430281a51e7ab87a. Container antigo 38741314330 construiu imagem com frontend em /app/wwwroot e usuário não root; nada publicado. Recompôr main, resolver colisão da nova ADR-70 com a já integrada (renumerar só a entrada não integrada), revisar e repetir CI antes de integrar. Sem CD antes da parada. |

Migrations: integrar uma PR por vez; quem vier por último recria somente a própria migration não integrada/aplicada sobre a main nova. Não reescrever migrations aplicadas, integradas ou alheias. Claude conserva A1/F2/A2; Codex não altera suas branches.

F2 v0.3 mantém GET de comando ausente no escopo do titular = 200 NotFound, inclusive se a chave existir só para terceiro; detalhe/pagamento alheios = 404. Contagem genérica auditoria_conta pode crescer sem alegar cobertura financeira: preservar financeiro/nao_integrada e FINANCEIRO_NAO_INTEGRADO. Defeito F1 de rollback após falha de COMMIT relatado por Claude precisa de reprodução/correção em PR própria, sem ampliação silenciosa do financeiro.

## M2 #82 — implementação por etapas, sem aprovação de integração

[Contrato M2 v0.4](docs/contratos/agenda/contrato-m2-excecao-pontual-2026-10-14-v0.4.md) e [auditoria v0.2](docs/contratos/auditoria/contrato-fatos-m2-f2-2026-10-14-v0.2.md) aprovados nas #73/#75. Produto: expira no início, sem hold, dois atos explícitos, desistência livre e aceite empresarial somente pelo proprietário atual. A implementação continua em draft, separada de integração/publicação.

Fonte publicada anterior **08a79bd4ce0b8e4fb3234ae3d6278d6dccbbe2bb** contém criação HTTP Serializable, detalhe e comando, composta com main adebbc7. [História integral das etapas 1–5](https://github.com/OGabrielcm/app-agendamentos/blob/08a79bd4ce0b8e4fb3234ae3d6278d6dccbbe2bb/PROGRESS.md) preserva fontes, falhas iniciais/correções e evidências disjuntas. Não somar recortes nem atribuir testes de uma fonte à posterior.

Implementado: tipos/DTOs estritos, FactsDigest canônico, UTC/microssegundos; duas tabelas, FK ObservedIdentityReviewId somente em Create, índices/CHECKs e guardas SQL de autoridade, contexto, transição, imutabilidade, dupla aprovação e origem reserva/snapshot financeiro. Down recusa fatos. Sem GiST/hold M2. Migration só em bancos efêmeros sintéticos; nenhuma migration integrada/aplicada fora deles foi reescrita.

Composição de identidade: prévia/digest inclui propostas M2 em todos os estados e decisões ordenadas, sem snapshots no DTO. Merge atualiza só IdentityCustomerId das Source, sem transição/evento M2 fabricado ou hold. ObservedIdentityReviewId detecta Source/Survivor posteriores mesmo no mesmo microssegundo. Remarcação/transferência legitimamente aceitas preservam origem M2; invariantes posteriores usam campos estáveis e prova financeira imutável, sem comparar slot/profissional atual ao histórico causal. Parte pessoal não consulta entidades M2 empresariais.

Prévia v0.2 acrescenta previewDigest dos fatos consentidos; opções continuam v0.1. Exclui nomes correntes de profissional/espaço (inclusive períodos), instante e mensagens; inclui nome de serviço, acordo, slot, estado financeiro e códigos de conflito. Digest não concede autorização/reserva. UI recusa digest incompatível.

Criação relê Reader na transação Serializable; bloqueia credencial/sessão, cliente resolvido/ativo/visível e proprietário atual. Proposta AwaitingBoth, decisão Create/testemunha de identidade e auditoria sem Reason são atômicas; resposta recarrega instantes persistidos. Replay confere visibilidade atual antes do hash global por ator, incluindo empresa. SQLSTATE é reconhecido em toda a cadeia, inclusive commit, com rollback/reconciliação e sem retry automático. Detalhe/comando são no-store e revalidam credencial/visibilidade; GET só calcula expiração/invalidação. Guarda SQL contempla AgendaGerir padrão de Atendente e preserva negação explícita.

**CI completo da etapa 5 passou na fonte 08a79bd**: Backend push 38934646096/PR 38934652792; Documentation 38934646151/38934652677 success. PR testou merge ref 8b0268d8da4454df3ba749a4048ebd145fdb2272 sobre adebbc7: **839 PostgreSQL/66 unitários/54 Python**, EF sem drift; **26 Node/159 mocks/3 offline/59 reais**, zero falhas/flaky/notRun, quatro skips demo existentes. Logs foram conferidos; saídas sintéticas 23/1 dos testes Python não são falhas do runner real. Essa evidência não certifica a etapa 6 nem aprova integração parcial.

Etapa 6: GET de lista readonly com pending/closed/omitido, limit 1–100 e keyset StartsAtUtc/Id ascendente em pending, CreatedAtUtc/Id descendente nos demais. Proprietário/AgendaGerir enxerga toda a empresa; profissional ativo só as próprias, antes de ordenar/Take/projetar. Cursor versionado vincula ator/empresa/filtro/posição, sem alegação de assinatura/autorização. Revalidação fresca impede entrega após revogação, inclusive para página vazia. Pending segue estado persistido aguardando e início futuro: invalidação apenas calculada não muda o filtro nem grava estado/evento; no início exato aparece em closed com EffectiveStatus=Expired. Cada página tem snapshot próprio, sem promessa entre páginas.

**61 PostgreSQL aprovados** na etapa 6, zero falhas/skips: 29 novos de lista e 32 regressões HTTP da criação. Cobrem empates com limites 1/2/3, ausência de duplicação/omissão, escopo antes da paginação, vínculos/grants atuais, cruzamento de empresa/ator/filtro, cursores inválidos e posição própria alterada válida, início exato, invalidação lazy e revogação durante snapshot. A execução inicial teve 60/61: fixture tentou UPDATE de override inexistente ao restaurar direito padrão; corrigida para revogar pela API, sem relaxar assertions, repetição verde. Release sem erros/avisos, format, 66 unitários e EF sem drift; 42 testes documentais/validação e CI da nova ponta são gates próprios antes de integrar.

Próximos: publicar/revisar a etapa 6 e conferir CI novo; depois decisões autorizadas, materialização confirmada de expiração/invalidação antes do 409, efetivação, worker, demais eventos/consumidor profissional nominal e UI/jornadas. Nenhuma revisão parcial libera merge, inclusive para o integrador reserva. Claude conserva #81/#83/A2; não assumir sua branch/migration nem iniciar CD/produção.

## Ambiente, providers e CI

Último readback antes da aplicação #79: root vercel.json preserva git.deploymentEnabled.main=false; Root Directory `/` comprovado em captura. Documentação oficial confirma a semântica da guarda; preview verde não mede acionamento de produção. Sem ferramenta autenticada Vercel, não declarar pausa medida por deploy de teste. Railway live sem source Git; patch staged repo/main/Wait for CI separado e não aplicado. **Não aceitar/deployar o patch.** Readback deve ser atualizado antes de qualquer integração que possa publicar; 403 de hooks/deployments não prova ausência de acionadores.

Ambiente cloud spec/observed 83/83 na última consulta; rede restricted/package_managers enforced, preferência All ainda não aplicada, sem ferramenta de edição exposta. Preservar scripts/domínios/campos e não reaplicar rascunho com stale_base.

Actions usa runners self-hosted com label agendamentos-ci. gabriel-pc-linux, -2 e -3 foram comprovados por atribuições de jobs; status atual exige nova consulta/execução, fila sozinha não prova indisponibilidade. Mac não executa esses CIs; o desktop deve ficar acordado com Docker/runners ativos até acabar a fila e os pós-merges necessários. Não reexecutar branches antigas em executor hospedado bloqueado pela franquia sem compor configuração atual. [Procedimento](docs/operacao/ci-runner-self-hosted.md), ADR-64 e CI preservam gates.

## Dependências de produto ainda abertas

F1 inicial continua recebimento manual integral/positivo após conclusão, sem correção/devolução ou preço zero aprovados. Essas fatias exigem direitos, limites e prova temporal próprios; transferência aceita A→B→A também bloqueia a elegibilidade inicial conforme contrato. F2 inicial não aprova recorrência/correção/acertos, nem dívida/saldo zero por ausência de registro. M3 e transferência de propriedade permanecem propostas. Whitelist de auditoria não absorve fatos novos automaticamente; ActorId isolado, saída/reentrada ou backfill inventado não provam raiz/participação causal.

## Fontes históricas preservadas

[Registro integral anterior à síntese](https://github.com/OGabrielcm/app-agendamentos/blob/4324a0954570d7fce296f9a33465cfc4e0aad5a4/PROGRESS.md), [handoffs #71](https://github.com/OGabrielcm/app-agendamentos/pull/71)/[#67](https://github.com/OGabrielcm/app-agendamentos/pull/67), [checkpoint cloud](docs/planejamento/checkpoint-orquestracao-2026-10-05.md) e [roadmap](docs/planejamento/roadmap-execucao-v2.md) conservam fila integral, revisões e limites datados. Base funcional #51/#50/#49 foi integrada em a06938567466d0b11daa0e560e58a12a7cb123eb; organização documental #55 em f43bbd9fbb38fc56a51276fb82d35c24f64f2974, com [evidências](docs/evidencias/organizacao-repositorio-2026-10-08.md). [Snapshot de 08/10](docs/historico/continuidade/2026-10-08/PROGRESS.md) e [histórico v1](docs/historico/v1/PROGRESS-historico-2026-09-08.md) preservam as etapas anteriores. ADR/KNOWLEDGE continuam append-only; não reescrever prefixos integrados.

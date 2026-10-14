# Continuidade do orquestrador Codex — 14/10/2026, v2

**Estado:** checkpoint de transferência solicitado por Gabriel. Observação datada; conferir Git/API antes de consumir código ou integrar. Não comprova aprovação das PRs, publicação ou chegada à parada combinada.

## Entrada e autorização

Assumir como Orquestrador e Revisor de `OGabrielcm/app-agendamentos`. Este é o sucessor da execução anterior. Ler este checkpoint, [AGENTS](../../AGENTS.md), [PROGRESS](../../PROGRESS.md), [CLAUDE](../../CLAUDE.md), [índice](../README.md), contratos aplicáveis e vault [00](../../vault-app-agendamentos/00%20Inicio.md)/[01](../../vault-app-agendamentos/01%20Estado%20atual.md). O [handoff anterior #67](https://github.com/OGabrielcm/app-agendamentos/blob/0dc526dc3c898e70345d05a857a94ca72cd106e6/docs/planejamento/handoff-codex-2026-10-14.md) contém a fila integral; reconciliar seus dados com este checkpoint e a API atual.

Gabriel mantém autorização para revisão, correções de integração, commits/push/PRs, merges e fechamento justificado de PRs neste repositório; não pedir nova autorização por PR. Dev #01/#02/#03 implementam/testam/publicam; o orquestrador integra uma PR por vez. Preservar os três chats cloud externos, branches e recursos existentes. Comentários não acionam chats inativos; esta interface não retomou os chats externos.

Usar Luna/Max nos Devs/auxiliares quando configurável e preferência XHigh no orquestrador. Três auxiliares desta execução foram invocados explicitamente com `gpt-6-luna` e `max`; isso não comprova modelo/effort interno do root nem dos chats externos. Não reiniciar implementações por confundir auxiliares com Devs externos.

Commits/branches em inglês. Sem worktrees, reset, force-push, descarte de trabalho alheio, novos comentários no código ou dependências de produção sem autorização própria. Produção manual, migrations/startup de produção, custos, credenciais e dados reais conservam limites de AGENTS. ADR/KNOWLEDGE são append-only; atualizar somente documentação/vault afetados e PROGRESS.

## Git e CI observados

Main: `574255db102b21dc549de4e56b15cf8351f68f70`, que integrou #66 (runner self-hosted). CI pós-merge de main: verify/frontend/documentation verdes. Não houve merge de aplicação nesta retomada.

| PR | Ponta observada | Estado e dependência |
| --- | --- | --- |
| #64 identidade | `4ef414ca804dc2be445113b356f2713510e417d9` | Aberta/draft, base main. Composta com main #66; frontend e documentação success, verify in_progress na última consulta. |
| #65 regras aprovadas | `2bdd1d4f31034fbc258fbda4899becb1b2c8c62c` | Aberta/draft, base branch #64. Registrar decisões de Gabriel; atualizar/compor após #64. |
| #67 handoff anterior | `0dc526dc3c898e70345d05a857a94ca72cd106e6` | Aberta/draft, base branch #65; checkpoint histórico preservado. |
| #68 M2 v0.3 | `6126d9c1ac9969e2abada8b7b327fbe34dbbd3ea` | Aberta/draft, base #65; contrato técnico precisa das correções abaixo. |
| #69 F2 v0.2 | `a8eeaacc9c88f065fbb57ca00dff6c8fdd0fb578` | Aberta/draft, base #65; contrato técnico precisa das correções abaixo. |
| #70 auditoria v0.1 | `b25c0863f98bd5e02e6b035a579f156437c0d0f3` | Aberta/draft, base #65; alinhar nominalmente aos produtores corrigidos. |

[CI #64](https://github.com/OGabrielcm/app-agendamentos/actions/runs/38648480311) executa em `gabriel-pc-linux`, label `agendamentos-ci`. Um runner, um job por vez; PC ligado/Docker aberto. Franquia hospedada permanece esgotada; não reexecutar fontes antigas em `ubuntu-latest` sem compor o workflow vigente. Steps/gates/timeouts preservados; [procedimento](../operacao/ci-runner-self-hosted.md). Reconsultar status; não tratar fila como falha nem local como CI remoto.

#64 preserva a branch #62 (`1395bb0312fc6fa2f4c96add8458e5cf0518045c`). Fix de timestamp/fingerprint persistido e fixture publicados antes da composição; árvores backend/frontend/scripts de `4ef414c` são idênticas às de `3716167`. ADR-61/64 preservados. Evidência local: 751 PostgreSQL/30 unitários, 156 mocks, 26 Node, 54 Python e 3 offline; [relato independente Linux](https://github.com/OGabrielcm/app-agendamentos/pull/64#issuecomment-6177419780) registra 59 reais/zero falhas/quatro skips, zero retries/flaky/notRun. Não somar subconjuntos; CI da fonte efetiva continua necessário. Documentação da composição: 42 testes/272 Markdown/zero erros/18 snapshots.

## Rede, autenticação e publicação pendente

Git read/fetch/push e API de repositório/PRs/CI funcionaram com a autenticação existente. Preferência de rede All (unrestricted); spec/observed 2/2, runtime conectado, enforcement unknown na consulta. Usar o setup/runtime skill disponível para verificar o novo ambiente; não repetir o salvamento de um draft antigo com stale_base nem sobrescrever campos/domínios/scripts atuais.

GitHub hooks/deployments retornam `403 Resource not accessible by integration`; isso é limite de permissão da integração e não prova ausência de acionadores. Não há conexão autenticada Railway/Vercel disponível neste ambiente. Não pedir tokens em chat nem procurar credenciais em campos alternativos.

Gabriel informou **“Vercel e Railway normalizados”**, mas ainda não especificou vínculo Git/autodeploy. Os workflows da main fazem CI, sem etapa de deploy. `frontend/vercel.json` não desativa deployments Git; Vercel conectado publica a cada push por padrão. Inspeções #42/#44 de providers desconectados são históricas.

Conferência somente leitura necessária: Railway → app-agendamentos → production → api → Settings → Source: repositório, branch e estado autodeploy. Vercel → projeto frontend → Settings → Git → Connected Git Repository; Settings → Environments → Production → Branch Tracking; existência de Deploy Hooks sem expor URLs. Conferir pelo acesso existente ou relato dos campos do painel. Não disparar deploy de teste. Se houver gatilho ativo, preparar ajuste específico e respeitar limites de produção. Não reinstaurar HOLD histórico/base antiga; registrar somente esta pendência operacional atual. Continuar partes independentes enquanto aguarda a informação.

## Regras aprovadas e correções contratuais

M2: expirar no início do atendimento; não reservar vaga durante os dois aceites; desistência livre antes da efetivação; aceite empresarial pelo proprietário atual. Dois atos explícitos mesmo quando a pessoa acumula papéis. F2: data é ocorrência; valor positivo; o titular cria/marca paga; histórico pessoal persiste após saída sem ampliar acesso de terceiros. #65 registra as regras, ainda não integrada na observação.

Revisões públicas qualificadas por SHA:

- [#68](https://github.com/OGabrielcm/app-agendamentos/pull/68#issuecomment-6180042710): produtor/consumidor divergem em nomes, clocks e materialização. Limitar invalidação por identidade a propostas aguardando; terminal mantém fatos e admite somente projeção `IdentityCustomerId`. Definir FactsDigest canônico e verificar visibilidade antes de replay. Reusar simultaneidade já aprovada §17.1; não reabrir a decisão de produto.
- [#69](https://github.com/OGabrielcm/app-agendamentos/pull/69#issuecomment-6180043013): impedir exposição automática F2 em `OperationsService.AuditAsync`; NOT NULL e guardas SQL para os dois fatos imutáveis; alinhar prova ao pagamento em tabela separada; precedência de command mismatch; cursor Base64Url não autentica posição. Resolução própria após fim do ciclo já aprovada. ADR-64 já pertence ao runner.
- [#70](https://github.com/OGabrielcm/app-agendamentos/pull/70#issuecomment-6180043318): allowlists nominais, prova e raiz correntes, sem backfill. Alinhar M2 lazy invalidation/ator de detecção e causal/registro; F2 duas tabelas; exclusão operacional global; ressalva de expiração tardia e paginação.

Auxiliares prepararam **M2 v0.4, F2 v0.3 e auditoria v0.2 fora do Git**, ainda propostas pendentes de revisão final/integração/implementação. O pacote de transferência, se anexado ao chat novo, contém esses textos e relatórios; um novo workspace não deve presumir os caminhos locais da sessão anterior. Sem pacote, usar revisões públicas e refs para reconstruir a correção, não alegar que os rascunhos foram publicados.

Últimos ajustes em cross-review: decisões M2 devem persistir `FactsDigest` imutável igual ao snapshot; `PayloadHash` opaco sozinho não prova o digest aceito. Desistência não exige aceite prévio. Eventos Create/Accept históricos usam transições/decisões imutáveis, não exigem que o estado corrente permaneça inicial. Simultaneidade só usa confirmação explícita e configuração aprovada; ação de reserva `AgendamentoEmpresa.SimultaneidadeConfirmada` exige prova M2 específica, sem ampliar a whitelist genérica. Conferir a coerência final entre os três arquivos antes de liberar código. Nenhum teste de aplicação foi executado para esses rascunhos documentais.

## Fila de continuidade

1. Atualizar estado real de #64 e providers; resolver achados proporcionais. Quando todos os gates estiverem satisfeitos, merge da ponta exata, CI pós-merge e fechamento justificado #62 incorporada, preservando branch.
2. Compor/integrar #65 sobre main resultante; conservar decisões e limites. Preservar #67 e este checkpoint como registros datados.
3. Corrigir/compor contratos #68/#69/#70 em branches próprias, preservando versões/drafts originais. Numerar ADRs novos sem colidir com 61–64. Compor índice/catálogo/PROGRESS explicitamente. Contratos propostos não liberam implementação por extensão.
4. Fila anterior: #58 → #60 → #61 documental (#60 continua proposta), compor #59 com identidade e testes compartilhados, integrar #63 matriz temporal sem expandir whitelist. Reconsultar pontas/comentários/reviews/CI.
5. Após contratos aprovados: Dev01 escrita M2/schema/UI/composição de identidade; Dev02 F2 duas tabelas/API/UI; Dev03 consumidores/provas/auditoria e exclusão operacional F2. Escopos exclusivos; combinar migrations e arquivos compartilhados no orquestrador. Evitar publicar eventos F2 enquanto o consumidor global ainda os expõe. Dev03 pode fazer inventário/filtro independente antes de consumir produtores existentes. Testes PostgreSQL/jornadas proporcionais e revisão de código/segurança continuam gates.
6. Administração conforme handoff: planos/ciclos → funções/overrides de vínculo → painel global. Inventário atual: `SubscriptionPaidCycle`/`PlanEntitlementService` e GETs existem; sem escrita runtime de ciclo ou cobrança. Backend aceita nove grants e UI oferece cinco: faltam quatro controles financeiros já aprovados. `CanManageUsers` já tem API/painel, não reimplementar. Autoridade/evidência de eventual escrita de ciclo exige contrato; não criar pagamento aprovado fictício, preço, provider ou cobrança por inferência.

Perguntar somente regras indispensáveis ainda ausentes para o recorte corrente. Preço zero/correção/devolução F1, acertos/cortes/provider, M3/M4.2–4, transferências e retenção conservam pendências; não expandir automaticamente a fila para resolvê-las todas.

**Parada obrigatória:** antes de IA real do aplicativo, e-mail externo e QA global. CI padrão e testes proporcionais continuam obrigatórios. A parada ainda não foi atingida. Teste manual de Gabriel acontece após o marco; integração e publicação continuam estados distintos.

Ao iniciar, apresentar matriz curta com estado/SHA/contrato/dependência/CI/próximo passo e executar a primeira ação possível. Manter comunicação concisa, sem repetir todo o histórico ou prometer monitoramento fora da execução ativa.

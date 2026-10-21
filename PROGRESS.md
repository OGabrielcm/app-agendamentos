# Estado de trabalho do app-agendamentos

Atualizado em **21/10/2026**. [AGENTS](AGENTS.md) e [ADR-72](ADR.md#adr-72--ritmo-de-entrega-proporcional-ao-risco) regem a continuidade. Esta é a síntese corrente; fontes anteriores conservam a história e não comprovam o estado de produção.

## Continuidade e limites

Decisão vigente: [ADR-79](ADR.md#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge). Foco somente no autônomo; empresas e autenticação nova congeladas. Claude integra UI de baixo risco, Codex revisa backend sensível. Checagem local proporcional registrada substitui CI verde como condição de merge; SHA esperado, uma integração por vez e providers permanecem. Workflows somente manuais; bateria completa uma vez antes de produção, ainda sem autorização. Preservar código, contratos, autoria e dados dos testadores.

**Parada obrigatória atingida: M2, F2 e A2 integradas, com CI e pós-merges aprovados.** Não iniciar IA real, e-mail externo, QA global ou CD de produção. Gabriel autorizou em 19/10 custo Hobby, migrations e CD somente do staging sintético isolado ([ADR-77](ADR.md#adr-77--staging-sintético-isolado-no-railway)). Checagem local proporcional continua obrigatória; CI completa fica manual. Produção, seu patch, migrations/startup e dados reais conservam seus limites. Sem worktrees/reset/force-push/descarte, novos comentários de código ou dependências de produção.

## Retomada corrente — 21/10/2026

API: main **685a85949611bb8091084a692981afa66c593d36**; contratos #96 e #102 integrados, sem integração das implementações de autenticação. [Checkpoint anterior integral](https://github.com/OGabrielcm/app-agendamentos/blob/685a85949611bb8091084a692981afa66c593d36/PROGRESS.md) preserva publicação sintética, testes/custo observados e fila de 19/10; não comprova estado atual dos providers.

| Frente | Estado conferido e próximo passo |
| --- | --- |
| #97, planos | Congelada em rascunho, 06a5d9e7; não revisar/integrar/retomar sem pedido explícito. |
| #103 fila; #104 verificação/recuperação | Congeladas em rascunho, 9abff8b e 05701ec; código/contratos/branches preservados. Aprovação anterior não libera merge. |
| #105 cadastro; #106 telas | Congeladas em rascunho, 3aa563a e 7107d65; sem retomada. D-C4 e envio externo continuam fechados. |
| #107 etapa 0 | Rascunho 00f98a9, menu/contexto/textos por flag; UI de baixo risco, Claude integra com checagem local registrada. Depois do merge, ligar VITE_PROFESSIONAL_MODE=true apenas no staging. |
| #108 etapa 1 | Rascunho 1a2efc3, Semana com grade, empilhada sobre #107; Claude compõe após integração da base e registra checagem proporcional. |
| Política e workflows | Integrada #109 em 417d825 com SHA esperado: ADR-79, AGENTS, regras/vault e ci.yml/docs.yml apenas workflow_dispatch. Docs0erros/42testes e YAML com jobs preservados; checagem local substitui runner pessoal como gate. |
| Staging e seed | checkSuites=false versionado pela #109; provedor ainda true, aplicação pendente (MCP sem campo/CLI sem autenticação). Seed autônomo aditivo implementado em c05a5c5 com 5 PostgreSQL/9 guardas unitárias e formatter aprovados; senha privada configurada somente no staging com skipDeploys. Flag só após #107 integrada. |

Evidência local de Claude registrada nas #107/#108: Prettier, tsc/build com flag off/on, 38 testes Node, 184 mocks com flag desligada e QA local isolado com flag ligada. São relatos das PRs, não execução/revisão nova do orquestrador. A ausência de CI verde deixa de bloquear merge, mas a checagem proporcional deve constar da PR do integrador. Jornadas reais/PostgreSQL completos continuam disponíveis manualmente e obrigatórios uma vez antes de qualquer publicação de produção.

Escopo: somente profissional autônomo; empresa/dono/atendente/vínculos/M2/A2/transferência/escala/comunicação/planos empresariais congelados na interface. Backend e contratos preservados, sem novas frentes empresariais. Remarcar por proposta + link do cliente existentes; remarcação direta depende de outra mudança sensível revisada pelo Codex. Não habilitar recursos de autenticação das PRs congeladas.

Readback inicial de 21/10: staging separado **aaa85d4b-ac94-409f-a4e9-d33d550f1fe9**, ambiente padrão production **aaaf302f-0be4-40c0-a56c-47df4449b394**, API **24084704-4808-4ffb-9acc-3b7774a3da5e**, origem **https://api-production-fdeca.up.railway.app**, source main/checkSuites=true, sem patch; App Sleeping ligado. Alterar só checkSuites e, após #107, a variável de build autorizada. Produção **b2c204c8-7a3d-488c-9392-ba81f8b2c24f** continua sem source Git e patch **62fc9e15-d4d7-4912-a94b-337ca74807ad STAGED**, intocado. Vercel main=false preservado. Sem produção, e-mail externo, IA real, QA global ou custo novo.

O profissional staging.kitb.professional permanece com seu acordo 08h–18h e horários indisponíveis; o novo seed deve oferecer conta própria sem vínculo. Senhas privadas fora do Git. A rede cloud está restricted/package_managers, enforced, revisão429/429 corrente; não contornar proxy nem alterar configuração por inferência. Smoke público não é presumido a partir de build ou estado de deployment.

## Retomada de 17/10 — histórico da reorganização



Gabriel retomou a execução para revisar/integrar a reorganização backend e corrigir a fixture temporal M2 em PR própria. A ordem de produção permanece **teste manual local do Gabriel → correções → publicação com o orquestrador**. A autorização posterior de 19/10 permite staging sintético com custo Hobby e autodeploy com Wait for CI; IA real, e-mail externo, QA global e CD de produção continuam sem início autorizado.

- Docs/raiz #92 integrada em f78cd50f e frontend #93 em 0d7d0865, pelo Claude; merges reconferidos pela API.
- Backend #94 revisada no SHA 06c2bc8239fcd0c32cf5c109ccf67532c002a3dd (comentário 6243987287) e integrada em **f84ea99b1c5c0266cce86c6c18b8b4a6af4efdc0**. Conferidos 137 R100 por igualdade de blobs; namespaces mantidos; Data/migrations/snapshot/testes/Program/configuração/workflows/providers intactos. Pós Backend 39084842805 e Docs 39084842865 aprovados.
- Tentativa inicial do verify #94 (job 117532115140) teve 15 falhas temporais M2 em /previa, Expected OK/Actual BadRequest; preservada. Attempt 2 (verify 117539039506), fora da janela, passou 1062 PostgreSQL/66 unitários/54 Python e EF sem drift. Frontend aprovado: 38 Node/184 mocks/3 offline/69 jornadas, zero falhas/flaky/notRun e quatro skips demo existentes. A correção da fixture é uma frente separada; não atribuir essas falhas aos renames.
- A #77 permanece separada. Sua preparação de hosting precisa ser recomposta e revalidada sobre a estrutura nova antes de publicar; comentário 6243994872 registra a dependência. Nenhum patch de provider ou deploy foi aplicado.

## Marco financeiro e agenda — histórico verificado

Marco M2/F2/A2 integrado na main: **beb8d53bffaf755f17a24bc20bba0ae94dcc99e7**, M2 integrada pela #82; A2 #91 permanece integrada em 15f2650b. Fontes Claude #83/#90 preservadas por ancestralidade nas composições #88/#91 e fechadas automaticamente. O [relatório do marco](docs/evidencias/relatorio-parada-obrigatoria-2026-10-17.md) separa integração, testes, publicação e pendências de produto.

| Frente | Fonte aprovada e integração | CI e pós-merge |
| --- | --- | --- |
| F2 #88/#83 | Fonte Claude 4d4fb9aa, composição aprovada 60d0c754; integração cdd3eee9. | CI 39040858445 e pós Backend 39041983734/Docs 39041983968 success. Checkout pós cdd3eee9; árvore PR/merge 4bcd61f3b1d6a8ab06fe09fc71c09321bf8d2b81. |
| A2 #91/#90 | Fonte Claude dab8891e, composição aprovada e12ffcfcdfe3d16f010b6c963954e53f6b78627d, comentário 6240638205; integração 15f2650b. | PR 39065121857/push 39065090908 e Docs success; checkout PR 29466141, árvore 5f23bdb40d37006e6ce5ca65b57f2780af7d938c. Pós Backend 39067521121/Docs 39067521080 success; checkout 15f2650b confirmado. |
| M2 #82 | Composição 20e378be62ebe5f515f4faf917434d766e4f6001 sobre 15f2650b; revisão técnica 6241284570; integração beb8d53b. | PR 39070422509/push 39070418548 e Docs 39070422536/39070418633 success. Checkout PR a8d140f0, árvore 188c55363a744e8515118c51596f07ae53e0a0a5. Pós Backend 39072502941/Docs 39072502945 success; checkout beb8d53b confirmado nos três jobs, mesma árvore e contagens. |

Contagens por run, sem somar PRs/recortes: F2 **802 PostgreSQL/30 unitários/54 Python; 29 Node/166 mocks/3 offline/61 jornadas reais sintéticas**. A2 PR **883 PostgreSQL/30 unitários/54 Python; 33 Node/172 mocks/3 offline/63 jornadas reais sintéticas**. Ambos com EF sem drift, zero falhas/flaky/notRun e quatro skips demo existentes. M2 push 39070418548/verify 117506836542 passou com checkout 20e378b: 1062 PostgreSQL/66 unitários/54 Python, EF sem drift. Frontend push/PR também success: 38 Node/184 mocks/3 offline/69 jornadas reais, zero falhas/flaky/notRun e quatro skips demo. Verify da PR também passou com as mesmas contagens e checkout a8d140f0. Pós-merge também aprovado, com as mesmas contagens e checkout beb8d53b.

A1 #81/#84 integrada em 284fe848, pós-merge Backend 38953067403 success na tentativa 2 e Docs 38953067367 success. A primeira tentativa falhou no cancelamento company-pilot (200 esperado/409 recebido); artefato 12070258521 preservado, causa não comprovada, sem mudança de código/assertions no rerun. A [síntese anterior na main cdd3eee9](https://github.com/OGabrielcm/app-agendamentos/blob/cdd3eee9d4e21f4d279c5ffc918aaa1ff51991e8/PROGRESS.md) conserva fontes, contagens e a fila #76 → #64 → #72–#75 → #78 → #79 → #80 → #84 → #86, seus pós-merges e fechamentos justificados. CI não prova versão/schema de produção.

## Comportamento e revisão das frentes

**F2:** despesa pessoal única e pagamento append-only; titular pela credencial atual, criação com direito pago/benefício atual, leitura/pagamento após fim do ciclo. Isolamento, chave global de comando, reconciliação MarkPaid e exclusão empresarial nominal revisados. Sem acesso por CanManageUsers/proprietário/grants a despesas alheias; sem edição, exclusão, recorrência ou totais. [Contrato F2 v0.3](docs/contratos/financeiro/contrato-f2-despesa-unica-2026-10-14-v0.3.md).

**A2:** somente CanManageUsers atual registra pagamento empresarial aprovado e anula ciclos, inclusive encerrados (D-A2-7). História e recebimentos preservados; direitos ignoram o ciclo anulado. Limites 1–366 dias, início −15 minutos/+90 dias, futuro somente adjacente. Locks/Serializable, credencial fresca, reconciliação após COMMIT e guardas SQL bidirecionais/imutabilidade revisados. Correções de UI: duração exata em microssegundos e comando pendente preservado na navegação. Fixture F2 deixou de alterar EndsAtUtc, corretamente imutável, usando tempo real sem afrouxar assertions. [Contrato A2 v0.2](docs/contratos/financeiro/contrato-a2-ciclo-pago-empresa-2026-10-16-v0.2.md) aprovado no SHA b0201ddc/comentário 6235071864, integrado em 131c9d5d com pós Docs 39040811620 success. ADR-73 registra a decisão já aprovada neste marco documental.

**M2:** snapshots/digests imutáveis, criação/decisões Serializable, ausência de hold, dois aceites explícitos, reserva/snapshot financeiro/auditoria/aviso somente local atômicos. Worker SKIP LOCKED em lotes de 100. Consumidor profissional nominal prova participação/raiz/transições e ordena antes da paginação. UI recupera resultado incerto por comando/detalhe; Create NotFound conserva ID/payload para reenvio explícito. Achados Claude 6204229654 já tratados: ObservedIdentityReviewId estrutural e timestamptz UTC/microssegundos após reload; disposição 6221897585. [M2 v0.4](docs/contratos/agenda/contrato-m2-excecao-pontual-2026-10-14-v0.4.md) e [auditoria v0.2](docs/contratos/auditoria/contrato-fatos-m2-f2-2026-10-14-v0.2.md) aprovados nas #73/#75.

A falha frontend inicial M2 (runs 39042804243/39042806911, artefato 12105568360) era botão de escrita aninhado na região readonly; regiões irmãs corrigem o isolamento e preservam assertions reais. Seis jornadas locais passaram; fixture de expiração usa espaço sem acordo a qualquer hora, e seletor final identifica data/início. Nove novas disputas PostgreSQL com barreiras completam §12: marcação, série, hold, mesma/outra proposta, unificação, saída, proprietário e worker; PIDs distintos e espera de lock onde aplicável, com inventário sem fatos parciais. Na composição A2, recorte 55 teve 54 aprovados e uma falha de fixture (INSERT de ciclo já anulado); corrigida para registrar→anular→substituir, reexecução dirigida preservação A2/worker passou 2/2. Falhas preservadas; recortes não substituem CI. A CI 39068218050 expôs ainda filtro de cartão efetivado e contaminação do profissional compartilhado (artefato 12114114912). Fixture passou a provisionar titulares/empresa próprios por APIs sintéticas, sem reduzir assertions; sequência M2/avaliações/v2 passou 9/9 no mesmo banco.

Somente a migration M2, então não integrada, foi recriada após A2: **20261017204052_AddCompanyBookingExceptionProposals**. Up/Down comparados à versão própria anterior; migrations A2/F2/F1 preservadas. Prova cobre ciclos A2 registrados/anulados/substituídos, comandos e auditoria no upgrade/rollback vazio, além de fatos pessoais F2/F1. Formatação .NET, EF sem drift, frontend build/Prettier/tsc passaram localmente. Consulta NuGet de vulnerabilidades indisponível localmente: restore usou pacotes travados em cache com NuGetAudit=false apenas no comando local; nenhum gate/configuração CI foi alterado.

## Ambiente, providers e runners

Readback Railway de 17/10: API live sem source Git; patch **62fc9e15-d4d7-4912-a94b-337ca74807ad STAGED**, três alterações repo/main/checkSuites, não aplicado. Não aceitar/deployar. Vercel root vercel.json mantém git.deploymentEnabled.main=false; metadados de preview não são prova de produção. Revalidar providers antes de nova integração que possa publicar. #77 permanece separada, sem publicação/CD.

Readback anterior, de 17/10: **226/226**, observations_current=true; rede restricted/package_managers enforced. Preferência All não aplicada, sem editar configuração nem reaplicar stale_base. Não ler/dumpar credenciais. Auxiliares internos Luna/XHigh reutilizados; novo auxiliar estrutural Luna/Max configurado por argumentos verificáveis, em clones próprios. Preferência XHigh do orquestrador não comprova runtime não exposto. Chats externos permanecem separados.

Três runners self-hosted receberam jobs atuais: gabriel-pc-linux, -2 e -3, label agendamentos-ci. Desktop/Docker devem permanecer ligados durante fila e pós-merges; Mac não executa esses jobs. [Procedimento](docs/operacao/ci-runner-self-hosted.md). Não reexecutar branches antigas no hosted bloqueado nem prometer monitoramento fora da execução ativa.

## Pendências e próxima sequência

Preços mensais iniciais e contratação manual foram aprovados em 19/10 (ADR-75). Permanecem texto de pagamento, corte/cobrança/provedor, upgrade/downgrade dentro do ciclo, proporcionalidade/dívida/reembolso; F1 correção/devolução/reconfirmação/preço zero; M3 e M4.2–4; consumidor de retenção/autoria A2 e exportação financeira conservam seus contratos/decisões próprios. F1 também tem correção técnica de rollback após COMMIT rejeitado ainda separada, a reproduzir/fechar. Ausência de registro/dívida desconhecida não é saldo zero. Detalhes e dependências no [roadmap](docs/planejamento/roadmap-execucao-v2.md) e [relatório](docs/evidencias/relatorio-parada-obrigatoria-2026-10-17.md).

M2/F2/A2 e seus pós-merges concluídos; relatório entregue neste marco #89. Parar: não iniciar os gates externos. A retomada autorizada da reorganização e o teste manual seguem a sequência acima; UI/UX por feature conserva seu planejamento próprio. [Vault](vault-app-agendamentos/00%20Inicio.md), [handoff #71](https://github.com/OGabrielcm/app-agendamentos/pull/71) e [#67](https://github.com/OGabrielcm/app-agendamentos/pull/67) preservam navegação e continuidade. ADR/KNOWLEDGE são append-only; nenhuma síntese reescreve seus prefixos integrados.

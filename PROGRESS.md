# Estado de trabalho do app-agendamentos

Atualizado em **17/10/2026**. [AGENTS](AGENTS.md) e [ADR-72](ADR.md#adr-72--ritmo-de-entrega-proporcional-ao-risco) regem a continuidade. Esta é a síntese corrente; fontes anteriores conservam a história e não comprovam o estado de produção.

## Continuidade e limites

Codex revisa e integra risco; Claude revisa e integra baixo risco. Uma integração por vez, CI verde na ponta, SHA esperado e pós-merge. Aprovação acompanha a PR; composição limpa da main exige nova CI, alteração funcional/conflito exige revisão do delta. Reserva de risco somente com esgotamento real e aprovação explícita já registrada. Commit/push por etapa e bilhete curto na PR; documentação no marco. Preservar autoria, branches e os três chats cloud externos; comentários não os retomam.

**A parada ainda não foi atingida: faltam CI, integração e pós-merge da M2.** Não iniciar IA real, e-mail externo, QA global ou CD. CI padrão e testes proporcionais sintéticos continuam obrigatórios. Sem produção, patch de provider, migration/startup manual de produção, credenciais/custos ou dados reais. Sem worktrees/reset/force-push/descarte, novos comentários de código ou dependências de produção.

## Estado reconciliado

Main verificada pela API: **15f2650b299a44f04764d6081e588e521030a314**, A2 integrada pela #91. Fontes Claude #83/#90 preservadas por ancestralidade nas composições #88/#91 e fechadas automaticamente. O [relatório do marco](docs/evidencias/relatorio-parada-obrigatoria-2026-10-17.md) separa integração, testes, publicação e pendências de produto.

| Frente | Fonte aprovada e integração | CI e pós-merge |
| --- | --- | --- |
| F2 #88/#83 | Fonte Claude 4d4fb9aa, composição aprovada 60d0c754; integração cdd3eee9. | CI 39040858445 e pós Backend 39041983734/Docs 39041983968 success. Checkout pós cdd3eee9; árvore PR/merge 4bcd61f3b1d6a8ab06fe09fc71c09321bf8d2b81. |
| A2 #91/#90 | Fonte Claude dab8891e, composição aprovada e12ffcfcdfe3d16f010b6c963954e53f6b78627d, comentário 6240638205; integração 15f2650b. | PR 39065121857/push 39065090908 e Docs success; checkout PR 29466141, árvore 5f23bdb40d37006e6ce5ca65b57f2780af7d938c. Pós Backend 39067521121/Docs 39067521080 success; checkout 15f2650b confirmado. |
| M2 #82 | Composição 20e378be62ebe5f515f4faf917434d766e4f6001 sobre 15f2650b; revisão técnica 6241284570 condicionada aos gates; sem integração. | PR 39070422509/push 39070418548 pendentes; Docs 39070422536/39070418633 success; pós-merge ainda não existe. |

Contagens por run, sem somar PRs/recortes: F2 **802 PostgreSQL/30 unitários/54 Python; 29 Node/166 mocks/3 offline/61 jornadas reais sintéticas**. A2 PR **883 PostgreSQL/30 unitários/54 Python; 33 Node/172 mocks/3 offline/63 jornadas reais sintéticas**. Ambos com EF sem drift, zero falhas/flaky/notRun e quatro skips demo existentes. Contagens finais da M2 aguardam os logs da composição atual.

A1 #81/#84 integrada em 284fe848, pós-merge Backend 38953067403 success na tentativa 2 e Docs 38953067367 success. A primeira tentativa falhou no cancelamento company-pilot (200 esperado/409 recebido); artefato 12070258521 preservado, causa não comprovada, sem mudança de código/assertions no rerun. A [síntese anterior na main cdd3eee9](https://github.com/OGabrielcm/app-agendamentos/blob/cdd3eee9d4e21f4d279c5ffc918aaa1ff51991e8/PROGRESS.md) conserva fontes, contagens e a fila #76 → #64 → #72–#75 → #78 → #79 → #80 → #84 → #86, seus pós-merges e fechamentos justificados. CI não prova versão/schema de produção.

## Comportamento e revisão das frentes

**F2:** despesa pessoal única e pagamento append-only; titular pela credencial atual, criação com direito pago/benefício atual, leitura/pagamento após fim do ciclo. Isolamento, chave global de comando, reconciliação MarkPaid e exclusão empresarial nominal revisados. Sem acesso por CanManageUsers/proprietário/grants a despesas alheias; sem edição, exclusão, recorrência ou totais. [Contrato F2 v0.3](docs/contratos/financeiro/contrato-f2-despesa-unica-2026-10-14-v0.3.md).

**A2:** somente CanManageUsers atual registra pagamento empresarial aprovado e anula ciclos, inclusive encerrados (D-A2-7). História e recebimentos preservados; direitos ignoram o ciclo anulado. Limites 1–366 dias, início −15 minutos/+90 dias, futuro somente adjacente. Locks/Serializable, credencial fresca, reconciliação após COMMIT e guardas SQL bidirecionais/imutabilidade revisados. Correções de UI: duração exata em microssegundos e comando pendente preservado na navegação. Fixture F2 deixou de alterar EndsAtUtc, corretamente imutável, usando tempo real sem afrouxar assertions. [Contrato A2 v0.2](docs/contratos/financeiro/contrato-a2-ciclo-pago-empresa-2026-10-16-v0.2.md) aprovado no SHA b0201ddc/comentário 6235071864, integrado em 131c9d5d com pós Docs 39040811620 success. ADR-73 registra a decisão já aprovada neste marco; ainda não integra a main anterior à #89.

**M2:** snapshots/digests imutáveis, criação/decisões Serializable, ausência de hold, dois aceites explícitos, reserva/snapshot financeiro/auditoria/aviso somente local atômicos. Worker SKIP LOCKED em lotes de 100. Consumidor profissional nominal prova participação/raiz/transições e ordena antes da paginação. UI recupera resultado incerto por comando/detalhe; Create NotFound conserva ID/payload para reenvio explícito. Achados Claude 6204229654 já tratados: ObservedIdentityReviewId estrutural e timestamptz UTC/microssegundos após reload; disposição 6221897585. [M2 v0.4](docs/contratos/agenda/contrato-m2-excecao-pontual-2026-10-14-v0.4.md) e [auditoria v0.2](docs/contratos/auditoria/contrato-fatos-m2-f2-2026-10-14-v0.2.md) aprovados nas #73/#75.

A falha frontend inicial M2 (runs 39042804243/39042806911, artefato 12105568360) era botão de escrita aninhado na região readonly; regiões irmãs corrigem o isolamento e preservam assertions reais. Seis jornadas locais passaram; fixture de expiração usa espaço sem acordo a qualquer hora, e seletor final identifica data/início. Nove novas disputas PostgreSQL com barreiras completam §12: marcação, série, hold, mesma/outra proposta, unificação, saída, proprietário e worker; PIDs distintos e espera de lock onde aplicável, com inventário sem fatos parciais. Na composição A2, recorte 55 teve 54 aprovados e uma falha de fixture (INSERT de ciclo já anulado); corrigida para registrar→anular→substituir, reexecução dirigida preservação A2/worker passou 2/2. Falhas preservadas; recortes não substituem CI. A CI 39068218050 expôs ainda filtro de cartão efetivado e contaminação do profissional compartilhado (artefato 12114114912). Fixture passou a provisionar titulares/empresa próprios por APIs sintéticas, sem reduzir assertions; sequência M2/avaliações/v2 passou 9/9 no mesmo banco.

Somente a migration M2 não integrada foi recriada após A2: **20261017204052_AddCompanyBookingExceptionProposals**. Up/Down comparados à versão própria anterior; migrations A2/F2/F1 preservadas. Prova cobre ciclos A2 registrados/anulados/substituídos, comandos e auditoria no upgrade/rollback vazio, além de fatos pessoais F2/F1. Formatação .NET, EF sem drift, frontend build/Prettier/tsc passaram localmente. Consulta NuGet de vulnerabilidades indisponível localmente: restore usou pacotes travados em cache com NuGetAudit=false apenas no comando local; nenhum gate/configuração CI foi alterado.

## Ambiente, providers e runners

Readback Railway de 17/10: API live sem source Git; patch **62fc9e15-d4d7-4912-a94b-337ca74807ad STAGED**, três alterações repo/main/checkSuites, não aplicado. Não aceitar/deployar. Vercel root vercel.json mantém git.deploymentEnabled.main=false; metadados de preview não são prova de produção. Revalidar providers antes de nova integração que possa publicar. #77 permanece separada, sem publicação/CD.

Runtime atual **216/216**, observations_current=true; rede restricted/package_managers enforced. Preferência All não aplicada, sem editar configuração nem reaplicar stale_base. Não ler/dumpar credenciais. Auxiliares internos Luna/XHigh reutilizados; novo auxiliar estrutural Luna/Max configurado por argumentos verificáveis, em clones próprios. Preferência XHigh do orquestrador não comprova runtime não exposto. Chats externos permanecem separados.

Três runners self-hosted receberam jobs atuais: gabriel-pc-linux, -2 e -3, label agendamentos-ci. Desktop/Docker devem permanecer ligados durante fila e pós-merges; Mac não executa esses jobs. [Procedimento](docs/operacao/ci-runner-self-hosted.md). Não reexecutar branches antigas no hosted bloqueado nem prometer monitoramento fora da execução ativa.

## Pendências e próxima sequência

Preço comercial, corte/cobrança/provedor, upgrade/downgrade/proporcionalidade/dívida/reembolso; F1 correção/devolução/reconfirmação/preço zero; M3 e M4.2–4; consumidor de retenção/autoria A2 e exportação financeira conservam seus contratos/decisões próprios. F1 também tem correção técnica de rollback após COMMIT rejeitado ainda separada, a reproduzir/fechar. Ausência de registro/dívida desconhecida não é saldo zero. Detalhes e dependências no [roadmap](docs/planejamento/roadmap-execucao-v2.md) e [relatório](docs/evidencias/relatorio-parada-obrigatoria-2026-10-17.md).

Depois de CI/integração/pós-merge M2 e A2: declarar parada e entregar relatório; não iniciar os gates externos. Após retomada autorizada, pastas em janela sem PRs abertas, depois UI/UX por feature. [Vault](vault-app-agendamentos/00%20Inicio.md), [handoff #71](https://github.com/OGabrielcm/app-agendamentos/pull/71) e [#67](https://github.com/OGabrielcm/app-agendamentos/pull/67) preservam navegação e continuidade. ADR/KNOWLEDGE são append-only; nenhuma síntese reescreve seus prefixos integrados.

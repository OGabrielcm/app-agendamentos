# Relatório da parada obrigatória — 17/10/2026

**Estado: parada obrigatória atingida.** M2, F2 e A2 estão integradas, com CI e pós-merges aprovados. Os resultados abaixo são de bancos e titulares sintéticos em desenvolvimento/CI, sem comprovar publicação ou schema de produção.

## Estado de integração e testes

| Frente | Fonte, revisão e integração | CI e pós-merge |
| --- | --- | --- |
| F2 — despesa pessoal única | Fonte Claude 4d4fb9aa; composição #88 aprovada em 60d0c754, comentário 6235242393. Main cdd3eee9d4e21f4d279c5ffc918aaa1ff51991e8; #83 fechada por ancestralidade. | PR 39040858445; pós Backend 39041983734 e Docs 39041983968 success. Checkout pós cdd3eee9; árvore PR/merge 4bcd61f3b1d6a8ab06fe09fc71c09321bf8d2b81. |
| A2 — registro e anulação de ciclo pago empresarial | Fonte Claude dab8891e; composição #91 aprovada em e12ffcfcdfe3d16f010b6c963954e53f6b78627d, comentário 6240638205. Main 15f2650b299a44f04764d6081e588e521030a314; #90 fechada por ancestralidade. | PR 39065121857/push 39065090908 e Docs success. Checkout PR 29466141, mesma árvore 5f23bdb40d37006e6ce5ca65b57f2780af7d938c. Pós Backend 39067521121 e Docs 39067521080 success; checkout 15f2650b conferido nos três jobs. |
| M2 — exceção pontual e consumidor de auditoria | #82, composição 20e378be62ebe5f515f4faf917434d766e4f6001 sobre main A2. Revisão técnica 6241284570; integrada em beb8d53bffaf755f17a24bc20bba0ae94dcc99e7. | PR 39070422509/push 39070418548 e Docs 39070422536/39070418633 success. Checkout PR a8d140f0, árvore 188c55363a744e8515118c51596f07ae53e0a0a5. Pós Backend 39072502941/Docs 39072502945 success; checkout beb8d53b conferido nos três jobs e mesma árvore. |

Contagens por run, sem somar entre PRs ou recortes:

| Evidência | PostgreSQL | Unitários | Python | Node | Mocks | Offline | Jornadas API/PG reais sintéticas |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| F2 CI e pós-merge | 802 | 30 | 54 | 29 | 166 | 3 | 61 |
| A2 CI e pós-merge | 883 | 30 | 54 | 33 | 172 | 3 | 63 |
| M2 CI e pós-merge | 1062 | 66 | 54 | 38 | 184 | 3 | 69 |

Nas evidências finais F2, A2 e M2 da PR: zero falhas/flaky/notRun, quatro skips demo preexistentes, formatação/build e modelo EF sem drift. Os pós A2 e M2 comprovaram, respectivamente, checkouts **15f2650b** e **beb8d53b** nos três jobs, com as mesmas contagens das candidatas e EF sem drift. Os SHAs emitidos por `git log -1 --format=%H` foram conferidos; linhas de limpeza `HEAD is now` podem apontar para um job anterior e não substituem essa prova.

## Revisão e correções verificadas

- **M2:** os runs 39042804243/39042806911 falharam por botão de escrita dentro da região readonly da prévia (artefato 12105568360). A correção separa regiões irmãs, preserva as assertions reais e reforça o mock. Seis jornadas locais passaram: duas ordens de aceite, papéis acumulados no celular, recusa/desistência, expiração, conflito final e resposta perdida reconciliada. Fixture de expiração independe da hora e o seletor identifica data/início.
- **Isolamento da jornada M2:** CI 39068218050 revelou quatro falhas: um cartão efetivado consultado no filtro de pendentes e três efeitos da fixture M2 sobre o profissional compartilhado. Artefato 12114114912 preservado. A fixture corrigida provisiona titulares/empresa próprios por APIs sintéticas; a reconciliação consulta Encerradas antes da mesma assertion. Seis jornadas M2, duas avaliações de clientes e fluxo v2 passaram em sequência no mesmo banco (9/9, sem skips/retries/flaky). A CI completa da nova ponta e o pós-merge passaram.
- **Concorrência M2:** nove cenários com barreira PostgreSQL real cobrem efetivação × marcação/série/hold/outra proposta/unificação/saída/worker, disputa na mesma proposta e aceite × proprietário. Conferem conexões distintas, espera real de lock onde aplicável, 409 documentado e ausência de gravação parcial. Na composição, recorte 55 teve 54 aprovados e uma falha da nova fixture histórica; após reconstruir registro→anulação→substituição, a reexecução dirigida preservação A2/worker passou 2/2. Essas falhas são preservadas e os recortes não substituem a CI da ponta.
- **Schema M2:** somente sua migration, então não integrada, foi recriada depois da A2: 20261017204052_AddCompanyBookingExceptionProposals. Up/Down comparados à própria versão anterior; migrations A2/F2/F1 preservadas. A prova de upgrade e rollback vazio mantém ciclos A2 registrados/anulados/substituídos, comandos e auditoria, além do baseline pessoal F1/F2.
- **A2:** limites de duração em microssegundos exatos e comando pendente durante navegação corrigidos na composição própria, preservando a fonte Claude. Fixtures F1/F2 passaram a simular fim de ciclo por tempo, respeitando a imutabilidade de EndsAtUtc sem reduzir assertions. Somente CanManageUsers atual pode registrar/anular, inclusive ciclos encerrados; história/recebimentos são preservados e direitos ignoram o ciclo anulado.
- **F2:** reconciliação MarkPaid exige resposta coerente antes de confirmar sucesso/remover a chave recuperável. Exclusão empresarial é nominal. Credencial/direito atual, isolamento de titularidade, fatos imutáveis e precedência de comando divergente revisados. F2 não libera edição, exclusão, recorrência ou totais.

Não atribuir evidência por arquivos: o run Node aprovado listou 33 casos nominais, enquanto o sandbox restrito só listava seis arquivos. A compilação local M2/A2 usou restore travado em cache com NuGetAudit=false no comando porque a consulta de vulnerabilidades NuGet estava indisponível; CI padrão/configuração de gates permanecem inalterados. [Aprendizado](../../KNOWLEDGE.md#verificação-de-casos-node-por-saída-nominal-e-permissão--17102026).

A revisão direta de código e segurança está registrada nas PRs. Os atalhos `/code-review` e `/security-review` não foram expostos neste runtime; não são relatados como executados.

## Pendências de produto e dependências

| Tema | O que permanece em aberto |
| --- | --- |
| Preço, cobrança e provedor | Preço comercial da assinatura, corte, cobrança, moeda comercial, gateway/provedor e tratamento de dívida. A2 registra aprovação administrativa; não executa cobrança. Valor de despesa pessoal F2 em centavos/BRL já pertence ao seu contrato e não resolve preço de plano. |
| Upgrade/downgrade | Alteração dentro do ciclo, proporcionalidade, créditos e reembolso dependem de regra própria. Anular registro errado não é cancelamento comercial. |
| F1 | Correção/devolução/reconfirmação/preço zero e seus efeitos permanecem em recorte próprio. O defeito técnico de rollback após COMMIT rejeitado também está separado, ainda a reproduzir/fechar. |
| M3 | Ausências seguem como proposta, sem ampliar a exceção M2. |
| M4.2 | Fechamento persistente de data, concorrência/bloqueio e cancelamentos atômicos. |
| M4.3 | Resolução, avisos locais e remarcação com aceite do cliente. |
| M4.4 | Reabertura auditada sem restaurar atendimentos cancelados. M4.1 existente é somente readonly. |
| Privacidade | Consumidor de inventário/retenção da autoria A2, exportação financeira e execução destrutiva exigem contratos/autorizações próprios. Inventário não concede leitura financeira, exclusão nem dívida zero. |

## Providers e limites da entrega

Railway live sem source Git; patch 62fc9e15-d4d7-4912-a94b-337ca74807ad continua STAGED e não foi aplicado. Vercel mantém guarda `git.deploymentEnabled.main=false` na raiz; metadados da prévia #82 de 17/10 21:19 apontam rootDirectory=null. Conferência de provider e preview não comprovam versão/schema de produção. Nenhum deploy de teste, patch, token ou credencial foi solicitado.

**Não iniciar IA real, e-mail externo, QA global ou CD.** A #77 permanece separada, sem publicação. Depois da parada/retomada autorizada: reorganização de pastas em janela sem PRs abertas, depois UI/UX por feature. A entrega destas frentes não encerra todo o programa v2.

Fontes: [PROGRESS](../../PROGRESS.md), [ADR-72](../../ADR.md#adr-72--ritmo-de-entrega-proporcional-ao-risco), [ADR-73](../../ADR.md#adr-73--anulação-a2-inclui-ciclos-encerrados), [roadmap](../planejamento/roadmap-execucao-v2.md), [M2 v0.4](../contratos/agenda/contrato-m2-excecao-pontual-2026-10-14-v0.4.md), [auditoria v0.2](../contratos/auditoria/contrato-fatos-m2-f2-2026-10-14-v0.2.md), [F2 v0.3](../contratos/financeiro/contrato-f2-despesa-unica-2026-10-14-v0.3.md), [A2 v0.2](../contratos/financeiro/contrato-a2-ciclo-pago-empresa-2026-10-16-v0.2.md).

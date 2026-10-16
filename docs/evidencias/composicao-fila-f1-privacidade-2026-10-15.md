# Composição da fila F1 e privacidade — 15/10/2026

**Estado:** preparação em branch própria sobre a [PR #75](https://github.com/OGabrielcm/app-agendamentos/pull/75), fonte `424160864eaa41094da9d79be5b695576802f0ca`; sem merge/publicação. A [revisão anterior](revisao-fila-documental-2026-10-15.md) e o [handoff #71](https://github.com/OGabrielcm/app-agendamentos/pull/71) preservam a sequência e as decisões. Esta composição não inicia escrita M2/F2, correção/devolução, retenção ou exclusão.

## Fontes preservadas

Os quatro textos abaixo foram copiados byte a byte dos commits publicados. Suas afirmações sobre main/estado readonly pertencem à data e ao SHA que o próprio documento cita; a reconciliação desta seção evita aplicá-las como checkpoint corrente. As branches dos autores permanecem intactas.

| Fonte | Documento e uso nesta composição |
| --- | --- |
| #58 `949f9c244435899436565b09186ac4728311fa24` | [Produtor F1](../contratos/financeiro/contrato-f1-referencias-unificacao-privacidade-2026-10-08.md): inventário factual datado, sem novo direito de leitura. A única diferença para a cópia ancestral consumida pela #61 é a correção de newline. |
| #60 `a9adb69e40eed36bfb4eb2cf4f6e40d98a00e8b1`; correção na #61 `2d815f28a03ef8a9fa8bb776be875b9a866d5446` | [Proposta F1 v0.2](../propostas/contrato-f1-correcao-devolucao-2026-10-08.md): usar a versão corrigida da descendente, mantendo v0.1 no [commit original](https://github.com/OGabrielcm/app-agendamentos/blob/a9adb69e40eed36bfb4eb2cf4f6e40d98a00e8b1/docs/propostas/contrato-f1-correcao-devolucao-2026-10-08.md). Motivo/auditoria e devolução somente após retorno real já aprovados; autoridade, reconfirmação e parcialidade/múltiplas devoluções continuam pendentes. |
| #61 `2d815f28a03ef8a9fa8bb776be875b9a866d5446` | [Proposta F2 de 13/10](../propostas/contrato-f2-despesa-unica-2026-10-08.md): histórica. As perguntas sobre data, valor e autoridade da primeira despesa pessoal foram resolvidas em 14/10; não reabrem produto nem impedem o recorte pessoal por associação com futura despesa empresarial. |
| #63 `639665dd3c2bb596dd3779b51f36a9826c8f33c0` | [Matriz temporal de 09/10](../contratos/auditoria/matriz-prova-temporal-unificacao-financeiro-2026-10-09.md): evidência preparatória, sem ampliar allowlist, atribuir evento não integrado ou fabricar raiz histórica. |

## Contratos aplicáveis na árvore candidata

A identidade persistente da [#64](https://github.com/OGabrielcm/app-agendamentos/pull/64), ponta consultada `678ca0975d72c3e797bfe04ea4791afe507e1624`, já está composta na cadeia #72–#75, mas continua sem merge. O [contrato de identidade v0.4](../contratos/agenda/contrato-unificacao-identidade-cliente-2026-10-08.md) e seu código candidato substituem a antiga descrição de identidade apenas readonly quando se avalia esta árvore. Isso não reescreve o snapshot datado da #58/#63 nem torna a proposta implementada na main.

O produtor F1 preserva recebimentos/snapshots e CustomerId/CustomerName históricos. Os blobs de ManualBookingReceipt, BookingFinancialSnapshot e migration continuam os conferidos na [revisão factual](revisao-fila-documental-2026-10-15.md). Cliente sobrevivente/participante/projeção da identidade não reatribui a declaração financeira. ClientesGerir, autoria e FK não concedem consulta monetária.

A [regra aprovada §17.7](../produto/regras-negocio-v2.md) define F2 pessoal: titular cria/marca paga, data de ocorrência, valor positivo e histórico pessoal preservado após saída sem acesso novo para terceiros. O [contrato F2 v0.3](../contratos/financeiro/contrato-f2-despesa-unica-2026-10-14-v0.3.md) continua proposta técnica em revisão, sem implementação. Recorrência/contexto empresarial futuro não entram por extensão. Os [contratos M2 v0.4](../contratos/agenda/contrato-m2-excecao-pontual-2026-10-14-v0.4.md) e [auditoria v0.2](../contratos/auditoria/contrato-fatos-m2-f2-2026-10-14-v0.2.md) delimitam eventos/provas propostos; a matriz anterior não os substitui ou amplia. Nomes e clocks efetivos exigem produtor integrado e prova própria antes do consumo.

## Composição consumidora seguinte — #59

A [#59](https://github.com/OGabrielcm/app-agendamentos/pull/59), ponta `6f0af8540e38d2a134edb30fee5ea3c6e02a000b`, passou pelo contrato consumidor antes da implementação, conforme [registro da revisão](https://github.com/OGabrielcm/app-agendamentos/pull/59#issuecomment-6071227715). O consumidor permite somente contagem de ManualBookingReceipts por referências reais da conta ou CompanyId exato, sem valores, nomes, IDs ou saldo. FINANCEIRO_NAO_INTEGRADO e eligibility indeterminada permanecem.

A composição de aplicação deve preservar os seeds Merged/participantes/helpers transacionais da identidade e todos os testes F1, além do schema 3 da exportação pessoal usada como testemunha de ausência de escrita. O inventário de privacidade continua schema 1, como no contrato consumidor; não confundir os dois envelopes. A referência antiga a M2 readonly pertence à base datada e não autoriza mudar predicados, interpretação financeira ou allowlist. Qualquer revisão integradora do contrato precisa explicitar essa compatibilidade antes de publicar a aplicação composta. PostgreSQL, HTTP/browser reais e CI da nova ponta são necessários; o relato de ambiente indisponível do Dev não equivale a falha de conteúdo nem dispensa de gate.

## Integração, providers e limites

Em 15/10, API GitHub confirma main `574255db102b21dc549de4e56b15cf8351f68f70`, #64/#76/#77 drafts e CI pendente do desktop do responsável. A sequência continua guarda #76 → identidade #64 → regras/contratos #72–#75 → composição documental → consumidor F1, uma PR por vez, com pós-merge. #58/#60/#61/#63 só podem ser fechadas como incorporadas depois de conferir a integração efetiva desta composição e a preservação de seus textos/correções; nenhum fechamento foi executado aqui.

A [preparação da migração #77](https://github.com/OGabrielcm/app-agendamentos/pull/77), `a26c6be4e18a273dacaa3a9e430281a51e7ab87a`, fica em branch separada. O MCP Railway já verificou repo/main/checkSuites apenas STAGED; não tratar o painel histórico como Git live. O domínio Railway existente foi escolhido como destino inicial, sem corte de produção. Preservar patches, configurações, credenciais, dados reais e os três chats externos.

Somente diff, coerência, links, catálogo, preservação dos textos e validador documental se aplicam a esta etapa. Não atribuir testes novos de aplicação a uma composição documental. Estado final e evidências em [PROGRESS](../../PROGRESS.md). IA real, e-mail externo e QA global permanecem após a parada explícita; ela não foi atingida.

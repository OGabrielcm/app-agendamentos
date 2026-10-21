# Índice da documentação

Comece por [README](../README.md) para executar o projeto, [AGENTS](../AGENTS.md) para instruções, [PROGRESS](../PROGRESS.md) para o estado corrente e [ARCHITECTURE](../ARCHITECTURE.md) para o sistema implementado. [PRD-v2](../PRD-v2.md), regras de negócio e contratos aprovados definem produto; [ADR](../ADR.md) conserva decisões e [KNOWLEDGE](../KNOWLEDGE.md), aprendizado histórico.

## Como interpretar as fontes

| Finalidade | Uso |
| --- | --- |
| Produto | Requisitos e regras aprovadas; não inferir conclusão pela existência do texto. |
| Contratos | Limites de cada fatia, versões e dependências; observar se há partes readonly ou pendentes. |
| Propostas | Recortes ainda sujeitos a decisão; não implementá-los como regra aprovada. |
| Operação | Instalação, autenticação, API e procedimentos; produção depende de autorização própria. |
| Qualidade | Aceite, roteiros e manutenção documental; plano não é resultado de execução. |
| Planejamento | Sequência/dependências; estado corrente somente em PROGRESS. |
| Evidências | Relatórios de uma fonte/data/ambiente; não aprovar outro SHA por extensão. |
| Histórico | Protótipo, transição e snapshots; manter proveniência, sem reaplicar instrução superada. |

O [contrato documental](documentation-contract.json) classifica todos os Markdown, exige referências e preserva compatibilidade. Seus campos role/domain/status descrevem a função documental; implementação, integração e publicação são estados separados, com evidência em PROGRESS/PRs. [Política de manutenção](qualidade/manutencao-documental.md), [plano da organização](planejamento/organizacao-repositorio-2026-10-08.md) e [scripts](../scripts/README.md) explicam o gate e os consumidores.

As versões anteriores das entradas estão em [continuidade/2026-10-08](historico/continuidade/2026-10-08). São cópias integrais verificadas contra o caminho/SHA original; links dessas cópias pertencem ao commit de origem. O histórico comum abaixo continua sujeito ao gate de links atual. Atalhos em caminhos antigos permanecem somente onde ADR/KNOWLEDGE linkam o caminho antigo; a navegação corrente usa destinos canônicos e os atalhos removidos estão em [caminhos antigos removidos](#caminhos-antigos-removidos).

## Catálogo por finalidade e domínio

### contratos

- [api](contratos/api.md) — contrato; vigente.
- [auth](contratos/auth.md) — contrato; vigente.
- [contas-e-sessoes](contratos/contas-e-sessoes.md) — contrato; vigente.

### contratos/agenda

- [M2 escrita v0.4 corrigida](contratos/agenda/contrato-m2-excecao-pontual-2026-10-14-v0.4.md) — contrato aprovado na #73; implementação e consumidor integrados na #82. Gates e evidências no [relatório do marco](evidencias/relatorio-parada-obrigatoria-2026-10-17.md); preserva [v0.3](contratos/agenda/contrato-m2-excecao-pontual-2026-10-14-v0.3.md).
- [contrato-agenda-g3-catalogo-2026-10-05](contratos/agenda/contrato-agenda-g3-catalogo-2026-10-05.md) — contrato; vigente-com-checkpoints-historicos.
- [contrato-agenda-g3-series-2026-10-05](contratos/agenda/contrato-agenda-g3-series-2026-10-05.md) — contrato; vigente-com-checkpoints-historicos.
- [contrato-m2-excecao-pontual-2026-10-07](contratos/agenda/contrato-m2-excecao-pontual-2026-10-07.md) — contrato; implementado-parcial-readonly-escrita-pendente.
- [contrato-m2-excecao-pontual-2026-10-14-v0.2](contratos/agenda/contrato-m2-excecao-pontual-2026-10-14-v0.2.md) — contrato; escrita-em-revisão, não implementada; prévia-readonly-v0.1-preservada.
- [contrato-paralelo-agenda-2026-10-05](contratos/agenda/contrato-paralelo-agenda-2026-10-05.md) — contrato; implementado-parcial-readonly-escrita-pendente.
- [contrato-unificacao-identidade-cliente-2026-10-08](contratos/agenda/contrato-unificacao-identidade-cliente-2026-10-08.md) — v0.4 aprovado em revisão técnica; implementação em andamento.
- [plano-g1-cancelamento-serie-2026-10-01](contratos/agenda/plano-g1-cancelamento-serie-2026-10-01.md) — contrato; vigente-com-checkpoints-historicos.
- [plano-g2-pendencias-clientes-2026-10-02](contratos/agenda/plano-g2-pendencias-clientes-2026-10-02.md) — contrato; vigente-com-checkpoints-historicos.
- [plano-m4-fechamento-data-2026-10-01](contratos/agenda/plano-m4-fechamento-data-2026-10-01.md) — contrato; M4.1-readonly-M4.2-4-pendentes.
- [plano-retomada-cloud-2026-10-02](contratos/agenda/plano-retomada-cloud-2026-10-02.md) — contrato; vigente-com-checkpoints-historicos.
- [sdd-v2-assistente-agenda-local](contratos/agenda/sdd-v2-assistente-agenda-local.md) — contrato; API-UI-implementadas-inferencia-real-pendente.
- [sdd-v2-calendario](contratos/agenda/sdd-v2-calendario.md) — contrato; vigente-com-checkpoints-historicos.
- [sdd-v2-clientes-contextuais](contratos/agenda/sdd-v2-clientes-contextuais.md) — contrato; vigente-com-checkpoints-historicos.
- [sdd-v2-comunicacao-local](contratos/agenda/sdd-v2-comunicacao-local.md) — contrato; vigente-com-checkpoints-historicos.
- [sdd-v2-link-cliente](contratos/agenda/sdd-v2-link-cliente.md) — contrato; vigente-com-checkpoints-historicos.
- [sdd-v2-marcacao-empresa](contratos/agenda/sdd-v2-marcacao-empresa.md) — contrato; vigente-com-checkpoints-historicos.
- [sdd-v2-opcoes-agenda-empresa](contratos/agenda/sdd-v2-opcoes-agenda-empresa.md) — contrato; vigente-com-checkpoints-historicos.
- [sdd-v2-propostas-atendimento](contratos/agenda/sdd-v2-propostas-atendimento.md) — contrato; vigente-com-checkpoints-historicos.
- [sdd-v2-recorrencia-empresa](contratos/agenda/sdd-v2-recorrencia-empresa.md) — contrato; vigente-com-checkpoints-historicos.
- [sdd-v2-recorrencia-particular](contratos/agenda/sdd-v2-recorrencia-particular.md) — contrato; vigente-com-checkpoints-historicos.
- [sdd-v2-servicos-contextuais](contratos/agenda/sdd-v2-servicos-contextuais.md) — contrato; vigente-com-checkpoints-historicos.
- [sdd-v2-transferencia-atendimento](contratos/agenda/sdd-v2-transferencia-atendimento.md) — contrato; vigente-com-checkpoints-historicos.

### contratos/auditoria

- [Fatos M2/F2 v0.2 alinhados](contratos/auditoria/contrato-fatos-m2-f2-2026-10-14-v0.2.md) — contrato aprovado na #75; exclusões F2 integradas e consumidor M2 integrado na #82. [Evidências do marco](evidencias/relatorio-parada-obrigatoria-2026-10-17.md); preserva [v0.1](contratos/auditoria/contrato-fatos-m2-f2-2026-10-14-v0.1.md).
- [contrato-auditoria-particular-2026-10-05](contratos/auditoria/contrato-auditoria-particular-2026-10-05.md) — contrato; vigente-parcial.
- [contrato-auditoria-profissional-2026-10-07](contratos/auditoria/contrato-auditoria-profissional-2026-10-07.md) — contrato; consulta-temporal-readonly-parcial.
- [plano-v1-auditoria-empresa-2026-10-01](contratos/auditoria/plano-v1-auditoria-empresa-2026-10-01.md) — contrato; vigente-parcial.

### contratos/empresas

- [sdd-v2-alteracao-acordo-horarios](contratos/empresas/sdd-v2-alteracao-acordo-horarios.md) — contrato; vigente-com-checkpoints-historicos.
- [sdd-v2-cadastro-pelo-convite](contratos/empresas/sdd-v2-cadastro-pelo-convite.md) — contrato; vigente-com-checkpoints-historicos.
- [sdd-v2-convites-horarios](contratos/empresas/sdd-v2-convites-horarios.md) — contrato; vigente-com-checkpoints-historicos.
- [sdd-v2-fundacao](contratos/empresas/sdd-v2-fundacao.md) — contrato; vigente-com-checkpoints-historicos.
- [sdd-v2-gestao-empresa](contratos/empresas/sdd-v2-gestao-empresa.md) — contrato; vigente-com-checkpoints-historicos.
- [sdd-v2-piloto-empresarial](contratos/empresas/sdd-v2-piloto-empresarial.md) — contrato; vigente-com-checkpoints-historicos.
- [sdd-v2-saida-vinculo](contratos/empresas/sdd-v2-saida-vinculo.md) — contrato; vigente-com-checkpoints-historicos.

### Composição legada F1 e prova temporal

- [Reconciliação de 15/10](evidencias/composicao-fila-f1-privacidade-2026-10-15.md) — fontes preservadas; decisões F2 atuais e dependências da identidade/privacidade.
- [Produtor F1](contratos/financeiro/contrato-f1-referencias-unificacao-privacidade-2026-10-08.md) — inventário factual datado; não concede leitura financeira.
- [Correção/devolução F1 v0.2](propostas/contrato-f1-correcao-devolucao-2026-10-08.md) — proposta corrigida; direitos/reconfirmação/parcialidade pendentes.
- [Primeira despesa F2, proposta de 13/10](propostas/contrato-f2-despesa-unica-2026-10-08.md) — histórica; decisões de 14/10 e contrato atual prevalecem no recorte pessoal.
- [Matriz temporal de 09/10](contratos/auditoria/matriz-prova-temporal-unificacao-financeiro-2026-10-09.md) — preparação datada, sem ampliação da allowlist.

### contratos/financeiro

- [A2 v0.2: ciclo pago empresarial](contratos/financeiro/contrato-a2-ciclo-pago-empresa-2026-10-16-v0.2.md) — contrato #85 e implementação #91 integrados, pós-merge aprovado; anulação de ciclos encerrados conforme D-A2-7/[ADR-73](../ADR.md#adr-73--anulação-a2-inclui-ciclos-encerrados). Preserva a [v0.1](contratos/financeiro/contrato-a2-ciclo-pago-empresa-2026-10-15.md).

- [F2 v0.3 corrigida](contratos/financeiro/contrato-f2-despesa-unica-2026-10-14-v0.3.md) — contrato aprovado e integrado; implementação F2 integrada pela #88 e pós-merge aprovado; preserva [v0.2](contratos/financeiro/contrato-f2-despesa-unica-2026-10-14-v0.2.md).
- [contrato-f1-recebimento-manual-2026-10-07](contratos/financeiro/contrato-f1-recebimento-manual-2026-10-07.md) — contrato; primeiro-recebimento-manual-positivo-demais-fatias-pendentes.
- [contrato-f2-despesa-unica-2026-10-14-v0.1](contratos/financeiro/contrato-f2-despesa-unica-2026-10-14-v0.1.md) — contrato; primeira-despesa-em-revisão, não implementada.
- [contrato-paralelo-financeiro-planos-2026-10-05](contratos/financeiro/contrato-paralelo-financeiro-planos-2026-10-05.md) — contrato; vigente-parcial.
- [contrato-termos-monetarios-snapshot-2026-10-05](contratos/financeiro/contrato-termos-monetarios-snapshot-2026-10-05.md) — contrato; vigente-parcial.
- [inventario-f1-recebimentos-manuais-2026-10-07](contratos/financeiro/inventario-f1-recebimentos-manuais-2026-10-07.md) — inventario-consumidor; vigente-parcial.

### contratos/privacidade

- [Composição e evidências F1/privacidade](evidencias/composicao-consumidor-f1-2026-10-15.md) — identidade preservada, testes locais reais e CI pendente.

- [Consumidor F1 nos inventários](contratos/privacidade/contrato-consumidor-f1-inventario-2026-10-08.md) — contrato revisado da #59; composição preserva inventário schema 1 e exportação pessoal schema 3, sem escrita ou detalhe financeiro.

- [contrato-exportacao-empresarial-operacional-2026-10-05](contratos/privacidade/contrato-exportacao-empresarial-operacional-2026-10-05.md) — contrato; vigente-parcial.
- [contrato-paralelo-privacidade-2026-10-05](contratos/privacidade/contrato-paralelo-privacidade-2026-10-05.md) — contrato; implementado-parcial-readonly-escrita-pendente.
- [sdd-v2-exportacao-pessoal](contratos/privacidade/sdd-v2-exportacao-pessoal.md) — contrato; vigente-parcial.

### evidencias

- [Relatório da parada obrigatória — 17/10/2026](evidencias/relatorio-parada-obrigatoria-2026-10-17.md) — fontes, integração, testes e pendências de produto; consultar o estado declarado no relatório.
- [Revisão da fila documental de 15/10](evidencias/revisao-fila-documental-2026-10-15.md) — fontes/dependências preservadas; sem integração.
- [composicao-financeiro-exportacao-operacional-2026-10-05](evidencias/composicao-financeiro-exportacao-operacional-2026-10-05.md) — evidencia; registro-datado-preservar.
- [composicao-termos-monetarios-fundacao-2026-10-05](evidencias/composicao-termos-monetarios-fundacao-2026-10-05.md) — evidencia; registro-datado-preservar.
- [correcao-entrada-monetaria-pr44-2026-10-05](evidencias/correcao-entrada-monetaria-pr44-2026-10-05.md) — evidencia; registro-datado-preservar.
- [correcao-fixtures-exportacao-financeiro-2026-10-05](evidencias/correcao-fixtures-exportacao-financeiro-2026-10-05.md) — evidencia; registro-datado-preservar.
- [ensaio-restauracao-v2-atual](evidencias/ensaio-restauracao-v2-atual.md) — evidencia; registro-datado-preservar.
- [entrega-agenda-g22-2026-10-05](evidencias/entrega-agenda-g22-2026-10-05.md) — evidencia; registro-datado-preservar.
- [entrega-agenda-g3-catalogo-2026-10-05](evidencias/entrega-agenda-g3-catalogo-2026-10-05.md) — evidencia; registro-datado-preservar.
- [entrega-alerta-duplicidades-visiveis](evidencias/entrega-alerta-duplicidades-visiveis.md) — evidencia; registro-datado-preservar.
- [entrega-assistente-agenda-local](evidencias/entrega-assistente-agenda-local.md) — evidencia; registro-datado-preservar.
- [entrega-auditoria-empresa](evidencias/entrega-auditoria-empresa.md) — evidencia; registro-datado-preservar.
- [entrega-auditoria-particular-2026-10-05](evidencias/entrega-auditoria-particular-2026-10-05.md) — evidencia; registro-datado-preservar.
- [entrega-auditoria-profissional-2026-10-07](evidencias/entrega-auditoria-profissional-2026-10-07.md) — evidencia; registro-datado-preservar.
- [entrega-cadastro-pelo-convite](evidencias/entrega-cadastro-pelo-convite.md) — evidencia; registro-datado-preservar.
- [entrega-cancelamento-series](evidencias/entrega-cancelamento-series.md) — evidencia; registro-datado-preservar.
- [entrega-comunicacao-local](evidencias/entrega-comunicacao-local.md) — evidencia; registro-datado-preservar.
- [entrega-exportacao-empresarial-operacional-2026-10-05](evidencias/entrega-exportacao-empresarial-operacional-2026-10-05.md) — evidencia; registro-datado-preservar.
- [entrega-exportacao-pessoal](evidencias/entrega-exportacao-pessoal.md) — evidencia; registro-datado-preservar.
- [entrega-f1-recebimento-manual-2026-10-07](evidencias/entrega-f1-recebimento-manual-2026-10-07.md) — evidencia; registro-datado-preservar.
- [entrega-financeiro-planos-fundacao-2026-10-05](evidencias/entrega-financeiro-planos-fundacao-2026-10-05.md) — evidencia; registro-datado-preservar.
- [entrega-gestao-empresarial](evidencias/entrega-gestao-empresarial.md) — evidencia; registro-datado-preservar.
- [entrega-m2-excecao-pontual-2026-10-07](evidencias/entrega-m2-excecao-pontual-2026-10-07.md) — evidencia; registro-datado-preservar.
- [entrega-previa-fechamento-data](evidencias/entrega-previa-fechamento-data.md) — evidencia; registro-datado-preservar.
- [entrega-privacidade-inventario-2026-10-05](evidencias/entrega-privacidade-inventario-2026-10-05.md) — evidencia; registro-datado-preservar.
- [entrega-propostas-atendimento](evidencias/entrega-propostas-atendimento.md) — evidencia; registro-datado-preservar.
- [entrega-retomada-cloud-2026-10-02](evidencias/entrega-retomada-cloud-2026-10-02.md) — evidencia; registro-datado-preservar.
- [entrega-termos-monetarios-snapshot-2026-10-05](evidencias/entrega-termos-monetarios-snapshot-2026-10-05.md) — evidencia; registro-datado-preservar.
- [entrega-transferencia-atendimento](evidencias/entrega-transferencia-atendimento.md) — evidencia; registro-datado-preservar.
- [entrega-v2-interna](evidencias/entrega-v2-interna.md) — evidencia; registro-datado-preservar.
- [fechamento-rodada-noturna-2026-10-01](evidencias/fechamento-rodada-noturna-2026-10-01.md) — evidencia; registro-datado-preservar.
- [rascunho-pr-rodada-noturna-2026-10-01](evidencias/rascunho-pr-rodada-noturna-2026-10-01.md) — evidencia; registro-datado-preservar.
- [recuperacao-docker-2026-10-01](evidencias/recuperacao-docker-2026-10-01.md) — evidencia; registro-datado-preservar.
- [reinicio-docker-autorizado-2026-10-01](evidencias/reinicio-docker-autorizado-2026-10-01.md) — evidencia; registro-datado-preservar.
- [relatorio-consolidado-rodada-noturna-2026-10-01](evidencias/relatorio-consolidado-rodada-noturna-2026-10-01.md) — evidencia; registro-datado-preservar.
- [relatorio-manha-2026-10-01](evidencias/relatorio-manha-2026-10-01.md) — evidencia; registro-datado-preservar.
- [retomada-rodada-noturna-2026-10-01](evidencias/retomada-rodada-noturna-2026-10-01.md) — evidencia; registro-datado-preservar.
- [revisao-concorrencia-notificacoes-2026-10-05](evidencias/revisao-concorrencia-notificacoes-2026-10-05.md) — evidencia; registro-datado-preservar.
- [revisao-estado-inativo-empresa-2026-10-05](evidencias/revisao-estado-inativo-empresa-2026-10-05.md) — evidencia; registro-datado-preservar.
- [revisao-final-regras-v2](evidencias/revisao-final-regras-v2.md) — evidencia; registro-datado-preservar.
- [revisao-mocks-direitos-plano-2026-10-05](evidencias/revisao-mocks-direitos-plano-2026-10-05.md) — evidencia; registro-datado-preservar.
- [revisao-pr35-2026-10-01](evidencias/revisao-pr35-2026-10-01.md) — evidencia; registro-datado-preservar.
- [revisao-pr36-2026-10-05](evidencias/revisao-pr36-2026-10-05.md) — evidencia; registro-datado-preservar.
- [revisao-pr42-2026-10-05](evidencias/revisao-pr42-2026-10-05.md) — evidencia; registro-datado-preservar.
- [revisao-pr44-2026-10-05](evidencias/revisao-pr44-2026-10-05.md) — evidencia; registro-datado-preservar.
- [revisao-pr49-orquestrador-2026-10-07](evidencias/revisao-pr49-orquestrador-2026-10-07.md) — evidencia; registro-datado-preservar.
- [revisao-pr50-orquestrador-2026-10-07](evidencias/revisao-pr50-orquestrador-2026-10-07.md) — evidencia; registro-datado-preservar.
- [revisao-pr51-orquestrador-2026-10-07](evidencias/revisao-pr51-orquestrador-2026-10-07.md) — evidencia; registro-datado-preservar.
- [revisao-rodada-noturna-2026-10-01](evidencias/revisao-rodada-noturna-2026-10-01.md) — evidencia; registro-datado-preservar.
- [revisao-saida-vinculo](evidencias/revisao-saida-vinculo.md) — evidencia; registro-datado-preservar.
- [validacao-retomada-docker-2026-10-01](evidencias/validacao-retomada-docker-2026-10-01.md) — evidencia; registro-datado-preservar.

### historico/transicao-v1-v2

- [arquitetura-historica-v1](historico/transicao-v1-v2/arquitetura-historica-v1.md) — historico; historico-preservar-integral.
- [blueprint-cutover-v2](historico/transicao-v1-v2/blueprint-cutover-v2.md) — historico; historico-preservar-integral.
- [plano-implementacao-v2](historico/transicao-v1-v2/plano-implementacao-v2.md) — historico; historico-preservar-integral.
- [revisao-integracao-v2](historico/transicao-v1-v2/revisao-integracao-v2.md) — historico; historico-preservar-integral.

### historico/v1

- [PROGRESS-historico-2026-09-08](historico/v1/PROGRESS-historico-2026-09-08.md) — historico; historico-preservar-integral.
- [REQUISITOS](historico/v1/REQUISITOS.md) — historico; historico-preservar-integral.
- [RoadMap-historico-2026-09-01](historico/v1/RoadMap-historico-2026-09-01.md) — historico; historico-preservar-integral.
- [RoadMap](historico/v1/RoadMap.md) — historico; historico-preservar-integral.
- [SDD](historico/v1/SDD.md) — historico; historico-preservar-integral.
- [agendamentos](historico/v1/agendamentos.md) — historico; historico-preservar-integral.
- [assistente-ia](historico/v1/assistente-ia.md) — historico; historico-preservar-integral.
- [criterios-aceite](historico/v1/criterios-aceite.md) — historico; historico-preservar-integral.
- [e1-validacao](historico/v1/e1-validacao.md) — historico; historico-preservar-integral.
- [e2-validacao](historico/v1/e2-validacao.md) — historico; historico-preservar-integral.
- [e3-validacao](historico/v1/e3-validacao.md) — historico; historico-preservar-integral.
- [entrega-evolucao](historico/v1/entrega-evolucao.md) — historico; historico-preservar-integral.
- [entrega-final](historico/v1/entrega-final.md) — historico; historico-preservar-integral.
- [evolucao-e2-especificacao](historico/v1/evolucao-e2-especificacao.md) — historico; historico-preservar-integral.
- [fase-2-validacao](historico/v1/fase-2-validacao.md) — historico; historico-preservar-integral.
- [fase-3-validacao](historico/v1/fase-3-validacao.md) — historico; historico-preservar-integral.
- [fase-4-validacao](historico/v1/fase-4-validacao.md) — historico; historico-preservar-integral.
- [fluxo-telas](historico/v1/fluxo-telas.md) — historico; historico-preservar-integral.
- [plano-evolucao](historico/v1/plano-evolucao.md) — historico; historico-preservar-integral.
- [smoke-test](historico/v1/smoke-test.md) — historico; historico-preservar-integral.

### historico/v2/descoberta

- [handoff-regras-negocio](historico/v2/descoberta/handoff-regras-negocio.md) — historico; historico-preservar-integral.

### historico/v2/primeiros-recortes

- [sdd-v2-agenda-empresa](historico/v2/primeiros-recortes/sdd-v2-agenda-empresa.md) — historico; historico-preservar-integral.
- [sdd-v2-agenda-particular](historico/v2/primeiros-recortes/sdd-v2-agenda-particular.md) — historico; historico-preservar-integral.
- [sdd-v2-operacao-particular](historico/v2/primeiros-recortes/sdd-v2-operacao-particular.md) — historico; historico-preservar-integral.
- [sdd-v2-resultado-empresa](historico/v2/primeiros-recortes/sdd-v2-resultado-empresa.md) — historico; historico-preservar-integral.

### operacao

- [Migração Vercel → Railway](operacao/migracao-vercel-railway-2026-10-15.md) — imagem unificada em preparação; corte, domínio e retirada pendentes.
- [Guarda Git Vercel main](operacao/vercel-main-git-deploy-guard-2026-10-14.md) — guarda de `main` integrada pela #76; conferir readback atual e limites de publicação no relatório do marco.
- [ci-runner-self-hosted](operacao/ci-runner-self-hosted.md) — procedimento; ultima-verificacao-datada.
- [demo-multicontexto-local](operacao/demo-multicontexto-local.md) — procedimento; ultima-verificacao-datada.
- [operacao-automatizada](operacao/operacao-automatizada.md) — procedimento; ultima-verificacao-datada.
- [operacao](operacao/operacao.md) — procedimento; ultima-verificacao-datada.
- [publicacao-acordo-horarios-pendente](operacao/publicacao-acordo-horarios-pendente.md) — procedimento; ultima-verificacao-datada.

### planejamento

- [Coordenação Codex/Claude de 15/10](planejamento/coordenacao-codex-claude-2026-10-15.md) — papéis exclusivos, migrations, runners e parada.

- [handoff-claude-opus-5-5-2026-10-14](planejamento/handoff-claude-opus-5-5-2026-10-14.md) — handoff; checkpoint de continuidade, sem CI/merge final comprovado.

- [checkpoint-orquestracao-2026-10-05](planejamento/checkpoint-orquestracao-2026-10-05.md) — planejamento; planejamento-com-checkpoints-datados.
- [orquestracao-cloud-2026-10-05](planejamento/orquestracao-cloud-2026-10-05.md) — planejamento; planejamento-com-checkpoints-datados.
- [plano-demo-multicontexto-local](planejamento/plano-demo-multicontexto-local.md) — planejamento; plano-executado-localmente-sem-aceite-global-presumido.
- [plano-ensaio-restauracao-v2-atual](planejamento/plano-ensaio-restauracao-v2-atual.md) — planejamento; plano-executado-localmente-sem-aceite-global-presumido.
- [plano-rodada-noturna-2026-10-01](planejamento/plano-rodada-noturna-2026-10-01.md) — planejamento; planejamento-com-checkpoints-datados.
- [protocolo-revisao-cloud-2026-10-05](planejamento/protocolo-revisao-cloud-2026-10-05.md) — planejamento; planejamento-com-checkpoints-datados.
- [roadmap-execucao-v2](planejamento/roadmap-execucao-v2.md) — planejamento; planejamento-com-checkpoints-datados.

### produto

- [criterios-aceite-v2-fundacao](produto/criterios-aceite-v2-fundacao.md) — produto; vigente.
- [regras-negocio-v2](produto/regras-negocio-v2.md) — produto; vigente.

### propostas

- [Agenda do profissional v1.0: expediente, bloqueios, status e observação](propostas/contrato-agenda-expediente-bloqueios-status-2026-10-21.md) — proposta; proposto-sem-implementacao. Base da Agenda do modo profissional; revisão Codex.
- [F1 v1.3: forma de pagamento, desconto, chave Pix e resumo](propostas/contrato-f1-forma-desconto-pix-resumo-2026-10-21.md) — proposta; proposto-sem-implementacao. Estende o F1 para a página Financeiro do modo profissional; revisão Codex.
- [Cadastro aberto, entrada e esqueci minha senha v0.1](propostas/contrato-cadastro-aberto-2026-10-19.md) — proposta; proposto-sem-implementacao. Depende da #96 (integrada); gate de e-mail externo fechado; D-C1 a D-C3 decididas; D-C4 (textos legais) pendente.
- [E-mail real, verificação e recuperação de senha v0.1](propostas/contrato-email-verificacao-recuperacao-2026-10-19.md) — proposta; proposto-sem-implementacao. Gate de e-mail externo fechado; domínio próprio é pré-requisito bloqueante; provedor, retenção e categorias pendentes de decisão.
- [contrato-m3-ausencias-2026-10-07](propostas/contrato-m3-ausencias-2026-10-07.md) — proposta; proposto-sem-implementacao.
- [contrato-transferencia-propriedade-2026-10-07](propostas/contrato-transferencia-propriedade-2026-10-07.md) — proposta; proposto-sem-implementacao.
- [decisoes-hospedagem-ia-2026-10-02](propostas/decisoes-hospedagem-ia-2026-10-02.md) — proposta; proposto-sem-implementacao.
- [preparacao-f1-correcao-devolucao-f2-2026-10-07](propostas/preparacao-f1-correcao-devolucao-f2-2026-10-07.md) — proposta; proposto-sem-implementacao.

### qualidade

- [matriz-entrega-academica-v2](qualidade/matriz-entrega-academica-v2.md) — qualidade; procedimento-ou-matriz-vigente.
- [qa-real-isolado-2026-10-05](qualidade/qa-real-isolado-2026-10-05.md) — qualidade; procedimento-ou-matriz-vigente.
- [qa-ui-windows](qualidade/qa-ui-windows.md) — qualidade; procedimento-ou-matriz-vigente.
- [roteiro-avaliacao-ia-leitura](qualidade/roteiro-avaliacao-ia-leitura.md) — qualidade; preparacao-avaliacao-real-pendente.
- [roteiro-demo-academica-v2](qualidade/roteiro-demo-academica-v2.md) — qualidade; procedimento-ou-matriz-vigente.

## Verificação desta organização

[Evidências e limites](evidencias/organizacao-repositorio-2026-10-08.md) registram comparação com baseline, preservação e revisão. Runs públicos da fonte final permanecem na issue/PR.

## Referências preservadas

ADR/KNOWLEDGE permanecem íntegros. Migrations, locks, scripts operacionais e o JSON de evidência existente mantêm seus caminhos; o [REQUISITOS.pdf](historico/v1/REQUISITOS.pdf) histórico fica junto do [REQUISITOS.md](historico/v1/REQUISITOS.md) v1 desde a reorganização de 2026-10-17. O catálogo não autoriza remover provas nem renovar aceites de produção/avaliação acadêmica.

## Caminhos antigos removidos

Na reorganização de 2026-10-17, os atalhos abaixo saíram da raiz e de `docs/` porque nenhum link corrente, nem de ADR/KNOWLEDGE, workflow, script ou código, os consumia. Menções textuais antigas (ADR, KNOWLEDGE, evidências datadas) correspondem a estes destinos; o campo `moves` do [contrato documental](documentation-contract.json) registra cada par.

| Caminho antigo | Destino canônico |
| --- | --- |
| `PROGRESS-historico-2026-09-08.md` | [docs/historico/v1/PROGRESS-historico-2026-09-08.md](historico/v1/PROGRESS-historico-2026-09-08.md) |
| `REQUISITOS.md` | [docs/historico/v1/REQUISITOS.md](historico/v1/REQUISITOS.md) |
| `RoadMap-historico-2026-09-01.md` | [docs/historico/v1/RoadMap-historico-2026-09-01.md](historico/v1/RoadMap-historico-2026-09-01.md) |
| `RoadMap.md` | [docs/historico/v1/RoadMap.md](historico/v1/RoadMap.md) |
| `SDD.md` | [docs/historico/v1/SDD.md](historico/v1/SDD.md) |
| `docs/agendamentos.md` | [docs/historico/v1/agendamentos.md](historico/v1/agendamentos.md) |
| `docs/api.md` | [docs/contratos/api.md](contratos/api.md) |
| `docs/assistente-ia.md` | [docs/historico/v1/assistente-ia.md](historico/v1/assistente-ia.md) |
| `docs/auth.md` | [docs/contratos/auth.md](contratos/auth.md) |
| `docs/criterios-aceite.md` | [docs/historico/v1/criterios-aceite.md](historico/v1/criterios-aceite.md) |
| `docs/entrega-cadastro-pelo-convite.md` | [docs/evidencias/entrega-cadastro-pelo-convite.md](evidencias/entrega-cadastro-pelo-convite.md) |
| `docs/entrega-comunicacao-local.md` | [docs/evidencias/entrega-comunicacao-local.md](evidencias/entrega-comunicacao-local.md) |
| `docs/entrega-final.md` | [docs/historico/v1/entrega-final.md](historico/v1/entrega-final.md) |
| `docs/entrega-gestao-empresarial.md` | [docs/evidencias/entrega-gestao-empresarial.md](evidencias/entrega-gestao-empresarial.md) |
| `docs/entrega-propostas-atendimento.md` | [docs/evidencias/entrega-propostas-atendimento.md](evidencias/entrega-propostas-atendimento.md) |
| `docs/entrega-transferencia-atendimento.md` | [docs/evidencias/entrega-transferencia-atendimento.md](evidencias/entrega-transferencia-atendimento.md) |
| `docs/entrega-v2-interna.md` | [docs/evidencias/entrega-v2-interna.md](evidencias/entrega-v2-interna.md) |
| `docs/fase-2-validacao.md` | [docs/historico/v1/fase-2-validacao.md](historico/v1/fase-2-validacao.md) |
| `docs/fase-4-validacao.md` | [docs/historico/v1/fase-4-validacao.md](historico/v1/fase-4-validacao.md) |
| `docs/fluxo-telas.md` | [docs/historico/v1/fluxo-telas.md](historico/v1/fluxo-telas.md) |
| `docs/operacao.md` | [docs/operacao/operacao.md](operacao/operacao.md) |
| `docs/publicacao-acordo-horarios-pendente.md` | [docs/operacao/publicacao-acordo-horarios-pendente.md](operacao/publicacao-acordo-horarios-pendente.md) |
| `docs/regras-negocio-v2.md` | [docs/produto/regras-negocio-v2.md](produto/regras-negocio-v2.md) |
| `docs/retomada-rodada-noturna-2026-10-01.md` | [docs/evidencias/retomada-rodada-noturna-2026-10-01.md](evidencias/retomada-rodada-noturna-2026-10-01.md) |
| `docs/roadmap-execucao-v2.md` | [docs/planejamento/roadmap-execucao-v2.md](planejamento/roadmap-execucao-v2.md) |
| `docs/sdd-v2-exportacao-pessoal.md` | [docs/contratos/privacidade/sdd-v2-exportacao-pessoal.md](contratos/privacidade/sdd-v2-exportacao-pessoal.md) |
| `docs/sdd-v2-piloto-empresarial.md` | [docs/contratos/empresas/sdd-v2-piloto-empresarial.md](contratos/empresas/sdd-v2-piloto-empresarial.md) |
| `docs/smoke-test.md` | [docs/historico/v1/smoke-test.md](historico/v1/smoke-test.md) |
| `REQUISITOS.pdf` | [docs/historico/v1/REQUISITOS.pdf](historico/v1/REQUISITOS.pdf) |

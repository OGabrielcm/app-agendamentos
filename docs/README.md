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

## Status

Cada Markdown tem um status do [contrato documental](documentation-contract.json). O validador recusa valores fora desta lista. O status descreve a função do documento; implementação, integração e publicação ficam em PROGRESS e nas PRs.

| Status | Significado |
| --- | --- |
| vigente | Fonte atual. Consumir. |
| proposta | Sujeita a decisão. Não implementar como regra aprovada. |
| substituido | Versão anterior. A linha aponta a versão que prevalece. Ler só para proveniência. |
| congelado | Empresa ou autenticação nova, congeladas pelo [ADR-79](../ADR.md#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge). Vale para o código existente; sem frente nova. |
| historico | Registro anterior. Não é instrução vigente. |
| evidencia-datada | Resultado de uma fonte, data e ambiente. Não prova outro SHA. |
| atalho | Caminho antigo que só aponta para o destino canônico. |

[Política de manutenção](qualidade/manutencao-documental.md) e [scripts](../scripts/README.md) explicam o gate e os consumidores. As versões anteriores das entradas estão em [continuidade/2026-10-08](historico/continuidade/2026-10-08): cópias integrais verificadas contra o caminho/SHA original, cujos links pertencem ao commit de origem. Não restam atalhos em caminhos antigos; o campo `moves` do contrato documental registra cada par de caminho antigo e destino.

## Catálogo por finalidade e domínio

### contratos

- [api](contratos/api.md) — vigente.
- [auth](contratos/auth.md) — vigente.
- [contas-e-sessoes](contratos/contas-e-sessoes.md) — vigente.

### contratos/agenda

- [contrato-agenda-g3-catalogo-2026-10-05](contratos/agenda/contrato-agenda-g3-catalogo-2026-10-05.md) — vigente.
- [contrato-agenda-g3-series-2026-10-05](contratos/agenda/contrato-agenda-g3-series-2026-10-05.md) — vigente.
- [contrato-paralelo-agenda-2026-10-05](contratos/agenda/contrato-paralelo-agenda-2026-10-05.md) — vigente. G2.2 readonly; escrita pendente.
- [contrato-unificacao-identidade-cliente-2026-10-08](contratos/agenda/contrato-unificacao-identidade-cliente-2026-10-08.md) — vigente. v0.4 aprovado em revisão técnica.
- [plano-g1-cancelamento-serie-2026-10-01](contratos/agenda/plano-g1-cancelamento-serie-2026-10-01.md) — vigente.
- [plano-g2-pendencias-clientes-2026-10-02](contratos/agenda/plano-g2-pendencias-clientes-2026-10-02.md) — vigente.
- [plano-m4-fechamento-data-2026-10-01](contratos/agenda/plano-m4-fechamento-data-2026-10-01.md) — vigente. M4.1 readonly; M4.2–4 pendentes.
- [plano-retomada-cloud-2026-10-02](contratos/agenda/plano-retomada-cloud-2026-10-02.md) — vigente.
- [sdd-v2-assistente-agenda-local](contratos/agenda/sdd-v2-assistente-agenda-local.md) — vigente. API e UI implementadas; inferência real pendente.
- [sdd-v2-calendario](contratos/agenda/sdd-v2-calendario.md) — vigente.
- [sdd-v2-clientes-contextuais](contratos/agenda/sdd-v2-clientes-contextuais.md) — vigente.
- [sdd-v2-link-cliente](contratos/agenda/sdd-v2-link-cliente.md) — vigente.
- [sdd-v2-propostas-atendimento](contratos/agenda/sdd-v2-propostas-atendimento.md) — vigente.
- [sdd-v2-recorrencia-particular](contratos/agenda/sdd-v2-recorrencia-particular.md) — vigente.
- [sdd-v2-servicos-contextuais](contratos/agenda/sdd-v2-servicos-contextuais.md) — vigente.
- [M2 escrita v0.4](contratos/agenda/contrato-m2-excecao-pontual-2026-10-14-v0.4.md) — congelado. Aprovado na #73, implementado na #82; evidências no [relatório do marco](evidencias/relatorio-parada-obrigatoria-2026-10-17.md).
- [sdd-v2-comunicacao-local](contratos/agenda/sdd-v2-comunicacao-local.md) — congelado.
- [sdd-v2-marcacao-empresa](contratos/agenda/sdd-v2-marcacao-empresa.md) — congelado.
- [sdd-v2-opcoes-agenda-empresa](contratos/agenda/sdd-v2-opcoes-agenda-empresa.md) — congelado.
- [sdd-v2-recorrencia-empresa](contratos/agenda/sdd-v2-recorrencia-empresa.md) — congelado.
- [sdd-v2-transferencia-atendimento](contratos/agenda/sdd-v2-transferencia-atendimento.md) — congelado.
- [M2 v0.3](contratos/agenda/contrato-m2-excecao-pontual-2026-10-14-v0.3.md), [M2 v0.2](contratos/agenda/contrato-m2-excecao-pontual-2026-10-14-v0.2.md) e [M2 readonly v0.1](contratos/agenda/contrato-m2-excecao-pontual-2026-10-07.md) — substituido pela v0.4.

### contratos/auditoria

- [Fatos M2/F2 v0.2](contratos/auditoria/contrato-fatos-m2-f2-2026-10-14-v0.2.md) — vigente. Aprovado na #75; exclusões F2 e consumidor M2 integrados.
- [contrato-auditoria-particular-2026-10-05](contratos/auditoria/contrato-auditoria-particular-2026-10-05.md) — vigente. Parcial.
- [contrato-auditoria-profissional-2026-10-07](contratos/auditoria/contrato-auditoria-profissional-2026-10-07.md) — vigente. Consulta temporal readonly parcial.
- [Matriz temporal de 09/10](contratos/auditoria/matriz-prova-temporal-unificacao-financeiro-2026-10-09.md) — evidencia-datada. Preparação sem ampliação da allowlist.
- [plano-v1-auditoria-empresa-2026-10-01](contratos/auditoria/plano-v1-auditoria-empresa-2026-10-01.md) — congelado.
- [Fatos M2/F2 v0.1](contratos/auditoria/contrato-fatos-m2-f2-2026-10-14-v0.1.md) — substituido pela v0.2.

### contratos/empresas

Todos congelados pelo ADR-79.

- [sdd-v2-alteracao-acordo-horarios](contratos/empresas/sdd-v2-alteracao-acordo-horarios.md) — congelado.
- [sdd-v2-cadastro-pelo-convite](contratos/empresas/sdd-v2-cadastro-pelo-convite.md) — congelado.
- [sdd-v2-convites-horarios](contratos/empresas/sdd-v2-convites-horarios.md) — congelado.
- [sdd-v2-fundacao](contratos/empresas/sdd-v2-fundacao.md) — congelado.
- [sdd-v2-gestao-empresa](contratos/empresas/sdd-v2-gestao-empresa.md) — congelado.
- [sdd-v2-piloto-empresarial](contratos/empresas/sdd-v2-piloto-empresarial.md) — congelado.
- [sdd-v2-saida-vinculo](contratos/empresas/sdd-v2-saida-vinculo.md) — congelado.

### contratos/financeiro

- [F2 v0.3](contratos/financeiro/contrato-f2-despesa-unica-2026-10-14-v0.3.md) — vigente. Implementação integrada pela #88.
- [contrato-f1-recebimento-manual-2026-10-07](contratos/financeiro/contrato-f1-recebimento-manual-2026-10-07.md) — vigente. Primeiro recebimento manual positivo; demais fatias pendentes.
- [contrato-paralelo-financeiro-planos-2026-10-05](contratos/financeiro/contrato-paralelo-financeiro-planos-2026-10-05.md) — vigente. Parcial.
- [contrato-termos-monetarios-snapshot-2026-10-05](contratos/financeiro/contrato-termos-monetarios-snapshot-2026-10-05.md) — vigente. Parcial.
- [inventario-f1-recebimentos-manuais-2026-10-07](contratos/financeiro/inventario-f1-recebimentos-manuais-2026-10-07.md) — vigente. Parcial.
- [Produtor F1](contratos/financeiro/contrato-f1-referencias-unificacao-privacidade-2026-10-08.md) — evidencia-datada. Inventário factual; não concede leitura financeira.
- [A2 v0.2: ciclo pago empresarial](contratos/financeiro/contrato-a2-ciclo-pago-empresa-2026-10-16-v0.2.md) — congelado. Implementado na #91; anulação de ciclos encerrados conforme [ADR-73](../ADR.md#adr-73--anulação-a2-inclui-ciclos-encerrados).
- [F2 v0.2](contratos/financeiro/contrato-f2-despesa-unica-2026-10-14-v0.2.md) e [F2 v0.1](contratos/financeiro/contrato-f2-despesa-unica-2026-10-14-v0.1.md) — substituido pela v0.3.
- [A2 v0.1](contratos/financeiro/contrato-a2-ciclo-pago-empresa-2026-10-15.md) — substituido pela v0.2.

### contratos/privacidade

- [Consumidor F1 nos inventários](contratos/privacidade/contrato-consumidor-f1-inventario-2026-10-08.md) — vigente. Inventário schema 1 e exportação pessoal schema 3, sem escrita ou detalhe financeiro.
- [contrato-paralelo-privacidade-2026-10-05](contratos/privacidade/contrato-paralelo-privacidade-2026-10-05.md) — vigente. Readonly; escrita pendente.
- [sdd-v2-exportacao-pessoal](contratos/privacidade/sdd-v2-exportacao-pessoal.md) — vigente. Parcial.
- [contrato-exportacao-empresarial-operacional-2026-10-05](contratos/privacidade/contrato-exportacao-empresarial-operacional-2026-10-05.md) — congelado.

### evidencias

Todas com status evidencia-datada. Os arquivos ficam na [pasta de evidências](evidencias); o contrato documental lista cada um. Evidência nova vai na PR, não em arquivo novo.

- [Relatório da parada obrigatória — 17/10/2026](evidencias/relatorio-parada-obrigatoria-2026-10-17.md) — fontes, integração, testes e pendências de produto do marco M2/F2/A2.
- [Composição e evidências F1/privacidade](evidencias/composicao-consumidor-f1-2026-10-15.md) e [reconciliação de 15/10](evidencias/composicao-fila-f1-privacidade-2026-10-15.md) — fontes e dependências da identidade/privacidade.
- [Revisão da fila documental de 15/10](evidencias/revisao-fila-documental-2026-10-15.md) — fontes/dependências preservadas; sem integração.

### historico

Todos com status historico.

- [Protótipo v1](historico/v1) — requisitos, roadmap, SDD e validações do protótipo; o [REQUISITOS.pdf](historico/v1/REQUISITOS.pdf) fica junto do [REQUISITOS.md](historico/v1/REQUISITOS.md).
- [Transição v1 → v2](historico/transicao-v1-v2) — arquitetura v1, [blueprint de corte](historico/transicao-v1-v2/blueprint-cutover-v2.md), plano e revisão da integração.
- [Descoberta v2](historico/v2/descoberta/handoff-regras-negocio.md) e [primeiros recortes v2](historico/v2/primeiros-recortes) — handoff das regras e SDDs iniciais de agenda, operação e resultado.

### operacao

- [operacao](operacao/operacao.md) — vigente. Publicação e recuperação.
- [Migração Vercel → Railway](operacao/migracao-vercel-railway-2026-10-15.md) — vigente. Imagem unificada em preparação; corte, domínio e retirada pendentes.
- [Guarda Git Vercel main](operacao/vercel-main-git-deploy-guard-2026-10-14.md) — histórico. Projeto Vercel apagado em 23/10/2026.
- [ci-runner-self-hosted](operacao/ci-runner-self-hosted.md) — vigente. Última verificação datada.
- [demo-multicontexto-local](operacao/demo-multicontexto-local.md) — vigente.
- [operacao-automatizada](operacao/operacao-automatizada.md) — vigente.
- [publicacao-acordo-horarios-pendente](operacao/publicacao-acordo-horarios-pendente.md) — vigente.

### planejamento

- [roadmap-execucao-v2](planejamento/roadmap-execucao-v2.md) — vigente.
- [Plano de lançamento do Atendaly](planejamento/plano-lancamento-2026-11-10.md) — vigente. Fases e decisões de 10/11 até abrir a produção; não autoriza publicação.
- [Plano de ação das pendências do loop de limpeza](planejamento/plano-acao-pendencias-limpeza-2026-11-30.md) — vigente. Bugs pré-existentes das revisões da #209, itens gated e decisão sobre o código congelado; não autoriza produção.
- [Inventário do código congelado](planejamento/inventario-codigo-congelado-2026-11-30.md) — vigente. Exclusivo, compartilhado e acoplado no backend, frontend, schema e testes, com etapas de limpeza; diagnóstico, não decide produto.
- [Auditoria e blueprint da etapa 2](planejamento/blueprint-etapa2-isolamento-2026-12-01.md) — proposta. Isolar a interface legada e o módulo de empresa sem apagar, em fatias strangler; aguarda o portão do dono.
- [Avaliação do plano das 2 sprints até o MVP](planejamento/avaliacao-plano-mvp-2026-10-27.md) — vigente. Avaliação técnica de 27/10 contra a main; não decide produto.
- [protocolo-revisao-cloud-2026-10-05](planejamento/protocolo-revisao-cloud-2026-10-05.md) — vigente.
- [orquestracao-cloud-2026-10-05](planejamento/orquestracao-cloud-2026-10-05.md) — vigente.
- [Coordenação Codex/Claude de 15/10](planejamento/coordenacao-codex-claude-2026-10-15.md) — vigente. Papéis, migrations, runners e parada; subordinada ao ADR-79.
- [checkpoint-orquestracao-2026-10-05](planejamento/checkpoint-orquestracao-2026-10-05.md), [plano-rodada-noturna-2026-10-01](planejamento/plano-rodada-noturna-2026-10-01.md), [handoff-claude-opus-5-5-2026-10-14](planejamento/handoff-claude-opus-5-5-2026-10-14.md), [organizacao-repositorio-2026-10-08](planejamento/organizacao-repositorio-2026-10-08.md), [plano-demo-multicontexto-local](planejamento/plano-demo-multicontexto-local.md) e [plano-ensaio-restauracao-v2-atual](planejamento/plano-ensaio-restauracao-v2-atual.md) — historico.

### produto

- [criterios-aceite-v2-fundacao](produto/criterios-aceite-v2-fundacao.md) — vigente.
- [regras-negocio-v2](produto/regras-negocio-v2.md) — vigente.

### propostas

- [Gateway de pagamento do plano pessoal](propostas/proposta-gateway-pagamento-2026-11-10.md) — proposta. Pesquisa de taxas (D3), decisão de Gabriel em 10/11: Mercado Pago em sandbox (Asaas como alternativa); conta de produção e custo pendentes. Desenho do webhook idempotente sem dependência nova.
- [Exclusão de conta pessoal pelo administrador v1.0](propostas/contrato-exclusao-conta-pessoal-2026-11-11.md) — aprovada; implementação pendente. Botão em Contas, anonimiza a conta e guarda só ciclos pagos e o registro do pedido (Fase 3).
- [Aviso de privacidade v1.0](propostas/aviso-privacidade-v1.0-2026-11-10.md) — proposta. D2/D-C4; aguarda aprovação de Gabriel, sem revisão jurídica.
- [Termos de uso v1.0](propostas/termos-uso-v1.0-2026-11-10.md) — proposta. D2/D-C4; plano pago pela ADR-96; aguarda aprovação de Gabriel, sem revisão jurídica.
- [Data do pagamento da despesa v1.0](propostas/contrato-data-pagamento-despesa-2026-10-27.md) — proposta. Despesa já paga na criação e data do pagamento separada do instante do servidor; revisão Codex.
- [Perfil do profissional v1.0](propostas/contrato-perfil-profissional-2026-10-23.md) — proposta. Nome, WhatsApp e profissão em Minha conta; plano lido dos direitos atuais.
- [Agenda do profissional v1.0: expediente, bloqueios, status e observação](propostas/contrato-agenda-expediente-bloqueios-status-2026-10-21.md) — proposta. Base da Agenda do modo profissional; revisão Codex.
- [F1 v1.3: forma de pagamento, desconto, chave Pix e resumo](propostas/contrato-f1-forma-desconto-pix-resumo-2026-10-21.md) — proposta. Estende o F1 para a página Financeiro do modo profissional; revisão Codex.
- [Correção/devolução F1 v0.2](propostas/contrato-f1-correcao-devolucao-2026-10-08.md) — proposta. Direitos, reconfirmação e parcialidade pendentes.
- [preparacao-f1-correcao-devolucao-f2-2026-10-07](propostas/preparacao-f1-correcao-devolucao-f2-2026-10-07.md) — proposta.
- [contrato-m3-ausencias-2026-10-07](propostas/contrato-m3-ausencias-2026-10-07.md) — proposta.
- [decisoes-hospedagem-ia-2026-10-02](propostas/decisoes-hospedagem-ia-2026-10-02.md) — proposta.
- [Cadastro aberto, entrada e esqueci minha senha v0.1](propostas/contrato-cadastro-aberto-2026-10-19.md) — vigente; implementado nas #103 a #106 (ADR-78, ADR-89). D-C1 a D-C3 decididas; D-C4 (textos legais) pendente.
- [E-mail real, verificação e recuperação de senha v0.1](propostas/contrato-email-verificacao-recuperacao-2026-10-19.md) — vigente; implementado nas #103 a #106 com transporte local; Resend e atendaly.com decididos na ADR-89. Domínio próprio é pré-requisito; provedor, retenção e categorias pendentes.
- [contrato-transferencia-propriedade-2026-10-07](propostas/contrato-transferencia-propriedade-2026-10-07.md) — congelado.
- [Primeira despesa F2, proposta de 13/10](propostas/contrato-f2-despesa-unica-2026-10-08.md) — substituido pelo [F2 v0.3](contratos/financeiro/contrato-f2-despesa-unica-2026-10-14-v0.3.md).
- [Ciclo pago pessoal registrado pelo administrador v1.0](contratos/financeiro/contrato-ciclo-pago-pessoal-2026-11-10.md) — vigente. Registro, renovação e anulação do plano pessoal pelo administrador (ADR-96).

### qualidade

- [matriz-entrega-academica-v2](qualidade/matriz-entrega-academica-v2.md) — vigente.
- [qa-real-isolado-2026-10-05](qualidade/qa-real-isolado-2026-10-05.md) — vigente.
- [qa-ui-windows](qualidade/qa-ui-windows.md) — vigente.
- [roteiro-avaliacao-ia-leitura](qualidade/roteiro-avaliacao-ia-leitura.md) — vigente. Avaliação real pendente.
- [roteiro-demo-academica-v2](qualidade/roteiro-demo-academica-v2.md) — vigente.

## Verificação desta organização

[Evidências e limites](evidencias/organizacao-repositorio-2026-10-08.md) registram comparação com baseline, preservação e revisão. Runs públicos da fonte final permanecem na issue/PR.

## Referências preservadas

ADR/KNOWLEDGE permanecem íntegros. Migrations, locks, scripts operacionais e o JSON de evidência existente mantêm seus caminhos. O catálogo não autoriza remover provas nem renovar aceites de produção/avaliação acadêmica.

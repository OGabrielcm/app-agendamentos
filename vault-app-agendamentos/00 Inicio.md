---
aliases: [Mapa do projeto]
tags: [agenda, entrada]
atualizado_em: 2026-10-07
---

**07/10 — três frentes integradas:** main funcional a069385, #51/c078a13 → #50/3007222 → #49/a069385. CIs exatas e pós-merges das três aprovados; CI final `37646462722` success na tentativa 2, preservando verify e reexecutando somente frontend após limite total do job. [Checkpoint atual](../docs/checkpoint-orquestracao-2026-10-05.md): fonte bc302d7/744 PostgreSQL/150mocks/57reais, quatro skips separados; M2 readonly/F1positivo/auditoria parcial e contratos pendentes preservados. Setup/draft2 mantidos, QA local200/28migrations, startupwarm preservado; produção/schema separados. Os registros seguintes são históricos.


**07/10 — composição das três frentes:** #51 integrada c078a13 com CI pós-merge aprovada; #50 integrada 3007222, CI pós-merge 37643388744 em execução. #49 compõe a main atual preservando schema financeiro e auditoria; ADR58/59/60 distintos. [Revisão M2](../docs/revisao-pr49-orquestrador-2026-10-07.md), 105 PostgreSQL/cinco jornadas locais aprovados; CI final/merge M2 pendentes. Histórico abaixo datado; produção/schema separados.

**07/10 — composição atual:** #51 integrada em `c078a13` após CI `37638178050` aprovada; CI pós-merge `37640803876` em execução. F1 incorpora a main com schema financeiro preservado e ADR-59, mantendo auditoria/ADR-58. CI exata e merge F1 pendentes. [Revisão F1](../docs/revisao-pr50-orquestrador-2026-10-07.md). Registros abaixo são checkpoints datados.

**07/10 — revisão do orquestrador:** [correção/evidências da #51](../docs/revisao-pr51-orquestrador-2026-10-07.md), commit `190fbe8`: fronteira 128/129 corrigida, 72 PostgreSQL e duas jornadas reais aprovados. Nova CI/integração pendentes; produção não alterada. As frentes #49/#50 seguem em revisão, preservando seus responsáveis e trabalho.

**07/10 — auditoria profissional em revisão:** [PR #51](https://github.com/OGabrielcm/app-agendamentos/pull/51), [matriz v1](../docs/contrato-auditoria-profissional-2026-10-07.md), [evidências/retomada](../docs/entrega-auditoria-profissional-2026-10-07.md). Base f56c94d integra #42/#44; publicação/schema HOLD. Cobertura parcial comprovada por raiz atual; sem acesso empresarial após saída.

**07/10 — revisão F1 pelo orquestrador:** [correção/evidências da #50](../docs/revisao-pr50-orquestrador-2026-10-07.md), commit `bd8957b`: rejeição definitiva não conserva comando incerto; 22 mocks financeiros e duas jornadas reais aprovados. Nova CI/integração pendentes; schema e produção não alterados por esta correção.

**07/10 — revisão/composição M2:** [evidências da #49](../docs/revisao-pr49-orquestrador-2026-10-07.md): nova fonte externa ddb169b e correções locais preservadas; 105 PostgreSQL/cinco jornadas selecionadas aprovados. CI/composição com main financeira pendentes; M2 readonly, M3 somente proposta documental. Registros abaixo mantêm suas datas.

## Agenda M2 — em revisão — 07/10/2026

[PR #49](https://github.com/OGabrielcm/app-agendamentos/pull/49), [contrato v0.1](../docs/contrato-m2-excecao-pontual-2026-10-07.md), [entrega/retomada](../docs/entrega-m2-excecao-pontual-2026-10-07.md). Prévia de exceção fora do acordo implementada e verificada localmente, sem reserva/proposta/hold/aviso. Base efetiva `f56c94d` confirma #42/#44 integradas; produção/schema continuam separados. Escrita M2 aguarda revisão e decisões críticas; [M3 v0.1](../docs/contrato-m3-ausencias-2026-10-07.md) é contrato proposto, inspecionado e sem implementação; M4 conserva decisões do plano. Blocos seguintes históricos; comentários não retomam chats.

## PR #44 — integração e publicação separadas — 06/10/2026

[Revisão atual](../docs/revisao-pr44-2026-10-05.md): Gabriel solicitou finalizar após #42 integrada na main `e87bdaa`. Composição documental preserva inputs executáveis de #44/`b33a665`, cuja CI `37401851156` está aprovada. Três conflitos de inserção reconciliados; testes/assertions/dependências/schema preservados. Integração no GitHub não aciona as instalações verificadas; **publicação/schema permanecem em HOLD**, exigindo migration monetária antes do startup em janela própria. Fonte final, review e CI da composição devem ser conferidos no registro remoto. Blocos abaixo conservam os checkpoints anteriores.

## Revisão isolada da PR #44 — 05/10/2026

[Revisão e retomada atuais](../docs/revisao-pr44-2026-10-05.md): Fonte `1a9b84d` revisada; fundação atual `7cb4872` composta somente em documentação, com oito conflitos reconciliados e aplicação/testes/schema/scripts preservados. CI primária do push/PR anterior e TRXs conferidos: 30 unitários, 494 PostgreSQL, 25 Node, 97 mocks e 51 jornadas reais; quatro skips condicionais separados. Nenhum novo bloqueador de código. #42 continua aberta; Railway retornou `Not Authorized` ao consultar o serviço com o acesso existente. **MERGE HOLD mantido**, sem produção/merge; nova ponta exige consulta própria de CI. Blocos anteriores conservam seus checkpoints.

## Coordenação atual — 06/10/2026 UTC (05/10 em Fortaleza)

O ciclo dos três Devs foi entregue; os chats estão `completed/idle`. O [checkpoint de coordenação](../docs/checkpoint-orquestracao-2026-10-05.md) registra #47/#46/#45 integradas e main `9dce9c8`, com CI das pontas finais e gate pós-merge da main final `37387488590` aprovados. #42/`cd96d85` e #44/`1a9b84d` estão publicadas em rascunho, sem merge, com CI final da PR e do push de ambas aprovada; #42/#44 mantêm **MERGE HOLD** enquanto o comando real de pre-deploy/migration no Railway não estiver confirmado. Consumir main/protocolo/SHAs efetivos; comentários não retomam chats. Blocos datados abaixo preservam consultas anteriores; CI/merge não comprovam produção.

## Termos monetários e snapshot — 05/10/2026

[PR #44 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/44), branch `feat/cloud-finance-terms-snapshot-2026-10-05`, dependente da fundação v0.2 da #42 no SHA `468651a`. Main consultada inicialmente `3278a45`/checkpoint #43; fetch final `367c9fa`, sem merge/rebase; fundação não integrada, **MERGE HOLD** por processo de migration antes do startup de produção não verificado. Recusa histórica já corrigida preservada, sem reaplicar P2. [Contrato v1](../docs/contrato-termos-monetarios-snapshot-2026-10-05.md) publicado em `9c636d3`; [entrega e retomada](../docs/entrega-termos-monetarios-snapshot-2026-10-05.md). Código `96c0c2e` implementado e verificado localmente; revisão/CI remotos pendentes. F1/F2 seguem em entregas separadas. Sem migration de produção, cobrança, custos ou merge próprio.

## Exportação empresarial operacional básica — 05/10/2026

Fatia independente Dev #03 na [PR #45 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/45), base `3278a454ea9ff4697d19d16b86faa011a02bb3a9`, com GPT-6.1 Sol / Ultra. [Contrato v1](../docs/contrato-exportacao-empresarial-operacional-2026-10-05.md) publicado cedo em `049e217`; [resultado, SHAs, verificações e retomada](../docs/entrega-exportacao-empresarial-operacional-2026-10-05.md) distinguem implementação local, revisão/CI e integração. A base consome #37/`706fd355` e #39/`dec0c027`, preservando a correção dos testes de notificações. Financeiro #42 em HOLD não foi consumido; exportação financeira e auditoria profissional temporal permanecem recortes próprios. Sem schema novo ou produção; merge/fechamento ficam com o orquestrador.

## Administração e privacidade — 05/10/2026

Base atual `c21acd7` confirma PR #36 integrada e [CI pós-merge aprovado](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37324840962); descrições antigas de PR aberta são históricas. Primeira fatia readonly de inventário/prévia da conta e encerramento empresarial definitivo na [PR #37 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/37), sem migration/escrita/destruição. Financeiro desconhecido, resolução de agenda e política/estratégia de retenção impedem declarar elegibilidade. [Contrato](../docs/contrato-paralelo-privacidade-2026-10-05.md), [comportamento, evidências e pendências](../docs/entrega-privacidade-inventario-2026-10-05.md). Sem merge/publicação desta fatia; produção não verificada.

# app-agendamentos · mapa do projeto

## G2.2 — prévia de unificação — 05/10/2026

A base `c21acd7ce9ee2aa2532d5130eca4051c0d56641e` integra a PR #36, com [CI pós-merge aprovado](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37324840962); registros anteriores aberta/sem merge são históricos. Na branch `feat/cloud-agenda-2026-10-05`, o [contrato paralelo v0.1](../docs/contrato-paralelo-agenda-2026-10-05.md) define prévia autorizada com sobrevivente e origem explícita de cada campo, associações e conflitos, sem escrita. Implementada e verificada localmente; confirmação persistente e integração financeira permanecem pendentes. Nenhum merge/publicação/schema de produção foi executado nesta frente. [Entrega, SHA, testes e composição](../docs/entrega-agenda-g22-2026-10-05.md).

## Auditoria particular suplementar — 05/10/2026

V1.3 verificada localmente em `f8ee4f0`, [PR #39 draft](https://github.com/OGabrielcm/app-agendamentos/pull/39), branch `feat/cloud-privacidade-auditoria-2026-10-05`, base `c21acd7`; [contrato v1](../docs/contrato-auditoria-particular-2026-10-05.md), [testes/review/composição](../docs/entrega-auditoria-particular-2026-10-05.md). CI/composição pendentes; readonly não amplia auditoria empresarial/global. PR #36 integrada, sem comprovar publicação; registros antigos são históricos. Inventário/PR #37 separado.

## Frente financeira — 05/10/2026

PR #36 integrada em `c21acd7`. Branch própria `feat/cloud-financeiro-2026-10-05`, contrato publicado em `3877533`; direitos/contexto/ciclo e condição futura de ausência verificados localmente. [Entrega e retomada](../docs/entrega-financeiro-planos-fundacao-2026-10-05.md). [Contrato normativo](../docs/contrato-paralelo-financeiro-planos-2026-10-05.md) e [estado de execução](../PROGRESS.md). Valores/cálculos e demais fatias financeiras permanecem abertos. Sem merge/publicação desta frente; estados anteriores conservam suas datas.

[PR #42 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/42); código verificado `eaf8597`, conexões compartilhadas separadas. Composição de documentos concorrentes/revisão/merge ficam com o orquestrador; CI remoto não comprovado. Reconsultar PR e contratos na retomada.

## Continuidade cloud — 02/10/2026

Main `66df678` integra PR #35, com merge e CI pós-merge confirmados por API; a branch de continuidade acrescenta G1.2 propostas futuras, correção de cancelamento concorrente, G2.1 revisão durável/pessoas diferentes e exportação pessoal de formato 2. [Entrega/matriz/evidências atuais](../docs/entrega-retomada-cloud-2026-10-02.md), [demo](../docs/roteiro-demo-academica-v2.md), [decisões de hospedagem/IA](../docs/decisoes-hospedagem-ia-2026-10-02.md). [PR #36 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/36) aberta; CI/evidências na entrega. Sem merge/publicação desta rodada; IA real e aceite humano sem comprovação. Unificação/backfill, M3, M4 escrita/resolução/reabertura e demais pacotes continuam abertos. [Contratos G1](../docs/plano-retomada-cloud-2026-10-02.md) e [G2](../docs/plano-g2-pendencias-clientes-2026-10-02.md), ADR-50/51. Estados abaixo preservam o histórico; “somente local” de PR #35 foi superado quanto à integração e ao CI pós-merge, sem comprovar publicação.

Este diretório é um vault Obsidian portátil dentro do repositório. No Mac ou no Windows, abra **`vault-app-agendamentos`** como vault. As notas resumem o estado e apontam para a documentação normativa; o código, ADR e PRD do repositório continuam sendo as fontes de verdade.

## Comece por aqui

1. [[01 Estado atual]] — versão publicada, branch em andamento e próximo passo.
2. [[02 Produto e público]] — quem usa e o que o produto promete.
3. [[03 Arquitetura]] e [[04 Domínio e autorização]] — partes do sistema e limites de acesso.
4. [[05 Fluxos implementados]] — comportamentos demonstráveis.
5. [[06 Publicação e operação]] — ambientes, migrações, backup e monitoramento.
6. [[07 Decisões]] e [[08 Roadmap]] — escolhas aprovadas, dependências e pendências.
7. [[09 Qualidade e testes]] e [[10 Guia para contribuir]] — provas e manutenção.
8. [[90 Glossário]] — nomes usados no código e nas conversas.

## Como manter o contexto confiável

- Atualize a nota afetada junto de cada PR que mude comportamento, esquema, operação ou decisão. Marque **publicado**, **em revisão** ou **planejado** sem misturar estados.
- Registre o commit ou a PR que comprova mudanças. Atualize primeiro a fonte normativa no repositório; aqui preserve uma síntese curta e links.
- Não copie senhas, tokens, links individuais de clientes, dumps, dados pessoais reais nem capturas privadas para o vault.
- Notas históricas podem permanecer, mas devem dizer que são históricas. Ao retomar um trabalho, confira `PROGRESS.md` e a branch antes de afirmar que uma função está no ar.

## Fontes do repositório

- [README](https://github.com/emmanuelulb/app-agendamentos/blob/main/README.md) · [Arquitetura](https://github.com/emmanuelulb/app-agendamentos/blob/main/ARCHITECTURE.md) · [PRD v2](https://github.com/emmanuelulb/app-agendamentos/blob/main/PRD-v2.md)
- [Regras aprovadas](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/regras-negocio-v2.md) · [ADRs](https://github.com/emmanuelulb/app-agendamentos/blob/main/ADR.md) · [Progresso](https://github.com/emmanuelulb/app-agendamentos/blob/main/PROGRESS.md)

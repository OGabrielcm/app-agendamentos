---
tags: [agenda, roadmap]
atualizado_em: 2026-10-05
---

## Termos monetários e snapshot — 05/10/2026

[PR #44 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/44), branch `feat/cloud-finance-terms-snapshot-2026-10-05`, dependente da fundação v0.2 da #42 no SHA `468651a`. Main consultada inicialmente `3278a45`/checkpoint #43; fetch final `367c9fa`, sem merge/rebase; fundação não integrada, **MERGE HOLD** por processo de migration antes do startup de produção não verificado. Recusa histórica já corrigida preservada, sem reaplicar P2. [Contrato v1](../docs/contrato-termos-monetarios-snapshot-2026-10-05.md) publicado em `9c636d3`; [entrega e retomada](../docs/entrega-termos-monetarios-snapshot-2026-10-05.md). Código `96c0c2e` implementado e verificado localmente; revisão/CI remotos pendentes. F1/F2 seguem em entregas separadas. Sem migration de produção, cobrança, custos ou merge próprio.


# Roadmap de entrega

## Frente financeira — 05/10/2026

Base `c21acd7` integra PR #36. Direitos P1/P2 e condição de ausência versionada F3 verificadas localmente na branch própria; [contrato da frente](../docs/contrato-paralelo-financeiro-planos-2026-10-05.md). Recebimentos F1, despesas F2, valores/acertos F3, relatórios F4, escolha futura completa P2 e cobrança P3 permanecem abertos. Precisão/arredondamento/seleção temporal aprovados; acertos por calendário com dias de corte pendentes; integração real depende de preço/provedor/ambiente autorizados. Sem merge/publicação ou pagamento processado.

[PR #42 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/42); código verificado `eaf8597`, conexões compartilhadas separadas. Composição de documentos concorrentes/revisão/merge ficam com o orquestrador; CI remoto não comprovado. Reconsultar PR e contratos na retomada.

## Continuidade cloud — 02/10/2026

Main `66df678` integra PR #35, com merge e CI pós-merge confirmados por API; a branch de continuidade acrescenta G1.2 propostas futuras, correção de cancelamento concorrente, G2.1 revisão durável/pessoas diferentes e exportação pessoal de formato 2. [Entrega/matriz/evidências atuais](../docs/entrega-retomada-cloud-2026-10-02.md), [demo](../docs/roteiro-demo-academica-v2.md), [decisões de hospedagem/IA](../docs/decisoes-hospedagem-ia-2026-10-02.md). [PR #36 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/36) aberta; CI/evidências na entrega. Sem merge/publicação desta rodada; IA real e aceite humano sem comprovação. Unificação/backfill, M3, M4 escrita/resolução/reabertura e demais pacotes continuam abertos. [Contratos G1](../docs/plano-retomada-cloud-2026-10-02.md) e [G2](../docs/plano-g2-pendencias-clientes-2026-10-02.md), ADR-50/51. Estados abaixo preservam o histórico; “somente local” de PR #35 foi superado quanto à integração e ao CI pós-merge, sem comprovar publicação.

**Retomada local:** 222 PostgreSQL/oito jornadas reais/backup/EF aprovados para `2470624`; [resultados](../docs/validacao-retomada-docker-2026-10-01.md). Fatia N0.3/A3/D14 adicional sob plano `b45642b`: [restore sintético do esquema v2 atual](../docs/ensaio-restauracao-v2-atual.md), sem concluir massa multicontexto/demo completa, IA real ou demais pacotes. CI remoto novo/UX/integração/publicação ainda abertos. Registros seguintes históricos.

Fonte V1.2 local `2470624`, DoD aberto; [relatório e pendências](../docs/relatorio-manha-2026-10-01.md). Sem novo push/PR/publicação.

V1.2 auditoria empresarial do dono implementada localmente/em validação após plano `18b1500`, correções de revisão `d53db83`. PostgreSQL/jornadas reais aguardam Docker. Auditoria particular/profissional afetado/financeira e restante de V1 continuam próprios recortes; IA real e M4.2-4 seguem abertos. Madrugada enviada em `3e0d22b`, novos commits somente locais, sem PR/deploy. [Entrega](../docs/entrega-auditoria-empresa.md), [revisão](../docs/revisao-rodada-noturna-2026-10-01.md).

**M4.1 implementado/testado localmente em `6683bbb`; M4.2-4 planejados**, sem PR/publicação; [plano e contratos](../docs/plano-m4-fechamento-data-2026-10-01.md).

M4 próprio planejado em `7abab93` após checkpoint `3772ec9`. M4.1 inventário readonly implementado/testado localmente; M4.2 confirmação/bloqueio, M4.3 resolução/remarcação e M4.4 reabertura continuam planejados. Contratos pendentes: iniciado, remarcação cancelado, resolução recusa/silêncio e proposta entrando sem cancelar original. [Plano](../docs/plano-m4-fechamento-data-2026-10-01.md), [consolidado atual](../docs/relatorio-consolidado-rodada-noturna-2026-10-01.md).

G1.1 implementado/testado em `45a0d16`, apenas local, sem PR/publicação; restante planejado.

**G1.1 implementado/testado somente local**, plano `0270fcf`: [cancelamento futuro](../docs/entrega-cancelamento-series.md) fecha esta fatia, não toda manutenção. Edição/propostas futuras, unificação, ausência/fechamento permanecem. M4 possui regras para plano próprio; G2 requer contrato, M3 condições/aceite. [Roadmap/evidências](../docs/retomada-rodada-noturna-2026-10-01.md).

Recorte pessoal V1 implementado/testado em `99d0a4e`, somente local; [versão verificada](../docs/retomada-rodada-noturna-2026-10-01.md). O programa permanece aberto.

**Atualização local de 01/10, checkpoint `9ab1aaf`:** [exportação pessoal básica gratuita](../docs/sdd-v2-exportacao-pessoal.md) implementada/testada localmente na branch noturna, com prova UI/API real. Privacidade/administração continua parcial: exportação empresarial/financeira, propriedade, encerramento/exclusão e retenção seguem planejados. [Commits/gates atuais](../docs/retomada-rodada-noturna-2026-10-01.md). Sem integração/publicação e sem inferência real.

**Planejamento completo de 01/10:** [recortes, dependências e critérios](../docs/plano-rodada-noturna-2026-10-01.md). Avanço local em aviso parcial de duplicidades e primeira fase da IA de agenda, sem publicação ou inferência real. Pendências persistentes/unificação, séries futuras, ausência/fechamento, financeiro/planos, privacidade/administração e comunicação externa permanecem no programa; preços/provedor e retenção exigem decisões específicas. [Matriz acadêmica](../docs/matriz-entrega-academica-v2.md) conserva as lacunas.

**Feito:** base v2/corte da v1, piloto, gestão empresarial, cadastro por convite e comunicação em caixa local publicados e verificados em contas QA, sem simular assinatura ou entrega de e-mail.

**Último pacote completo publicado:** [comunicação em caixa de testes local](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-comunicacao-local.md), sem provedor externo ou alegação de entrega real.

**Primeira fatia de mudanças publicada:** [proposta de horário com aceite](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-propostas-atendimento.md), rota direta bloqueada e aviso na caixa local.

**Transferência publicada:** [profissional/espaço de destino com aceite do cliente](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-transferencia-atendimento.md), preservando atendimento e preço/duração. Catálogo por profissional com novo serviço/preço, alterações de acordo, saídas, ausências e fechamento continuam posteriores. “Mudanças e resolução” ainda não está concluído.

**Integrada, não publicada:** [alteração dos horários do acordo](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/sdd-v2-alteracao-acordo-horarios.md) em `c4f7328`, com proposta, aceite do profissional e bloqueio até resolver atendimentos futuros afetados. Railway recusou o upload da nova API; versão anterior restaurada. [Retomada mínima](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/publicacao-acordo-horarios-pendente.md). Condições financeiras do acordo, saídas, ausências e fechamento seguem abertos.

**Saída integrada, ainda não publicada:** merge `fc7eb0b` da [PR #33](https://github.com/emmanuelulb/app-agendamentos/pull/33) em 30/09/2026. [Solicitação, aprovação e resolução](https://github.com/emmanuelulb/app-agendamentos/blob/1d11cae6e9e3684c5ffa1cd99583536375acac9e/docs/sdd-v2-saida-vinculo.md) têm conclusão automática confirmada por Gabriel para a data aprovada ou depois, apenas com resolução explícita de todos os atendimentos afetados. Horário passado e proposta pendente não resolvem atendimento `Agendado`. Implementação validada com backend, 14 jornadas Chromium e ensaio sintético de migração aprovados; revisão independente e CI finais passaram no SHA `edde01a`, integrado em `fc7eb0b`; publicação segue pendente e fora do escopo. Ausência e fechamento continuam posteriores.

**Próximos recortes:**

1. Saída de vínculos integrada em `fc7eb0b` pela PR #33; manter publicação da escala e da saída como pendência separada e avançar depois para ausências e fechamento sem abandonar atendimentos afetados.
2. Manutenção da recorrência, histórico e duplicidade de clientes sem perda de reservas.
3. Recebimentos/despesas/acertos manuais, dashboard e planos. Cobrança real aguarda preço/provedor.
4. Exportação, exclusão/anonimização, transferência da empresa e retenção definida.
5. IA real local, só leitura: resumo da agenda e períodos livres, com avaliação documentada e dados mínimos enviados ao modelo.

Envio real de e-mail permanece futuro e depende de provedor existente/autorizado; a caixa local não prova entrega.

**Definição de pronto:** cada recorte precisa ligar critério de aceite a evidência e resultado; revisar autorização, isolamento, concorrência e histórico; passar testes proporcionais e CI no commit final; atualizar documentação/vault; e verificar a versão publicada quando prevista. Exceções e validações humanas ficam registradas, sem serem presumidas. A checklist auditável está no [roadmap de execução](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/roadmap-execucao-v2.md#defini%C3%A7%C3%A3o-de-pronto-dod-e-verifica%C3%A7%C3%A3o). O programa inteiro ainda não está concluído.

Fonte viva: [roadmap de execução](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/roadmap-execucao-v2.md) e [regras aprovadas](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/regras-negocio-v2.md).

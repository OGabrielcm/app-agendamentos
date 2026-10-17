# Preparação do relatório da parada obrigatória — 17/10/2026

**Estado:** em preparação. A parada ainda não foi atingida. Este documento registra os gates conhecidos antes da integração de M2 e A2; o orquestrador preencherá os campos finais quando houver evidência de CI, integração e pós-merge na ponta efetiva.

## Estado por frente

| Frente | Estado confirmado | Evidência / gate restante |
| --- | --- | --- |
| F2 | Integrada pela #88 na main `cdd3eee9d4e21f4d279c5ffc918aaa1ff51991e8`; pós-merge aprovado. | [PROGRESS](../../PROGRESS.md) registra fontes, CI e pós-merge. A publicação/produção não é inferida. |
| M2 | Implementação composta na PR [#82](https://github.com/OGabrielcm/app-agendamentos/pull/82), head `73cc3142f0cda4d4ee771c0bac6336db17123966`. | Root repetiu seis jornadas reais novas após a correção de seleção de espaço independente da hora; Prettier e tsc passaram. A matriz PostgreSQL com barreira exigida na §12 ainda bloqueia aprovação e está em implementação por dois auxiliares. Os 28 mocks pertencem ao head anterior `837b124652312b27f4731b0a519d28e2fc17f897`, não ao head atual. CI final, integração e pós-merge pendentes. |
| A2 | Implementação composta na PR [#91](https://github.com/OGabrielcm/app-agendamentos/pull/91), SHA `e12ffcfcdfe3d16f010b6c963954e53f6b78627d`. | A evidência local informada pelo orquestrador cobre 33 casos Node nominais e seis mocks aprovados. CI desta ponta, integração e pós-merge pendentes. O contrato v0.2 está integrado; ADR-73 está proposto na PR #89, ainda fora da main. |

As contagens pertencem à evidência da ponta indicada e não devem ser somadas entre recortes. Para Node, usar os casos nominais mostrados no run aprovado; o número de arquivos de teste não representa o número de casos. A execução restrita que só listou seis arquivos não prova seis casos, conforme [aprendizado de verificação](../../KNOWLEDGE.md#verificação-de-casos-node-por-saída-nominal-e-permissão--17102026).

## Campos finais após os gates

Preencher somente após a integração efetiva de cada frente e leitura dos resultados na ponta nova:

| Campo | M2 | A2 |
| --- | --- | --- |
| SHA integrado na main | A preencher pelo orquestrador | A preencher pelo orquestrador |
| CI de integração e runs verificados | A preencher pelo orquestrador | A preencher pelo orquestrador |
| CI pós-merge e SHA de checkout | A preencher pelo orquestrador | A preencher pelo orquestrador |
| Resultado nominal e limitações verificadas | A preencher pelo orquestrador | A preencher pelo orquestrador |

A declaração da parada continuará dependente desses gates. CI da main e branch draft não substituem a comprovação pós-merge; nenhum teste local comprova versão ou schema em produção.

## Pendências de produto e escopo preservadas

- Preço, dia de corte, valor, moeda, cobrança e provedor de pagamento permanecem sem decisão e não são inferidos dos registros administrativos A2/F2.
- Upgrade/downgrade no meio do ciclo, proporcionalidade, crédito, dívida e reembolso exigem decisões e contratos próprios.
- Correção/devolução/reconfirmação/preço zero de F1 permanecem fora do F2 e A2. A falha conhecida de rollback após rejeição de COMMIT em F1 é correção técnica separada, ainda a reproduzir/fechar.
- M3 de ausências segue como proposta própria, sem extensão da M2.
- M4.2 requer confirmação persistente do fechamento, concorrência e cancelamentos atômicos; M4.3 cobre resolução, avisos locais e remarcação com aceite; M4.4 cobre reabertura auditada sem restaurar atendimentos cancelados. M4.1 é somente readonly.
- Retenção, exportação financeira e ações destrutivas mantêm seus próprios limites de contrato/autorização. Inventários não liberam leitura financeira nem exclusão.

## Limites desta preparação

Não iniciou IA real, envio de e-mail externo, QA global, CD ou publicação. A #77 permanece separada. Nenhuma verificação de provider, credencial ou produção é inferida a partir de testes locais/CI. A reorganização de pastas continua reservada à janela sem PRs abertas e a UX segue depois da parada, por feature.

Fontes correntes: [PROGRESS](../../PROGRESS.md), [ADR-72](../../ADR.md#adr-72--ritmo-de-entrega-proporcional-ao-risco), [ADR-73](../../ADR.md#adr-73--anulação-a2-inclui-ciclos-encerrados), [roadmap v2](../planejamento/roadmap-execucao-v2.md), [M2 v0.4](../contratos/agenda/contrato-m2-excecao-pontual-2026-10-14-v0.4.md), [auditoria v0.2](../contratos/auditoria/contrato-fatos-m2-f2-2026-10-14-v0.2.md) e [A2 v0.2](../contratos/financeiro/contrato-a2-ciclo-pago-empresa-2026-10-16-v0.2.md).

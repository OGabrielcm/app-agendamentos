# Progresso do MVP

Estado em 08/09/2026: **sete fases concluídas**. Gabriel autorizou a continuidade até a entrega e o envio à branch remota. O [registro anterior ao fechamento](PROGRESS-historico-2026-09-08.md) foi preservado como histórico, não como estado atual.

| Fase | Resultado | Evidência |
|---|---|---|
| 1 - Contratos | Concluída | ADR, SDD e matriz de aceite; commit 8169672 |
| 2 - Base | Concluída | docs/fase-2-validacao.md; commit 6da25d9 |
| 3 - Acesso e cadastros | Concluída | docs/fase-3-validacao.md; commit 93b6e07 |
| 4 - Agendamento | Concluída | docs/fase-4-validacao.md; commit 23c24d4 |
| 5 - Interface | Concluída | React/Vite, seis testes UI em duas passagens e ciclo adicional UI10 |
| 6 - Validação | Concluída | 135 testes backend, 14 cenários finais aprovados e CI verde |
| 7 - Publicação | Concluída | Vercel/Railway, smoke HTTPS e backup restaurado com inventário idêntico |

Aplicação publicada: f245898. CI aprovado em efe2d73, sem diferença de código de aplicação em relação ao publicado. A atualização final seguinte altera somente documentação. [Entrega e limites](docs/entrega-final.md).

Nenhuma fase obrigatória permanece aberta. Evoluções fora do MVP e eventual merge em main dependem de novo trabalho/revisão. Credenciais, backup e evidências privadas não foram versionados.

## Evolução E1–E5 — iniciada em 08/09/2026

Objetivo persistente ativo. Branch feat/gabriel-evolucao-ia, derivada da entrega 7457fa1. Plano autorizado em docs/plano-evolucao.md. Limite de consumo pago de IA: zero, confirmado por Gabriel.

- E1: implementação em andamento; modelo real ainda não configurado. Nenhuma chamada paga autorizada.
- E2–E5: pendentes.
- Próxima prova: contrato do assistente, integração com formulário e testes de interpretação/consulta sem gravação.

- E1: contrato/transporte passou em 25 testes focados; avaliação real 11/20 na primeira passagem e 18/20 na segunda, ambas ainda insuficientes nos casos críticos. Terceira passagem em andamento.
- Ambiente local evolution: API 127.0.0.1:57236, UI 127.0.0.1:57237, PostgreSQL isolado; Ollama 0.33.0, qwen3:4b em loopback com cloud desabilitada.
- E2: contrato documentado; entidades aditivas preparadas, ainda sem migration/aplicação. Não reconstruir/reiniciar API com esse modelo até gerar e aplicar migration; API de QA atual continua no assembly E1 já carregado.

- E1: avaliação real aprovada no critério (19/20 e 5/5 intenções restritas); fluxo UI/API/SQL passou duas vezes consecutivas sem retries. Evidências em work/qa/evolution-20260908-1958. Revisão e commit da etapa em fechamento.

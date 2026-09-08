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

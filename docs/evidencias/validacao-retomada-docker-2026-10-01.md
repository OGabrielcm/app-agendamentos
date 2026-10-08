# Validação após abertura manual do Docker — 01/10/2026

Entrada verificada no disco: branch `feat/gabriel-rodada-noturna`, HEAD `c79eac5f34daeb4c5cbfc757d1206a3e41303f34`, árvore limpa. Aplicação permanece no código de `2470624`, com correções de `d53db83`. Gabriel reabriu o Docker e pediu retomada; motor **29.4.3** respondeu em menos de um segundo. Nenhum reparo, restart, alteração de `dockerInference`, ACL, ownership ou configuração persistente foi feito nesta retomada.

## Gates executados

| Gate | Resultado e evidência local ignorada |
| --- | --- |
| PostgreSQL completo | **222/222 aprovados**, zero falhas/ignorados, 2m31s; `work/evidence/retomada-integration.trx`. Inclui quatro regressões M4.1 e 15 casos de auditoria empresarial adicionados na manhã. |
| Chromium/API/PostgreSQL reais | **8/8 aprovados**, um worker, zero retries, 13,4s; `work/evidence/retomada-real-playwright.json`. Exportação/duplicidades/IA desligada, séries, prévia de fechamento e auditoria, em 1440px e 390px. |
| Backup/restauração existente | **1 teste aprovado**, 34,398s; `work/evidence/retomada-backup-restore.log`. Quatro fases históricas e rejeição de snapshot sem proteção obrigatória; bancos descartáveis exclusivos. Ainda não prova restauração com massa do esquema v2 mais recente. |
| Modelo EF pelo CLI do projeto | **Sem mudanças pendentes**, exit0; `work/evidence/retomada-ef-model.log`. Ferramenta manifestada `dotnet-ef 10.0.11` restaurada no ambiente isolado, sem atualizar versão. Primeira chamada recusada por faltar conexão design time; nova chamada com referência sintética sem senha passou, sem conectar ao banco. |

Comandos: `dotnet test backend/Agendamentos.IntegrationTests -c Release --no-build --no-restore`; quatro specs `*-real.spec.ts` com `QA_ENV_FILE` explícito; `python -m unittest discover -s scripts/tests -p test_backup_restore.py -v`; `dotnet ef migrations has-pending-model-changes --project backend/Agendamentos.Api --configuration Release --no-build`. SDK/Node/Python/Chromium já existentes; conexão Testcontainers usa o pipe local correto.

Sessão UI QA nova retornou `running`; o stop validou identidade e retornou `stopped`, preservando evidências e removendo somente API/Vite/PostgreSQL próprios. Testcontainers e ensaio de restauração limparam seus recursos descartáveis. Não foram usados bancos de produção ou containers alheios. Credenciais QA são exclusivamente sintéticas, ignoradas e não publicadas.

## Estado e continuidade

Os gates PostgreSQL/UI real/backup/modelo que estavam bloqueados na manhã agora têm execução comprovada. V1.2 e correção M4.1 ficam **verificadas localmente**, sem confundir com integração/publicação ou DoD completo: novo CI remoto e aceite humano continuam pendentes. Build, unitários, frontend, formatters e publish anteriores continuam vinculados ao mesmo código; não foram repetidos sem alteração.

Nenhum novo push, PR, merge, deploy, migration de produção, custo, permissão ou envio externo. CI remoto histórico de `3e0d22b` permanece falho no frontend; não há novo CI dos commits locais. IA do produto continua desligada e sem inferência real; estes E2E comprovam o estado desligado, não um modelo.

O [roadmap completo](../planejamento/plano-rodada-noturna-2026-10-01.md) permanece: IA real/avaliação; ausência/exceções e fechamento efetivo/resolução/reabertura; edição de séries/unificação; financeiro/condições/planos; auditoria particular/profissional e demais exportações; propriedade/encerramento/retenção; comunicação externa autorizada; documentação, demonstração e defesa. UX e escopo acadêmico aguardam Gabriel; nenhum requisito foi retirado.

Fatia independente seguinte planejada em `b45642b` e implementada/testada: [ensaio v2 atual](ensaio-restauracao-v2-atual.md), com [plano prévio](../planejamento/plano-ensaio-restauracao-v2-atual.md), ligado a N0.3/A3 e backup/recuperação. Restaura também esquema atual e cinco registros sintéticos, sem alterar produto ou produção.

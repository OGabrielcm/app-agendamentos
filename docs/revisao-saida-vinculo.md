# Revisão e validação da saída do vínculo — 29/09/2026

Recorte `feature/company-membership-exit`, originalmente em `2e23385`, comparado com `main 40b0ccb`. Esta rodada corrige os achados da revisão, registra a decisão de Gabriel e prepara integração por PR revisado. Não executa publicação nem alteração do banco de produção.

Revisão e estado de integração: [PR #33](https://github.com/emmanuelulb/app-agendamentos/pull/33). Código corrigido em `1d11cae6e9e3684c5ffa1cd99583536375acac9e`, com [CI de backend e interface aprovada](https://github.com/emmanuelulb/app-agendamentos/actions/runs/36659105414). A revisão independente do inspetor QA, em contexto limpo, não identificou bloqueio concreto; o comentário de revisão na PR acompanha o SHA final. As atualizações documentais não equivalem a publicação.

## Problemas comprovados e correções

1. **Alta — encerramento com atendimento não resolvido.** `MembershipExitWorker` e o serviço de impacto excluíam reservas com horário encerrado. Um atendimento ainda `Agendado` desaparecia da lista e permitia encerrar o vínculo. O predicado comum agora exige resolução explícita para toda reserva dessa empresa/profissional com data igual ou posterior à saída, independentemente do horário.
2. **Média — bloqueio da fila.** O worker aplicava `LIMIT 100` antes de eliminar pedidos com pendências. Cem pedidos anteriores bloqueados impediam encerrar um pedido posterior elegível. A seleção agora filtra vínculo ativo/profissional e ausência de pendências antes do limite, mantendo bloqueio de linha, `SKIP LOCKED` e transação serializável.
3. **Baixa — contrato e documentação.** Opções filtradas respondem 200; prévia da série informa `SAIDA_APROVADA`, enquanto sua confirmação responde 409 `SERIE_REVISAR`. Contrato, interface e vault foram reconciliados. ADR-46 foi preservado; ADR-47 registra a decisão final.

Gabriel aprovou conclusão automática na data aprovada ou depois, somente após resolução explícita de todos os atendimentos afetados, sem novo clique do proprietário. Proposta ainda pendente e passagem do horário não resolvem o atendimento original. Autorizou as correções, testes e merge após revisão do PR; publicação permanece fora desta rodada.

## Verificações executadas

| Verificação | Resultado |
| --- | --- |
| Regressão antes das correções | 3 falhas reproduzidas em 6 casos: impacto omitido no horário final, fila bloqueada e pedidos posteriores não concluídos |
| Backend Release | Build e `dotnet publish` locais aprovados; sem publicação externa |
| Formatação/analisadores | `dotnet format --verify-no-changes --no-restore` aprovado |
| Testes backend | 11 unitários e 150 integrações aprovados em PostgreSQL real |
| Backup/restauração | `python -m unittest discover -s scripts/tests -v`: 1 teste aprovado, com fases de coexistência, retirada do legado e detecção de proteção ausente |
| Modelo EF | `has-pending-model-changes`: nenhuma alteração de modelo sem migration |
| Frontend Node 22 | Prettier, TypeScript/Vite e 14 jornadas Chromium aprovados, sem retries |
| Migração 22→23→24 | Backup **sintético** schema22 exportado/restaurado e SQL idempotente aplicado em PostgreSQL 18.6; 25→26 tabelas, valores das 24 tabelas de dados existentes preservados, incluindo 5 reservas em estados distintos |
| Proteções após migração | 3 exclusões de agenda, 2 FKs validadas da saída e índice único parcial de pedido aberto; repetição do SQL preservou dados e histórico |

O teste de workers usa barreira após aquisição dos bloqueios em duas seleções concorrentes. Com 100 pedidos bloqueados e 150 elegíveis, verifica conclusão e auditoria exatamente uma vez por pedido, inclusive depois de conflito serializável e novo ciclo. Há casos separados para membros inelegíveis, horário/data no fuso da agenda, resolução por conclusão/falta/cancelamento e transferência aceita. O teste aprovação × reserva utiliza concorrência real, mas não força sobreposição determinística; isso limita a prova e não constitui defeito confirmado.

No Windows, a preparação da interface passou a executar o Vite pelo Node e ligar explicitamente `127.0.0.1`, o endereço do manifesto QA. Tentativas anteriores sem essa ligação não validaram jornadas e foram preservadas como diagnóstico. O checkout foi normalizado localmente para LF para executar os mesmos checks do CI, sem mudanças de conteúdo nos arquivos não afetados.

Evidências locais ignoradas: `work/review-membership-exit/{before-fixes.trx,full/regression.trx,playwright-final3.json,migration-rehearsal.json}`. Ambiente sintético de navegador: `work/ui-qa-membership-exit-final3`. Dumps, manifestos e credenciais não devem entrar no Git. O ensaio sintético não substitui backup recente e verificado da produção na janela de publicação.

## Gates finais

- **PR:** código, decisão e verificações locais prontos; revisão independente e CI devem acompanhar o SHA final.
- **Merge:** somente após revisão do PR sem bloqueios e CI verde no mesmo SHA; não usar esta evidência para presumir publicação.
- **Publicação:** pendente e não autorizada nesta rodada. Confirmar disponibilidade do Railway antes de qualquer parada; gerar/restaurar backup recente da base real, repetir ensaio 22→23→24 na versão final, executar migração e deploy coordenados, smoke, backup posterior e monitor. Não executar `Down` nem voltar API incompatível após migrar.

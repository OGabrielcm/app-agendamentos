# Coordenação Codex e Claude — decisão de 15/10/2026

Fonte: instrução direta de Gabriel nesta retomada. Este registro compõe os [limites de AGENTS](../../AGENTS.md) e o [protocolo de revisão](protocolo-revisao-cloud-2026-10-05.md); não reinicia os três Devs cloud externos nem autoriza publicação. Estado corrente e evidências permanecem em [PROGRESS](../../PROGRESS.md).

| Responsável | Escopo exclusivo | Entrega |
| --- | --- | --- |
| Codex | Único integrador; revisão/merges, aprovação dos contratos e composição de PROGRESS/ADR/KNOWLEDGE/vault; escrita M2 e auditoria M2 | Fila #72 → #73 → #74 → #75 → #78 → #79; #77 separada; uma integração por vez com gates na base atual e pós-merge |
| Claude A1 | UI das quatro funções financeiras delegáveis já aceitas pelo backend em CompanyMembers.tsx | Branch feat/company-financial-grants-ui-2026-10-15 a partir da main |
| Claude F2 | PersonalExpenses/PersonalExpensePayments, PersonalExpensesController e FinancePlansPage conforme F2 v0.3 | Excluir nominalmente DespesaPessoal.Criada/MarcadaPaga de OperationsService.AuditAsync antes de ordenar/Take/projetar e antes de publicar produtores |
| Claude A2 | Escrita de ciclo pago/plano empresarial | [Contrato novo primeiro](../contratos/financeiro/contrato-a2-ciclo-pago-empresa-2026-10-15.md); somente CanManageUsers registra pagamento aprovado, decisão direta posterior de Gabriel |

Claude usa clones próprios e abre somente PRs draft, com CI verde no runner e comentário **“Pronto para revisão do orquestrador”**. Não faz merge nem edita PROGRESS/ADR/KNOWLEDGE/vault; ADRs propostos vêm no corpo da PR. Codex revisa por comentário e Claude corrige na mesma branch. O painel global CanManageUsers já existe de ponta a ponta: conferir, sem reimplementação.

A F2 v0.3 recebeu aprovação técnica explícita na [PR #74](https://github.com/OGabrielcm/app-agendamentos/pull/74), fonte c3877217c50c630ff63c54f9facb0cb1dabc45de, blob 277264ec24f15efabe6baae6693ec55a539dd829. Não há mudança semântica planejada; Codex avisa na #74 antes de mudar o contrato. Aprovação não significa integração ou implementação. M2/auditoria seguem composição e seus próprios gates.

## Banco e runners

Integrar uma PR com migration por vez. Quem integrar por último remove/recria somente sua migration ainda não integrada/aplicada sobre a nova main, compondo ModelSnapshot. Migrations integradas/aplicadas e trabalho alheio são preservados.

Gabriel informou o plano de três instâncias gabriel-pc-linux, gabriel-pc-linux-2 e gabriel-pc-linux-3, label agendamentos-ci, para permitir jobs da mesma PR em paralelo. A atribuição observada nesta retomada comprova somente gabriel-pc-linux; não registrar as demais como online antes de evidência da API/execução. PC/Docker precisam permanecer ligados. Preservar gates e configuração, sem voltar a executor hospedado bloqueado.

## Limites

CD automático somente **depois** da parada obrigatória; não iniciar agora. Parar antes de IA real, e-mail externo e QA global. CI padrão e testes proporcionais continuam obrigatórios. Não anunciar a parada enquanto houver trabalho obrigatório ou decisão indispensável pendente. Commits/branches em inglês; sem worktrees/reset/force-push/descarte. Nenhuma nova autorização de produção, custos, credenciais ou dados reais.

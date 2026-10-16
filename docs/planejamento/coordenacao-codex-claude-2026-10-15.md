# Coordenação Codex e Claude — decisão de 15/10/2026

Fonte: instrução direta de Gabriel nesta retomada. Este registro compõe os [limites de AGENTS](../../AGENTS.md) e o [protocolo de revisão](protocolo-revisao-cloud-2026-10-05.md); não reinicia os três Devs cloud externos nem autoriza publicação. Estado corrente e evidências permanecem em [PROGRESS](../../PROGRESS.md).

| Responsável | Escopo exclusivo | Entrega |
| --- | --- | --- |
| Codex | Integrador principal; revisão/merges, aprovação dos contratos e composição de PROGRESS/ADR/KNOWLEDGE/vault; escrita M2 e auditoria M2 | Fila #72 → #73 → #74 → #75 → #78 → #79; #77 separada; uma integração por vez com gates na base atual e pós-merge |
| Claude A1 | UI das quatro funções financeiras delegáveis já aceitas pelo backend em CompanyMembers.tsx | Branch feat/company-financial-grants-ui-2026-10-15 a partir da main |
| Claude F2 | PersonalExpenses/PersonalExpensePayments, PersonalExpensesController e FinancePlansPage conforme F2 v0.3 | Excluir nominalmente DespesaPessoal.Criada/MarcadaPaga de OperationsService.AuditAsync antes de ordenar/Take/projetar e antes de publicar produtores |
| Claude A2 | Escrita de ciclo pago/plano empresarial | [Contrato novo primeiro](../contratos/financeiro/contrato-a2-ciclo-pago-empresa-2026-10-15.md); somente CanManageUsers registra pagamento aprovado, decisão direta posterior de Gabriel |

Claude usa clones próprios e pode abrir PR draft desde o primeiro commit. Só declara **“Pronto para revisão do orquestrador”** após CI verde na ponta atual; publicações intermediárias identificam os gates ainda pendentes. Não faz merge durante a janela ativa do Codex nem edita PROGRESS/ADR/KNOWLEDGE/vault; ADRs propostos vêm no corpo da PR. Codex revisa por comentário e Claude corrige na mesma branch. O painel global CanManageUsers já existe de ponta a ponta: conferir, sem reimplementação.

A F2 v0.3 foi aprovada na [PR #74](https://github.com/OGabrielcm/app-agendamentos/pull/74) e integrada em 6a85ecb, pós-merge Documentation CI 38892920344 success. O esclarecimento da fonte 39e21bb mantém a tabela HTTP: consulta de comando sem chave própria = 200 NotFound; detalhe/pagamento alheios = 404. M2 v0.4 (#73) e auditoria v0.2 (#75) também integradas, incluindo prova estrutural de identidade e preservação da origem após alteração legítima. Contratos aprovados não comprovam escrita completa ou produção. Codex avisa na PR pertinente antes de qualquer nova mudança contratual.

## Banco e runners

Integrar uma PR com migration por vez. Quem integrar por último remove/recria somente sua migration ainda não integrada/aplicada sobre a nova main, compondo ModelSnapshot. Migrations integradas/aplicadas e trabalho alheio são preservados.

As três instâncias gabriel-pc-linux, gabriel-pc-linux-2 e gabriel-pc-linux-3, label agendamentos-ci, foram comprovadas por atribuição de jobs: pós-merge #75 run 38893337730 no -2; CI #79 run 38895087617 com frontend no principal e verify no -3. Essa observação não comprova disponibilidade permanente. PC deve continuar acordado com Docker e runners em execução; desligar o Mac usado para conversar não afeta o desktop. Preservar gates/configuração, sem voltar ao executor hospedado bloqueado.

## Limites

CD automático somente **depois** da parada obrigatória; não iniciar agora. Parar antes de IA real, e-mail externo e QA global. CI padrão e testes proporcionais continuam obrigatórios. Não anunciar a parada enquanto houver trabalho obrigatório ou decisão indispensável pendente. Commits/branches em inglês; sem worktrees/reset/force-push/descarte. Nenhuma nova autorização de produção, custos, credenciais ou dados reais.

## Continuidade — autorização adicional de Gabriel em 15/10

1. Commit e push frequentes na própria branch após cada etapa funcional; PR draft pode existir desde o primeiro commit. Etapa funcional não dispensa CI/revisão final nem deve ser descrita como entrega completa.
2. Ao terminar cada turno, comentar na PR tocada: **“Estado: … / Feito: … / Próximo passo: … / Bloqueios: …”**. O bilhete informa SHA, evidência efetiva e gates pendentes, sem segredos ou promessa de acompanhamento automático.
3. Quando a janela de uso do Codex se esgotar, Claude pode integrar como reserva **somente** PR com CI verde na ponta atual e revisão explícita já registrada pelo orquestrador. Uma integração por vez, proteção `--match-head-commit` ou equivalente de SHA esperado, conferência atual de providers e CI pós-merge antes da seguinte. Comentar em cada PR **“integrado como reserva”** com SHA/evidências. Não aprovar contratos nem decidir produto. Essa exceção substitui a exclusividade anterior apenas nessa condição; não é licença para merge paralelo durante a execução ativa do Codex.
4. Ao renovar a janela, Codex lê bilhetes e comentários “integrado como reserva”, reconcilia main/pontas/providers/CI pela API e retoma do estado real. Revisão explícita recomendada: **“Revisado pelo orquestrador no SHA <sha>: aprovado para integração”**, sempre com gates ou ressalvas concretos. Mudança de SHA/base exige nova avaliação/CI; revisão de fonte antiga não aprova a nova automaticamente.

O integrador reserva conserva a parada antes de IA real, e-mail externo e QA global, CD somente após a parada e todos os limites próprios de produção. A exceção de integração não autoriza editar memória exclusiva do Codex.

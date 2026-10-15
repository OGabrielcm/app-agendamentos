# Revisão da fila documental preservada — 15/10/2026

**Estado:** leitura/revisão proporcional pelo orquestrador, sem integração nem implementação. Main consultada `574255d`; identidade candidata #64 `678ca09`; guarda raiz #76 `e64aab1`. Desktop/runner desligado segundo Gabriel; CI das novas pontas fica na fila para a tarde, sem dispensa de gates. Fontes antigas verdes ou bloqueadas por franquia não aprovam composições novas.

## Fontes reconciliadas

| Fila | Fonte publicada lida | Resultado e próximo passo |
| --- | --- | --- |
| #58 produtor F1 | `949f9c244435899436565b09186ac4728311fa24` | Inventário factual mantém 20 colunas/11 FKs Restrict e limites de leitura. Integrar composição documental após #64 e contratos, preservando o texto como observação datada e qualificando o estado da identidade resultante |
| #60 correção/devolução | `a9adb69e40eed36bfb4eb2cf4f6e40d98a00e8b1` | Continua proposta. A versão corrigida descendente está na #61; motivo/auditoria de correção e devolução só após retorno real já são aprovados. Não reabrir essas perguntas nem habilitar escrita |
| #61 preparação F2/F1 | `2d815f28a03ef8a9fa8bb776be875b9a866d5446` | Conserva F1 v0.2 e F2 v0.2 históricas. Reconciliar as antigas perguntas F2 com as decisões de 14/10 e o contrato pessoal atual; elas não bloqueiam novamente a primeira despesa pessoal. Recorrência, contexto empresarial futuro e F1 correção/devolução permanecem fora do recorte |
| #63 matriz temporal | `639665dd3c2bb596dd3779b51f36a9826c8f33c0` | Prova/matriz datada; não amplia whitelist. Após #64, registrar o SHA integrado real e qualificar os antigos estados readonly, sem inventar raízes ou fatos de auditoria |
| #59 inventário F1 | `6f0af8540e38d2a134edb30fee5ea3c6e02a000b` | Composição de aplicação posterior: manter seed Merged/participantes/helper serializável junto dos cenários F1, schema pessoal 3 e contadores F1. Exige PostgreSQL/jornadas/CI novos; não fica aprovada por esta revisão documental |

As reviews/comentários das #58/#60/#61/#63 foram consultados novamente. A correção F1 v0.2 pertence à descendente #61; não copiar a versão v0.1 da #60 sobre ela. A integração continua uma PR por vez, conferindo head, reviews gerais/linhas, CI e pós-merge. Branches e propostas originais preservadas.

## Conferência factual do produtor F1

Na árvore candidata com identidade, três blobs ainda são exatamente os inventariados pela #58:

| Fonte de código | Blob SHA |
| --- | --- |
| ManualBookingReceipt.cs | `29fc7e532f6808f4b32f8d456e9eeb038c5fff32` |
| BookingFinancialSnapshot.cs | `e5e0441d49ab70c950815966c6893c05eecbab2f` |
| 20261007133522_AddManualBookingReceipts.cs | `b211242c42c486237f1da35a1d5c869dc0944c0a` |

Somente ManualBookingReceipts referencia diretamente o cliente no financeiro; BookingFinancialSnapshots usa BookingId. Unificação não reescreve CustomerId/CustomerName dos recebimentos, termos ou snapshots. ClientesGerir não concede leitura monetária. EF/Down/FKs não são promessa de impossibilidade de SQL administrativo. Esta conferência é leitura de fonte/hash, não execução PostgreSQL nova.

## Dependências e limites preservados

Prioridade de integração: guarda #76 → #64 → regras #72 que incorporam #65 → contratos corrigidos #73/#74/#75 → #58/#60/#61 documental → composição #59 e matriz #63. Os checks antigos das fontes anteriores continuam históricos; cada composição e pós-merge têm gate próprio. O usuário já autorizou merges/fechamentos justificados; a pendência é CI, sem nova autorização por PR.

Somente após contratos integrados e revisados avançam Dev01 M2/identidade, Dev02 F2 e Dev03 provas/consumidores. Administração segue planos/ciclos → funções/overrides → painel global, começando pelo inventário/contrato pertinente. Não criar ciclo pago fictício, provider/preço/cobrança por inferência; CanManageUsers já existente deve ser reutilizado.

Sem IA real, e-mail externo ou QA global. Produção manual, migrations/startup, custos, credenciais e dados reais mantêm limites próprios. Não consertar acesso Railway ou alterar Vercel/painéis por inferência desta revisão. Vercel conectado/main automático; guarda raiz preparada, ainda não aplicada na main. Railway source conectado com autodeploy indisponível por integração GitHub, Wait for CI ligado na captura mais recente.

## Verificação deste documento

Diff/coerência/fontes locais e validador documental da composição. Nenhum teste de aplicação novo foi executado para este registro; não atribuir evidência remota ao desktop desligado. Estado/síntese corrente em [PROGRESS](../../PROGRESS.md).

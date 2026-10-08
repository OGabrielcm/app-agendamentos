# Plano — demonstração local multicontexto

Base conferida: `600ee7db0a35594d0c8965af4144ae0ab9cea9fd`, branch `feat/gabriel-rodada-noturna`, árvore limpa. Continuidade N0.3/A3 do [roadmap](plano-rodada-noturna-2026-10-01.md), autorizada exclusivamente em QA local com dados fictícios. Nenhum comando `/plan`/`/go` instalado foi encontrado; esta sequência escrita precede o código.

## Massa e limites

Estender o bootstrap Windows existente com opção explícita `-Demo`. Reusar apenas as duas contas sintéticas já provisionadas: persona A (staff) dona Alfa/atendente Beta; persona B (provider) profissional Alfa/dona e profissional Beta. Beta exige proposta/aceite próprios do dono; horários Alfa 08–18/Beta18–20 no mesmo dia semanal evitam conflito de acordo. Atendente usa funções padrão do contrato, sem delegação nova ou alteração de permissões reais. Piloto continua administrativo e somente no banco QA novo, sem simular plano pago.

Cada empresa recebe cliente/catálogo/reserva distintos; particular da A existente permanece separado. Dados/nomes deixam claro que são fictícios. Não seedar IA, pagamento, ausência ou fechamento efetivo como entregues. Caixa local não é envio externo. Não criar contas externas ou instalar runtime.

## Aceite observável

| Critério | Prova |
| --- | --- |
| Destino isolado | Bootstrap aceita somente diretório novo abaixo de `work/qa`, cria/valida container/labels/ID/porta loopback próprios antes de migrations/seed. Verificador valida manifesto local, caminho sem reparse, repoHash/sessionId, processos/executáveis/starttime e porta do processo antes de autenticar. Sem conexão fornecida pelo usuário ou `.env`. |
| Identificação de teste | Manifesto declara `local-synthetic`, duas empresas/papéis/IDs/date e IA desligada. UI QA, somente com `-Demo`, mostra aviso de ambiente local/dados fictícios/IA desligada. Configuração normal de Vite/produção não recebe banner. |
| Papéis reais | API comprova vínculos aceitos, duas empresas com proprietários distintos, B profissional em ambas e A atendente Beta. Dono lê auditoria/prévia; membro recebe404. B sem gestão global recebe403 na auditoria operacional. |
| Isolamento | Clientes/catálogo/reserva Alfa consultados sob Beta (e inverso) retornam404; listagens legítimas mostram apenas seus recursos. Não usar GET empresa200 de membro como falha de isolamento. |
| Funcionalidades presentes | Agenda particular/empresarial, clientes, catálogo, vínculos, auditoria empresarial e prévia readonly; UI desktop/celular mostra empresas/contexto e banner. IA real/fechamento persistente/financeiro permanecem lacunas. |
| Reexecução segura | Bootstrap no mesmo diretório recusa antes de escrever; novo diretório cria outro banco isolado. Verificador/jornada podem repetir leituras e login sintético sem criar novos clientes/empresas/atendimentos. Conferir IDs/quantidades das entidades de demonstração. Login cria apenas sessões sintéticas. |
| Negativas da guarda | Manifesto externo, destino API não loopback, identidade de container divergente e sessão encerrada recusados antes de login/escrita. Não reparar ou ampliar permissões para contornar. |
| Encerramento | Stop existente confirma ownership e encerra somente API/Vite/PostgreSQL próprios; evidências preservadas. |

## Implementação e verificação

Arquivos previstos: `scripts/start-ui-qa.ps1` (opção/seed/manifesto), guarda readonly de sessão QA reutilizada pelos testes, `frontend/vite.qa.config.ts` (aviso exclusivo), spec real multicontexto/guardas e roteiro dedicado. Sem mudanças em API, auth, modelo/migrations ou regras de produto. Review independente de script/isolamento/asserções pertinente ao risco.

Gates: parser PowerShell, TypeScript/Vite/Prettier afetados, execução bootstrap em sessão nova, verificador real antes da jornada, casos Chromium desktop/celular com API/PostgreSQL reais e negativas de identidade, recusa de reuso, nova verificação da massa sem duplicação, stop e recusa pós-stop. 222 PostgreSQL e ensaio v2 anteriores continuam válidos enquanto aplicação não mudar. Atualizar README/QA/roteiro/changelog/progresso/roadmap/vault afetados, conferir links e commitar localmente.

Contribui à preparação acadêmica e prova específica desses fluxos, sem declarar toda demo/defesa/AV2, UX ou roadmap concluídos. IA real exige autorização/runtime/modelo; financeiro/planos, retenção e contratos de fechamento permanecem decisões/recortes próprios. Sem push/PR/merge/deploy/produção/custos/mensagens externas.

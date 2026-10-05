# Revisão da jornada de empresa inativa — 05/10/2026

Na fonte financeira `842514f`, a CI `37381079610` aprovou backend e mocks, mas a jornada `companies.spec.ts` ainda esperava o texto antigo “Rascunho sem assinatura ativa”. A aplicação passou a exibir os direitos contextuais e “Empresa sem operação habilitada”.

O orquestrador reproduziu a falha com Chromium/API/PostgreSQL sintéticos e executou a jornada completa corrigida: **1/1 aprovado, zero skips/flaky/retries**. Somente a asserção obsoleta mudou; configuração de espaços, políticas, catálogo e convite mantém suas verificações. Produção, permissões, workflow e limite de autenticação não foram alterados por esta correção.

Evidências locais: `/tmp/orchestrator-finance-company-state-evidence/`, com resultados antes/depois, screenshot e diff. A composição com outras entregas e sua CI final exigem validação separada; o HOLD de migrations da #42 permanece.

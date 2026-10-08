Fonte histórica: [a92f7ff / docs/entrega-final.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/docs/entrega-final.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# Entrega final do MVP - 08/09/2026

**Registro histórico.** O MVP foi substituído pelo corte v2 autorizado em 28/09/2026; as rotas de agendamento citadas abaixo não pertencem ao código ativo. Ver [blueprint atual](../transicao-v1-v2/blueprint-cutover-v2.md).

As sete fases foram concluídas. Aplicação f245898, branch feat/gabriel-interface-entrega. O commit efe2d73 foi aprovado no [GitHub Actions](https://github.com/emmanuelulb/app-agendamentos/actions/runs/34271598080); suas diferenças posteriores à aplicação são operacionais/documentais. O fechamento seguinte altera somente Markdown, excluído do gatilho de CI.

## Publicação verificada

- Frontend: https://app-agendamentos-alpha.vercel.app
- API: https://api-production-ef992.up.railway.app/health/ready
- Railway API: deployment 939a8f92-486a-4f2b-823c-4121044080ed.
- Vercel: deployment dpl_mAaJLyU6AxYxMBW5TzU6y691UCdd.
- PostgreSQL 18.6 privado, com volume; migrations e conta inicial aplicadas.

## Evidências e verificação

135 testes backend aprovados (19 unitários, 116 integração); quatro regressões específicas adicionais de Location aprovadas. Seis testes de interface passaram duas vezes consecutivas sem retries; um ciclo adicional mediu criação/inativação/reativação/exclusão pela UI e banco. O consolidado possui 14 cenários aprovados, nove com verificação de persistência, nenhuma falha aberta.

Fluxo público: login, agendamento pela UI, conflito 409 sem duplicação, cancelamento liberando slot, prestador vendo somente sua agenda e escrita recusada com 403/zero registros. HTTPS/CSP/CORS foram medidos. O backup custom foi restaurado em PostgreSQL isolado: sete tabelas com contagens/checksums idênticos e duas constraints de exclusão presentes.

Backup SHA256: 76622bf8ad259eb4c6202168a06af6e9afb5bbca7631b968bfd6888cd1e113d1.

Relatório PDF de cinco páginas, JSON normalizado, descrição de QA, imagens e inventário foram entregues no diretório privado outputs/entrega-final da tarefa Codex. Credenciais e dump ficam separados e fora do Git. A versão entregue naquela data continha scripts de QA e publicação do protótipo; o código atual retirou `scripts/verify-published.mjs` e adaptou `scripts/start-ui-qa.py` para a v2. Procedimento atual em [operação](../../operacao/operacao.md).

## Limites e estado preservado

Chromium desktop e viewport móvel simulada; Safari, Firefox e aparelhos físicos não foram testados. Axe cobre as superfícies executadas, sem certificação global. Não houve teste de carga, alta disponibilidade ou auditoria externa de segurança.

Serviços publicados ativos. Banco/API/UI locais de QA mantidos para reprodução; container de restauração parado com dados preservados. Dados e contas QA identificados permanecem: catálogos do fluxo público final inativos e duas reservas canceladas; um cliente preliminar sem histórico continua ativo. A chave SSH operacional permanece registrada. Não foram enviados e-mails.

A branch foi entregue no remoto. main permanece sujeita ao fluxo normal de PR e revisão; nenhum merge automático foi realizado.

---
tags: [agenda, testes, qa]
atualizado_em: 2026-09-28
---
# Qualidade e testes

**Base publicada:** PR #18 e CI da `main` aprovadas. Smoke no domínio cobriu sessão existente, cliente/serviço/reserva particular, 409 de conflito, série, link do cliente, cancelamento, conclusão/falta, isolamento e remoção da v1. Escritas foram conferidas no PostgreSQL. Backup pré/pós-corte restaurado e inventário comparado.

**Piloto:** PR #19 aprovada e integrada; CI da ponta teve 11 testes unitários, 100 de integração/PostgreSQL, oito cenários de interface, build, formatação, modelo EF e restauração de backup. Caso completo local: ativação administrativa, convite, aceite, delegação/revogação, cadastro/atendimento e desativação sem perda de histórico. Jornada pública validada em Chromium: a API e a interface do piloto foram publicadas, a permissão delegada funcionou pela UI, e a desativação preservou reserva/vínculo. SQL confirmou assinatura inativa, auditoria idempotente e cancelamento. Backup pós-publicação restaurado; o teste físico em celular continua pendente.

Para novos recortes, testar no nível certo: regra pura em unidade, autorização e persistência por HTTP/PostgreSQL, experiência em navegador e falhas externas com fila/reenvio. Testar concorrência nas exclusões do banco, não só com mocks. Não repetir uma suíte aprovada sem mudança ou preocupação concreta; a CI da PR confirma a ponta final em ambiente limpo.

**Gestão empresarial publicada:** PR #21 passou na CI com build, formatação, migração sem divergência, 11 unitários, 104 testes de integração PostgreSQL e oito cenários de navegador. Os testes novos cobrem proposta/aceite do dono, tentativa de forjar papel, conflito particular, restrição por permissão, capacidade, convite/acordo/atendimento futuro e corrida entre ativar/criar espaço. A primeira repetição local de QA usou uma conta com acordo semanal anterior; o cenário agora lê acordos existentes e escolhe horário livre. No domínio público, a conta sintética completou a manutenção de espaços, configurações, aceite e reserva do próprio dono; reserva cancelada e piloto desativado. Backups pré/pós-publicação restaurados. A prova em aparelho físico segue pendente.

**Cadastro por convite publicado:** CI final da PR #23 passou com 11 unitários, 111 integrações PostgreSQL, nove jornadas de navegador, formatação/build e modelo EF sem diferenças. Cobertura inclui identidade pendente, hash e vínculo do link, revisão, senha única, aceite separado, proteção de contas existentes, revogação, renovação, conflito de espaço e concorrência. A revisão corrigiu a data do calendário após fuso, 401 tardio no logout e o QA que ultrapassava o limite real de login; o limite da API permaneceu. Migration 17→18 ensaiada em backup com 21 tabelas compartilhadas preservadas, depois confirmada no banco publicado. Jornada pública sintética, backup pós-publicação restaurado e monitor sem falhas. [Relatório](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-cadastro-pelo-convite.md).

**Limites de prova:** captura móvel do Chromium não é teste em aparelho físico. Solicitação de alerta do Mac não era prova de recebimento; Gabriel confirmou depois. Caixa de e-mail local não prova entrega real ao cliente. Modelo de IA simulado não comprova integração real.

Fontes: [CI](https://github.com/emmanuelulb/app-agendamentos/actions), [entrega v2](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-v2-interna.md), [PROGRESS](https://github.com/emmanuelulb/app-agendamentos/blob/main/PROGRESS.md).

---
tags: [agenda, estado]
atualizado_em: 2026-09-29
---
# Estado atual

**No ar:** a agenda contextual v2. O protótipo v1 e seu assistente foram retirados. A migração preservou contas, sessões, auditoria e dados contextuais; eliminou somente os dados fictícios do protótipo. [Entrega da base](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-v2-interna.md).

**Piloto empresarial publicado e verificado:** a PR #19 foi integrada à `main` em `5aefd41`. API, interface, migração, backup e jornada pública com duas contas QA foram aprovados. A ativação é manual, auditada e não representa pagamento.

**Gestão empresarial publicada e verificada:** PR #21 integrada em `a705e08`. O dono propõe e aceita sua própria atuação profissional; espaços e configurações são mantidos com permissões e proteção de compromissos. CI, jornada pública com conta sintética e backups pré/pós-publicação passaram. [Entrega e demonstração](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-gestao-empresarial.md).

**Decisões já tomadas:** merges autônomos permitidos somente neste repositório após revisão e verificações; sem serviços novos contratados, gasto pago de IA ou exclusão de dados reais. E-mails começam em caixa de testes local. A nova IA local deve resumir a agenda e explicar períodos livres, sem gravar atendimentos. O vault deve acompanhar o crescimento do projeto.

**Aceite humano:** Gabriel confirmou o alerta do Mac. Uso em aparelho físico ainda não foi confirmado, apesar da verificação automatizada de layout móvel.

**Cadastro por convite publicado e verificado:** PR #23 integrada em `681e9e5`. O dono gera link manual para pessoa sem conta; ela confere o acordo, define senha e aceita separadamente. CI, jornada pública sintética, migration 17→18 e backups pré/pós-publicação passaram. O e-mail não é verificado; `EmailConfirmed=false`. [Entrega e demonstração](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-cadastro-pelo-convite.md).

**Comunicação local publicada e verificada:** PR #25 integrada em `bb28b1f`. Confirmações, lembretes e avisos de alteração/cancelamento ficam em fila durável e caixa de testes autorizada. CI, migração 18→19 ensaiada e aplicada, jornada pública sintética, backup pós-publicação e monitor passaram. Nenhum e-mail sai do sistema. [Entrega](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-comunicacao-local.md).

**Em revisão, não publicado:** PR rascunho #27 inicia mudanças e resolução com proposta de novo horário e aceite/recusa do cliente pelo link. O original permanece confirmado até o aceite; a rota direta antiga agora responde 409 e a proposta gera aviso só na caixa local. 11 unitários, 130 integrações PostgreSQL, 11 jornadas de navegador e ensaio das migrations passaram localmente. Transferências, acordos, saídas, ausências e fechamento continuam abertos. [SDD](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/sdd-v2-propostas-atendimento.md).

**Próximo passo:** revisar/CI/publicar essa fatia depois de ensaio no backup, então fechar as demais mudanças; depois manutenção da agenda, financeiro, privacidade e IA local. Ver [[08 Roadmap]] e [estado detalhado](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/roadmap-execucao-v2.md).

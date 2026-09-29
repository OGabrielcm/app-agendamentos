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

**Em implementação, ainda não integrado/publicado:** `feature/local-notification-outbox` acrescenta fila durável e caixa de testes local para confirmação, lembretes e avisos de alteração/cancelamento. Nenhum e-mail sai do sistema. Testes de backend e jornada focada no navegador passaram; PR, migração ensaiada em backup e publicação ainda faltam. [Contrato](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/sdd-v2-comunicacao-local.md).

**Próximo passo:** fechar revisão e CI da comunicação, publicar após ensaio de backup; depois, mudanças e resolução de acordos/atendimentos. Ver [[08 Roadmap]] e [estado detalhado](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/roadmap-execucao-v2.md).

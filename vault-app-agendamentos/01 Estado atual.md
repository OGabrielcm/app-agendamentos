---
tags: [agenda, estado]
atualizado_em: 2026-09-28
---
# Estado atual

**No ar:** a agenda contextual v2. O protótipo v1 e seu assistente foram retirados. A migração preservou contas, sessões, auditoria e dados contextuais; eliminou somente os dados fictícios do protótipo. [Entrega da base](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-v2-interna.md).

**Piloto empresarial publicado e verificado:** a PR #19 foi integrada à `main` em `5aefd41`. API, interface, migração, backup e jornada pública com duas contas QA foram aprovados. A ativação é manual, auditada e não representa pagamento.

**Gestão empresarial publicada e verificada:** PR #21 integrada em `a705e08`. O dono propõe e aceita sua própria atuação profissional; espaços e configurações são mantidos com permissões e proteção de compromissos. CI, jornada pública com conta sintética e backups pré/pós-publicação passaram. [Entrega e demonstração](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-gestao-empresarial.md).

**Decisões já tomadas:** merges autônomos permitidos somente neste repositório após revisão e verificações; sem serviços novos contratados, gasto pago de IA ou exclusão de dados reais. E-mails começam em caixa de testes local. A nova IA local deve resumir a agenda e explicar períodos livres, sem gravar atendimentos. O vault deve acompanhar o crescimento do projeto.

**Aceite humano:** Gabriel confirmou o alerta do Mac. Uso em aparelho físico ainda não foi confirmado, apesar da verificação automatizada de layout móvel.

**Em revisão local, ainda não publicado:** cadastro pelo convite de pessoa sem conta. A branch `feature/invite-account-onboarding` liga conta pendente, acordo e link; revisão do acordo precede senha e aceite. Regressão completa local, navegador e ensaio da migration em cópia de backup passaram; CI e publicação faltam. [Contrato](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/sdd-v2-cadastro-pelo-convite.md).

**Próximo passo:** concluir verificação e revisão desse cadastro; depois, comunicação em caixa local. Ver [[08 Roadmap]] e [estado detalhado](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/roadmap-execucao-v2.md).

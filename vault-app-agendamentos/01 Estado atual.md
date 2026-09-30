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

**Primeira fatia de mudanças publicada:** PR #27 integrada em `07e4298`. A equipe propõe outro horário e o cliente aceita/recusa pelo link; o original segue confirmado até o aceite. A rota direta antiga responde 409 e a proposta gera aviso só na caixa local. CI, migrações 19→21, smoke público, backup pós-corte e monitor recuperado passaram. [Entrega](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-propostas-atendimento.md).

**Transferência publicada e verificada:** PR #29 integrada em `7fad2e3`. A equipe pode propor profissional/espaço de destino na mesma empresa; o cliente compara e aceita pelo link, preservando ID, origem histórica, preço e duração. Trocar profissional exige catálogo centralizado e `AgendaGerir`; espaço do mesmo profissional respeita o acordo. CI aprovou 11 unitários, 133 integrações e 12 jornadas de navegador. Migração 21→22 ensaiada no backup final e aplicada; smoke público com SQL, backup pós-publicação e monitor passaram. [Entrega](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/entrega-transferencia-atendimento.md).

**Escala integrada, ainda não publicada:** PR #31 em `main c4f7328`. A proposta de nova escala semanal preserva o acordo anterior até aceite e resolução explícita de reservas incompatíveis; termos financeiros e saída seguem futuros. CI aprovou 11 unitários, 138 integrações e 13 jornadas. Backup final restaurado e ensaiado 22→23, mas o Railway recusou o upload (`Deploys have been paused temporarily`) antes de aplicar a migration. API anterior recuperada como `463de0e5`; Vercel continua `dpl_A5o8…`, banco com 22 migrations e monitor sem pendências. [Checkpoint e retomada](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/publicacao-acordo-horarios-pendente.md).

**Saída do vínculo em revisão, não integrada nem publicada:** `feature/company-membership-exit` registra pedido/data, exige decisão do dono e bloqueia novas reservas a partir da data aprovada sem cancelar as existentes. Gabriel confirmou a conclusão automática pelo worker na data ou depois, apenas com todos os atendimentos afetados explicitamente resolvidos (ADR-47). Atendimento `Agendado` a partir da saída continua pendente mesmo após seu horário; proposta pendente não basta, e transferência aceita para destino compatível resolve. Pedido sem resposta por sete dias não encerra vínculo. Termos financeiros permanecem manuais/futuros. A rodada local de 29/09 aprovou 11 unitários e 150 integrações; regressão de navegador, ensaio em backup e CI ainda estão em verificação. Correções/merge após revisão autorizados; publicação fora desta rodada. [Contrato da branch em revisão](https://github.com/emmanuelulb/app-agendamentos/blob/feature/company-membership-exit/docs/sdd-v2-saida-vinculo.md).

**Próximo passo desta rodada:** concluir verificações/revisão da saída e integrar a PR autorizada. Publicação permanece separada: a escala aguarda Railway aceitar deploys, sem interromper a API enquanto a pausa persistir. Depois seguem ausência e fechamento, manutenção da agenda, financeiro, privacidade e IA local. O pacote “Mudanças e resolução” ainda está aberto. Ver [[08 Roadmap]] e [estado detalhado](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/roadmap-execucao-v2.md).

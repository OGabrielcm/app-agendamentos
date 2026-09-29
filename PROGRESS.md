# Progresso do app-agendamentos

> Estado corrente em 28/09/2026: a PR #18 foi integrada e a base v2 `5614a97` está publicada para teste interno. O corte, os backups e o monitor foram verificados; Gabriel confirmou o alerta do Mac. A confirmação em aparelho físico ainda está pendente. O piloto empresarial foi integrado e publicado em 5aefd41, com smoke público e backup verificados. A gestão empresarial foi integrada na PR #21 e publicada em `a705e08`; detalhes da publicação estão em `docs/entrega-gestao-empresarial.md`. O cadastro por convite empresarial foi integrado na PR #23 e publicado em `681e9e5`; ver `docs/entrega-cadastro-pelo-convite.md`. Os registros anteriores permanecem históricos.

Estado histórico em 24/09/2026: o MVP funcional e a descoberta v2 aprovada estavam na `main` pelos PRs #1 e #2. A implementação v2 ainda estava em revisões empilhadas (#3–#16), com [revisão única de integração à `main` (PR #17)](https://github.com/emmanuelulb/app-agendamentos/pull/17) em rascunho. A [CI da ponta da cadeia](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35951936971) passou; nenhum recurso v2 havia sido publicado. O plano era [plano-implementacao-v2.md](docs/plano-implementacao-v2.md) e a estratégia de branches está na [revisão de integração](docs/revisao-integracao-v2.md). O histórico abaixo não deve ser lido como estado atual da branch.

Estado em 08/09/2026: **sete fases concluídas**. Gabriel autorizou a continuidade até a entrega e o envio à branch remota. O [registro anterior ao fechamento](PROGRESS-historico-2026-09-08.md) foi preservado como histórico, não como estado atual.

| Fase | Resultado | Evidência |
|---|---|---|
| 1 - Contratos | Concluída | ADR, SDD e matriz de aceite; commit 8169672 |
| 2 - Base | Concluída | docs/fase-2-validacao.md; commit 6da25d9 |
| 3 - Acesso e cadastros | Concluída | docs/fase-3-validacao.md; commit 93b6e07 |
| 4 - Agendamento | Concluída | docs/fase-4-validacao.md; commit 23c24d4 |
| 5 - Interface | Concluída | React/Vite, seis testes UI em duas passagens e ciclo adicional UI10 |
| 6 - Validação | Concluída | 135 testes backend, 14 cenários finais aprovados e CI verde |
| 7 - Publicação | Concluída | Vercel/Railway, smoke HTTPS e backup restaurado com inventário idêntico |

Aplicação publicada: f245898. CI aprovado em efe2d73, sem diferença de código de aplicação em relação ao publicado. A atualização final seguinte altera somente documentação. [Entrega e limites](docs/entrega-final.md).

Nenhuma fase obrigatória permanece aberta. Evoluções fora do MVP e eventual merge em main dependem de novo trabalho/revisão. Credenciais, backup e evidências privadas não foram versionados.

## Evolução E1–E5 — iniciada em 08/09/2026

Objetivo persistente ativo. Branch feat/gabriel-evolucao-ia, derivada da entrega 7457fa1. Plano autorizado em docs/plano-evolucao.md. Limite de consumo pago de IA: zero, confirmado por Gabriel.

- E1: implementação em andamento; modelo real ainda não configurado. Nenhuma chamada paga autorizada.
- E2–E5: pendentes.
- Próxima prova: contrato do assistente, integração com formulário e testes de interpretação/consulta sem gravação.

- E1: contrato/transporte passou em 25 testes focados; avaliação real 11/20 na primeira passagem e 18/20 na segunda, ambas ainda insuficientes nos casos críticos. Terceira passagem em andamento.
- Ambiente local evolution: API 127.0.0.1:57236, UI 127.0.0.1:57237, PostgreSQL isolado; Ollama 0.33.0, qwen3:4b em loopback com cloud desabilitada.
- E2: contrato documentado; entidades aditivas preparadas, ainda sem migration/aplicação. Não reconstruir/reiniciar API com esse modelo até gerar e aplicar migration; API de QA atual continua no assembly E1 já carregado.

- E1: avaliação real aprovada no critério (19/20 e 5/5 intenções restritas); fluxo UI/API/SQL passou duas vezes consecutivas sem retries. Evidências em work/qa/evolution-20260908-1958. Revisão e commit da etapa em fechamento.

- E1 concluída localmente e commitada em 56854a9; ainda não enviada ao remoto nesta rodada.
- E2: migration aditiva aplicada apenas no QA local; 176 testes backend aprovados (37 unitários +139 integração), incluindo sessões e conflitos reais no COMMIT. UI em validação.
- Corrida de gestores corrigida; mesma falha reproduzida no UnitOfWork compartilhado por teste nativo e corrigida sem remover a proteção Serializable. Evidências antes/depois em TestResults/evolution.
- Testes antigos reconciliados: CORS agora permite cookies somente à origem exata; teste de rollback roda em banco descartável próprio e considera todas as migrations posteriores.

- E2 validada localmente: 176 testes backend, fluxo de contas duas passagens finais sem retries, regressão original de seis testes aprovada. Cookie/proxy publicado será confirmado em E5. Nenhum serviço pago contratado; convites compartilhados manualmente pelo gestor.

- E2 commit c434375; testes locais e regressão básica aprovados.
- E3 implementada: semana e histórico paginado, 182 testes backend aprovados; UI em fechamento das passagens finais.
- E4: Gabriel confirmou execução no Mac, sem novos serviços; backup diário, retenção7dias, checagem15min, condicionado a computador conectado. Biblioteca de backup com snapshot consistente foi restaurada em QA:16tabelas e2constraints conferidas.

- E3 validada localmente: 182 testes backend e duas passagens UI finais (e3-ui-final3/4), com histórico, escopo, filtros, calendário acessível e rolagem.

- E3 commit22dd484. E4 em validação: LaunchAgent instalado, primeiro ciclo automático concluiu backup verificado de produção. Auditoria e painel preparados; recebimento da notificação de teste ainda não confirmado pelo usuário.

- E4: 187 testes backend aprovados (37+150); painel e auditoria passaram em UI. Monitor nativo do Mac ativo, backup de produção restaurado, sem chamadas pagas de IA. Migração operacional somente aditiva. Validação final E5 em andamento.

## Entrega técnica publicada — 09/09/2026

E1–E4 implementadas; E5 técnica verificada e publicada. Aplicação 2424497, verificação 86bbaf2, CI 34305490266 aprovado. Detalhes em docs/entrega-evolucao.md. Permanecem pendentes confirmação/adiamento do uso humano/celular e confirmação do alerta no Mac. Objetivo não foi marcado concluído sem essas respostas.

## Renomeação Entities → Models — 09/09/2026

Solicitação de Gabriel: pasta e namespace renomeados para `Models`, com referências no backend, testes, snapshot e metadados de migrations atualizadas. Diff C# verificado como substituição exclusiva de namespace; operações de migrations, schema e regras preservados. Baseline da branch 4a19d29: 15 testes SchemaTests aprovados; após a troca: 37 unitários + 150 integração aprovados, incluindo os mesmos 15 testes e HasPendingModelChanges=false. `dotnet format --verify-no-changes --no-restore` e `git diff --check` aprovados. Evidências locais: TestResults/rename-models (TRX final de integração; resultado unitário no log da execução).

## Pendência documental para a próxima alteração de código — 18/09/2026

Gabriel pediu que a próxima implementação/refatoração, neste chat ou em outro, inclua a organização documental discutida. Orientação persistida em `AGENTS.md`: consolidar entrada para agentes, criar `CHANGELOG.md`, incorporar checklist pré-commit e tornar setup, troubleshooting e variáveis de ambiente localizáveis. Reutilizar os documentos existentes, sem inventar histórico nem expor segredos. Pendência ainda não executada integralmente; concluir junto da próxima mudança de código autorizada e registrar aqui. Neste registro: apenas documentação, links locais conferidos e `git diff --check` aprovado.

## Descoberta de produto — regras de negócio v2

🟢 **Descoberta v2 aprovada em 23/09/2026.** Decisões consolidadas em `docs/regras-negocio-v2.md`; impacto no código e sequência de implementação em `docs/revisao-final-regras-v2.md`; critérios iniciais em `docs/criterios-aceite-v2-fundacao.md`. A documentação foi integrada à `main` no PR #1. Esta branch combina a implementação avançada com aquelas decisões; o próximo passo é verificar essa integração, definir a `main` com código por PR e então reconciliar os contratos da primeira etapa.

## Fundação v2 — recorte 1A em desenvolvimento, 23/09/2026

- `main` definida como base funcional com regras aprovadas: PR #2 integrado; CI da `main` passou. Branches antigas de trabalho incorporadas foram removidas do remoto; `staging` foi mantida como área compartilhada.
- Auditoria e blueprint de transição: [plano](docs/plano-implementacao-v2.md), [PRD v2](PRD-v2.md), [SDD 1A](docs/sdd-v2-fundacao.md) e ADR-22. Divergências com o MVP estão em [revisão final](docs/revisao-final-regras-v2.md).
- Em implementação na branch: modelo e migração aditiva de empresas, espaços, vínculos, permissões e `EmpresaId` opcional na auditoria; API de configuração de empresa em rascunho; testes de isolamento, limite, delegação e revogação. Isso não entrega ainda a agenda por contexto nem convites.
- Interface mínima de configuração de empresas e espaços adicionada, com teste de navegação/criação no conjunto de UI. Ela não afirma que a agenda v2 está ativa.
- Organização documental pedida em `AGENTS.md` incluída junto desta alteração: entrada consolidada, [CHANGELOG.md](CHANGELOG.md), checklist pré-commit e índice de documentação/instalação/problemas/ambiente no [README.md](README.md). Conferir os links e os testes antes de marcar o recorte como concluído.
- Evidência verificada: solução compilou em Release sem avisos e 37 testes unitários passaram localmente; modelo EF sem divergência e SQL aditivo inspecionado. A [CI final da PR #3](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35921110924) passou com SDK 10.0.400, testes de integração em PostgreSQL, migração, formatação, build da interface e jornada de UI. Nenhuma migração foi aplicada à base publicada. A PR permanece aberta para revisão; os critérios F01–F18 completos dependem dos recortes seguintes.

---

**Ao concluir cada task:** marcar o estado, registrar evidência verificável e commitar. O histórico das fases 0–2 está em `PROGRESS-historico-2026-09-08.md`.

## Primeiro recorte 1B — clientes por contexto, 23/09/2026

- Branch `feat/gabriel-v2-contextos` parte do commit final da PR #3 e mantém a fundação 1A intacta para revisão. Este recorte não foi integrado à `main` nem publicado.
- `ClientesContextuais` separa atuação particular e empresa com restrição de banco; não há atribuição automática dos cadastros do MVP. API e tela **Atuação v2** usam contexto explícito, e clientes v2 não entram na agenda antiga. Regras e limites em [SDD 1B](docs/sdd-v2-clientes-contextuais.md) e ADR-23.
- Evidência final do recorte: solução e interface compilaram em Release; 37 testes unitários locais passaram. A [CI da PR #4](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35924988871) passou com formatação, testes HTTP/PostgreSQL, modelo/migração e navegação de interface, incluindo o isolamento dos clientes. Nenhuma migração foi aplicada à base publicada. Serviços e reservas contextuais seguem para recortes posteriores de 1B.

## Segundo recorte 1B — serviços por contexto, 23/09/2026

- Branch `feat/gabriel-v2-servicos` empilhada sobre `feat/gabriel-v2-contextos`, sem integrar a `main` nem publicar.
- Catálogo novo separado por atuação particular e empresa; modelo empresarial centralizado ou por profissional, `CatalogoGerir` delegável e auditado. API/tela v2 consultam somente o contexto autorizado; a agenda antiga continua usando `Servicos` sem acesso aos novos serviços. Regras e limites em [SDD 1B serviços](docs/sdd-v2-servicos-contextuais.md) e ADR-24.
- Migração `AddContextServices` adiciona tabela e modo de catálogo com padrão centralizado, sem atribuir serviços antigos a uma empresa. Build e 37 testes unitários locais passaram; modelo EF não tem mudanças pendentes e SQL foi inspecionado. A [CI da PR #5](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35927640552) passou em formatação, build, testes HTTP/PostgreSQL, verificação de migração e navegação real. Nenhuma migração foi aplicada à base publicada; a PR permanece aberta para revisão.

## Terceiro recorte 1B — agenda particular contextual, 23/09/2026

- Branch `feat/gabriel-v2-agenda` empilhada sobre `feat/gabriel-v2-servicos`, sem integrar à `main` nem publicar.
- Modelo e migração aditivos de `AgendamentosContextuais` e `ConfiguracoesAgendaParticular`: dono pessoal/empresa explícito, snapshot de serviço, horário UTC, exclusões GiST por profissional e espaço, configuração individual do prazo de cancelamento sem mudar a tabela de usuários. Rotas deste recorte operam apenas na atuação particular. Regras e limites em [SDD 1B agenda](docs/sdd-v2-agenda-particular.md) e ADR-25.
- Implementados: criação, consulta, remarcação, cancelamento, conclusão/falta explícitas e limite gratuito de 30 no mês do atendimento. Contas ainda ligadas ao prestador do MVP são bloqueadas para nova marcação v2 até reconciliação. Testes de integração cobrem isolamento, snapshot, conflito de profissional/espaço, cota, transição e configuração. A [CI final de código da PR #6](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35931003438) passou com PostgreSQL, migração, formatação, 37 testes unitários, 167 testes de integração e navegação da interface existente. Nenhuma migração foi aplicada à base publicada; agendamento empresarial, comunicação e UI v2 permanecem pendentes.

## Primeiro recorte da fase 2 — convites e períodos contratados, 23/09/2026

- Branch `feat/gabriel-v2-convites` empilhada sobre a agenda contextual da PR #6, sem integração à `main` nem publicação.
- API autenticada de convites para contas existentes: proposta semanal por espaço, validade de sete dias, reserva da cadeira enquanto pendente, aceite com revalidação de agenda, recusa e revogação. Após aceite, os períodos bloqueiam marcações particulares. O banco associa o vínculo ao convite aceito. [SDD do recorte](docs/sdd-v2-convites-horarios.md) e ADR-26 detalham as regras e limites.
- E-mail, cadastro pelo convite, termos financeiros, alterações do acordo, desligamento, interface e agendamento empresarial continuam pendentes. Build e 37 testes unitários passaram localmente. O CI da [PR #7](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35933265555) passou com formatação, testes HTTP/PostgreSQL, migração e navegação da interface. Nenhuma migração foi aplicada à base publicada.

## Segundo recorte da fase 2 — agenda empresarial, 23/09/2026

- Branch `feat/gabriel-v2-agenda-empresa` empilhada sobre `feat/gabriel-v2-convites`, sem integração à `main` nem publicação. [SDD da agenda empresarial](docs/sdd-v2-agenda-empresa.md) e ADR-27 descrevem o alcance.
- API empresarial usa cliente/serviço do próprio contexto, profissional e espaço com vínculo ativo, período semanal aceito e assinatura ativa para novas marcações. Visibilidade completa é delegada por função; profissional sem ela só vê e opera os próprios atendimentos. Preço/duração são congelados e a auditoria registra criação, transição e exceção de cliente simultâneo.
- Migração `AddCompanyBookings` adiciona configurações do prazo de cancelamento e da exceção D1, além de exclusão GiST do cliente empresarial padrão. As exclusões de profissional/espaço existentes seguem aplicadas à tabela contextual compartilhada. Testes de integração cobrem escopo, contrato, calendário e conflitos; sua execução PostgreSQL ocorreu na CI porque este host não possui Docker ativo.
- Verificações: solução Release local compilada sem avisos e 37 testes unitários passaram. A [CI final da PR #8](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35935682521) passou nas duas execuções, com formatação, 37 testes unitários, 173 testes de integração/PostgreSQL, modelo EF sem mudanças pendentes e jornada da interface existente. Ainda faltam UI empresarial, e-mails, propostas ao cliente e reconciliação da agenda do MVP; nenhuma migração foi aplicada à base publicada.

## Primeiro recorte de leitura da fase 3 — calendário v2, 23/09/2026

- Branch `feat/gabriel-v2-agenda-ui` empilhada sobre a PR #8, sem integração à `main` nem publicação. [SDD do calendário](docs/sdd-v2-calendario.md) e ADR-28 descrevem o escopo.
- API pessoal agregada reúne os próprios atendimentos particulares e empresariais ainda acessíveis e os períodos do acordo vigente; a saída da empresa remove essa visão pessoal sem apagar o histórico empresarial. A resposta empresarial inclui nomes de profissional e espaço para a interface. A nova página oferece calendário de dia/semana por atuação; páginas v2 não dependem da agenda legada ao abrir.
- Testes acrescentados para agregação particular/empresarial, isolamento de outra conta, retirada após encerramento do vínculo e navegação v2 sem dependência da agenda antiga. Build Release local da solução e build TypeScript/Vite passaram. A [CI final de código da PR #9](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35937846997) passou com formatação, 37 testes unitários, 173 testes de integração/PostgreSQL, migração sem divergência e navegação real da interface. A tela é somente de leitura e ainda não envia comunicação ao cliente; nenhuma migração foi aplicada à base publicada.

## Segundo recorte da fase 3 — operação particular inicial, 24/09/2026

- Branch `feat/gabriel-v2-agenda-actions` empilhada sobre o calendário v2, sem integração à `main` nem publicação. [SDD da operação particular](docs/sdd-v2-operacao-particular.md) e ADR-29 definem o alcance.
- Interface de criação com cliente/serviço particular ativo, data/hora e prévia de duração/preço; registro de conclusão ou falta após confirmação. A API de agenda particular continua validando conflitos, períodos contratados e cota. Remarcação, cancelamento, e-mail e fluxo empresarial na interface aguardam recortes posteriores.
- Build local da interface e formatação dos arquivos alterados passaram. A [CI final de código da PR #10](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35939286761) passou com navegação real da criação e registro de falta, 37 testes unitários, 173 testes de integração/PostgreSQL e modelo EF sem divergência. Nenhuma migração foi aplicada à base publicada.

## Terceiro recorte da fase 3 — opções de agenda empresarial, 24/09/2026

- Branch `feat/gabriel-v2-opcoes-agenda-empresa` empilhada sobre a operação particular, sem integração à `main` nem publicação. [SDD das opções empresariais](docs/sdd-v2-opcoes-agenda-empresa.md) e ADR-30 definem o escopo.
- Consulta API por data expõe apenas profissionais ativos e períodos aceitos do vínculo atual, com visibilidade conforme `AgendaGerir` ou a própria identidade. Retorna se a assinatura permite criar, mas não promete vaga livre: a escrita revalida tudo. Nenhuma migração nova.
- Build Release local passou sem avisos, assim como 37 testes unitários. Os testes HTTP/PostgreSQL, a formatação no SDK da CI e a navegação existente passaram na [CI da PR #11](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35940732469). A interface de marcação empresarial é o próximo recorte; nenhuma migração foi aplicada à base publicada.

## Quarto recorte da fase 3 — marcação empresarial na interface, 24/09/2026

- Branch `feat/gabriel-v2-marcacao-empresa` empilhada sobre a consulta de opções, sem integração à `main` nem publicação. [SDD da marcação empresarial](docs/sdd-v2-marcacao-empresa.md) e ADR-31 descrevem o comportamento.
- Formulário empresarial no Calendário v2 escolhe cliente, serviço, profissional, espaço/período e horário dentro do acordo; a API confirma disponibilidade. Exceção de cliente simultâneo exige política favorável e confirmação específica após conflito. Não há migração nova.
- Builds locais do backend e do frontend passaram, sem avisos no backend. O teste de navegação da marcação empresarial, os testes HTTP/PostgreSQL, a formatação e os demais cenários passaram na [CI da PR #12](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35942185393). Comunicação ao cliente, recorrência, cobrança e ponte com o MVP continuam como trabalhos posteriores. Nenhuma migração foi aplicada à base publicada.

## Quinto recorte da fase 3 — resultado empresarial, 24/09/2026

- Branch `feat/gabriel-v2-resultado-empresa` empilhada sobre a marcação empresarial, sem integração à `main` nem publicação. [SDD do resultado empresarial](docs/sdd-v2-resultado-empresa.md) e ADR-32 definem o alcance.
- `canManage` orienta por atendimento a ação no calendário da empresa; leitura completa isolada não concede escrita. A visão pessoal unificada permite registrar conclusão ou falta nos próprios atendimentos empresariais. Um componente de confirmação atende aos dois contextos, mantendo pagamento separado.
- Builds locais do backend e frontend passaram, sem avisos no backend. A [CI de código da PR #13](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35943471144) passou com testes HTTP/PostgreSQL, navegação da ação empresarial, formatação e verificação do modelo EF. Nenhuma migração nova ou aplicação à base publicada.

## Sexto recorte da fase 3 — série particular, 24/09/2026

- Branch `feat/gabriel-v2-recorrencia` empilhada sobre o resultado empresarial, sem integração à `main` nem publicação. [SDD da série particular](docs/sdd-v2-recorrencia-particular.md) e ADR-33 definem o escopo.
- Prévia e gravação integral de 1–120 ocorrências particulares escolhidas; frequências semanal, vários dias por semana, duas semanas, quinze dias corridos e mensal na interface. A pessoa revisa conflitos/cota, ajusta ou retira ocorrências e confirma se escolher menos que a quantidade original. Cada atendimento recebe identificação da série; migração aditiva `AddBookingSeries` preserva os antigos.
- Build Release local da solução passou sem avisos; build da interface passou. A [CI final da PR #14](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35946218566) passou com 37 testes unitários, 176 testes de integração/PostgreSQL, navegação da interface, formatação e modelo EF sem divergência. Comunicação, edição de sequência, série empresarial e reconciliação da agenda legada continuam posteriores. Nenhuma migração foi aplicada à base publicada.

## Sétimo recorte da fase 3 — série empresarial, 24/09/2026

- Branch `feat/gabriel-v2-recorrencia-empresa` empilhada sobre a série particular, sem integração à `main` nem publicação. [SDD da série empresarial](docs/sdd-v2-recorrencia-empresa.md) e ADR-34 definem o alcance.
- Prévia de 1–120 datas com verificação de vínculo, profissional, espaço, cliente e período contratado em cada ocorrência; confirmação de simultaneidade individual se a política da empresa permitir. Criação em transação revalida e grava todas ou nenhuma. A interface oferece revisão, ajuste e retirada de datas e confirmação explícita da quantidade menor.
- Build Release local da solução e build da interface passaram. A [CI final de código da PR #15](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35948481970) passou nas duas execuções com formatação, navegação, 37 testes unitários, 178 testes de integração/PostgreSQL e modelo EF sem divergência. Não há migração nova; comunicação ao cliente, edição da sequência e reconciliação legada seguem pendentes.

## Primeiro recorte da fase 4 — link do cliente, 24/09/2026

- Branch `feat/gabriel-v2-link-cliente` empilhada sobre a série empresarial, sem integração à `main` nem publicação. A revisão de arquitetura da fase 3, o alcance e os limites estão no [SDD do link](docs/sdd-v2-link-cliente.md) e ADR-35.
- API em revisão: token individual aleatório armazenado como hash, emissão somente por quem pode operar o atendimento, consulta pública mínima e cancelamento com mensagem opcional antes do início. A migração `AddCustomerBookingLinks` adiciona hash, origem e mensagem sem alterar registros anteriores. O calendário mostra cancelamento do cliente; a página sem conta e o botão de compartilhamento manual estão na interface.
- Evidência local: solução Release sem avisos, 37 testes unitários, build TypeScript/Vite, formatação dos arquivos alterados, modelo EF sem divergência e teste isolado de navegação em navegador real passaram. A [CI da PR #16](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35951597026) passou nas duas execuções com 37 testes unitários, 180 de integração/PostgreSQL, 13 cenários de navegação aprovados e um cenário de IA previamente ignorado; formatação e modelo EF também passaram. E-mail automático, lembretes, central de avisos e propostas de troca continuam para os próximos recortes. Nenhuma migração foi aplicada à base publicada.

## Revisão das branches v2 para integração — 24/09/2026

- Revisão da PR #17 retomada: dois testes de corrida repetidos 20 vezes sem falhas. Criação de espaços passou a traduzir deadlock `40P01` em 409 `CONCORRENCIA_REPETIR`; teste HTTP/PostgreSQL injeta o erro no commit e verifica ausência de gravação. Falhas intermitentes anteriores continuam sem causa comprovada; revisão de autorização/migração e publicação permanecem separadas. Após a alteração, 37 testes unitários e 184 de integração passaram; formatação aprovada. Ensaio com backup verificado em banco descartável preservou 16 tabelas de dados legados, aplicou nove migrations v2 e foi idempotente. Evidências privadas em `work/v2-review-20260924/`.
- Investigação da intermitência: o log de erros internos passa a incluir tipo de exceção e SQLSTATE, sem mensagem nem dados pessoais. Teste HTTP/PostgreSQL injeta `55P03` e confere 500 genérico, diagnóstico restrito e nenhuma escrita persistida. A causa dos antigos 500 continua desconhecida; o próximo evento terá informação segura para distinguir código do banco de falha da aplicação. Após a mudança, 37 testes unitários, 185 de integração e a formatação dos arquivos alterados passaram.
- Coleta de diagnóstico seguro conectada aos dois testes de corrida: em falha, a asserção inclui tipo e SQLSTATE sem mensagem da exceção. Três testes focados passaram, incluindo injeção controlada de `55P03`; os dois testes de corrida passaram em mais 20 repetições locais com diagnóstico ativo. Nenhuma causa das falhas anteriores foi presumida.
- Revisão de convites: a transação serializável ainda deixava deadlock `40P01` como erro interno. A tradução para 409 foi adicionada; teste HTTP/PostgreSQL injeta o erro no commit, verifica ausência de convite/períodos e mantém a corrida real entre propostas para a mesma sala. A causa das intermitências antigas de agendamento/espaço ainda não foi comprovada.
- Na suíte completa, a corrida legada de agendamento com prestador falhou uma vez com `Prepared=0` antes do SaveChanges. A versão anterior do teste não capturava respostas; o teste foi instrumentado para registrar status/corpo HTTP e tipo/SQLSTATE seguro. Quatro cenários focados passaram. A primeira suíte completa falhou também em 22 testes da classe `BookingTests` por timeout de conexão na inicialização do PostgreSQL; isso demonstra pressão do ambiente de teste, sem provar a causa da falha isolada anterior. As classes de integração foram serializadas, preservando `Task.WhenAll` dentro dos cenários. Duas passagens completas passaram depois: 37 testes unitários e 186 de integração em cada, com formatação aprovada. A execução sequencial aumentou a duração da integração de cerca de 1 minuto para 1 minuto e 39 segundos / 2 minutos e 52 segundos neste Mac.
- Revisão de permissão e catálogo: três operações serializáveis restantes (`SetPermission`, `SetCatalogMode` e criação de serviço empresarial) agora traduzem deadlock `40P01` em 409. Três testes HTTP/PostgreSQL injetam o erro no commit e verificam que o estado anterior permanece; cinco testes focados, incluindo fluxos existentes, passaram. Após o ajuste, 37 testes unitários, 189 de integração e a formatação passaram.

- Revisão de permissões: revogar `ClientesGerir` de um atendente agora impede também o POST de novos clientes na empresa, sem retirar a criação do proprietário nem do profissional. Teste HTTP/PostgreSQL cobre antes, durante e depois da revogação. Build Release sem avisos, 37 testes unitários e formatação passaram localmente; a [CI da #17](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35958722484) passou nas duas execuções com 37 testes unitários, 183 de integração/PostgreSQL, modelo EF e interface.
- Revisão de concorrência: as agendas particular e empresarial v2 agora convertem deadlock detectado pelo PostgreSQL em 409 `CONCORRENCIA_REPETIR`, além da falha de serialização já tratada. Teste HTTP/PostgreSQL novo injeta deadlock no commit e verifica resposta 409 sem reserva persistida. Build Release sem avisos, 37 testes unitários e formatação dos arquivos alterados passaram localmente; a [CI da #17](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35956939726) passou com 37 testes unitários, 182 de integração/PostgreSQL, modelo EF e interface, nas duas execuções. Uma execução anterior do teste de corrida particular retornou 500 sem expor o SQLSTATE; a repetição passou. A causa daquela ocorrência continua não identificada, portanto esta correção não é apresentada como resolução comprovada da intermitência.
- Na [CI documental da #17](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35957274252), o teste concorrente de criação de espaços falhou uma vez porque nenhuma requisição retornou 201; a repetição passou. A causa não foi isolada. Os dois testes de corrida (espaço e agenda particular) passaram a exibir status e corpo das duas respostas se falharem, sem mudar as condições de aceite, para permitir diagnóstico da próxima ocorrência.
- A revisão de autorização identificou que um profissional não via clientes dos próprios atendimentos quando outra pessoa havia criado o cadastro. A leitura empresarial agora inclui esses clientes, mantém restritos os cadastros sem relação com sua agenda e preserva o acesso a cadastros que ele criou antes da primeira marcação. Teste HTTP/PostgreSQL de regressão foi acrescentado. Build Release sem avisos, formatação e 37 testes unitários passaram localmente; a [CI da #17](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35955625009) validou 181 testes de integração/PostgreSQL após repetição de uma falha intermitente no teste de corrida particular, além de 37 testes unitários e navegação.
- Na revisão da #17, foi corrigida a revogação individual de funções padrão do atendente: a API agora combina padrão do papel e exceções explícitas, e a lista de vínculos mostra o acesso efetivo. A função delegável `EspacosGerir` passa a valer na criação de espaços. Migração `AddMembershipPermissionOverrides` acrescenta `Permitida = true` às concessões existentes, sem removê-las; teste HTTP/PostgreSQL de regressão verifica revogação, restauração e gestão delegada. Build Release sem avisos, 37 testes unitários e verificação do modelo EF passaram localmente. Como este host não dispõe de Docker, a [CI da correção](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35954756712) executou os testes com PostgreSQL: 181 de integração, 37 unitários, formatação, modelo EF e navegação passaram. Nenhuma migração foi aplicada à base publicada; a PR ainda aguarda revisão de código.
- `main` permanece no MVP e nos contratos aprovados; `staging` não foi alterada. A [PR #17](https://github.com/emmanuelulb/app-agendamentos/pull/17) reúne a cadeia linear #3–#16 numa comparação única com `main`, preservando os diffs menores para revisão. [Estratégia e limites](docs/revisao-integracao-v2.md).
- A [CI de código da PR #17](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35952396089) passou com frontend e backend; a [verificação do inventário documental](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35952733772) também passou. As oito migrações v2 foram inspecionadas no método `Up` sem remoção, renomeação ou alteração de coluna existente; testes de esquema, atualização a partir do legado e concorrência passaram na integração. O gate de revisão antes do merge e a publicação separada permanecem pendentes.

## Revisão focada de autorização — 24/09/2026

Controladores v2 e serviços de empresa, cadastro, agenda, calendário e link do cliente foram conferidos quanto ao escopo do usuário/empresa. Sete testes HTTP/PostgreSQL focados passaram para isolamento particular/empresa/legado, profissional e link individual; nenhum acesso cruzado foi confirmado no recorte. Detalhes e limites em `docs/revisao-integracao-v2.md`. Naquele ponto, a revisão completa e a decisão de merge continuavam pendentes; ver a rodada Astra abaixo.

## Revisão Astra da PR #17 — 24/09/2026

Executado o prompt autorizado a partir da ponta `4aea516`, contra `main` em `1d93d4a`, no worktree `app-agendamentos-v2-review-20260924`. Revisados autorização, contextos, convites, agendas/séries, links públicos, navegação e migrations. Foram reproduzidos e corrigidos cancelamento/conclusão que sobrescreviam uma remarcação concorrente, período nulo de convite que retornava 500 e Sair inacessível em janela de 1280×720. Links anteriores são invalidados quando o horário efetivamente muda; atualização no mesmo horário os preserva.

- Gates locais: build e publish Release sem avisos, formatação, 37 testes unitários, 193 de integração/PostgreSQL, seis regressões focadas, modelo EF sem diferença pendente, build/frontend e 14 cenários de navegação aprovados. Um teste de IA real continua ignorado; não é alegado como aprovado. A nova regressão de menu passou duas vezes consecutivas.
- Corridas históricas: mais cinco repetições por cenário passaram, somadas a 40 anteriores conferidas em TRX. A causa das duas falhas antigas não foi reproduzida; testes novos de remarcação cobrem defeitos distintos. Detalhes, mitigação, risco residual e evidência necessária na próxima ocorrência constam na revisão.
- Ensaio em cópia do backup verificado: 17→27 tabelas, histórico EF 5→15 (nove migrations v2 com DDL e uma somente de metadados), 16 tabelas de dados legados preservadas em suas colunas preexistentes, reaplicação idempotente. Container descartável removido, produção intocada.
- Documentação: `CHANGELOG.md`, `DESIGN.md`, `ARCHITECTURE.md`, `docs/api.md`, `docs/sdd-v2-link-cliente.md`, esta continuidade e revisão consolidada atualizados. README e AGENTS não exigiram mudança nesta rodada. Nenhum vault Obsidian foi identificado; nota sugerida, se houver vault: `Projetos/app-agendamentos/Revisao-PR17.md`.
- Evidências e ambientes de QA permanecem ignorados pelo Git em `work/astra-review-20260924` e `work/ui-qa-astra-review`. O preview anterior de Gabriel foi preservado. Não houve contratação, IA paga, deploy, migração real ou merge. Próximo passo: enviar a ponta corrigida, confirmar CI e obter autorização explícita de Gabriel para o merge do código, conforme a trava do prompt. Classificação de legado e ativação v2 continuam separadas.

## Inventário mínimo para reconciliação — 24/09/2026

Leitura do último backup verificado, sem dados pessoais: 3 contas, 3 clientes, 3 prestadores, 4 serviços e 4 agendamentos legados. A origem real/sintética de cada registro não foi presumida. `docs/revisao-integracao-v2.md` registra a decisão pendente antes de qualquer ativação da v2 na base publicada. Nenhum dado foi alterado.

## Correção do roteiro de publicação — 24/09/2026

`docs/operacao.md` e `README.md` foram reconciliados com o roteamento `/api` da Vercel e com a sessão HttpOnly/Secure já implementada. O guia antigo indicava API separada no navegador e afirmava que cookies não eram usados, o que contrariava `frontend/vercel.json`, `frontend/src/api.ts` e `docs/contas-e-sessoes.md`. O roteiro agora distingue a publicação histórica do MVP da evolução E1–E4 e bloqueia uso automático do procedimento para a v2. Nenhum código, configuração hospedada ou dado publicado foi alterado.

Correção da preparação do QA após o primeiro CI da revisão: backend aprovado; frontend retornou 429 no login do UI09 porque o teste isolado novo acrescentava uma autenticação dentro da janela de um minuto. As asserções de menu/logout foram movidas integralmente para o UI06, reutilizando sua sessão; nenhum limite ou verificação foi relaxado, nenhum retry foi adicionado. O UI06 consolidado passou duas vezes; a suíte completa seguinte aprovou os 13 cenários executáveis, com um de IA ignorado. São 14 cenários no total, mantendo a mesma cobertura adicionada.

## Corte total do protótipo v1 — 28/09/2026

Gabriel confirmou que os dados de domínio antigos eram fictícios e autorizou retirar integralmente o protótipo v1, sem copiar linhas para a v2. Também autorizou eliminar o assistente antigo porque sua finalidade futura será outra. A decisão está no ADR-36 e no [blueprint](docs/blueprint-cutover-v2.md); a branch isolada é `refactor/retire-legacy-v1`, a partir de `016444f` da `main`.

- API/interface: controladores, serviços, repositório, tipos e páginas do protótipo retirados. A v2 é a entrada principal; contas, sessões, auditoria e operação foram preservadas. Claims globais de papel/prestador saíram, enquanto gestão de contas continua independente das funções por empresa. Assistente antigo removido; uma nova função de IA v2 depende da decisão de produto ainda solicitada.
- Migration `RetireLegacyPrototype`: SQL revisado remove só cinco tabelas antigas e `AspNetUsers.Papel/PrestadorId`, mantendo as tabelas contextuais e de identidade. Dois testes de esquema e dois de migração com registros sintéticos passaram em PostgreSQL descartável; EF informa ausência de drift.
- Ensaio no último backup verificado: 17 → 22 tabelas, histórico de 5 → 16 migrations, valores das colunas compartilhadas das 11 tabelas antigas preservados, cinco tabelas fictícias removidas e segunda aplicação idempotente. Arquivo privado: `work/cutover/migration-rehearsal.json`; produção não foi escrita.
- Backend: build Release sem avisos; suíte final completa com 11 testes unitários e 93 de integração/PostgreSQL aprovados, incluindo oito métodos antigos com resposta 404. Modelo EF sem mudanças pendentes e formatação sem diferença. CI da PR ainda precisa confirmar em ambiente limpo.
- Interface: build e formatação passaram. QA isolado `v2-cutover` criou atendimento particular, empresa sinteticamente ativa apenas nesse banco, vínculo e atendimento empresarial. A suíte final completa de navegador aprovou os sete cenários, incluindo as duas escritas, isolamento, sessões, operação e remoção das rotas antigas. CI da PR ainda precisa confirmar o conjunto final.
- Uma corrida de carregamento do fuso substituía a data escolhida antes da resposta da API. A data do usuário agora prevalece; o cenário de navegador segura a resposta do fuso para comprovar esse caso. Nenhuma reserva real foi alterada.
- Antes de publicar: revisar PR/CI, adaptar qualquer configuração de Railway `preDeploy` ainda ativa no serviço, fazer backup atual e janela de manutenção, migrar/validar com a API antiga parada e só então liberar interface/API v2. A decisão de ativação empresarial e a nova utilidade da IA continuam aguardando Gabriel. Nenhum merge ou deploy automático nesta rodada.

## Correções da revisão da PR #18 — 28/09/2026

Gabriel aceitou corrigir os três achados e bloquear explicitamente Down. A verificação de backup agora exige as constraints correspondentes ao histórico EF restaurado; o comando avulso reutiliza o snapshot consistente do monitor. O ensaio cria seu diretório de saída. `RetireLegacyPrototype.Down` lança erro antes de DDL; o Up e as migrations históricas não mudaram. ADR-37 registra a decisão.

A regressão nova de backup exercita migrations reais em PostgreSQL descartável para v1, coexistência e v2, além de rejeitar snapshot íntegro sem proteção obrigatória; foi incorporada ao CI. Durante sua execução, a prontidão por socket reconheceu o servidor temporário do entrypoint: a espera agora exige TCP, conforme registrado no KNOWLEDGE. O backup pré-corte verificado e o ensaio em uma raiz limpa já passaram nas reproduções corrigidas. Build Release sem avisos, 11 testes unitários e 95 de integração passaram, incluindo recusa de Down para a migration anterior e para zero sem alterar histórico/schema. Regressão de backup aprovada nos três esquemas e na rejeição de proteção ausente; reprodução final do ensaio em pasta limpa aprovada. SQL Up byte a byte idêntico ao anterior, modelo EF e formatação aprovados. CI da nova ponta ainda precisa confirmar o conjunto em ambiente limpo. Não houve alteração de produção, merge, nova IA ou ativação de empresa.

## Publicação v2 e início do piloto — 28/09/2026

- Publicada a base main5614a97: API Railway `d7217b4c-307c-4864-a086-397157f5019e`; interface Vercel `dpl_BeesTF6pLrDsdi9jeNo7cdEWaQP1`. Domínio canônico e bundle conferidos. API antiga foi parada antes do backup final e migration; preDeploy temporário retirado após sucesso.
- Backup final restaurado e ensaiado. Comparação direta da base após corte preservou valores das 11 tabelas compartilhadas; cinco tabelas v1 ausentes, 16 migrations e três exclusões contextuais. Backup pós-corte restaurado: 22 tabelas, três exclusões.
- Smoke publicado com UI/API/SQL: sessão anterior preservada, cadastros/reserva, conflito, série, cancelamento/link, conclusão/falta e isolamento passaram. Dois registros exclusivamente QA foram datados no passado como pré-condição de resultado; não alterados atendimentos reais. Capturas desktop/móvel conferidas.
- Checkout original atualizado por fast-forward para main5614a97; monitor reinstalado no mesmo caminho, sem perder histórico/configuração. Ciclo automático sem falhas e alerta confirmado por Gabriel após reenvio. Uso em aparelho físico permanece pendente, sem impedir a publicação técnica ou o piloto autorizado.
- Piloto: coluna separada de assinatura, CLI auditada e idempotente, política de acesso central, nomes de pessoas/espaços nos DTOs e UI de convites/permissões. Build, formatação/modelo EF e 11 unitários +100 integração aprovados; jornada do piloto aprovada, incluindo delegação de espaço pela UI e recusa após revogação; suíte de oito cenários teve sete aprovações e uma asserção antiga ambígua (texto repetido na lista e no seletor), corrigida para consultar o item da lista. Os dois cenários afetados passaram na repetição. CI ainda deve confirmar a ponta final. Migração aditiva ainda somente em QA. Detalhes em docs/sdd-v2-piloto-empresarial.md.

- Fechamento local do piloto: 100 integrações e 11 unitários aprovados; após o ajuste final do DTO de permissão de espaços, 14 testes afetados passaram. A jornada UI foi reexecutada e aprovou concessão/uso pela interface e revogação, criação e preservação de atendimento após desativação. Os dois cenários de empresa afetados passaram; a CI confirmará os oito juntos. Backup/restauração passou também no esquema do piloto. Capturas finais de convites/permissões conferidas; alinhamento dos controles corrigido. Diagramas da base publicada atualizados e copiados a Downloads, sem apresentar o piloto como publicado.

## Piloto publicado e vault iniciado — 28/09/2026

- PR #19 integrada em `5aefd41`; CI da main aprovada. API Railway `ef4a0d3a-7292-457d-ac15-f99a8d7492bf` e frontend Vercel `dpl_BCxddwS2fWSqubnTgi1XTFXJsQsL` publicados. Migração aditiva 16→17 ensaiada no backup anterior; comando temporário de preDeploy removido.
- Jornada pública aprovada com empresa e usuários QA: ativação idempotente por CLI, convite/aceite, permissão de espaço pela interface e recusa após revogação, cadastros e reserva, desativação mantendo vínculo/atendimento e cancelamento autorizado. SQL confirmou assinatura falsa, piloto falso ao final, capacidade cinco, um evento de cada transição, vínculo ativo e reserva cancelada. Backup pós-piloto restaurado; monitor concluiu sem falhas.
- Gabriel pediu atualizar o vault Obsidian à medida que o projeto crescer. Criado `vault-app-agendamentos/` na PR #20, já integrada à `main`; AGENTS obriga leitura na retomada e atualização relevante antes de commits. O vault resume fatos e aponta para PRD/ADR/arquitetura como fontes normativas. O recorte de gestão empresarial em desenvolvimento continua sem merge/publicação.

## Gestão empresarial publicada — 28/09/2026

- Branch `feature/company-owner-and-spaces`, baseada em `main37aa115`: endpoint de proposta profissional do próprio proprietário, aceite explícito pelo fluxo existente, manutenção de espaços com proteção de capacidade/compromissos e telas de catálogo/política da agenda. Sem migration nem mudança em dados publicados.
- Build backend/frontend e formatação passaram; 11 unitários, 104 integrações PostgreSQL e oito cenários de navegador passaram no QA local isolado e na CI da PR #21. Os cenários novos cobrem autoatribuição, conflito pessoal, espaços comprometidos, corrida pela capacidade e configuração pela interface. A execução repetida revelou que a conta QA já possuía um acordo semanal; o teste agora consulta os acordos e escolhe período livre.
- PR #21 integrada em `a705e08`. API Railway `ecd8de18-aca1-49f3-a8a5-98bc591c9414` e interface Vercel `dpl_EqaoYdeaH3779jmDWrNiC92YdHFF` publicadas no domínio atual. Jornada pública com conta sintética validou proposta/aceite do dono, configurações, reserva e cancelamento. Piloto da empresa QA ficou desativado; assinatura nunca foi ativada. Backups pré/pós-publicação restaurados e monitor sem falhas. Ver [entrega](docs/entrega-gestao-empresarial.md).
- Contratos em `docs/sdd-v2-gestao-empresa.md` e `docs/api.md`; contexto correspondente atualizado em `vault-app-agendamentos/`. Próximo pacote: cadastro pelo convite, com revisão de segurança antes da implementação.

## Cadastro pelo convite — revisão local iniciada em 28/09/2026

- Branch `feature/invite-account-onboarding` baseada na `main e450353`. Contrato em `docs/sdd-v2-cadastro-pelo-convite.md` e ADR-41: criar identidade pendente, convite e link vinculado na mesma transação; revisar acordo antes da senha, entrar e aceitar separadamente. E-mail de conta ativa ou pendente de outro fluxo não recebe link capaz de trocar senha. Compartilhamento manual, sem envio de e-mail.
- Migration aditiva `AddCompanyOnboardingLinks` acrescenta `AccountLinks.CompanyInvitationId` anulável e FK restritiva; não foi aplicada na base publicada. O `Down` é bloqueado para não perder o vínculo de autorização. API e interface passaram em seis testes focados HTTP/PostgreSQL, 11 unitários, 110 integrações e nove jornadas de navegador; cinco testes focados de schema passaram após bloquear a reversão. O modelo EF não tem divergência. Ensaio em cópia restaurada do backup preservou valores das 21 tabelas compartilhadas, manteve 22 tabelas, aplicou 17→18 migrations e confirmou reaplicação idempotente, sem alterar produção. Revisão/CI, publicação e QA no domínio ainda faltam.
- Vault atualizado como estado de revisão, sem link real, senha, token ou dado de cliente. Próximo passo: regressão consolidada, revisão de segurança e fechamento da PR.
- Primeira CI da PR #23: backend aprovado; interface identificou na virada UTC/Fortaleza a seleção da mesma data inicial sendo substituída após o carregamento do fuso, afetando duas jornadas, e uma resposta 401 tardia sobrescrevendo a mensagem de logout. `ContextCalendarPage` marca a data ao receber foco; `App` dá precedência ao logout intencional. Três cenários afetados passaram no QA local, incluindo regressão controlada de 401 atrasado. A CI da ponta corrigida ainda precisa passar antes de merge/publicação.
- Segunda CI da PR #23: backend e oito jornadas de interface aprovados; o fluxo do piloto ainda expôs substituição da data no runner Linux. O calendário agora marca também eventos de entrada e consulta a escolha do usuário no momento de aplicar a atualização tardia do fuso. O teste empresarial confere data de referência e data do formulário antes de selecionar profissional. Os dois cenários de agenda afetados passaram localmente; nova CI é obrigatória.
- Terceira CI da PR #23: backend e oito jornadas de interface aprovados, inclusive o piloto e ambas as datas. O nono cenário de login recebeu 429 porque a suíte sequencial ultrapassou o limite real de tentativas por IP. O teste agora respeita o `Retry-After` e repete somente essa tentativa segura; o limite do produto permanece igual. A sequência 20×401 seguida de 429 foi reproduzida somente no QA isolado, e a jornada afetada passou após a espera informada pela API. Ainda falta CI verde da ponta para merge/publicação.

## Cadastro pelo convite publicado — 28/09/2026

- Quarta CI da PR #23 aprovada: 11 unitários, 111 integrações PostgreSQL, nove jornadas de interface, build, formatação e modelo EF. Merge em `681e9e5`; a árvore da branch era idêntica à do merge.
- Backup pré-publicação `agenda-20260929T004400Z-9a8e6c43.tar` restaurado; migration 17→18 ensaiada nessa cópia com 21 tabelas compartilhadas preservadas e reaplicação idempotente. API Railway `2ef24a49-b197-40c2-a785-bcd4ea194582` ficou saudável com instância anterior removida; preDeploy temporário executou a migration e foi retirado. Interface Vercel `dpl_F4WYZti4c4e45Bmh9fThorFE3UkD` ficou pronta no domínio atual.
- Jornada pública sintética aprovada para link novo/reemitido, rejeição do anterior, revisão, senha, login e aceite. SQL agregado confirmou 18 migrations, vínculo aceito/conta ativada ainda sem e-mail confirmado e empresa QA em rascunho sem assinatura/piloto. Backup pós-publicação `agenda-20260929T005117Z-0e358d09.tar` restaurado; 22 tabelas, três exclusões e monitor sem falhas. Detalhes e limite do e-mail manual em [entrega](docs/entrega-cadastro-pelo-convite.md).
- O vault foi atualizado com estado publicado e próximo pacote. Comunicação começa em caixa de testes local, sem afirmar envio real nem titularidade verificada do e-mail. A IA local de resumo de agenda permanece no roadmap.

## Comunicação em caixa de testes local — 29/09/2026

- Branch `feature/local-notification-outbox`, ainda sem PR/merge/publicação: fila durável de confirmação, série, lembretes 24h/1h, remarcação e cancelamento; captura local transacional com três tentativas e pendências; leitura/reenvio/correção por atuação e permissão. Nenhum e-mail é enviado. Migration `AddLocalCommunicationOutbox` é aditiva e bloqueia `Down`; ADR-42, SDD, contratos HTTP, arquitetura e vault foram reconciliados.
- Revisão detectou corrida entre atualização de endereço e captura: atualizações de cliente agora respondem 409 se a versão da mensagem mudou, sem fingir sucesso. Teste HTTP/PostgreSQL confirma que alteração de e-mail preserva destinatário da mensagem já capturada e atualiza só as pendentes. O teste antigo de reversão do cadastro foi apontado diretamente para sua migration, porque o novo `Down` bloqueado seria alcançado primeiro.
- Evidência local: modelo EF sem diferença, formatação .NET, build e Prettier da interface aprovados; 11 unitários e 119 integrações PostgreSQL aprovados antes do último ajuste. Depois dele, 12 integrações afetadas passaram. Dez jornadas de navegador passaram no QA local isolado, inclusive a caixa de comunicação. Uma tentativa focada falhou na inicialização do container auxiliar do Testcontainers; Docker estava acessível e a repetição passou. A CI da ponta final ainda deve validar o conjunto em ambiente limpo.
- Ensaio da migration 18→19 no backup verificado `agenda-20260929T005117Z-0e358d09.tar`: 21 tabelas compartilhadas preservadas por comparação de valores, 22→24 tabelas, seis checks da fila presentes e segunda aplicação idempotente. PostgreSQL descartável removido; produção não foi modificada. Evidência privada: `work/release-communication-20260929/migration-rehearsal.json`.
- Próximo passo: revisão final do diff, PR e CI; depois publicação controlada, smoke no domínio e backup pós-publicação restaurado. O pacote continua aberto e não satisfaz a definição de pronto publicada.

## Comunicação local publicada — 29/09/2026

- PR #25 passou na CI com backend, PostgreSQL, formatação, modelo EF e dez jornadas de navegador; merge em `bb28b1f`. O checkout operacional avançou por fast-forward limpo. Backup fresco `agendamentos-20260929T021639Z-28ee577c.tar` foi restaurado e a migration 18→19 ensaiada nessa cópia: 21 tabelas compartilhadas preservadas, 22→24 tabelas e seis checks da fila, sem escrita em produção.
- API antiga parada sem remover serviço/banco; preDeploy temporário aplicou a migration na nova imagem e foi retirado após o sucesso. API Railway `d795d38e-55ec-48f2-8d86-fbee19307429` saudável; leitura agregada confirmou 19 migrations, duas tabelas novas e seis checks. Interface Vercel `dpl_5orwkL6HeiX9ynZZaC5TvKvfbgD5` pronta e promovida ao domínio canônico. Nenhum e-mail foi enviado.
- Smoke no domínio com conta sintética confirmou menu/aviso local, criação de reserva, confirmação capturada, cancelamento capturado e lembretes interrompidos. A primeira tentativa perdeu a janela do teste porque o Mac hibernou por bateria baixa de 23:33:51 a 00:00:08; no banco, o aviso foi capturado em 29 segundos. Repetição com energia AC passou em 54 segundos. Backup pós-publicação `agendamentos-20260929T035917Z-4bd08762.tar` restaurado: 24 tabelas e três exclusões contextuais. Monitor reinstalado no mesmo caminho, primeiro ciclo com interface/API saudáveis e zero pendências.
- [Relatório de entrega](docs/entrega-comunicacao-local.md) separa prova automática, limites e validação humana. Próximo pacote: mudanças e resolução; envio real, retenção e IA local seguem próprios recortes do roadmap.

## Propostas de horário com aceite — primeira fatia local em 29/09/2026

- Branch `feature/customer-booking-proposals`, baseada na `main 54d7a56`, ainda sem PR/merge/publicação. Atendimento original permanece agendado; `BookingChangeProposal` segura alternativa por até 24h e antes do atendimento mais próximo. Cliente aceita/recusa pelo link individual; equipe revoga; worker expira. Índice único e três exclusões GiST protegem propostas, enquanto reservas comuns e propostas consultam a outra tabela sob transação serializável. Aceite revalida contexto, acordo, cota e disponibilidade, altera o mesmo atendimento e invalida o link anterior. A migration é aditiva com `Down` bloqueado; só foi aplicada ao banco descartável de QA.
- Testes focados HTTP/PostgreSQL cobriram particular, empresa, piloto inativo, recusa, expiração, revogação, cancelamento pelo cliente, disputa entre reserva e proposta e entre aceite e revogação. Suíte local completa: 11 unitários e 129 integrações aprovados; modelo EF sem mudanças pendentes. Build da interface/Prettier e 11 jornadas de navegador passaram, inclusive criação na agenda e aceite na página do cliente. O primeiro navegador QA escolheu um horário coberto por acordo empresarial e recebeu corretamente `HORARIO_CONTRATADO`; a jornada agora consulta agenda unificada e blocos antes de selecionar a alternativa. Ensaio no último backup verificado: 19→20 migrations, 23 tabelas compartilhadas preservadas, 24→25 tabelas, três exclusões da proposta e segunda execução idempotente. Produção intocada; evidência privada em `work/release-proposals-20260929/migration-rehearsal.json`.
- Ainda aberto para a definição de pronto do pacote: revisar/CI/PR, ensaio em backup e publicação desta fatia; reconciliar a rota antiga de remarcação direta com a exigência de aceite, incluir o aviso da proposta na comunicação local e implementar transferência, acordo, saída, ausência e fechamento. Não apresentar a primeira fatia como pacote completo nem como versão publicada. Contrato em [SDD](docs/sdd-v2-propostas-atendimento.md) e decisão em ADR-43.

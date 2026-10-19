# Instruções para agentes neste repositório

## Entrada e precedência

Ao iniciar/retomar neste projeto, leia [PROGRESS](PROGRESS.md), [CLAUDE](CLAUDE.md), o [índice documental](docs/README.md), os contratos aplicáveis e os padrões por tipo de tarefa em [padroes/INDEX](padroes/INDEX.md). Preserve trabalho e decisões; não reinicie etapas concluídas.

A instrução vigente do usuário prevalece. Histórico conserva autorização, repositório e escopo originais, sem permissão geral. Consuma contratos publicados: proposta não é regra aprovada; código, produto e evidência têm papéis distintos.

## Ritmo de entrega — decisão de 17/10/2026

[ADR-72](ADR.md#adr-72--ritmo-de-entrega-proporcional-ao-risco) prevalece sobre trechos conflitantes dos documentos anteriores:

- Contrato somente para concorrência, financeiro, permissões, schema destrutivo ou privacidade. Tela, texto e ajuste pequeno seguem direto ao código, com PR e testes proporcionais.
- Uma versão por contrato: corrigir a revisão na mesma PR e no mesmo arquivo; não criar outro arquivo de versão. Preservar fontes históricas já publicadas.
- Aprovação vale pela PR: merge da main sem conflito exige novo CI verde, sem nova revisão; alteração funcional/conflito exige revisão do delta. Merge usa SHA esperado.
- Documentação nos marcos: PROGRESS, vault, ADR e catálogo ao fim de cada frente, sem atualização mecânica em toda PR. Comentários de PR curtos, com evidências e próximo passo.
- Codex revisa e integra PRs de risco nas categorias acima, inclusive contratos desses assuntos. Claude revisa e integra baixo risco: docs, UI sem permissão/dinheiro, testes e CI, preservando gates, com CI verde na ponta atual e `--match-head-commit` ou proteção equivalente pela API. Coordenar uma integração por vez e conferir pós-merge.
- Depois da parada: pastas em janela sem PRs abertas; depois UI/UX por feature. IA real, e-mail externo, QA global, CD e produção conservam seus gates.

## Autorização vigente e limites

Gabriel autorizou o orquestrador a revisar, corrigir, integrar e fechar justificadamente PRs de **OGabrielcm/app-agendamentos**. A divisão de risco de 17/10 rege Codex/Claude; Dev01/02/03 externos preservam suas frentes. [Plano](docs/planejamento/orquestracao-cloud-2026-10-05.md).

- Trabalhar em branch própria e compor mudanças concorrentes sem sobrescrever trabalho dos Devs. Nesta sessão, não criar worktree, não usar reset/force-push e não trocar, apagar ou alterar branches alheias.
- Commits em **inglês**, conforme autorização vigente; orientações antigas de idioma em `padroes/git.md` não prevalecem sobre ela.
- Não adicionar comentários novos no código nem dependências de produção sem aprovação. A organização documental não autoriza alteração de aplicação, schema ou dependências.
- Não executar publicação, migration/startup manual de produção, alteração de credenciais, contratação, aumento de plano, consumo de IA paga ou eliminação de dados reais sem autorização própria. Decisões indispensáveis de produto/custo continuam pendentes de decisão; avance nas partes independentes.
- Não registrar segredos, tokens, dumps, dados reais de clientes, links individuais ou capturas privadas em Git, logs, relatórios ou vault. Manifestos QA e credenciais permanecem locais e privados.
- Conferir efeitos de acionamento dos provedores antes de integrar mudança que possa publicar. CI/merge não comprovam versão ou schema de produção; inspeção histórica não prova ausência/pausa atual de deploy.

Autorizações antigas de outros repositórios e HOLDs históricos não ampliam este escopo. [Histórico](docs/historico/continuidade/2026-10-08/AGENTS.md).

## Continuidade e integrador reserva — decisão de 15/10/2026

Commit/push por etapa funcional; draft pode existir desde o primeiro commit. Ao encerrar, bilhete curto na PR: “Estado: … / Feito: … / Próximo passo: … / Bloqueios: …”. Registrar aprovação e gates na PR. Para risco, Claude só integra como reserva com janela Codex esgotada, revisão já registrada, CI verde na ponta, SHA esperado, conferência de providers e pós-merge, uma por vez; comentar “integrado como reserva”. Não aprova contratos nem decide produto. Baixo risco segue a divisão de 17/10 sem exigir esgotamento. Na retomada, reconciliar bilhetes e API; sem integração paralela ou ampliação dos limites de produção. [Coordenação](docs/planejamento/coordenacao-codex-claude-2026-10-15.md).

## Consulta, delegação e encerramento

Consultar o [protocolo](docs/planejamento/protocolo-revisao-cloud-2026-10-05.md) ao retomar, depender de outra frente e publicar. Conferir main, ponta, comentários, reviews e CI. Aprovação acompanha a PR: merge da main sem conflitos exige novo CI verde, sem nova revisão; mudança funcional ou resolução de conflito exige avaliação proporcional do delta. Comentários não retomam chats nem alteram instruções já carregadas.

Paralelizar só escopos independentes/exclusivos, preservar Dev01/02/03 externos e reutilizar auxiliares. Gabriel definiu Luna/Max nos Devs/auxiliares (`gpt-6-luna`, `max`, quando configurável); orquestrador prefere XHigh. Isso prevalece sobre tabelas antigas, sem comprovar runtime não exposto. Registrar somente configuração verificável. Relatar evidências e pendências, sem prometer monitoramento fora da execução.

## Gates de comportamento e autorização

- **Concorrência no banco:** alterações em constraints contextuais `EXCLUDE USING gist` (ADR-25/27) exigem PostgreSQL e disputa real. Não substituir validação do banco por prévia ou UI.
- **ContextBooking:** criação/cancelamento reconciliam cota, vínculo, espaço, cliente e status no serviço do contexto. Preservar leituras, invalidação e transação serializável; reconhecer SQLSTATE em toda a cadeia de exceções do provider.
- **Autenticação e direitos:** preservar usuário único, JWT/sessão, `CanManageUsers` global e funções do vínculo consultadas no servidor. Não deduzir permissão atual de propriedade histórica, ActorId ou papel apenas na interface.
- **Auditoria e financeiro:** consumir os contratos específicos. Saída/reentrada e raiz temporal não permitem atribuir fatos antigos ao participante atual; fatos novos não entram automaticamente na whitelist. Ausência de registro, dívida desconhecida ou assinatura encerrada não comprovam saldo zero.
- Mudanças em concorrência, criação/cancelamento contextual ou autenticação/permissões passam pelo gate `/code-review` ou `/security-review` antes de fechar; constraints/auth exigem também avaliação de segurança conforme o risco.
- Verificar comportamento no motor real e comparar com o baseline. Não suprimir erros, afrouxar assertions ou inventar evidência para aprovar. Registrar comandos/resultados e limites na PR e consolidar em PROGRESS ao fim da frente, conforme [verificação](padroes/verificacao.md).

Usar o manifesto local de `dotnet-ef` e `--configuration Release`; no EF, `-c` seleciona DbContext. Alteração somente documental exige diff, links, coerência e preservação das fontes; não repetir testes de aplicação sem motivo. O gate padrão de CI continua aplicável às mudanças que o exigem.

Comunicação começa em caixa de testes local; não habilitar envio real por inferência. A IA local deve resumir a agenda e explicar períodos livres somente a partir dos dados autorizados, sem alterar atendimentos. Corte/recuperação do protótipo seguem [blueprint v2](docs/historico/transicao-v1-v2/blueprint-cutover-v2.md), decisões aprovadas e ensaio operacional; preservar contas e dados reais.

## Documentação e memória

[PRD v2](PRD-v2.md) e [regras aprovadas](docs/produto/regras-negocio-v2.md) definem produto; os SDDs/contratos delimitam cada fatia. [ARCHITECTURE](ARCHITECTURE.md) descreve o sistema implementado, [DESIGN](DESIGN.md) concentra os tokens visuais. [ADR](ADR.md) e [KNOWLEDGE](KNOWLEDGE.md) são append-only: decisão nova recebe entrada nova; não reescrever decisões ou tentativas anteriores.

Conflito real entre PRD/ADR/SDD ou documentação e código: apresentar seguir A, seguir B ou solução híbrida, aguardar a decisão necessária e registrá-la no ADR. Não tratar diferença entre checkpoints datados como nova decisão de produto. Escopo só muda por adição explícita com impacto PRD→ADR→SDD→PROGRESS ou nova versão, sem expansão silenciosa.

PROGRESS é a única síntese corrente; consolidar estado e evidência ao fim de cada frente, junto dos marcos de vault/ADR/catálogo, sem exigir atualização em toda PR. CLAUDE é cache curto de links, sem histórico nem cópia de status. README concentra instalação/navegação; [docs/README](docs/README.md) organiza as fontes. Snapshots preservam os textos integrais e sua proveniência; não se tornam instruções vigentes por conterem palavras como “atual”.

## Checklist antes de preparar um commit

Conferir os documentos afetados pelo comportamento: instalação/configuração/API/variáveis, README/CHANGELOG, arquitetura/design/contratos e decisões. Não editar todos mecanicamente nem inventar publicação. Evidência fica na PR; PROGRESS/vault/ADR/catálogo são consolidados ao fim da frente. Conferir links, fontes e correspondência com o código. Revisão/CI pertencem à fonte efetiva; implementação, integração e publicação são estados separados.

## Vault Obsidian

Abra `vault-app-agendamentos/` como vault no Mac/Windows. Ao retomar, leia [00 Inicio](vault-app-agendamentos/00%20Inicio.md) e [01 Estado atual](vault-app-agendamentos/01%20Estado%20atual.md). Atualize notas afetadas ao fim da frente, com links canônicos e estado verificável (planejado/em revisão/integrado/publicado), sem duplicar checkpoints. O estado de execução detalhado permanece no [roadmap v2](docs/planejamento/roadmap-execucao-v2.md).

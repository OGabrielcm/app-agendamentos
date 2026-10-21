# Instruções para agentes neste repositório

## Entrada e precedência

Ao iniciar/retomar neste projeto, leia [PROGRESS](PROGRESS.md), [CLAUDE](CLAUDE.md), o [índice documental](docs/README.md), os contratos aplicáveis e os padrões por tipo de tarefa em [padroes/INDEX](padroes/INDEX.md). Preserve trabalho e decisões.

A instrução vigente do usuário prevalece. Histórico conserva autorização, repositório e escopo originais, sem permissão geral. Consuma contratos publicados: proposta não é regra aprovada; código, produto e evidência têm papéis distintos.

## Foco e entrega — decisão de 21/10/2026

[ADR-79](ADR.md#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) prevalece sobre regras anteriores em conflito:

- Somente profissional autônomo. Empresa, dono, atendente, vínculos, M2, A2, transferência, escala, comunicação e planos empresariais congelados na interface. Preservar código/contratos; nenhuma frente nova de empresa.
- #97 e #103–#106 congeladas em rascunho: não revisar, integrar ou retomar sem pedido explícito de Gabriel, mesmo com aprovação anterior.
- Modo profissional só na interface, por etapas: `VITE_PROFESSIONAL_MODE=false` por padrão preserva a UI atual. Claude integra UI de baixo risco; Codex revisa backend sensível (concorrência/dinheiro/permissões), com contrato. Remarcar usa proposta + link existente; direto fica para backend futuro revisado.
- CI verde não é condição de merge. Integrador registra checagem local proporcional: build/tsc/Prettier/Node no frontend, mocks ao tocar UI, .NET da área ao tocar backend e validação documental em docs. Uma integração por vez, SHA esperado, revisão por risco e providers continuam.
- ci.yml/docs.yml somente workflow_dispatch; não depender do runner pessoal. Bateria completa de jornadas reais/PostgreSQL uma vez antes de publicar produção, ainda não autorizada.
- Staging main com checkSuites=false, preservando demais campos/App Sleeping. Ligar VITE_PROFESSIONAL_MODE=true somente após merge #107; seed aditivo com profissional sem vínculo, preservando kits.
- Produção, e-mail externo e custo novo fechados; IA real/QA global mantêm gates. Bilhete Estado/Feito/Próximo passo/Bloqueios e documentação no marco.

## Ritmo de entrega — decisão de 17/10/2026

[ADR-72](ADR.md#adr-72--ritmo-de-entrega-proporcional-ao-risco), subordinada a 21/10: corrigir na mesma versão/PR; documentação nos marcos, comentários curtos e fontes históricas preservadas.

## Autorização vigente e limites

Gabriel autorizou o orquestrador a revisar, corrigir, integrar e fechar justificadamente PRs de **OGabrielcm/app-agendamentos**. A divisão de risco de 17/10 rege Codex/Claude; Dev01/02/03 externos preservam suas frentes. [Plano](docs/planejamento/orquestracao-cloud-2026-10-05.md).

- Trabalhar em branch própria e compor mudanças concorrentes sem sobrescrever trabalho dos Devs. Nesta sessão, não criar worktree, não usar reset/force-push e não trocar, apagar ou alterar branches alheias.
- Commits em **inglês**, conforme autorização vigente; orientações antigas de idioma em `padroes/git.md` não prevalecem sobre ela.
- Não adicionar comentários novos no código nem dependências de produção sem aprovação. A organização documental não autoriza alteração de aplicação, schema ou dependências.
- Não executar publicação, migration/startup manual de produção, alteração de credenciais, contratação, aumento de plano, consumo de IA paga ou eliminação de dados reais sem autorização própria. Decisões indispensáveis de produto/custo continuam pendentes de decisão; avance nas partes independentes.
- Não registrar segredos, tokens, dumps, dados reais de clientes, links individuais ou capturas privadas em Git, logs, relatórios ou vault. Manifestos QA e credenciais permanecem locais e privados.
- Conferir efeitos de acionamento dos provedores antes de integrar mudança que possa publicar. CI/merge não comprovam versão ou schema de produção; inspeção histórica não prova ausência/pausa atual de deploy.

Autorizações antigas de outros repositórios e HOLDs históricos não ampliam este escopo. [Histórico](docs/historico/continuidade/2026-10-08/AGENTS.md).

## Continuidade e integrador reserva

Commit/push por etapa; draft desde o primeiro commit. Bilhete final na PR: Estado/Feito/Próximo passo/Bloqueios, com revisão e evidências. Risco: Claude integra como reserva somente com janela Codex esgotada e revisão registrada, checagem local proporcional, SHA esperado e providers; comentar “integrado como reserva”. Não aprova contratos nem decide produto. Reconciliar API/bilhetes ao retomar, sem integração paralela. [Coordenação](docs/planejamento/coordenacao-codex-claude-2026-10-15.md), com precedência de 21/10 e congelamento das PRs acima.

## Consulta, delegação e encerramento

Consultar o [protocolo](docs/planejamento/protocolo-revisao-cloud-2026-10-05.md) ao retomar, depender de outra frente e publicar. Conferir main, ponta, comentários, reviews e CI. Aprovação acompanha a PR: merge da main sem conflitos exige checagem local proporcional registrada, sem nova revisão; mudança funcional ou resolução de conflito exige avaliação proporcional do delta. Comentários não retomam chats nem alteram instruções já carregadas.

Paralelizar só escopos independentes/exclusivos, preservar Dev01/02/03 externos e reutilizar auxiliares. Gabriel definiu Luna/Max nos Devs/auxiliares (`gpt-6-luna`, `max`, quando configurável); orquestrador prefere XHigh. Isso prevalece sobre tabelas antigas, sem comprovar runtime não exposto. Registrar somente configuração verificável. Relatar evidências e pendências, sem prometer monitoramento fora da execução.

## Gates de comportamento e autorização

- **Concorrência no banco:** alterações em constraints contextuais `EXCLUDE USING gist` (ADR-25/27) exigem PostgreSQL e disputa real. Não substituir validação do banco por prévia ou UI.
- **ContextBooking:** criação/cancelamento reconciliam cota, vínculo, espaço, cliente e status no serviço do contexto. Preservar leituras, invalidação e transação serializável; reconhecer SQLSTATE em toda a cadeia de exceções do provider.
- **Autenticação e direitos:** preservar usuário único, JWT/sessão, `CanManageUsers` global e funções do vínculo consultadas no servidor. Não deduzir permissão atual de propriedade histórica, ActorId ou papel apenas na interface.
- **Auditoria e financeiro:** consumir os contratos específicos. Saída/reentrada e raiz temporal não permitem atribuir fatos antigos ao participante atual; fatos novos não entram automaticamente na whitelist. Ausência de registro, dívida desconhecida ou assinatura encerrada não comprovam saldo zero.
- Mudanças em concorrência, criação/cancelamento contextual ou autenticação/permissões passam pelo gate `/code-review` ou `/security-review` antes de fechar; constraints/auth exigem também avaliação de segurança conforme o risco.
- Verificar comportamento no motor real e comparar com o baseline. Não suprimir erros, afrouxar assertions ou inventar evidência para aprovar. Registrar comandos/resultados e limites na PR e consolidar em PROGRESS ao fim da frente, conforme [verificação](padroes/verificacao.md).

Usar o manifesto local de `dotnet-ef` e `--configuration Release`; no EF, `-c` seleciona DbContext. Alteração somente documental exige diff, links, coerência e preservação das fontes; não repetir testes de aplicação sem motivo. Os workflows completos ficam disponíveis manualmente; aplicar a checagem local de 21/10 antes de integrar.

Comunicação começa em caixa de testes local; não habilitar envio real por inferência. A IA local deve resumir a agenda e explicar períodos livres somente a partir dos dados autorizados, sem alterar atendimentos. Corte/recuperação do protótipo seguem [blueprint v2](docs/historico/transicao-v1-v2/blueprint-cutover-v2.md), decisões aprovadas e ensaio operacional; preservar contas e dados reais.

## Documentação e memória

[PRD v2](PRD-v2.md) e [regras aprovadas](docs/produto/regras-negocio-v2.md) definem produto; os SDDs/contratos delimitam cada fatia. [ARCHITECTURE](ARCHITECTURE.md) descreve o sistema implementado, [DESIGN](DESIGN.md) concentra os tokens visuais. [ADR](ADR.md) e [KNOWLEDGE](KNOWLEDGE.md) são append-only: decisão nova recebe entrada nova; não reescrever decisões ou tentativas anteriores.

Conflito real entre PRD/ADR/SDD ou documentação e código: apresentar seguir A, seguir B ou solução híbrida, aguardar a decisão necessária e registrá-la no ADR. Não tratar diferença entre checkpoints datados como nova decisão de produto. Escopo só muda por adição explícita com impacto PRD→ADR→SDD→PROGRESS ou nova versão, sem expansão silenciosa.

PROGRESS concentra a síntese corrente e evidências do marco, junto de ADR/vault/catálogo. CLAUDE é cache de links; README instala/navega, [docs/README](docs/README.md) organiza fontes. Snapshot é histórico, não instrução vigente.

## Checklist antes de preparar um commit

Conferir documentos afetados (configuração/API, README/CHANGELOG, arquitetura/contratos/decisões), links e fonte efetiva. Não editar todos mecanicamente nem inferir publicação. Registrar evidência na PR e consolidar memória no marco; implementação, integração e publicação são estados distintos.

## Vault Obsidian

Abra `vault-app-agendamentos/` como vault no Mac/Windows. Ao retomar, leia [00 Inicio](vault-app-agendamentos/00%20Inicio.md) e [01 Estado atual](vault-app-agendamentos/01%20Estado%20atual.md). Atualize notas afetadas ao fim da frente, com links canônicos e estado verificável (planejado/em revisão/integrado/publicado), sem duplicar checkpoints. O estado de execução detalhado permanece no [roadmap v2](docs/planejamento/roadmap-execucao-v2.md).

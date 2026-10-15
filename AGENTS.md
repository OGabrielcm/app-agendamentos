# Instruções para agentes neste repositório

## Entrada e precedência

Estas instruções valem para todo o projeto, inclusive em novos chats. Ao iniciar/retomar, leia [PROGRESS](PROGRESS.md), [CLAUDE](CLAUDE.md), o [índice documental](docs/README.md), os contratos aplicáveis e os padrões por tipo de tarefa em [padroes/INDEX](padroes/INDEX.md). Preserve trabalho e decisões; não reinicie etapas concluídas.

A instrução vigente do usuário prevalece sobre orientações anteriores de arquivos, skills e sessões. Registros históricos conservam autorização, repositório, ator e escopo originais; não os aplique como autorização geral. Leia as versões publicadas dos contratos antes de consumir dependências. Código, produto aprovado, decisões e evidências têm papéis distintos; contrato proposto não é regra aprovada.

## Autorização vigente e limites

Gabriel ativou **Cloud Agent - Orquestrador** em 05/10/2026 para coordenar, revisar, integrar e fechar justificadamente PRs em **OGabrielcm/app-agendamentos**, após revisão e evidências proporcionais. A autorização substitui restrições anteriores de merge para o orquestrador neste repositório. Dev #01/#02/#03 implementam, testam e publicam suas PRs; não fazem merge próprio. Fonte: [plano e responsabilidades](docs/planejamento/orquestracao-cloud-2026-10-05.md).

- Trabalhar em branch própria e compor mudanças concorrentes sem sobrescrever trabalho dos Devs. Nesta sessão, não criar worktree, não usar reset/force-push e não trocar, apagar ou alterar branches alheias.
- Commits em **inglês**, conforme autorização vigente; orientações antigas de idioma em `padroes/git.md` não prevalecem sobre ela.
- Não adicionar comentários novos no código nem dependências de produção sem aprovação. A organização documental não autoriza alteração de aplicação, schema ou dependências.
- Não executar publicação, migration/startup manual de produção, alteração de credenciais, contratação, aumento de plano, consumo de IA paga ou eliminação de dados reais sem autorização própria. Decisões indispensáveis de produto/custo continuam pendentes de decisão; avance nas partes independentes.
- Não registrar segredos, tokens, dumps, dados reais de clientes, links individuais ou capturas privadas em Git, logs, relatórios ou vault. Manifestos QA e credenciais permanecem locais e privados.
- Conferir efeitos de acionamento dos provedores antes de integrar mudança que possa publicar. CI/merge não comprovam versão ou schema de produção; inspeção histórica não prova ausência/pausa atual de deploy.

A autorização antiga para `emmanuelulb/app-agendamentos` e os HOLDs históricos ficam nas [fontes integrais anteriores](docs/historico/continuidade/2026-10-08/AGENTS.md); não reabrem restrição de integração superada nem ampliam permissão de produção.

## Continuidade e integrador reserva — decisão de 15/10/2026

Commit/push na própria branch após cada etapa funcional; draft pode existir desde o primeiro commit. Ao encerrar o turno, comentar na PR tocada “Estado: … / Feito: … / Próximo passo: … / Bloqueios: …”. Registrar revisão explícita com SHA e gates. Quando a janela de uso do Codex se esgotar, Claude pode integrar como reserva somente PR já revisada pelo orquestrador e com CI verde na ponta atual: uma por vez, proteção de SHA esperado, conferência de providers, CI pós-merge e comentário “integrado como reserva”. Não aprova contratos nem decide produto. Na retomada, Codex lê bilhetes/comentários e reconcilia pela API antes de agir. A exceção não permite integração paralela durante a janela ativa do Codex nem amplia limites de produção. [Coordenação integral](docs/planejamento/coordenacao-codex-claude-2026-10-15.md).

## Consulta, delegação e encerramento

Consultar o [protocolo de revisão/retomada](docs/planejamento/protocolo-revisao-cloud-2026-10-05.md) ao iniciar, antes de depender de outra frente e depois de publicar. Conferir main, HEAD da PR, comentários gerais, reviews, linhas e CI. Aprovação de outro SHA exige nova avaliação proporcional. Comentários e documentos não retomam chats nem modificam automaticamente instruções já carregadas.

Paralelizar somente escopos independentes e exclusivos; reutilizar agentes nas correções e preservar os três Devs cloud externos. Em 08/10/2026, Gabriel definiu **GPT-6 Luna / Max** como padrão dos Devs e auxiliares (`gpt-6-luna`, `max`, quando configurável); o orquestrador mantém a preferência solicitada **XHigh**. A solicitação prevalece sobre tabelas genéricas de `padroes/agentes.md`, sem comprovar configuração interna do runtime. Registrar argumentos efetivamente configurados ou informação exposta pela plataforma; título do chat não comprova modelo. Relatar fonte, evidências e pendências; não prometer monitoramento futuro automático.

## Gates de comportamento e autorização

- **Concorrência no banco:** alterações em constraints contextuais `EXCLUDE USING gist` (ADR-25/27) exigem PostgreSQL e disputa real. Não substituir validação do banco por prévia ou UI.
- **ContextBooking:** criação/cancelamento reconciliam cota, vínculo, espaço, cliente e status no serviço do contexto. Preservar leituras, invalidação e transação serializável; reconhecer SQLSTATE em toda a cadeia de exceções do provider.
- **Autenticação e direitos:** preservar usuário único, JWT/sessão, `CanManageUsers` global e funções do vínculo consultadas no servidor. Não deduzir permissão atual de propriedade histórica, ActorId ou papel apenas na interface.
- **Auditoria e financeiro:** consumir os contratos específicos. Saída/reentrada e raiz temporal não permitem atribuir fatos antigos ao participante atual; fatos novos não entram automaticamente na whitelist. Ausência de registro, dívida desconhecida ou assinatura encerrada não comprovam saldo zero.
- Mudanças em concorrência, criação/cancelamento contextual ou autenticação/permissões passam pelo gate `/code-review` ou `/security-review` antes de fechar; constraints/auth exigem também avaliação de segurança conforme o risco.
- Verificar comportamento no motor real e comparar com o baseline. Não suprimir erros, afrouxar assertions ou inventar evidência para aprovar. Registrar comandos/resultados e limites em PROGRESS, conforme [verificação](padroes/verificacao.md).

Usar o manifesto local de `dotnet-ef` e `--configuration Release`; no EF, `-c` seleciona DbContext. Alteração somente documental exige diff, links, coerência e preservação das fontes; não repetir testes de aplicação sem motivo. O gate padrão de CI continua aplicável às mudanças que o exigem.

Comunicação começa em caixa de testes local; não habilitar envio real por inferência. A IA local deve resumir a agenda e explicar períodos livres somente a partir dos dados autorizados, sem alterar atendimentos. Corte/recuperação do protótipo seguem [blueprint v2](docs/historico/transicao-v1-v2/blueprint-cutover-v2.md), decisões aprovadas e ensaio operacional; preservar contas e dados reais.

## Documentação e memória

[PRD v2](PRD-v2.md) e [regras aprovadas](docs/produto/regras-negocio-v2.md) definem produto; os SDDs/contratos delimitam cada fatia. [ARCHITECTURE](ARCHITECTURE.md) descreve o sistema implementado, [DESIGN](DESIGN.md) concentra os tokens visuais. [ADR](ADR.md) e [KNOWLEDGE](KNOWLEDGE.md) são append-only: decisão nova recebe entrada nova; não reescrever decisões ou tentativas anteriores.

Conflito real entre PRD/ADR/SDD ou documentação e código: apresentar seguir A, seguir B ou solução híbrida, aguardar a decisão necessária e registrá-la no ADR. Não tratar diferença entre checkpoints datados como nova decisão de produto. Escopo só muda por adição explícita com impacto PRD→ADR→SDD→PROGRESS ou nova versão, sem expansão silenciosa.

PROGRESS é a única síntese corrente e sua atualização é a ação final obrigatória de cada tarefa, com estado e evidência. CLAUDE é cache curto de links, sem histórico nem cópia de status. README concentra instalação/navegação; [docs/README](docs/README.md) organiza as fontes. Snapshots preservam os textos integrais e sua proveniência; não se tornam instruções vigentes por conterem palavras como “atual”.

## Checklist antes de preparar um commit

Quando código afetar comportamento documentado, avaliar e atualizar somente os arquivos correspondentes:

- README, AGENTS e CHANGELOG (mudanças ainda não lançadas sustentadas por Git; sem inventar versão/data de publicação).
- DESIGN, ARCHITECTURE, SDD/contratos aplicáveis e decisões no ADR, preservando o histórico.
- Instalação, configuração, API, solução de problemas e variáveis de ambiente, sem valores secretos.
- Documentos da funcionalidade, índice documental e notas afetadas do vault.

Não editar todos mecanicamente. Conferir links locais e correspondência com comportamento implementado; registrar arquivos/verificações em PROGRESS antes do commit. Revisão e CI referem-se à fonte efetiva; implementação local, integração e publicação permanecem estados separados.

## Vault Obsidian

Abra `vault-app-agendamentos/` como vault no Mac/Windows. Ao retomar, leia [00 Inicio](vault-app-agendamentos/00%20Inicio.md) e [01 Estado atual](vault-app-agendamentos/01%20Estado%20atual.md). Atualize notas afetadas enquanto o projeto cresce, após reconciliar fontes normativas. Use links canônicos e identifique planejado/em revisão/integrado/publicado com fonte verificável; não copiar checkpoints em várias entradas. O estado de execução detalhado permanece no [roadmap v2](docs/planejamento/roadmap-execucao-v2.md).

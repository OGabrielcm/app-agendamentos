# Retomada verificada da rodada noturna — 01/10/2026

**Versão atual de aplicação:** M4.1 `6683bbba0d8ea77cfbbc3da051d3efdc8a50f826`; plano `7abab93`, checkpoint G1.1 preservado `3772ec9`. [Consolidado completo](relatorio-consolidado-rodada-noturna-2026-10-01.md). Commit seguinte somente documental, sem novos gates de aplicação.


## Continuidade posterior — M4.1

Checkpoint `3772ec9` preservado; plano `7abab93` seguido de prévia empresarial readonly, com 17 novos testes PostgreSQL/seis UI simulados/duas jornadas reais. Passagem final completa: **30/203/8/23/6/3** (unitário/PostgreSQL/Node/Chromium simulado/Chromium real/avaliador sintético), zero ignorados/retries. [Relatório consolidado atual com caminhos/commits/gates/bloqueios](relatorio-consolidado-rodada-noturna-2026-10-01.md), [plano M4](../contratos/agenda/plano-m4-fechamento-data-2026-10-01.md), [contrato](entrega-previa-fechamento-data.md). M4.2-4 planejados, sem IA real/instalação/ação remota. Registros G1 e exportação abaixo são históricos; seus contadores não substituem esta passagem.


## Atualização final — continuidade G1.1

Código/testes/CSS e documentos G1.1 verificados em **`45a0d1652b21dd58d77fb62b8148ecda0dc7f54f`**, após plano `0270fcf`, exportação `99d0a4e` e refs `a9a3f57`. Reconciliação das referências em commit documental seguinte; a árvore da aplicação é a mesma dos gates finais. Nenhuma PR ou publicação.

Após exportação `99d0a4e` e docs `a9a3f57`, plano `0270fcf` e implementação de **cancelamento de este e próximos** em séries particulares/empresariais. [Plano antes do código](../contratos/agenda/plano-g1-cancelamento-serie-2026-10-01.md), [contrato e evidências](entrega-cancelamento-series.md). Versão exata fixada no fechamento Git posterior. Prévia completa, ordem cronológica atual, autorização por ocorrência e confirmação serializável preservam histórico; alteração relevante exige nova prévia e falha desfaz todo o lote.

Passagem final: **30/30 unitários, 186/186 integrações PostgreSQL (13 novos casos), 8/8 frontend, 17/17 Chromium/API simulada (24,3s), 4/4 Chromium/API/PostgreSQL reais (11,1s), 3/3 avaliador HTTP sintético**, zero ignorados/retries. Release zero erros/avisos, formatters, modelo EF sem drift e publish local aprovados. Artefatos `work/evidence/g1-*`; capturas inspecionadas em `work/qa/g1-real-final-20261001/captures/`. QA próprio encerrado. As 14 jornadas legadas e backup Python não foram repetidos; sem schema novo. Nenhuma inferência de produto foi executada.

O padrão `padroes/agentes.md` pede exploração delegada/revisão independente. Este segundo recorte aplicou a orientação com agente `gpt-6.1-sol/high`, conforme exigência do usuário: reconhecimento dos critérios e review somente leitura. Corrigido ErrorBox após TypeScript/revisão; largura da prévia corrigida após capturas e retestada em 17 cenários simulados/quatro reais. Sem bloqueadores restantes apontados; não equivale a CI remoto/aceite humano. A ausência de delegação/revisão registrada abaixo descreve apenas a fase de exportação.

**Roadmap em conteúdo:** base v2, piloto, gestão, convites, comunicação em caixa local, propostas de horário e transferência publicados conforme registros anteriores; escala/saída integradas à main, publicação pendente. Locais desta branch: aviso parcial de duplicidades, API/UI/adaptador readonly IA, exportação pessoal e G1.1 cancelamento futuro. Abertos: edição/propostas futuras de séries; pendências/unificação de clientes; ausência/fechamento; termos financeiros, recebimentos/despesas/acertos/dashboard; planos/cobrança; propriedade/encerramento/exclusão/retenção; exportação empresarial/financeira; comunicação externa; IA empresarial e inferência real. Avanços parciais não encerram os pacotes.

**Plano G1.1 executado:** consultar futuras agendadas a partir da âncora/contexto; validar todas as permissões antes de mostrar dados; listar snapshots/propostas e fingerprint; reconsultar em Serializable; reutilizar cancelamentos individuais/fila/propostas/auditoria/cota; rejeitar mudança e desfazer todo o lote em conflito; exigir confirmação na UI, descartar respostas antigas e conferir calendário quando incerto; executar concorrência/rollback, desktop/celular, review e docs antes de commit.

**Escolha e sequência:** G1.1 tinha aceite suficientemente especificado. G2 exige contrato de ID sobrevivente/precedência de campos/referências/conflitos. M3 depende de condições financeiras/aceite sem fluxo definido. M4 tem regras gerais aprovadas, mas precisa plano maior de data/bloqueio de reservas, cancelamentos, pendências urgentes e reabertura; não foi artificialmente considerado bloqueado por decisão inexistente. Próxima etapa viável: planejar M4 ou detalhar G1 restante.

**Bloqueios preservados:** aprovação específica de runtime/modelo e avaliação para IA real, sem instalar agora; preços/provedor e retenção aguardam definição; Gabriel revisará UX/escopo acadêmico. Critérios acadêmicos: escopo funcional prometido, IA real integrada, interdisciplinaridade, docs/testes/demo/defesa; sem prazo exato ou exigência confirmada de deploy público. Sem IA real e recortes restantes não há aceite AV2. Sem push/PR/merge/deploy, migration de produção, gasto, segredos, segurança/ownership/permissões ou mensagens externas. Original `9ab1aaf` com pendências intacto; trabalho somente na cópia gravável.

## Registro anterior — exportação pessoal


Código, testes, QA e contratos da retomada commitados localmente em **`99d0a4e69848bbb07850b0da5088bac979bfff9d`** (`feat: Conclua exportação pessoal e verifique a jornada real`), sobre `9ab1aaf`. O commit documental seguinte fixa esta referência e as notas do vault, sem alterar aplicação. Branch da cópia ativa limpa ao fechar; o checkout original permanece em `9ab1aaf` com suas alterações pendentes intactas. Nenhum envio remoto.

## Estado recuperado e preservação

O checkout indicado foi encontrado em `C:\Users\Gabriel Cartaxo\Documents\Codex\2026-09-30\task\app-agendamentos-noite`, na branch `feat/gabriel-rodada-noturna`, HEAD `9ab1aaf`. Foram conferidos no Git os commits `9e1e340` (planejamento), `56e76c1` (duplicidades), `e506eb3` (IA readonly) e `9ab1aaf` (documentação), sobre `78891ef`; o merge da PR #33, `fc7eb0b`, está no histórico. Os arquivos de implementação existem e seus diffs correspondem às descrições. O roadmap **não está completo**: o fechamento anterior já registra recortes e inferência real pendentes.

Os arquivos `2026-09-30/task/evidence/final-unit.trx` e `final-integration.trx` foram lidos como XML: 30/30 e 161/161 aprovados, zero falhas/ignorados. Eles comprovam esses contadores históricos; não foram tratados como execução desta retomada. Os oito testes frontend, jornadas simuladas e testes do avaliador foram executados novamente e ampliados conforme o recorte abaixo.

O original continha alterações não commitadas de exportação pessoal e QA. Foram preservadas integralmente em cópia isolada, sem stash/reset/commit no original. O checkout ativo desta retomada é `C:\Users\Gabriel Cartaxo\Documents\Codex\2026-10-01\task\app-agendamentos-noite`, mesma branch e histórico, dentro da área gravável autorizada. Não confundir seus novos commits locais com a ponta do original. O clone foi feito por filesystem, sem rede, e seu origin é a cópia local anterior.

Limite de execução verificado no fechamento: Git funciona na conta do sandbox que criou esta cópia; a tentativa de conferência elevada, executada como outra conta, recebeu `dubious ownership`. Nenhum ownership, ACL ou `safe.directory` foi alterado. Para transportar o trabalho sem configurar essas exceções, `work/evidence/retomada-noturna.bundle` contém os commits novos da branch e declara `9ab1aaf` como pré-requisito já existente no original. Bundle validado no sandbox. Importar/aplicar futuramente exige preservar/reconciliar as alterações pendentes do original; nenhuma importação foi executada nesta retomada.

Foram lidos AGENTS, CLAUDE, PROGRESS, padrões aplicáveis, índice de skills, convenções backend, início/estado do vault e plano/fechamento anteriores. Não há comandos locais `/plan` e `/go` implementados no índice/diretórios consultados; seus nomes continuam significando planejar e executar, conforme o plano existente. A execução não criou comandos, delegou agentes nem alterou a seleção de modelo da sessão. O override `gpt-6.1-sol/high` é uma exigência do usuário; este relatório não transforma o registro histórico de configuração em nova comprovação do modelo da plataforma.

## Recorte executado

O próximo recorte independente escolhido foi **V1 exportação pessoal básica gratuita**, previsto nas regras §14 e já iniciado no checkout, sem custo, cobrança, modelo real ou decisão de retenção. [SDD](../contratos/privacidade/sdd-v2-exportacao-pessoal.md), [entrega](entrega-exportacao-pessoal.md), ADR-49.

- API `GET /api/v2/minha-conta/exportacao`, exclusivamente do titular: perfil/preferências e clientes, serviços, atendimentos e propostas particulares de todo o histórico, inclusive inativos/cancelados. JSON versionado, filename fixo, sem cache.
- Snapshot `RepeatableRead`, DTOs explícitos, propriedade/referências verificadas e revalidação de credencial em conexão nova após serializar. Sem empresas, financeiro, comunicação, sessões, links ou segredos; sem migration nova ou escrita.
- Limites 10.000 registros por coleção e 16 MiB UTF-8: erro 413 sem arquivo parcial. Referência contaminada recebe 409; credencial revogada recebe 401.
- Minha conta oferece download explícito, preserva formulário de senha, trata erro/retry e descarta resposta antiga após logout/troca de conta.
- QA Windows novo usa SDK/Node/Chromium/imagem PostgreSQL já existentes. API/Vite em loopback, IA desativada, massa sintética e container próprio. A alteração de ACL do rascunho foi retirada da cópia para respeitar a restrição desta sessão.

O código e os testes de exportação iniciados anteriormente foram revisados e integrados localmente; o trabalho adicional corrigiu o bootstrap e fechou a prova UI/API/PostgreSQL real, documentação e commits. Nada foi apresentado como implementação inédita quando já estava no disco.

## Verificações executadas

SDK portátil .NET **10.0.400**, Node **22.23.3**, PostgreSQL **18.6**, Playwright/Chromium do lockfile. Dependências Node existentes foram copiadas; restore NuGet locked usou somente o cache existente e fonte offline vazia. TEMP, APPDATA, LOCALAPPDATA, home CLI e configuração Docker de teste foram isolados por variáveis somente do processo, dentro da pasta autorizada. Não houve instalação, leitura de `.env`/UserSecrets/credenciais reais, trust, mudança de permissões ou configuração persistente de usuário.

| Comando/gate | Resultado e artefato local |
| --- | --- |
| `dotnet restore Agendamentos.slnx --locked-mode --configfile ../NuGet.offline.config` | Aprovado, cache existente; lockfiles preservados. |
| `dotnet build Agendamentos.slnx -c Release --no-restore` | Zero erros/avisos. |
| `dotnet test backend/Agendamentos.UnitTests -c Release --no-build --no-restore` | **30/30**, zero ignorados; `work/evidence/recovery-unit.trx`. |
| `dotnet test backend/Agendamentos.IntegrationTests -c Release --no-build --no-restore` | **173/173**, zero ignorados, 1m50s; `work/evidence/recovery-integration-final.trx` e `.log`. Inclui 12 casos de exportação, schema/drift, autorização e concorrência reais. Modelo de IA é double. |
| `dotnet format Agendamentos.slnx --verify-no-changes --no-restore` | Exit 0, `work/evidence/recovery-format.log`. Normalização de CRLF não mudou conteúdo. BOMs históricos das migrations foram preservados e conferidos separadamente com `format whitespace --verify-no-changes`. |
| `dotnet publish backend/Agendamentos.Api -c Release --no-build --no-restore -o work/qa/publish-recovery` | Pacote local; nenhum servidor publicado. |
| Frontend `npm test`; `npm run build`; `npm run format:check` | **8/8** testes puros, TypeScript/Vite e Prettier aprovados. |
| Frontend `npm run test:mock` | **12/12** Chromium, um worker/zero retries, 20,0s na passagem final; `work/evidence/recovery-mocked-final.log`. API simulada. |
| `node --test scripts/tests/evaluate-agenda-ai.test.mjs` | **3/3**, HTTP sintético; não comprova inferência. |
| Parser PowerShell de start/stop QA | Zero erros após correções. |
| Start QA → `/health/ready`/UI → `npm run test:e2e -- continuity-real.spec.ts` → stop QA | **2/2** Chromium, 11,1s, um worker/zero retries; API/PostgreSQL reais, desktop 1440px e celular 390px. `work/evidence/recovery-real-results.json`, `recovery-real.log`. Sessão final `stopped`; evidências preservadas. |

A jornada real não intercepta/forja respostas. Cria cliente/serviço sintéticos, mostra duplicidade e permite continuar, confirma 503 do assistente desligado sem bloquear reserva, cria atendimento e atualiza/inativa o serviço. O JSON baixado mantém o preço/duração/nome originais do atendimento e os valores atuais do serviço; tentativa de nova reserva inativa recebe 409. O download contém os IDs dos registros criados e o perfil da sessão. Sem rolagem horizontal; capturas de Minha conta desktop/celular inspecionadas visualmente. Originais em `frontend/test-results/`, cópia preservada em `work/qa/recovery-real-final-20261001/captures/`.

Os 12 testes backend da exportação cobrem isolamento entre contas/empresa, inativos/histórico/propostas em todos os estados, whitelist sem segredos e SQL somente de leitura, limites sem truncamento, contaminação de referências, revogação cookie/Bearer durante consulta e snapshot com mudança concorrente. Comparação: a evidência anterior registrava 30/161; a árvore atual passou 30/173. Não foram repetidas as 14 jornadas históricas nem o teste Python de backup/restauração; não houve schema novo. Algumas jornadas legadas dependem de `postgres.env`, ausente por desenho neste QA. A prova real nova cobre somente o recorte descrito, sem alegar regressão integral dessas jornadas.

## Falhas recuperadas e revisão

- Restore inicial encontrou TEMP/configuração NuGet fora do sandbox. Resolvido com diretórios por processo e restore offline; nenhuma ACL/trust/configuração de usuário alterada.
- A primeira tentativa das integrações falhou na inicialização do fixture pelo URI do named pipe, antes dos cenários. `DOCKER_HOST=npipe://./pipe/dockerDesktopLinuxEngine` no processo dos testes corrigiu a causa; nenhuma regra/teste foi afrouxado. Docker CLI usa seu formato próprio `npipe:////./pipe/dockerDesktopLinuxEngine`.
- Bootstrap: arrays expandidos posicionalmente, dois resultados de `Get-Command docker` e `UseNewEnvironment` descartando `Environment`. Binding por nome, seleção de um executável e overlay limpo corrigiram as causas. Prova Node sintética da configuração: `false` com a combinação anterior, `true` com overlay; nenhum valor secreto exibido.
- Uma tentativa chegou a criar QA mas a API encerrou sem connection string; seus recursos registrados foram encerrados pelo stop. A sessão final iniciou, rodou as duas jornadas e encerrou API/Vite/container próprios. Nenhum recurso alheio foi removido.
- O mock inicial terminou lentamente porque o sandbox impediu encerrar Vite. O processo próprio foi validado por PID/caminho/argumento e encerrado; a passagem final com acesso aos próprios processos fechou em 20,0s.

Revisão local de autorização/whitelist, snapshot, revogação, serialização limitada, lifecycle de download, binding/ambiente e cleanup aplicada; testes reais sustentam os critérios. Não foi feita nova revisão independente, CI remoto ou revisão humana. Os gates remotos continuam próprios da futura PR; não reutilizar a revisão independente histórica da IA como revisão desta exportação.

## Roadmap resumido e bloqueios

Base/contextos, piloto, gestão, convites, comunicação local, propostas e transferência já estão registrados como publicados. Escala e saída foram integradas à main, com publicação pendente; nenhuma inspeção de produção ocorreu nesta retomada.

Avanços locais: aviso parcial de duplicidade, primeira fase API/UI/adaptador IA readonly, exportação pessoal básica e prova de navegador/API real do recorte. Permanecem **séries “este e próximos”, pendência/unificação de clientes, ausência/fechamento, termos financeiros, recebimentos/despesas/acertos/dashboard, planos/cobrança, propriedade/encerramento/exclusão/retenção, exportação empresarial/financeira, comunicação externa e IA empresarial**. V1 exportação não fecha todo o pacote privacidade/administração; aviso de duplicidade não implementa unificação.

IA real permanece aberta: nenhum runtime/modelo foi instalado ou baixado e nenhuma inferência foi executada. Seu uso/instalação, modelo/licença/capacidade e avaliação precisam aprovação específica; avançar em partes independentes até lá. Mocks, double, adaptador, testes HTTP e uso de Codex não substituem inferência do produto. Preços/provedor de cobrança e política de retenção exigem decisões próprias. Gabriel ainda revisará UX/escopo acadêmico; não houve alteração desse escopo nem aceite humano presumido.

Critérios acadêmicos disponíveis continuam: escopo funcional prometido, interdisciplinaridade, IA real integrada, docs/testes/evidências e demo/defesa. Não há prazo final exato nem exigência confirmada de deploy público. [Matriz](../qualidade/matriz-entrega-academica-v2.md) e [roteiro](../qualidade/roteiro-demo-academica-v2.md) mantêm as lacunas. Sem IA real e recortes prometidos ainda pendentes, não há aceite AV2 nem conclusão do programa.

Somente código/testes/docs/commits locais. **Sem push, PR, merge, deploy, migração de produção, custos, mensagens externas, instalação ou alteração de permissões.** A seleção de modelo da plataforma não é administrada pelo código do aplicativo. Reversão futura dos commits locais exige revisar as dependências entre exportação e sua jornada; não há rollback de banco próprio deste recorte.

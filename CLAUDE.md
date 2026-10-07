# CLAUDE.md — Cache do projeto

## Integração das três frentes — 07/10/2026

Main funcional `a06938567466d0b11daa0e560e58a12a7cb123eb`: #51/c078a13, #50/3007222 e #49/a069385 integradas nesta ordem. CIs exatas e pós-merges das três aprovadas. CI final `37646462722` success na tentativa 2, com verify original aprovado e frontend reexecutado na mesma main após limite total do job. Fonte composta #49 bc302d7 passou 744 PostgreSQL/30 unitários, 150 mocks e 57 reais/quatro skips existentes; logs/árvore conferidos. [Checkpoint corrente](docs/checkpoint-orquestracao-2026-10-05.md) e revisões próprias distinguem execução, integração e produção.

ADR-58 (auditoria), ADR-59 (F1) e ADR-60 (M2) reconciliados; schema financeiro com 28 migrations preservado. M2 readonly, primeiro recebimento positivo F1 e auditoria parcial; escrita M2, preço zero/correção/devolução/F2 e nova whitelist mantêm seus contratos/decisões. M3/propriedade somente propostas documentais.

Setup conectado/unrestricted e rascunho revision 2 preservado; QA local com HTTP 200 e 28 migrations e IA desligada, startup reutiliza sua sessão. Sem produção manual ou campanha global adicional; auxiliares configurados explicitamente em gpt-6.1-sol/ultra, trabalho dos Devs externos preservado. Checkpoints abaixo conservam sua data; comentários não retomam chats e nenhum monitoramento futuro é prometido.

## Composição M2 com a main financeira — 07/10/2026

#51 integrada em `c078a13`, CI pós-merge `37640803876` aprovada; #50 integrada em `3007222d32818d74f6fde9dac500005ead930465` após CI exata `37642084343` aprovada (639 PostgreSQL/30 unitários, 134 mocks, 55 reais/quatro skips existentes). CI pós-merge financeira `37643388744` em execução. #49 incorpora essa main e preserva migration/model snapshot financeiro, runtime de auditoria e o helper M2 de ddb169b com regressões de ambos os autores. Program mantém os três serviços/middlewares; conflitos documentais compostos aditivamente. ADR-58 auditoria, ADR-59 F1, ADR-60 M2, com referências reconciliadas. [Revisão M2](docs/revisao-pr49-orquestrador-2026-10-07.md): 105 PostgreSQL/cinco jornadas selecionadas locais aprovados; nova CI da composição e merge ainda pendentes. M2 segue readonly/M3 somente proposta; produção/schema continuam separados. Checkpoints abaixo conservam seu estado datado.

## Composição F1 com auditoria integrada — 07/10/2026

A #51 foi integrada em `c078a1391c45c2ea4ddda9c20bd0aa77e61b5b67`, HEAD revisado `1d09110`, CI da PR `37638178050` aprovada (566 PostgreSQL/30 unitários, 112 mocks, 53 reais/quatro skips existentes). CI pós-merge `37640803876` em execução neste registro. A #50 incorpora essa main preservando DI/middleware da auditoria, migration F1 e model snapshot; conflitos documentais compostos aditivamente. Auditoria conserva ADR-58; F1 passa a ADR-59. [Revisão F1](docs/revisao-pr50-orquestrador-2026-10-07.md) documenta a correção e os gates locais. Nova CI da composição e merge F1 ainda pendentes; os checkpoints abaixo preservam seu estado datado. Publicação/schema de produção continuam separados.

Auditoria profissional temporal em revisão: [contrato/matriz](docs/contrato-auditoria-profissional-2026-10-07.md), [entrega/retomada](docs/entrega-auditoria-profissional-2026-10-07.md), PR #51. Main base efetiva f56c94d com #42/#44 integradas; publicação/schema continuam HOLD.

## F1 — recebimento manual integral — 07/10/2026

Main efetiva `f56c94dafd2b0c6ad6466cf32d6d6f5c2df5e8b8` buscada e conferida: #42/#44 integradas, revisão final/CI pós-merge #44 aprovadas no registro remoto. MERGE HOLD antigo é histórico; publicação/schema de produção continuam pendentes. Retomada explícita de Gabriel autoriza a primeira confirmação manual F1 na branch `feat/cloud-financeiro-f1-2026-10-07`, checkout existente, sem reset/worktree/force-push ou branches alheias. [Contrato F1 v1.2](docs/contrato-f1-recebimento-manual-2026-10-07.md) publicado cedo na [PR #50](https://github.com/OGabrielcm/app-agendamentos/pull/50). Primeira confirmação implementada em `5817b7c`, revisão estática e gates locais aprovados: 567 PostgreSQL (73 F1), 30 unitários, 118 mocks e oito jornadas reais; restore pré/pós-F1, sem drift. [Entrega/limites/retomada](docs/entrega-f1-recebimento-manual-2026-10-07.md); CI final/merge são estados remotos próprios. Baseline 36 PostgreSQL e duas jornadas reais aprovada; [inventário efetivo de coleção/FKs](docs/inventario-f1-recebimentos-manuais-2026-10-07.md) e [preparação das próximas fatias](docs/preparacao-f1-correcao-devolucao-f2-2026-10-07.md). Profissional recebedor direto empresarial usa financeiro pessoal pago, decisão aprovada nesta retomada; preço zero ainda pendente. Implementação/inspeção configuradas `gpt-6.1-sol`/`ultra`, somente configuração verificável. Merge/fechamento exclusivos do orquestrador; sem produção manual/custos/dependências/comentários novos. Correção/devolução e F2 ficam nas fatias seguintes.

## Orquestrador sucessor — composição M2, 07/10/2026

[Revisão da #49](docs/revisao-pr49-orquestrador-2026-10-07.md): fonte inicial `682b6a1`, correções locais `ea26715`/`29ae1c1` reconciliadas por merge normal com nova fonte externa `ddb169b`. Runtime conserva o helper mais completo do Dev; regressões de ambos preservadas, **105 PostgreSQL e cinco jornadas M2/contextos aprovados**, zero falhas/skips. Seletor exato e label distinta mantidos sem afrouxar assertions. CI final e composição com a main financeira pendentes; #51 já integrada em `c078a13`, CI pós-merge em execução. M2 continua readonly; M3 é somente proposta documental. Históricos abaixo conservam sua data; produção/schema seguem separados.

## Dev #01 — M2 readonly — 07/10/2026

[Contrato e limite M2](docs/contrato-m2-excecao-pontual-2026-10-07.md), [entrega/retomada](docs/entrega-m2-excecao-pontual-2026-10-07.md), PR #49 com verificação local e revisão/CI remotas pendentes. Consumir main efetiva; #44 está integrada, registros antigos são históricos. Prévia não cria reserva/hold/proposta/aviso nem substitui duplo consentimento. Escrita depende de revisão e decisões críticas; [M3 v0.1](docs/contrato-m3-ausencias-2026-10-07.md) é contrato proposto, sem implementação. Produção/schema e merge/fechamento seguem próprios.

## PR #44 — integração e publicação separadas — 06/10/2026

[Revisão atual](docs/revisao-pr44-2026-10-05.md): Gabriel solicitou finalizar após #42 integrada na main `e87bdaa`. Composição documental preserva inputs executáveis de #44/`b33a665`, cuja CI `37401851156` está aprovada. Três conflitos de inserção reconciliados; testes/assertions/dependências/schema preservados. Integração no GitHub não aciona as instalações verificadas; **publicação/schema permanecem em HOLD**, exigindo migration monetária antes do startup em janela própria. Fonte final, review e CI da composição devem ser conferidos no registro remoto. Blocos abaixo conservam os checkpoints anteriores.

## PR #42 — integração sem publicação — 06/10/2026

Gabriel autorizou seguir até merge; [estado e evidências atuais](docs/revisao-pr42-2026-10-05.md) comprovam ausência de ligação Git/triggers/hooks nas instalações Railway/Vercel e ensaio migrate 22→26 sobre backup restaurado. Integração não inicia API; publicação/schema permanecem em HOLD, sem produção alterada. Preservar branch-base da #44 para retarget/revalidação pelo responsável. Ponta/merge/CI final devem ser consultados no GitHub; registros anteriores são históricos.

## Revisão isolada da PR #44 — 05/10/2026

[Revisão e retomada atuais](docs/revisao-pr44-2026-10-05.md): Fonte `1a9b84d` revisada; fundação atual `7cb4872` composta somente em documentação, com oito conflitos reconciliados e aplicação/testes/schema/scripts preservados. CI primária do push/PR anterior e TRXs conferidos: 30 unitários, 494 PostgreSQL, 25 Node, 97 mocks e 51 jornadas reais; quatro skips condicionais separados. Nenhum novo bloqueador de código. #42 continua aberta; Railway retornou `Not Authorized` ao consultar o serviço com o acesso existente. **MERGE HOLD mantido**, sem produção/merge; nova ponta exige consulta própria de CI. Blocos anteriores conservam seus checkpoints.

## Checkpoint atual — 06/10/2026 UTC (05/10 em Fortaleza)

O ciclo dos três Devs foi entregue; os chats estão `completed/idle`. O [checkpoint de coordenação](docs/checkpoint-orquestracao-2026-10-05.md) registra #47/#46/#45 integradas e main `9dce9c8`, com CI das pontas finais e gate pós-merge da main final `37387488590` aprovados. #42/`cd96d85` e #44/`1a9b84d` estão publicadas em rascunho, sem merge, com CI final da PR e do push de ambas aprovada; #42/#44 mantêm **MERGE HOLD** enquanto o comando real de pre-deploy/migration no Railway não estiver confirmado. Consumir main/protocolo/SHAs efetivos; comentários não retomam chats. Blocos datados abaixo preservam consultas anteriores; CI/merge não comprovam produção.

## Termos monetários e snapshot — 05/10/2026

[PR #44 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/44), branch `feat/cloud-finance-terms-snapshot-2026-10-05`, dependente da fundação v0.2 da #42 no SHA `468651a`. Main consultada inicialmente `3278a45`/checkpoint #43; fetch final `367c9fa`, sem merge/rebase; fundação não integrada, **MERGE HOLD** por processo de migration antes do startup de produção não verificado. Recusa histórica já corrigida preservada, sem reaplicar P2. [Contrato v1](docs/contrato-termos-monetarios-snapshot-2026-10-05.md) publicado em `9c636d3`; [entrega e retomada](docs/entrega-termos-monetarios-snapshot-2026-10-05.md). Código `96c0c2e` implementado e verificado localmente; revisão/CI remotos pendentes. F1/F2 seguem em entregas separadas. Sem migration de produção, cobrança, custos ou merge próprio.

## Exportação empresarial operacional básica — 05/10/2026

Fatia independente Dev #03 na [PR #45 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/45), base `3278a454ea9ff4697d19d16b86faa011a02bb3a9`, com GPT-6.1 Sol / Ultra. [Contrato v1](docs/contrato-exportacao-empresarial-operacional-2026-10-05.md) publicado cedo em `049e217`; [resultado, SHAs, verificações e retomada](docs/entrega-exportacao-empresarial-operacional-2026-10-05.md) distinguem implementação local, revisão/CI e integração. A base consome #37/`706fd355` e #39/`dec0c027`, preservando a correção dos testes de notificações. Financeiro #42 em HOLD não foi consumido; exportação financeira e auditoria profissional temporal permanecem recortes próprios. Sem schema novo ou produção; merge/fechamento ficam com o orquestrador.

## Orquestração ativa — 05/10/2026

Gabriel autorizou o orquestrador a revisar, integrar e fechar justificadamente PRs em `OGabrielcm/app-agendamentos`; Dev #01/#02/#03 mantêm suas atribuições e não fazem merge. [Plano](docs/orquestracao-cloud-2026-10-05.md), [consulta e retomada](docs/protocolo-revisao-cloud-2026-10-05.md). PR #36 integrada em `c21acd7`, CI pós-merge aprovado; publicação/schema não verificados. Orientações históricas abaixo são superadas quanto a esse estado/autorização.

## G2.2 — prévia de unificação — 05/10/2026

A base `c21acd7ce9ee2aa2532d5130eca4051c0d56641e` integra a PR #36, com [CI pós-merge aprovado](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37324840962); registros anteriores aberta/sem merge são históricos. Na branch `feat/cloud-agenda-2026-10-05`, o [contrato paralelo v0.1](docs/contrato-paralelo-agenda-2026-10-05.md) define prévia autorizada com sobrevivente e origem explícita de cada campo, associações e conflitos, sem escrita. Implementada e verificada localmente; confirmação persistente e integração financeira permanecem pendentes. Nenhum merge/publicação/schema de produção foi executado nesta frente. [Entrega, SHA, testes e composição](docs/entrega-agenda-g22-2026-10-05.md).

## Administração e privacidade — 05/10/2026

Base atual `c21acd7` confirma PR #36 integrada e [CI pós-merge aprovado](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37324840962); descrições antigas de PR aberta são históricas. Primeira fatia readonly de inventário/prévia da conta e encerramento empresarial definitivo na [PR #37 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/37), sem migration/escrita/destruição. Financeiro desconhecido, resolução de agenda e política/estratégia de retenção impedem declarar elegibilidade. [Contrato](docs/contrato-paralelo-privacidade-2026-10-05.md), [comportamento, evidências e pendências](docs/entrega-privacidade-inventario-2026-10-05.md). Sem merge/publicação desta fatia; produção não verificada.

## Auditoria particular suplementar — 05/10/2026

V1.3 verificada localmente na branch `feat/cloud-privacidade-auditoria-2026-10-05`, código `f8ee4f0`, base `c21acd7`, [PR #39 draft](https://github.com/OGabrielcm/app-agendamentos/pull/39). [Contrato e limites](docs/contrato-auditoria-particular-2026-10-05.md), [testes/review/composição](docs/entrega-auditoria-particular-2026-10-05.md). CI/composição pendentes; sem publicação/merge/migration. PR #36 integrada; estados antigos conservam data. Auditoria própria associa ação/recurso/contexto, não apenas ActorId; preservar inventário/PR #37 separado.

## Frente financeira — 05/10/2026

Base comum `c21acd7`, PR #36 integrada. Branch `feat/cloud-financeiro-2026-10-05`; [contrato financeiro](docs/contrato-paralelo-financeiro-planos-2026-10-05.md), estado em PROGRESS. Direitos por contexto/ciclo e condição futura de ausência verificados localmente (280 PostgreSQL, 30 unitários, duas jornadas reais e restore); valores/cálculos não implementados, cortes de calendário pendentes. Sem merge, publicação, produção ou custos nesta frente. Autorização da PR #36 era específica. Registros anteriores conservam suas datas.

## Integração da PR #36 — 05/10/2026

Merge da PR #36 solicitado por Gabriel antes das três novas frentes. Publicação automática ativa em pelo menos um provedor; concluir gates e confirmar pausa ou rodada de publicação autorizada antes de integrar. [Revisão e limites atuais](docs/revisao-pr36-2026-10-05.md), resultado final na PR. Estados de 02/10 abaixo mantêm sua data.

## Continuidade cloud — 02/10/2026

G1.2 reutiliza propostas individuais com escolha explícita/preview pura/lote serializável; cancelamentos incluem leituras e invalidação na transação. G2.1 persiste pares de contatos coincidentes por contexto e decisão pessoas diferentes sem unificar, com nova tabela/FKs Restrict e exportação 2. [Contratos, estado, testes e limites](docs/entrega-retomada-cloud-2026-10-02.md), ADR-50/51. Autorização atual: código/testes/docs/vault/commits/push/PR própria; sem merge, publicação ou migrations de produção. Commits em inglês, nenhum comentário novo no código ou dependência de produção sem aprovação. [PR #36 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/36) aberta; main `66df678`/PR #35 e CI pós-merge confirmados por API. A branch ainda aguarda integração à main/publicação; histórico abaixo mantém suas datas.

**Regra deste arquivo:** cache que carrega em toda sessão. Mantenha **< 200 linhas**. Sem histórico, sem duplicar valores de outros docs. Se uma regra precisa valer 100% das vezes, transforme em hook, não em texto. Teste de poda por linha: "remover isto causaria erro do agente?"

---

## Sobre este projeto

**app-agendamentos.** A v2 contém atuação particular, empresas e permissões por contexto. Gabriel autorizou em 28/09/2026 retirar o protótipo v1 e seus dados fictícios, mantendo contas e operação compartilhadas; ADR-36 e `docs/blueprint-cutover-v2.md` registram o corte. Fonte de produto: `PRD-v2.md` e `docs/regras-negocio-v2.md`; estado: `PROGRESS.md`. Código em revisão não equivale a publicação.

**Stack curta:** C# / .NET 10 (LTS) + ASP.NET Core Web API (Controller→serviços por contexto→EF Core/Npgsql) + PostgreSQL + JWT/cookie (ASP.NET Core Identity) + xUnit/Testcontainers. Backend + Postgres no Railway. Frontend React + Vite + TypeScript na Vercel. Monorepo (`/backend`, `/frontend`).

---

## Áreas sensíveis (peça-assinatura deste projeto)

- **Constraints contextuais de concorrência** (`EXCLUDE USING gist`, ADR-25/27) — qualquer mudança exige testes de PostgreSQL e concorrência real.
- **Criação/cancelamento de `ContextBooking`** — cota, vínculo, espaço, cliente e status convergem no serviço do contexto.
- **Autenticação JWT/sessão e permissões empresariais** — usuário único, `CanManageUsers` global e funções do vínculo consultadas no servidor.

Mudanças nessas três áreas passam pelo gate de review (`/code-review` ou `/security-review`) antes de fechar.

---

## Docs deste projeto (contratos e memória)

| Arquivo                                | Papel                                                                    | Carregue quando                                                                          |
| -------------------------------------- | ------------------------------------------------------------------------ | ---------------------------------------------------------------------------------------- |
| PRD original (externo, não versionado) | Fonte original de produto                                                | Não presumir acesso; usar REQUISITOS.md + decisões aprovadas do ADR como base disponível |
| `REQUISITOS.md`                        | Levantamento formal de Requisitos Funcionais (RF) e Não Funcionais (RNF) | Entrega acadêmica de requisitos; conferir cobertura antes de implementar                 |
| `SDD.md`                               | Contrato técnico histórico do protótipo v1                               | Comparar decisões antigas; não usar como API atual                                       |
| `ADR.md`                               | Log append-only de decisões arquiteturais                                | Antes de propor mudança que contraria decisão existente                                  |
| `ARCHITECTURE.md`                      | Snapshot de como o sistema É hoje                                        | Entender o estado atual sem inferir do código                                            |
| `KNOWLEDGE.md`                         | HD append-only — histórico, glossário, tentativas que falharam           | Antes de propor solução parecida com algo já tentado                                     |
| `RoadMap.md`                           | Plano de entregas por resultado e dependência                            | Localizar em qual etapa estamos                                                          |
| `PROGRESS.md`                          | Estado ativo da rodada atual                                             | Ao iniciar/retomar/fechar qualquer task da rodada                                        |
| `docs/blueprint-cutover-v2.md`         | Escopo, riscos e verificação do corte v1                                 | Antes de editar domínio, esquema ou deploy                                               |
| `vault-app-agendamentos/00 Inicio.md`  | Memória Obsidian com estado, fontes e próximos recortes                  | Ao retomar ou fechar mudança relevante                                                   |
| `docs/auth.md`                         | Notas de auth (JWT, claims, decisões)                                    | Mexer em autenticação (fase 3)                                                           |
| `docs/fluxo-telas.md`                  | Mapa de navegação e fluxos de decisão das telas                          | Base para prototipação no Figma (fase 5) ou ao discutir UX de qualquer tela              |
| `docs/smoke-test.md`                   | Procedimento de smoke test                                               | Verificar produção após deploy (fase 7)                                                  |
| `DESIGN.md`                            | Fonte única de marca/tom visual                                          | Tokens e comportamento da interface implementada                                         |

---

## Padrões (carregar sob demanda — NÃO estão neste arquivo)

| Arquivo                                     | Carregue quando                                                    |
| ------------------------------------------- | ------------------------------------------------------------------ |
| `padroes/refatoracao.md`                    | for tocar código que já existe e funciona                          |
| `padroes/documentos.md`                     | for criar/editar qualquer .md de contrato ou memória               |
| `padroes/engenharia.md`                     | for escrever ou revisar código                                     |
| `padroes/verificacao.md`                    | for marcar qualquer coisa como concluída                           |
| `padroes/agentes.md`                        | for delegar, paralelizar ou escolher modelo                        |
| `padroes/git.md`                            | for commitar ou abrir PR                                           |
| Referência antiga a `padroes/proibicoes.md` | Arquivo ausente; não presumir instruções que não estão disponíveis |
| `padroes/contexto.md`                       | quando a sessão ficar longa ou o agente repetir erro               |
| `skills/INDEX.md`                           | antes de tarefa que tenha skill dedicada                           |

---

## Skills do projeto (`.claude/skills/`)

Instaladas, carregam automaticamente quando o padrão de trigger casa:

- `agendamentos-conventions` — arquitetura em camadas, templates de Controller/Service/Repository, regras de negócio RN da SDD §7
- `ef-core-migrations` — workflow de nova migration EF Core (criar → revisar SQL gerado → aplicar → testar → commit), incluindo a exceção da migration manual da constraint de concorrência
- `pr-checks` — gate ordenado pré-PR (git → build → format → unit → integração → migration check → publish)
- `cicd-infra-helper` — CI/CD e infra (GitHub Actions, Docker, Railway/Vercel)
- `business-analyst-po-helper` — discovery estruturado antes de qualquer feature nova além do PRD

Ver `skills/INDEX.md` para as skills globais relevantes já instaladas nesta máquina.

---

## Ambiente

- **Repo desta cloud:** https://github.com/OGabrielcm/app-agendamentos. Integrações, CI e dependências vigentes no [checkpoint](docs/checkpoint-orquestracao-2026-10-05.md); autorização do orquestrador no plano ativo. Não inferir publicação/schema de produção.
- **Railway:** API e PostgreSQL publicados; operação em docs/operacao.md
- **Vercel:** interface publicada; acesso em README.md
- **Time:** 3 pessoas — 2 dedicadas ao backend (C#), 1 ao frontend, divididos por camada

---

## Onde o projeto está (2026-09-30)

A agenda v2, gestão empresarial, convites, comunicação local e transferência estão publicados. A alteração de horários do acordo está integrada, com publicação pendente por pausa do Railway. Saída do vínculo integrada em `fc7eb0b` pela [PR #33](https://github.com/emmanuelulb/app-agendamentos/pull/33), fora da produção. ADR-47 confirma conclusão automática na data aprovada ou depois, somente após resolução explícita de todos os atendimentos afetados; horário passado e proposta pendente não resolvem um atendimento ainda `Agendado`. Pedido sem resposta não encerra vínculo. Revisão e CI do SHA final aprovadas; publicação fica fora desta rodada. A nova IA permanece pendente. Consultar `PROGRESS.md`, `docs/publicacao-acordo-horarios-pendente.md` e `docs/sdd-v2-saida-vinculo.md` para evidências e próximos passos.

### Continuidade

Retomada de 01/10: exportação pessoal básica e QA Windows verificados localmente na mesma branch, em cópia gravável sob `2026-10-01/task/app-agendamentos-noite`; original preservado. Estado/testes/commits e limites em `docs/retomada-rodada-noturna-2026-10-01.md`. Inferência real, demais recortes e publicação permanecem pendentes.

Rodada local de 01/10: `feat/gabriel-rodada-noturna` sobre `main 78891ef` implementa aviso parcial de duplicidades e primeira fase da IA de agenda. Modelo real ainda pendente; sem integração/publicação. Evidências e continuidade em `docs/fechamento-rodada-noturna-2026-10-01.md`; plano completo e matriz acadêmica ligados ali. A autorização desta sessão limita a entrega a commits locais.

Não reiniciar fases concluídas. A `main` já contém o aplicativo e a descoberta v2; novas alterações entram por PR. Credenciais não entram em Git, logs ou relatório.

### Atenção na continuidade

Os serviços contextuais usam transações serializáveis e traduzem conflitos conhecidos; a verificação no banco continua obrigatória. Reconhecer SQLSTATE em toda a cadeia de exceções do provider. O repositório do protótipo foi retirado. Usar manifesto local dotnet-ef e `--configuration Release` (a opção `-c` do EF seleciona DbContext).

---

**Fim.** Se este arquivo cresceu acima de 200 linhas, aplique o teste de poda por linha e mova o excesso para o doc apropriado.

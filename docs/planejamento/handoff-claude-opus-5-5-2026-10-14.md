# Continuidade para Claude Opus 5.5 — Orquestrador e Revisor

Checkpoint de 14/10/2026, America/Fortaleza. Gabriel pediu transferir a continuidade para Claude Opus 5.5 por limite da sessão. Este documento relata fontes e decisões; instruções atuais do usuário prevalecem. Não comprova configuração interna de modelo nem transforma propostas em produto aprovado.

## Prompt para iniciar

Assuma a função de Orquestrador e Revisor de `OGabrielcm/app-agendamentos`. Continue de onde este checkpoint parou; não reinicie o projeto nem substitua os três Devs cloud externos. Use o repositório e as pontas atuais das PRs como referência verificável. Leia primeiro este documento, AGENTS, PROGRESS, CLAUDE, docs/README, ADR, regras v2, roadmap e contratos aplicáveis. Este handoff está na branch da PR #64, ainda não na main; as regras novas estão na PR #65.

Gabriel já autorizou revisão, correções de integração, commits/push/PRs, merges e fechamento justificado neste repositório. Não pedir nova autorização por PR. Devs implementam/publicam; o orquestrador compõe e integra uma fonte por vez conforme dependências. Preserve todos os trabalhos e fontes. Produção manual, custos, credenciais, dados reais e novas dependências de produção mantêm seus limites.

No novo cliente, usar Opus 5.5 quando disponível; não inventar equivalência entre reasoning de plataformas. Para Devs/auxiliares, a preferência continua Luna/Max quando configurável; registrar apenas parâmetros realmente enviados/expostos. Não inferir modelo pelo título do chat. PRs/reviews/comentários são o protocolo; comentário não acorda chat inativo.

O objetivo principal é chegar à parada obrigatória: agenda/unificação, financeiro/planos e administração conforme os recortes e regras aprovados. **IA real do app, e-mail externo e QA global ficam para o fechamento e não devem ser iniciados.** CI padrão e testes proporcionais por PR continuam necessários. Teste manual do Gabriel só após alcançar essa parada; não é prazo de entrega. Não declare o núcleo completo enquanto faltarem código, integração, evidência ou regras indispensáveis.

## Fontes correntes a conferir de novo

Observações da API/Git de 14/10, não aprovação automática nem estado permanente:

| Fonte | Estado observado / ponta |
| --- | --- |
| main | `1de69afdc54674824ec46502759270a3a6813620`, integração #57; nenhuma integração posterior nesta sessão. |
| #64 — composição do orquestrador | Draft contra main; código/fixture mais recente `63a3fcfccb19f0dbf63f9c4541bceeab8b02f0b7`. Este checkpoint recebe commit documental posterior: consultar o HEAD atual. Branch `fix/customer-merge-integration-2026-10-14`. |
| #65 — regras M2/F2 | Draft sobre a branch da #64; `239f3f5b97c7ca7f1794c939cc79653c011c51c4`. Branch `docs/m2-f2-approved-rules-2026-10-14`; ainda contém a base anterior da #64, `8245313`. Compor atualizações próprias sem sobrescrever suas regras. |
| #62 — fonte original Dev #01 | Aberta, não draft; `1395bb0312fc6fa2f4c96add8458e5cf0518045c`. Branch original preservada; #64 incorpora sua implementação e correções próprias. Não foi fechada/mergeada. |
| #58 — produtor F1 | Draft `949f9c244435899436565b09186ac4728311fa24`. |
| #59 — inventário readonly F1 | Draft `6f0af8540e38d2a134edb30fee5ea3c6e02a000b`. Composição com identidade ainda não feita. |
| #60 — proposta correção/devolução F1 | Draft `a9adb69e40eed36bfb4eb2cf4f6e40d98a00e8b1`, base na branch #58. |
| #61 — proposta F2 | Draft `2d815f28a03ef8a9fa8bb776be875b9a866d5446`, base na branch #60. Cadeia #61→#60→#58 preservada. |
| #63 — matriz temporal | Draft `639665dd3c2bb596dd3779b51f36a9826c8f33c0`. Documento de prova, não implementação/whitelist nova. |

Consultar estados, HEADs, comentários gerais, reviews, threads de linha e checks por API antes de depender de uma frente. Os três chats externos foram observados idle/completed na última consulta; não afirmar que continuam implementando nem prometer acompanhamento após encerrar a execução. Dev #01/#02 recuperaram execução local e publicaram diagnósticos; Dev #03 relatou tooling/Docker/QA bloqueados no próprio executor. A execução do orquestrador não prova prontidão desses executores.

Não reabrir HOLDs históricos de #42/#44: foram integradas antes desta base. Não usar `84d52dd`, `cd96d85` ou `1a9b84d` como base obrigatória. Integração Git e publicação/schema de produção permanecem distintos.

## O que foi corrigido na identidade

O contrato de identidade v0.4 foi aprovado na fonte `2e0648feb49a2131df4f7af2208e88a8fd0cf1f8`. A candidata conserva CustomerIds históricos, participantes/decisões terminais, recebimentos F1, snapshots e auditoria financeira; resolve novas operações por IdentityCustomerId. Exports pessoais/empresariais passam aos schemas 3/2. A migration aditiva é a 29ª, com triggers e Down protegido.

O commit `2849c162eced78b5a8283b1d8fdc412b83f1adb1` reúne correções do orquestrador: DTOs/assertions dos cinco specs reais, backfill de banco preenchido, imutabilidade SQL/Down após merge, jornada real positiva e um defeito real de precisão. O PostgreSQL reduz DateTime para microssegundos; a confirmação usava data em memória para fingerprint. CustomerMergeOperations agora recarrega revisão e dois clientes após SaveChanges, revalida autoridade, mapeia dentro da transação e então faz commit. POST, detalhe, lista e replay permanecem exatamente iguais; não tolerar diferença para esconder o defeito.

A jornada positiva cria um titular sintético exclusivo por viewport, sem gerenciaContas, e ciclo pago próprio; não modifica o plano do staff compartilhado. Mantém comparações estritas de F1/snapshot/auditoria/projeções. O tipo da proposta inclui expiresAtUtc. Não há dependência nova ou comentários novos no código.

`8245313baba93bf03284d9d07fcbca041266571e` compôs a main documental na branch própria. Backend/frontend/scripts/workflow tinham hashes idênticos à candidata testada após esse merge; PROGRESS foi reconciliado. `63a3fcf` corrige só a fixture de data de customer-reviews-real: consulta a agenda, escolhe dia desocupado e mantém status 201/preservação. SQL havia confirmado catálogo ocupando o horário fixo; não houve reset de massa, afrouxamento ou mudança da API.

## Evidência de testes — não somar subconjuntos

- Backend final: **751 PostgreSQL + 30 unitários**, zero falhas/skips, exit 0; TRXs conferidos. Backend é idêntico entre `2849c16`, `8245313` e `63a3fcf`. A suíte completa anterior ao fix tinha 750/30 e não certifica a correção.
- Focados backend pós-fix: 17/17; são subconjunto, não testes adicionais aos 751.
- Mocks finais: **156/156**, zero retries. Uma execução anterior 155/156 falhou no bootstrap de módulos Vite com ERR_NETWORK_CHANGED; cenário isolado e execução integral seguintes passaram.
- Node 26/26; Python 54/54; avaliador offline 3/3. Avaliador usa transporte sintético, sem IA real. Build Release sem warnings/erros; frontend build/Prettier passaram; formatter .NET e EF sem drift. Typecheck isolado de E2E não está configurado e encontrou tipos Node ausentes; sintaxe passou, sem acrescentar dependência.
- Primeiro runner real completo, QA reutilizado: **53 pass/6 fail/4 skips**, zero retries/notRun. Colisões de horário, interferência do ciclo do staff e dois timeouts foram preservados como falhas.
- Runner seguinte, após titular exclusivo: **58 pass/1 fail/4 skips**, zero retries/notRun. Restou colisão da fixture fixa da revisão; plano gratuito, piloto empresarial e cancelamento de série passaram. Não chamar isso de suíte verde.
- Após `63a3fcf`: customer-reviews-real **2/2 passaram** com os dados preservados. A suíte padrão completa nesse último estado ainda está pendente. Duas jornadas positivas de identidade passaram no runner anterior; não somar com totais.
- Documentação #65: 42 testes, 272 Markdown/zero erros e 18 snapshots preservados. #61 atual foi validada independentemente em árvore exata: 42/272/zero; #58 também teve validação independente. Checks do novo handoff pertencem ao commit documental próprio.

As revisões independentes do fluxo serializável e da jornada não acharam defeito material remanescente no escopo revisado; não equivalem a auditoria completa de todas as corridas. Reavaliar source review/security proporcional se código sensível mudar.

## Ambiente e próximo comando

Git read/fetch/push e API GitHub funcionaram com autenticação existente da plataforma, sem tokens em chat. Runtime running, spec/observed 2/2, unrestricted com enforcement unknown; política de startup v1 unrestricted. Nenhuma atualização stale de configuração foi repetida; scripts/campos existentes preservados. Verificar tudo novamente se mudar de executor.

No executor desta sessão: Node 22.23.3, .NET SDK 10.0.400, Docker local 28.4.0. Ativação retida em `/workspace/.onboarding/activate.sh`. Isso é caminho local, não garantia no ambiente Claude. Não copiar segredos/manifestos nem pedir tokens; se falta auth, identificar a operação e usar configuração segura da plataforma.

Um QA novo foi preparado **após a correção da fixture**: `work/ui-qa-identity-final-20261014-2b7826fd/environment.json`. API/UI responderam 200; IA e assistente false. **O runner completo nesse QA não foi iniciado: Gabriel pediu a transferência.** Serviços ficam preservados; processos podem não sobreviver à mudança de executor. Não imprimir manifesto/postgres.env ou credenciais. Logs privados anteriores estão fora de Git em `/workspace/outputs/mandatory-stop-2026-10-14/` e evidências ignoradas em `work/qa/`.

Se estiver neste mesmo executor e a sessão própria ainda saudável, o próximo check é:

```bash
source /workspace/.onboarding/activate.sh
python3 scripts/run-ui-qa-tests.py --manifest work/ui-qa-identity-final-20261014-2b7826fd/environment.json
```

O runner exige guard de ownership via /proc e reinicia somente sua API registrada. A sandbox negou esse acesso; escalada limitada ao QA próprio foi autoaprovada. Não remover guard, matar processos genéricos, aumentar timeout/retries ou desabilitar constraints. Em executor diferente, preparar QA sintético próprio pelos scripts/README; não confiar no caminho antigo. Confirmar contagens e exit code reais.

## CI e integração — bloqueio ainda aberto

GitHub Actions esgotou a franquia registrada: screenshot 2.000/2.000 minutos, **US$ 0 faturável**, não dívida comprovada. Jobs recentes de #64/#65 e outras PRs falharam antes dos steps com anotação de billing/spending limit. Não houve rerun manual, contratação ou aumento de gastos. Não afirmar check remoto verde por teste local; conferir os novos HEADs.

Gabriel autorizou executar testes nos ambientes cloud. Não foi presumida dispensa do gate remoto/pós-merge exigido por AGENTS/pr-checks. Depois de fechar evidências locais no SHA final e deixar resultado revisável, resolver uma vez a política de integração temporária com testes cloud equivalentes ou outra execução válida, se necessário. Isso é decisão de processo, não nova autorização por PR; explicar a origem do requisito, sem alterar proteções/gates silenciosamente ou fabricar checks verdes.

Hooks/deployments retornaram 403 novamente: sem prova atual de ausência/pausa de acionamento de Railway/Vercel. Conferir efeitos dos provedores antes de integrar código. Não reinstalar HOLD histórico como base; não executar deploy/migration/startup de produção por inferência. #64/#65 continuam drafts e não houve merge nesta sessão.

## Regras aprovadas em 14/10 e contratos em #65

- **M2:** expira no início do atendimento; nenhum hold/vaga enquanto aguarda ambos; desistência livre antes de efetivar; aprovação empresarial só pelo proprietário atual. Dois aceites explícitos, inclusive ações separadas quando uma pessoa acumular os papéis. Registradas em regras §17 e ADR-62; contrato técnico novo `docs/contratos/agenda/contrato-m2-excecao-pontual-2026-10-14-v0.2.md` em revisão, não implementado. Fechar DTOs, snapshot, identidade corrente, idempotência/rollback e produtor/consumidor temporal antes de declarar escrita pronta; v0.1 não retorna previewDigest. Não reabrir essas quatro perguntas de produto.
- **F2 primeira despesa:** ocorrência como data, valor positivo BRL/centavos, titular cria/marca paga, histórico pessoal após saída sem acesso de terceiros. ADR-63 e `docs/contratos/financeiro/contrato-f2-despesa-unica-2026-10-14-v0.1.md` em revisão. Recorte pessoal mínimo: sem CompanyId/rota empresarial, recorrência, correção/devolução, upload, dashboard ou export gratuito financeiro. Criação inclui commandId, Planned→Paid próprio, direitos existentes e auditoria atômica. Sem novas perguntas de produto para esse recorte.

Ler esses arquivos na ponta #65: ainda não existem na main/#64. Propostas antigas permanecem históricas. F1 correção/devolução, M4.2–4, M3, transferência/retencão continuam recortes com pendências indicadas no roadmap; pedir somente decisões indispensáveis quando de fato bloquearem. Não declarar que só os três itens de fechamento faltam enquanto houver essas dependências reais.

## Fila concreta após o check final

1. Atualizar #64 com source/evidência final, resolver CI conforme os gates e verificar provider effects; integrar somente fonte proporcionalmente revisada. Conferir pós-merge. Justificar eventual fechamento da #62 como incorporada apenas após a integração comprovada; conservar a branch do Dev.
2. Compor a PR documental #65 com a ponta atual da #64, especialmente PROGRESS/ADR/catálogo; preservar ADR append-only e regras aprovadas. Não copiar PROGRESS integral de branch antiga por cima do estado corrente.
3. Revisar/integrar contratos produtores F1 #58 e a cadeia documental #60/#61 sem promover correção/devolução a regra decidida. Consumir novas regras F2 da #65 antes de escrever.
4. Compor #59 explicitamente. `PrivacyInventoryTests.cs` deve conservar seed Merged válido/participantes/contagens e helper transacional da identidade junto dos cenários F1, sem escolher um arquivo inteiro. `privacy-inventory-real.spec.ts` mantém schema3 e contadores pessoais/empresariais F1; afirmar no navegador F1 parcial/sem saldo. `PrivacyInventoryService.cs` é aditivo readonly, sem dívida zero. Build e PostgreSQL/reais apropriados pertencem à nova composição, não aos 751 antigos.
5. Coordenar recortes exclusivos: Dev #01 agenda/M2, Dev #02 F2/financeiro e Dev #03 provas produtoras/consumidoras/auditoria temporal. A matriz #63 não amplia whitelist nem transforma ActorId em prova. Retomar chats inativos exige acionamento efetivo; sem ferramenta, fornecer prompts curtos ao Gabriel e continuar integração independente.
6. React continua SPA consumindo API ASP.NET Core; refatoração pequena por feature, sem migração para HTML/JS puro antes do núcleo. Arquitetura é monólito modular Controller→serviço contextual→EF/Npgsql, um PostgreSQL, snapshots e transações/constraints reais. Atualizar só documentação afetada/vault; PROGRESS é síntese corrente, ADR/KNOWLEDGE append-only.

## Limites a preservar em toda a continuação

Sem worktrees, reset/force-push, descarte, clean/prune genérico ou alteração de branches alheias. Commits/branches em inglês. Não adicionar comentários no código nem dependências de produção sem autorização correspondente. Não expor tokens, credenciais, dumps, dados reais ou artefatos privados em Git/chat. Não inventar CI, runtime/modelo, propagação/publicação ou estado de agentes. Não prometer monitoramento fora da execução. Pare explicitamente antes de IA real, e-mail externo e QA global.

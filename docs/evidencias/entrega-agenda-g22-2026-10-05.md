# Entrega G2.2 — prévia autorizada de unificação — 05/10/2026

Branch `feat/cloud-agenda-2026-10-05`, base remota confirmada `c21acd7ce9ee2aa2532d5130eca4051c0d56641e`. Fonte de aplicação/testes verificada: `edd63ff96ce2b25ed9ef23dcd4dd00623a7475aa`; consolidação documental posterior não altera esses fontes. Contrato v0.1 publicado antes do código em `22b7706`. PR em rascunho indicada na resposta de entrega; integração/publicação/schema de produção não executados ou verificados nesta frente.

## Resultado e limites

Titular particular, proprietário ou gestor com ClientesGerir escolhe explicitamente sobrevivente e origem de nome/e-mail/celular/situação de um par Pending. A API retorna cadastro proposto, diferenças, inventário das associações reais e contagem de conflitos, sem detalhes de agenda/financeiro/tokens. PostgreSQL RepeatableRead/READ ONLY, validação contextual e autorização reconsultada depois do snapshot. Nenhum cliente, revisão, atendimento, proposta, link, aviso, auditoria ou snapshot é alterado. Different permanece decidido; contato coincidente não comprova identidade.

A interface exige todas as escolhas, invalida resposta quando elas mudam e descarta respostas de contexto/sessão/revisão anteriores. Recuperação trata entrada inválida, falta de acesso, fatos alterados, erro de rede e resposta inválida. E-mail longo no celular foi corrigido reutilizando `detail-list`, sem CSS global novo. Não existe confirmação persistente. O fingerprint v0.1 é consultivo; mesma contagem não comprova mesmos fatos/versões para uma futura escrita.

## Evidências locais

Somente dados sintéticos e bancos descartáveis PostgreSQL 18.6. Chromium instalado 151.0.7922.173 em 1440/390 px; download do executável gerenciado Playwright foi recusado por política de rede, sem bypass. Configuração alternativa de lançamento ficou em `work/qa`, ignorada pelo Git.

| Critério | Comando/evidência | Resultado |
| --- | --- | --- |
| Preservação da base G1.2/G2.1/exportação 2/auditoria | `dotnet test ... --filter 'FullyQualifiedName~CustomerDuplicateReviewTests|FullyQualifiedName~SeriesProposalTests|FullyQualifiedName~PersonalExport|FullyQualifiedName~CompanyAudit'`; `work/qa/agenda-baseline/*.trx` | Baseline 59/59, zero falhas/ignorados |
| G2.2, isolamento, escolhas, conflitos e revogação durante leitura | `CustomerMergePreviewTests`, `work/qa/agenda-preview/postgres-focused/*.trx` | 10/10 PostgreSQL, zero falhas/ignorados; comparação de registros completos antes/depois |
| Regressões da solução, concorrência, persistência, exportação e permissões | `dotnet test Agendamentos.slnx -c Release --no-build --logger trx --results-directory work/qa/agenda-preview/final-dotnet` | 278/278 PostgreSQL e 30/30 unitários, zero falhas/ignorados |
| Interface e G2.1 anterior | Playwright config temporária, `customer-merge-preview.spec.ts customer-reviews.spec.ts` | 30/30 simulados, zero retries; mock não comprova persistência |
| E-mail longo móvel | Novo cenário em `customer-merge-preview.spec.ts` | 1/1 simulado adicional, conteúdo integral e largura <=390 px |
| Jornada real desktop/celular | `customer-merge-preview-real.spec.ts`; `work/qa/agenda-preview/real-verified-results.json` e `real-verified-artifacts/**/customer-merge-preview.png` | 2/2 com API/PostgreSQL, zero retries; ambos sobreviventes/fontes, inventário, link/proposta/atendimento/clientes/revisão preservados |
| Compilação/formatação/modelo | Build .NET Release, dotnet format verify, frontend build/Node/Prettier, EF has-pending-model-changes e publish local | Aprovados; .NET zero warnings/errors, EF sem drift; publish em work/qa, sem deployment |
| Revisão independente | Agente em contexto limpo, API/testes/UI e contratos | Nenhum gap confirmado pendente; 404/409 reconciliado com G2.1 e overflow de e-mail corrigido |

As primeiras jornadas reais falharam por seletores exatos de label que incluíam texto das opções e por regex de situação aplicada ao texto concatenado de dt/dd. Os seletores foram substituídos pelo nome acessível exato do combobox e a situação pelo dd correspondente; nenhuma asserção de preservação foi afrouxada. Logs/artefatos anteriores permanecem em `work/qa/agenda-preview`. O formatter inicialmente apontou whitespace; correção limitada aos arquivos G2.2 foi seguida por verify/build/testes aprovados.

## Composição e contratos

- `e064592`: API/testes/componente/specs de prévia; mudança `partial` no serviço e dois endpoints nos controllers existentes.
- `edd63ff`: conexão mínima isolada no `CustomerDuplicateReviewPanel.tsx` e descarte do estado da prévia.
- Documentação central/ADR/vault em commit separado. Nenhuma mudança em AppDbContext, Program/DI, migrations, snapshot, navegação/rotas globais ou CSS.
- Contrato próprio: [agenda v0.1](../contratos/agenda/contrato-paralelo-agenda-2026-10-05.md), implementado somente para leitura.
- Consumido por fetch/leitura, sem alterar branch alheia: financeiro v0.1 em `387753372407e3751c33d659c81c7c55bcbbd6cc`, maturidade proposta de integração. Esse checkpoint altera somente o arquivo do contrato; não contém inventário/FKs financeiros implementados ou QA integrado. Direitos não substituem autorização; ausência sem versão aceita é condição desconhecida. Não há alegação de integração financeira completa.

## Continuidade

Confirmação persistente G2.2 exige representação durável origem/sobrevivente/decisão, revalidação completa e concorrência serializável/rollback, preservando as referências financeiras reais quando forem implementadas. Backfill/reabertura não estão aprovados implicitamente. G3 avança em PR própria de quantidade inteira/variantes, sem refazer G1.2; lifecycle restante de catálogo/snapshots mantém recorte próprio. M2/M3 dependem de acordo/autorização/condições aceitas versionadas reais. M4 escrita depende das quatro decisões pendentes em [plano normativo](../contratos/agenda/plano-m4-fechamento-data-2026-10-01.md); proposta apresentada a Gabriel neste chat, ainda sem resposta, não foi aplicada.

IA real, transporte externo e campanha global UX/outros navegadores/demo continuam para fechamento; testes locais desta funcionalidade estão nesta fatia. Sem merge, publicação, migration de produção, custos, download de modelos, exclusão de dados reais, alteração de permissões/credenciais existentes ou mensagens externas.

## Ambiente e modelo

A skill `cloud-environment-onboarding:setup` não estava disponível no catálogo/checkout; preparo seguiu README e `cloud-environment-runtime`. .NET10.0.400 e Node22.23.3 em `/workspace/.tools`, Docker28.4.0 saudável. Restore pelos lockfiles; nenhum cache/processo/manifesto/credencial anterior foi presumido. Sessão QA própria em `work/ui-qa-agenda-20261005`, com segredos privados ignorados pelo Git.

Configuração selecionada e efetivamente despachada para implementação/revisão: `gpt-6.1-sol`, reasoning `ultra`. Os subagentes e o ambiente não expõem metadados independentes para conferir a identidade/effort efetivos do runtime; isso permanece não verificável. O orquestrador é identificado pelas instruções da sessão como Codex baseado em GPT-6. Esse uso não corresponde a inferência da IA do aplicativo.

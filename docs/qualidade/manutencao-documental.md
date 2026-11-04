# Manutenção documental

O [índice](../README.md) e o [contrato JSON](../documentation-contract.json) compõem a navegação e o inventário verificável. [AGENTS](../../AGENTS.md) define precedência/limites; [PROGRESS](../../PROGRESS.md) concentra o estado corrente. Atualize somente documentos afetados; preserve ADR/KNOWLEDGE e a proveniência das evidências.

## Fluxo de alteração

1. Identifique o papel: produto, contrato, proposta, operação, qualidade, planejamento, evidência ou histórico. Não converter proposta em aprovação nem relatório em instrução atual.
2. Adicione o Markdown ao inventário `documents`, com `path`, `role`, `domain` e `status`. O `status` precisa estar na lista `statuses` do contrato; o [índice](../README.md#status) explica cada valor. Os metadados descrevem finalidade documental, nunca comprovam lançamento da aplicação.
3. Use caminhos relativos canônicos e fragmentos existentes. Em renome, reconcilie consumidores; registre `moves` e conserve atalho quando referências anteriores exigirem. Atalhos usam `canonical` e link direto; ciclos não são permitidos.
4. Preserve originais integrais de entradas condensadas como snapshots com `source_path`, SHA Git completo e SHA-256. Nunca reescrever o conteúdo congelado. Histórico comum continua na validação corrente.
5. Execute os comandos abaixo. Registre fonte, resultado e limites no PR/PROGRESS antes de integrar.

```bash
python3 -B scripts/tests/test_documentation_validation.py
python3 -B scripts/validate-docs.py --root . --contract docs/documentation-contract.json
```

O workflow [Documentation CI](../../.github/workflows/docs.yml) executa em PR/push sem filtro de paths, com histórico Git completo para verificar snapshots. O CI existente conserva seus gates; tooling novo em scripts/workflows pode acionar a suíte da aplicação mesmo sem mudar seu comportamento.

## Contrato e limites

`required` exige entradas/políticas/tooling; `required_links` exige navegação crítica; `entrypoints` limita linhas e bytes UTF-8; `moves` exige destino canônico e atalho declarado. Todo Markdown rastreado e novo não ignorado precisa de registro. Um arquivo somente em cache/artefato ignorado não satisfaz link ou inventário. Saída 0 indica sucesso, 1 defeitos documentais, 2 erro de configuração/descoberta.

O parser cobre links Markdown/imagens/referências, wikilinks/aliases do vault, fragmentos com headings ATX/Setext, duplicados, Unicode, âncoras explícitas e IDs de bloco. Ignora exemplos dentro de fences/code, comentários HTML e frontmatter. É um subconjunto documentado, não renderizador CommonMark/YAML/HTML completo. URLs externas são contadas sem rede; frontmatter/paths em código ou configurações não são validados semanticamente. CI documental não verifica rotas HTTP, autorização, deploy ou validade de evidência de produto.

Snapshots validam bytes/hash contra `git show` do caminho/SHA original. Seus links são diagnosticados separadamente no contexto original; problemas antigos permanecem no relatório e não certificam links correntes. Apenas os registros com prova explícita de snapshot recebem esse tratamento; classificar algo como histórico não o isenta do gate.

Para demonstrar o baseline exato sem alterar o checkout, extraia `git archive <SHA>` e forneça ao modo `--links-only --files-from <inventário JSON>` a lista de caminhos de `git ls-tree`. Esse modo é evidência histórica, sem inventário/budgets/compatibilidade, e não substitui o comando completo usado pelo CI.

Os budgets iniciais e critérios estão no [plano](../planejamento/organizacao-repositorio-2026-10-08.md). Exceder um budget exige revisar a responsabilidade da entrada ou justificar uma alteração explícita do contrato. Não esconder texto corrente em snapshot para conseguir aprovação.

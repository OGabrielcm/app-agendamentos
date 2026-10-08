# Organização documental — evidências de 08/10/2026

Escopo autorizado na [issue #53](https://github.com/OGabrielcm/app-agendamentos/issues/53), com [plano e mapa publicados antes dos movimentos](https://github.com/OGabrielcm/app-agendamentos/issues/53#issuecomment-6059231967). Base auditada: `a92f7ff1618556812cf22674112a1a4298c3a6f1`. [Plano](../planejamento/organizacao-repositorio-2026-10-08.md), [catálogo](../documentation-contract.json), [índice](../README.md) e [estado corrente](../../PROGRESS.md).

## Resultado local

| Verificação | Resultado e limite |
| --- | --- |
| Baseline exato | `git archive` + inventário de `git ls-tree`: 177 Markdown, 24 destinos ausentes e um fragmento inválido. O reconhecimento não confunde URLs externas com defeitos locais. |
| Organização | 140 documentos movidos, 69 atalhos preservados e links canônicos reconciliados; propostas, contratos parciais e evidências conservam sua maturidade. |
| Preservação | 18 snapshots integrais conferidos contra `git show`/SHA-256; ADR e KNOWLEDGE idênticos; os 396 arquivos originais não Markdown permanecem byte a byte, incluindo aplicação, schema, locks e scripts preexistentes. |
| Tooling | 42 testes documentais passaram. Cobertura inclui falhas/correções de destinos, renomes antes do staging, fragmentos, Unicode/espaços, ambiguidade do vault, inventário/compatibilidade, adulteração de snapshots e exits 0/1/2. |
| Links/inventário corrente | Validador completo sem defeitos nas fontes correntes, com inventário não vazio e budgets cumpridos. Snapshots verificam origem separadamente; o fragmento inválido do README original continua diagnosticado no histórico. |
| Revisão | Revisões independentes de arquitetura/proveniência e entradas/autorizações; achados de schema da exportação, estado de integração do assistente e literal histórico corrompido foram corrigidos e reconferidos. |

Comandos de evidência local:

```bash
python3 -B scripts/tests/test_documentation_validation.py
python3 -B scripts/validate-docs.py --root . --contract docs/documentation-contract.json
git diff --check
```

O teste do baseline usou o novo validador sobre extração do SHA de origem, com `--links-only --files-from` e saída esperada 1. Inventários/relatórios JSON de execução ficam em `work/documentation-organization-20261008/`, ignorado; não servem como dependência dos links ou do CI. O catálogo versionado contém a prova reproduzível dos snapshots, mapa e budgets.

## Integração e limites

Os resultados acima são locais. Revisão da PR, CI da fonte exata e confirmação pós-merge serão registrados na issue/PR e reconciliados em PROGRESS. O workflow documental novo roda em PR/push sem filtro; scripts/workflows acionam também o CI completo já existente. Um run de outro SHA não aprova a fonte final.

Não foram alterados aplicação, modelo/migrations, dependências de produção, executáveis operacionais, dados reais, credenciais ou configuração de publicação. Os trabalhos externos permanecem preservados. O panorama de [arquitetura](../../ARCHITECTURE.md) descreve a implementação conferida: SPA React/Vite, host .NET por módulos, serviços contextuais/EF Core e PostgreSQL compartilhado; não promete inferência real de IA, entrega de e-mail ou produção atual.

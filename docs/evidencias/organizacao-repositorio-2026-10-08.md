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

Os resultados locais foram publicados na [PR #55](https://github.com/OGabrielcm/app-agendamentos/pull/55), fonte `7b7c897ac1255edd2275a205498a95717fb15fd7`, integrada em `f43bbd9fbb38fc56a51276fb82d35c24f64f2974`. [Revisão da fonte](https://github.com/OGabrielcm/app-agendamentos/pull/55#pullrequestreview-5456350973). Pais do merge conferidos e árvore Git `4609e83f3b9a4b8c488e873d3e44afc8b563d946` idêntica à ponta e ao merge de teste da PR. O workflow documental novo roda em PR/push sem filtro; scripts/workflows acionam também o CI completo já existente. Um run de outro SHA não aprova a fonte final.

| Fonte/evento | Backend/frontend CI | Documentation CI |
| --- | --- | --- |
| `7b7c897`, push | [37774878533 — success](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37774878533) | [37774878675 — success](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37774878675) |
| `7b7c897`, PR | [37774942411 — success](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37774942411) | [37774942396 — success](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37774942396) |
| `f43bbd9`, pós-merge | [37777086220 — success](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37777086220) | [37777086256 — success](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37777086256) |

O verify da fonte publicada confirmou 744 PostgreSQL/30 unitários, 54 Python (12 existentes + 42 novos) e EF sem drift. Seis entradas passaram de 271.719 para 32.017 bytes UTF-8 (88,2%) e de 1.409 para 318 linhas; o fechamento documental posterior pode ajustar esses totais dentro dos budgets. A PR também confirmou 57 jornadas reais/quatro skips condicionais existentes, zero inesperados/flaky e `notRun:[]`; contagens de mocks e jornadas permanecem separadas nos artefatos da respectiva fonte.

Não foram alterados aplicação, modelo/migrations, dependências de produção, executáveis operacionais, dados reais, credenciais ou configuração de publicação. Os trabalhos externos permanecem preservados. O panorama de [arquitetura](../../ARCHITECTURE.md) descreve a implementação conferida: SPA React/Vite, host .NET por módulos, serviços contextuais/EF Core e PostgreSQL compartilhado; não promete inferência real de IA, entrega de e-mail ou produção atual.

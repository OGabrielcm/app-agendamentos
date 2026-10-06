# Composição local dos termos monetários com a fundação — 05/10/2026

**Consulta posterior:** a [revisão isolada da PR #44](revisao-pr44-2026-10-05.md) reconcilia fonte, nova base documental, CI primária e HOLD atuais; as consultas abaixo preservam o histórico da entrega.

Clone compartilhado próprio `/tmp/orchestrator-money-composition`, branch `feat/orchestrator-money-composition-2026-10-05`. Base monetária `9dd91f6aa47213653855b106c902bcdecaca172b`; correção revisada e documentação em `abaa1d75391521980e364747dcde679d097e8fcc`. Composição local sem fast-forward com a fundação `c23fb337ae2cabc6dca38b73734ddbf106f3f50a`, que reúne financeiro, exportação, catálogo e runner #47. Sem push ou merge remoto.

Foram resolvidos 13 blocos em 12 arquivos: ADR, AGENTS, ARCHITECTURE, CHANGELOG, CLAUDE, PROGRESS, README, Program, API, roadmap e duas entradas do vault. As adições documentais foram preservadas. Program mantém a captura financeira e acrescenta serviço/cache da exportação; a API conserva a distinção entre fundação sem valores e extensão monetária. ADR-55 financeiro e ADR-56 exportação permanecem; somente o ADR monetário novo passa a ADR-57. ContextBookings e SDD compuseram automaticamente.

Os três arquivos do patch monetário SHA256 `9e11b80e9ea4946c47d4eb69bd6647b40c5c582093254e9833561bc10972fd81`, domínio financeiro, captura e Data/schema permanecem idênticos à preparação `abaa1d7`. O runner #47 e seus testes permanecem idênticos à fundação consumida. [Precisão e limite da UI histórica](correcao-entrada-monetaria-pr44-2026-10-05.md) continuam válidos: consulta mínima por ID conhecido não equivale a uma lista própria histórica após saída.

## Verificação proporcional da composição

| Gate local                                    | Resultado conferido                                                                            |
| --------------------------------------------- | ---------------------------------------------------------------------------------------------- |
| Restore locked e ferramenta EF local          | Ambos aprovados                                                                                |
| Release, nó único                             | Zero avisos ou erros                                                                           |
| Formatter .NET completo                       | Sem alterações necessárias                                                                     |
| EF pending-model                              | Sem drift; não aplica migration                                                                |
| Publish Release local                         | Pacote produzido, sem deployment                                                               |
| Unitários .NET                                | 30 aprovados, zero falhas ou skips no TRX                                                      |
| Python existente                              | 12 aprovados: 11 runner/guard e um backup/restore descartável                                  |
| Frontend build e Prettier                     | Aprovados                                                                                      |
| Node, importação dos três arquivos de testes  | 25 individuais aprovados                                                                       |
| Playwright da entrada monetária, 1440/390 px  | 8 aprovados; callbacks simulados, sem API real                                                 |
| Playwright mocked completo após fixture final | 97 casos/97 execuções aprovados em 131,6 s; um worker, zero retries/skips/flaky/falhas no JSON |
| PostgreSQL real selecionado                   | 36 aprovados, zero falhas ou skips no TRX                                                      |

O Chromium local usa override ignorado `.mts`; a suite usa mocks, sem API real. Os logs do Vite registram fontes fora da allow list pelo symlink do cache de node_modules; o gate comprova comportamento funcional, não renderização dessas fontes.

O TRX real contém 13 casos de captura financeira, seis estados efetivos de exportação/plano, nove de lifecycle do catálogo, sete de direitos de plano e um de atendente retornando sem grant atual. Execução com PostgreSQL descartável e dados sintéticos; não representa a suite completa do CI. O backup/restauração conferiu 27 migrations, 31 tabelas, cinco constraints, dez registros sintéticos e inventário restaurado idêntico. A tentativa inicial de descoberta sob sandbox não abriu o socket do runner e não conta como teste aprovado; a execução real posterior produziu o TRX acima.

Logs, TRXs, comandos, durações e resoluções estão em `work/qa/money-composition/`, ignorado pelo Git. Árvores antes da atualização das fixtures: backend `8bb369e6e263588a6eb8ccfc002c867cfe6d0d6d`, API `9ba6b78abe454cf9331097e0226f58f7038537a1`, frontend/src `7de6dae16aa3c45630f5415adcfa8acf17b648d4`, scripts `18b7a3bec55f61796f48363831a7ee2ae23932b8`. O registro JSON conserva também as árvores dos dois pais e de Data/Finance, para conferir uma atualização limitada às fixtures.

A CI remota de `c23fb337` falhou no gate de mocks da exportação; não está declarada verde. O sucessor `39d28d060672e1ecc6acb7e0b32157db83f85d9a` foi incorporado em novo merge local: somente fixture de direitos da exportação, sua documentação e PROGRESS, com resolução aditiva deste último. Backend, API, frontend/src, scripts e os três arquivos monetários revisados permanecem idênticos à composição já testada; os 36 PostgreSQL não foram repetidos. [Evidência da fixture](correcao-fixtures-exportacao-financeiro-2026-10-05.md) distingue baseline 4/4 falhos, correção 4/4 e 89 mocks aprovados na fundação; CI renovada pendente. O sucessor test-only `cd96d858eea063cf257165201f781f2003d928c6` também foi incorporado: assertion da exportação real passa a exigir o texto exato `Empresa sem operação habilitada`, mais documentação/PROGRESS com resolução aditiva. Aplicação, backend, schema, mocks, Node, runner e os três arquivos monetários permanecem idênticos a `4690bc7`; não foram repetidos os 36 PostgreSQL, 97 mocks ou 25 Node. A evidência real da #42 registra baseline falho e quatro jornadas corrigidas aprovadas em 9,1 s, sem retry/skips/flaky, preservando 409 → reparo → 200/download, privacidade e headers; não é uma nova execução dessas jornadas na composição monetária. CI renovada da árvore final continua pendente. CI completa e publicação pertencem ao coordenador. **MERGE HOLD de #42/#44 permanece pelo processo de migrations antes do startup de produção não verificado**; nenhuma migration ou operação de produção foi executada.

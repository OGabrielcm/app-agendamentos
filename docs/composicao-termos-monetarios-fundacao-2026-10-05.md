# Composição local dos termos monetários com a fundação — 05/10/2026

Clone compartilhado próprio `/tmp/orchestrator-money-composition`, branch `feat/orchestrator-money-composition-2026-10-05`. Base monetária `9dd91f6aa47213653855b106c902bcdecaca172b`; correção revisada e documentação em `abaa1d75391521980e364747dcde679d097e8fcc`. Composição local sem fast-forward com a fundação `c23fb337ae2cabc6dca38b73734ddbf106f3f50a`, que reúne financeiro, exportação, catálogo e runner #47. Sem push ou merge remoto.

Foram resolvidos 13 blocos em 12 arquivos: ADR, AGENTS, ARCHITECTURE, CHANGELOG, CLAUDE, PROGRESS, README, Program, API, roadmap e duas entradas do vault. As adições documentais foram preservadas. Program mantém a captura financeira e acrescenta serviço/cache da exportação; a API conserva a distinção entre fundação sem valores e extensão monetária. ADR-55 financeiro e ADR-56 exportação permanecem; somente o ADR monetário novo passa a ADR-57. ContextBookings e SDD compuseram automaticamente.

Os três arquivos do patch monetário SHA256 `9e11b80e9ea4946c47d4eb69bd6647b40c5c582093254e9833561bc10972fd81`, domínio financeiro, captura e Data/schema permanecem idênticos à preparação `abaa1d7`. O runner #47 e seus testes permanecem idênticos à fundação consumida. [Precisão e limite da UI histórica](correcao-entrada-monetaria-pr44-2026-10-05.md) continuam válidos: consulta mínima por ID conhecido não equivale a uma lista própria histórica após saída.

## Verificação proporcional da composição

| Gate local                                   | Resultado conferido                            |
| -------------------------------------------- | ---------------------------------------------- |
| Restore locked e ferramenta EF local         | Ambos aprovados                                |
| Release, nó único                            | Zero avisos ou erros                           |
| Formatter .NET completo                      | Sem alterações necessárias                     |
| EF pending-model                             | Sem drift; não aplica migration                |
| Publish Release local                        | Pacote produzido, sem deployment               |
| Frontend build e Prettier                    | Aprovados                                      |
| Node, importação dos três arquivos de testes | 25 individuais aprovados                       |
| Playwright da entrada monetária, 1440/390 px | 8 aprovados; callbacks simulados, sem API real |
| PostgreSQL real selecionado                  | 36 aprovados, zero falhas ou skips no TRX      |

O TRX real contém 13 casos de captura financeira, seis estados efetivos de exportação/plano, nove de lifecycle do catálogo, sete de direitos de plano e um de atendente retornando sem grant atual. Execução com PostgreSQL descartável e dados sintéticos; não representa a suite completa do CI. A tentativa inicial de descoberta sob sandbox não abriu o socket do runner e não conta como teste aprovado; a execução real posterior produziu o TRX acima.

Logs, TRXs, comandos, durações e resoluções estão em `work/qa/money-composition/`, ignorado pelo Git. Árvores antes da atualização das fixtures: backend `8bb369e6e263588a6eb8ccfc002c867cfe6d0d6d`, API `9ba6b78abe454cf9331097e0226f58f7038537a1`, frontend/src `7de6dae16aa3c45630f5415adcfa8acf17b648d4`, scripts `18b7a3bec55f61796f48363831a7ee2ae23932b8`. O registro JSON conserva também as árvores dos dois pais e de Data/Finance, para conferir uma atualização limitada às fixtures.

A CI remota de `c23fb337` falhou no gate de mocks da exportação; não está declarada verde. Correção das fixtures e novo HEAD da #42 ainda serão incorporados com evidência própria. CI completa e publicação pertencem ao coordenador. **MERGE HOLD de #42/#44 permanece pelo processo de migrations antes do startup de produção não verificado**; nenhuma migration ou operação de produção foi executada.

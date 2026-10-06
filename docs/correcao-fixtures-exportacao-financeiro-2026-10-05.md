# Fixture de exportação após composição financeira

05/10/2026. A CI da composição financeira `c23fb337ae2cabc6dca38b73734ddbf106f3f50a`, [PR 37387675916](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37387675916), aprovou o backend, mas registrou quatro mocks de exportação falhos e 85 aprovados. O checkout real da PR foi `c1e6d49d48f2006901b5a7980ab6cc5e1603995a`, composição sintética com a main `9dce9c8`.

A fixture empresarial retornava `200 []` para `/api/v2/empresas/{id}/direitos`. A interface composta exige o DTO de direitos; `PlanRightsPanel` encontrou `pendingReasons` ausente. A reprodução local executou os quatro casos originais uma vez, com quatro falhas, antes de alterar a fixture.

O único ajuste de teste adiciona 21 linhas ao handler da spec de exportação, retornando o DTO completo `Inactive` coerente com `PlanEntitlementService`. Preserva direitos por papel, ausência de criação financeira e `debtState: Unknown`. Todas as assertions de resposta atrasada, troca de empresa, logout, empresa divergente e delegado permanecem. Nenhum arquivo de aplicação, grant, limite, migration ou dependência foi alterado.

Depois da correção, quatro casos afetados aprovados em 7,7s e a suíte completa de **89 mocks aprovada em 2,2min**, um worker, zero retries, falhas, skips ou flaky. Prettier e diff-check aprovados. Revisão independente conferiu o DTO e a preservação das assertions. O arquivo corrigido tem SHA256 `d81d4cde7fc3c7116a3627d57c9250b6296b90b88d2c070683da050f4a0067cd`.

Artefatos locais sanitizados em `/tmp/orchestrator-company-export-mock-evidence/`: patch `fixture-fix.diff`, JSONs, logs, screenshots e `changed-files.json`. Mocks comprovam o comportamento da interface com callbacks sintéticos; não são prova de API ou persistência real. Os 98 PostgreSQL da correção de política não foram repetidos, pois o backend e a interface de produção permanecem idênticos.

## Expectativa de estado na jornada real de exportação

A CI renovada de `39d28d060672e1ecc6acb7e0b32157db83f85d9a`, [push 37389074223](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37389074223), aprovou backend e mocks, mas registrou 48 jornadas reais aprovadas, uma falha e quatro skips condicionais. O arquivo de exportação tinha três passes e uma falha. A assertion da empresa inativa ainda esperava `Rascunho sem assinatura ativa`; `PlanRightsPanel` já apresenta `Empresa sem operação habilitada`.

A reprodução isolada confirmou uma falha em 17,7s nessa assertion, com o estado correto e o botão de exportação presentes no DOM. Somente a assertion foi atualizada para o texto exato. O arquivo real completo passou **4/4 em 9,1s**, zero retries, skips, flaky ou erros. Preservados: desktop/celular, whitelist, headers no-store, exclusão de contas/senhas/atendimento particular, ausência de arquivo no 409 real, restauração da referência em finally e recuperação 200/download. Revisão independente conferiu o diff e os JSONs.

Hash SHA256 da spec corrigida: `d9dbc5cf3c1f06f9834a0ee87f4db70e02103ac28242ae8e878cba42689228be`. Evidências locais sanitizadas em `/tmp/orchestrator-company-export-real-evidence/`, incluindo `baseline.json`, `final.json`, `privacy-headers.json` e `state-assertion-fix.diff`. PostgreSQL, API e Chromium próprios; nenhum recurso de produção ou outro checkout foi usado. A aplicação e os mocks não mudaram com esta assertion, e os 98 PostgreSQL e 89 mocks anteriores não foram repetidos.

Publicação do candidato corrigido exige consulta de CI nova. **#42/#44 mantêm MERGE HOLD** pelo comando efetivo de migrations antes do startup no Railway ainda não confirmado; estas correções não verificam ou configuram produção.

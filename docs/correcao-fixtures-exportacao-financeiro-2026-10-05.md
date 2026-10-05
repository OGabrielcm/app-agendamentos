# Fixture de exportação após composição financeira

05/10/2026. A CI da composição financeira `c23fb337ae2cabc6dca38b73734ddbf106f3f50a`, [PR 37387675916](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37387675916), aprovou o backend, mas registrou quatro mocks de exportação falhos e 85 aprovados. O checkout real da PR foi `c1e6d49d48f2006901b5a7980ab6cc5e1603995a`, composição sintética com a main `9dce9c8`.

A fixture empresarial retornava `200 []` para `/api/v2/empresas/{id}/direitos`. A interface composta exige o DTO de direitos; `PlanRightsPanel` encontrou `pendingReasons` ausente. A reprodução local executou os quatro casos originais uma vez, com quatro falhas, antes de alterar a fixture.

O único ajuste de teste adiciona 21 linhas ao handler da spec de exportação, retornando o DTO completo `Inactive` coerente com `PlanEntitlementService`. Preserva direitos por papel, ausência de criação financeira e `debtState: Unknown`. Todas as assertions de resposta atrasada, troca de empresa, logout, empresa divergente e delegado permanecem. Nenhum arquivo de aplicação, grant, limite, migration ou dependência foi alterado.

Depois da correção, quatro casos afetados aprovados em 7,7s e a suíte completa de **89 mocks aprovada em 2,2min**, um worker, zero retries, falhas, skips ou flaky. Prettier e diff-check aprovados. Revisão independente conferiu o DTO e a preservação das assertions. O arquivo corrigido tem SHA256 `d81d4cde7fc3c7116a3627d57c9250b6296b90b88d2c070683da050f4a0067cd`.

Artefatos locais sanitizados em `/tmp/orchestrator-company-export-mock-evidence/`: patch `fixture-fix.diff`, JSONs, logs, screenshots e `changed-files.json`. Mocks comprovam o comportamento da interface com callbacks sintéticos; não são prova de API ou persistência real. Os 98 PostgreSQL da correção de política não foram repetidos, pois o backend e a interface de produção permanecem idênticos.

Publicação do candidato corrigido exige consulta de CI nova. **#42/#44 mantêm MERGE HOLD** pelo comando efetivo de migrations antes do startup no Railway ainda não confirmado; esta correção não verifica ou configura produção.

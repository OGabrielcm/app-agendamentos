# Composição local de financeiro e exportação operacional

05/10/2026. Branch própria `feat/orchestrator-finance-composition-2026-10-05`, base de trabalho `2cd282bca487b3fd21554f94faedc80feb868353`. A composição já consome a fundação financeira `842514facb3a21a3d7a7e31bf06aee541f1cf1cd` e exportação/catálogo/séries `729cbd3538be67b33b9aef6b5b9a591538540b2c`. Esta correção é necessária ao integrar #42 à exportação #45; não aponta falha da fatia #45 isolada em sua base anterior ao financeiro.

## Resultado

`settings.operationEnabled` e `settings.spaceLimit` da exportação passam a usar `PlanEntitlementPolicy`, a mesma política aprovada que determina a operação e capacidade atuais da empresa. Ambas as leituras usam o `AppDbContext` da exportação, a transação PostgreSQL `RepeatableRead` readonly e o instante `exportedAtUtc` já capturado. Não há consulta por outro serviço/contexto nem alteração da whitelist do JSON schema 1.

Flag legada de assinatura não comprova ciclo pago. Ciclo vigente usa intervalo UTC `[início,fim)` e sua capacidade; sem ciclo vigente, a capacidade armazenada permanece. Piloto administrativo continua sujeito à capacidade efetiva. Excesso de espaços ativos impede operar; espaços inativos não contam. Consulta/exportação pelo proprietário atual continua disponível mesmo sem operação habilitada.

Não há schema, migration, dependência ou grant novo. Ciclos, origem/evidência financeira, termos monetários, dívida e lançamentos não entram no arquivo; `excludedScopes` conserva `financial`. A autorização exclusiva do proprietário atual e a revalidação da credencial/propriedade depois da serialização permanecem.

Fontes: [contrato financeiro](../contratos/financeiro/contrato-paralelo-financeiro-planos-2026-10-05.md), [entrega da fundação](entrega-financeiro-planos-fundacao-2026-10-05.md) e [contrato isolado da exportação](../contratos/privacidade/contrato-exportacao-empresarial-operacional-2026-10-05.md). Os estados anteriores registrados nessas entregas conservam suas bases e datas.

## Evidência proporcional

O exporter original de `2cd282b` reproduziu `operationEnabled=true` com somente a flag legada, quando o esperado era `false`. O adapter não isolou o argumento da theory pelo filtro `DisplayName`: executou os seis casos, com quatro valores incorretos e dois casos sem as leituras da política. Essa execução é uma prova negativa; não é uma suíte aprovada. TRX: `work/qa/finance-export-plan-baseline/finance-export-plan-baseline.trx`.

Depois da restauração da correção, **98/98 PostgreSQL aprovados**, zero falhas/ignorados:

- 70 exportação + seis novos estados + seis permissões de catálogo, 82/82 em 59s: `work/qa/finance-export-plan-composition/finance-export-plan-composition.trx`;
- nove lifecycle/snapshots de catálogo, 9/9 em 13s: `work/qa/finance-export-plan-catalog/finance-export-plan-catalog.trx`;
- sete direitos/vigência/capacidade/propriedade, 7/7 em 9s: `work/qa/finance-export-plan-rights/finance-export-plan-rights.trx`.

Os seis estados novos são flag legada, ciclo ativo inclusive no início, ciclo expirado exclusive no fim, ciclo futuro, piloto e capacidade excedida. Cada caso verifica o endpoint real, a whitelist, isolamento de outra empresa, invariância de todas as tabelas e leitura readonly no mesmo contexto/snapshot. O relógio avança um minuto entre leituras para comprovar que os dois campos continuam avaliados no instante exportado. Revisão independente estática e conferência dos TRXs sem bloqueador concreto.

Restore locked, build Release sem avisos/erros e formatter dos dois arquivos aprovados antes desta consolidação; essas saídas iniciais não foram persistidas em log. Os gates completos foram executados novamente na composição final abaixo, com logs primários.

## Infraestrutura integrada localmente e gates finais

Correção e evidências commitadas em `33c1374277226d7012c099f88d725d448dd4f1e7`. Infraestrutura #47 já revisada, candidato `4e18db5cb4b5efdbadb6efe5ffc1436442e1118a`, integrada por merge local `--no-ff` em `43a942ab2bfb4ee5291650bba21570d13fdd3eb6`, sem conflito. Documentação de ambas as frentes preservada. Backend/frontend idênticos antes/depois dessa merge: árvores `75aaf2483129863f36caa318073179b79e34d562` e `8e61d7e596db7b8a9ff8102f8e6dc15c1ace3913`. Prova: `work/qa/finance-export-composition-final/tree-invariance.log`. Contra `2cd282b`, os únicos arquivos de backend/frontend alterados são o exporter corrigido e o novo teste de seis estados. Os 98 testes não foram repetidos após a merge de infraestrutura.

Gates completos executados no merge `43a942ab`, todos com exit 0, comandos/stdout/stderr e tempos persistidos em `work/qa/finance-export-composition-final/`:

- `restore.log`: restore locked, projetos atualizados;
- `tool-restore.log`: ferramenta local EF 10.0.11 restaurada;
- `build.log`: solução Release, `-m:1 --disable-build-servers -nodeReuse:false`, zero avisos/erros;
- `format.log`: formatter completo `--verify-no-changes --no-restore`;
- `ef-model.log`: `has-pending-model-changes --configuration Release --no-build`, modelo sem alterações; design time usa conexão sintética local sem banco e não aplica migrations;
- `publish.log`: pacote Release local em `work/qa/finance-export-composition-final/publish/`, sem implantação;
- `gates.json`: exit codes e durações dos seis comandos.

O checkpoint documental posterior somente registra essa execução e preserva as árvores de aplicação verificadas. Logs, TRXs e pacote são artefatos locais ignorados pelo Git; não foram publicados nem enviados como dados de produção.

## Limites e retomada

Composição local, sem push, merge remoto ou publicação. **#42 permanece em MERGE HOLD** até confirmar factualmente o processo de migrations antes do startup no provedor; este trabalho não verifica ou configura produção. #44, exportação financeira e demais recortes permanecem próprios. O orquestrador consulta o SHA final, reviews e CI antes de eventual integração remota.

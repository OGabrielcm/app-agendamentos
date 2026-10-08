# E2E real por arquivo com API QA isolada — 05/10/2026

A suíte real passou a exceder o limite compartilhado de autenticação de 20 requisições por minuto/IP. Login, definição/troca de senha e consulta de convite de entrada usam a mesma política. Os testes de catálogo atingiram a requisição 21 ao autenticar o profissional do segundo viewport; a exportação empresarial encontrou `429` ao definir a senha de uma nova conta. Isso ocorreu com backend e mocks aprovados.

As árvores testadas são estados distintos do head informado pela API do GitHub:

| Run           | Evento e head da frente   | Checkout executado                                                         | Resultado E2E real                                                                                 |
| ------------- | ------------------------- | -------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------- |
| `37381236750` | Push catálogo `ce7e4a0`   | `ce7e4a084cc91bfb68d6a7780b62724ecb2fe7d6`                                 | 29 aprovados, oito falhos, quatro ignorados; sete falhas `429` e um timeout sem status registrado. |
| `37381352652` | PR catálogo `ce7e4a0`     | Merge sintético `506254e93f42ea14fc35d7e032e1d9b60f23e661` sobre `367c9fa` | 40 aprovados, um falho `429`, quatro ignorados.                                                    |
| `37381662732` | Push exportação `b7908a9` | `b7908a9bfdddc86cc535a833a98e4ca67b044844`                                 | 39 aprovados, quatro ignorados.                                                                    |
| `37381669693` | PR exportação `b7908a9`   | Merge sintético `3a1c8e9ad3d2abc6d0c81cbd877414a06c70acca`                 | 42 aprovados, um falho `429`, quatro ignorados.                                                    |

A PR contém quatro casos de quantidade de série da main ausentes do push. A duração também muda o momento de renovação da janela. O timeout de `operations.spec.ts` no push de catálogo pode ser consequência de login recusado, mas o log não registra seu status; não foi tratado como `429` comprovado. Na frente financeira, run `37381079610`, checkout `842514f`, a única falha foi uma assertion antiga do rótulo de rascunho substituído pelo painel de direitos; sua correção de teste é independente deste runner.

## Execução

Preparar o backend Release e iniciar o ambiente local com `python3 scripts/start-ui-qa.py`. Executar da raiz:

```bash
python3 scripts/run-ui-qa-tests.py
```

`QA_ENV_FILE` ou `--manifest` seleciona um manifesto do próprio checkout sob `work/ui-qa*`. O runner exige API/UI loopback, banco QA com IA desligada e PID/DLL da API deste checkout. O [guard compartilhado](../../scripts/ui_qa_process.py) confirma o executável `dotnet` real e exatamente os argumentos `dotnet` e a DLL absoluta deste checkout; um caminho da DLL em argumentos de outro processo não é suficiente. Linux usa `/proc`; o fallback portátil exige o caminho do executável registrado por `ps` e os tokens exatos. O restart reaplica o guard imediatamente antes de enviar o sinal de encerramento. A descoberta vem do Playwright real, com um worker e zero retries. Cada arquivo descoberto é executado uma única vez, com todas as suas variações.

Antes do primeiro arquivo e entre arquivos, o runner chama o [restart existente](../../scripts/restart-ui-qa.py). Isso elimina a janela em memória anterior, inclusive o orçamento usado pelo bootstrap ou por uma execução local anterior. O PostgreSQL e seus dados permanecem; o processo API e a chave JWT são renovados. Cada arquivo usa um novo processo Playwright, recarregando a sessão e sem reaproveitar tokens do arquivo anterior. Não altera limiter, timeout, assertions ou configuração de produção; não repete respostas `429` nem casos falhos. `npm run test:e2e` continua disponível para a execução original.

Para um recorte explícito, usar nomes descobertos, por exemplo:

```bash
python3 scripts/run-ui-qa-tests.py accounts.spec.ts booking-transfers.spec.ts
```

Um `--config` local pode selecionar o executável do navegador; o runner continua exigindo `frontend/e2e`, um worker e zero retries. Na CI, apenas a chamada final da suíte real muda para o runner; mocks e demais gates permanecem como estavam.

## Resultados e limites

Cada execução cria uma pasta nova em `work/qa/ui-real-isolated/`, com descoberta e `summary.json`; cada arquivo tem seu log Playwright, JSON, screenshots de falha e log de restart. O runner confere as contagens com a descoberta e mantém aprovados, falhos, ignorados e flaky separados. Zero testes ou relatório inconsistente falham a execução. Falha de teste mantém seu exit code e permite avaliar os demais arquivos; falha de restart encerra os grupos seguintes, registrados como não executados. Os artefatos já estão sob o caminho coletado pela CI.

Verificação local sobre a fonte `367c9fafa3d1ed6c5e8d3ab92e798e2451544783`: 23 arquivos executados uma vez, 39 testes aprovados, quatro skips condicionais da demonstração, zero falhos/flaky ou arquivos não executados. A medição HTTP por processo registrou pico de oito chamadas da política compartilhada em `accounts.spec.ts`, seis em `company-onboarding.spec.ts` e cinco em `booking-transfers.spec.ts`; todos os arquivos ficaram abaixo de 20 e nenhuma requisição recebeu `429`. A fixture de catálogo pertence à frente `ce7e4a0`, ausente desta fonte; sua verificação final acompanha a composição dessa frente.

Onze testes do runner e do guard aprovados cobrem preservação de falha/ignorado, ausência de repetição, restart recusado, relatório com zero testes, processo correto, Python com a DLL em `--label`, argumentos extras inclusive vazio e executável impostor. A prova com processos reais aceitou a API própria e recusou o restart de um Python alheio sem encerrá-lo. A suite completa começou antes da correção do guard; os restarts posteriores já a utilizaram. Um gate focado após a correção verifica também a entrada final do runner.

O probe real manteve o middleware original: 20 requisições inválidas retornaram `400`, a 21ª retornou `429`/`TENTATIVAS_EXCEDIDAS`/`Retry-After: 60`. Após restart guardado, um login válido e a consulta do atendimento sintético original retornaram `200`, com o mesmo container PostgreSQL. O [teste PostgreSQL existente](../../backend/Agendamentos.IntegrationTests/AuthTests.cs) também verifica a recusa na 21ª requisição. Novas alterações de fixtures devem manter o consumo de cada arquivo dentro do orçamento; a separação não autoriza elevar ou desativar o limite.

Evidências locais em `/tmp/orchestrator-qa-runner-evidence/`: `auth-budget.json`, `auth-per-file.json`, `process-guard-live.json`, `runner-and-guards-unit.log`, `runner-full.log`, `runner-final-guard.log` e os resultados apontados por cada summary. Sem dependência nova, alteração de backend, migration ou publicação nesta investigação.

# Scripts do app-agendamentos

Inventário da fonte `a92f7ff1618556812cf22674112a1a4298c3a6f1`: **13 arquivos no nível principal e quatro testes, total 17**. Inclui CLIs e módulos auxiliares. A organização documental acrescenta o validador e seu teste próprios; não move nem altera os executáveis existentes.

[Índice documental](../docs/README.md), [operação](../docs/operacao/operacao.md), [operação automatizada](../docs/operacao/operacao-automatizada.md), [QA isolado](../docs/qualidade/qa-real-isolado-2026-10-05.md) e [QA Windows](../docs/qualidade/qa-ui-windows.md) são os procedimentos de referência. Os comandos abaixo são descrições, não evidência de execução ou autorização de produção, instalação de monitor ou ativação de IA.

## Operação e backup

| Arquivo | Entrada e consumidores | Limites |
| --- | --- | --- |
| [install_ops_agent.py](install_ops_agent.py) | `python3 scripts/install_ops_agent.py --help`; instala o LaunchAgent macOS conforme o runbook. | Requer ambiente/SSH/Docker configurados e instalação autorizada. `--report-to-api` habilita registro remoto. |
| [ops_runner.py](ops_runner.py) | `python3 scripts/ops_runner.py --help`; execução usa `--config CAMINHO_PRIVADO`; opções `--force-backup` e `--test-alert`. | Monitor, snapshot/restauração e retenção de seus backups; configuração e artefatos privados. |
| [ops_backup.py](ops_backup.py) | Módulo importado pelo runner, verificadores e testes; sem CLI. | Snapshot consistente, inventário/checksum e restauração em Docker descartável. |
| [verify-backup.py](verify-backup.py) | `python3 scripts/verify-backup.py`, somente dentro do procedimento operacional autorizado. | Lê banco remoto por SSH, cria pacote privado e restaura em outro banco. Não suporta `--help`. |
| [rehearse-cutover.py](rehearse-cutover.py) | `python3 scripts/rehearse-cutover.py`, após revisar o ensaio histórico e suas pré-condições. | Usa backup verificado, Docker e DLL Release para ensaio em cópia descartável. Não suporta `--help`; não é procedimento automático de publicação atual. |

`verify-backup.py` e `rehearse-cutover.py` ignoram argumentos: acrescentar `--help` executaria o fluxo real. Consultar seu código e runbook para reconhecimento. Migrations históricas e ensaios de restauração são necessários à reprodução de bancos; não são candidatos a limpeza por idade.

## QA de interface

| Arquivo | Entrada e consumidores | Limites |
| --- | --- | --- |
| [start-ui-qa.py](start-ui-qa.py) | `python3 scripts/start-ui-qa.py --help`; CI usa o bootstrap padrão; `--session NOME` isola outra sessão. | Python, Docker, .NET 10/DLL Release, Node 22/Vite disponíveis; massa sintética, serviços loopback e IA desligada. |
| [restart-ui-qa.py](restart-ui-qa.py) | `python3 scripts/restart-ui-qa.py --help`; recebe manifesto posicional; runner chama entre arquivos. | Valida ownership/PID/DLL e preserva banco QA. `--migrate` e `--grant-manager` são opções explícitas para o ambiente sintético. |
| [run-ui-qa-tests.py](run-ui-qa-tests.py) | `python3 scripts/run-ui-qa-tests.py --help`; `--manifest`, `--config` e specs opcionais; consumido pela CI. | QA saudável e Playwright/Chromium disponíveis; um worker, zero retries e reinício da API entre arquivos. |
| [ui_qa_process.py](ui_qa_process.py) | Módulo compartilhado por restart, runner e testes; sem CLI. | Guard de processos Linux/POSIX; preserva identidade e ownership da sessão. |
| [start-ui-qa.ps1](start-ui-qa.ps1) | `Get-Help ./scripts/start-ui-qa.ps1`; parâmetros `RepoPath`, `PortableDotnet`, `PortableNode`, `WorkDir`, portas e `-Demo`. | Windows/PowerShell 7.4+, Docker local e runtimes portáteis existentes; sessão nova e massa sintética. |
| [assert-ui-qa-session.ps1](assert-ui-qa-session.ps1) | `Get-Help ./scripts/assert-ui-qa-session.ps1`; `RepoPath` e `ManifestPath`; consumido pela jornada real de demonstração. | Valida manifesto, processos, ownership, loopback e IA desligada. |
| [stop-ui-qa.ps1](stop-ui-qa.ps1) | `Get-Help ./scripts/stop-ui-qa.ps1`; `RepoPath` e `ManifestPath`. | Encerra recursos da própria sessão Windows, descarta banco sintético e conserva evidências. |

Exemplo para uma sessão Python própria, com os pré-requisitos já disponíveis, a partir da raiz do repositório:

```bash
python3 scripts/start-ui-qa.py --session documentation-demo
python3 scripts/run-ui-qa-tests.py --manifest work/ui-qa-documentation-demo/environment.json
```

O runner invoca `npm run test:e2e` e reinicia a API entre arquivos; não substituir por uma suíte inteira sobre uma sessão manual compartilhada. Manifestos, bancos e evidências pertencem à sessão; seguir o runbook para encerrá-la sem atingir outros processos. Em PowerShell, `Get-Help` consulta o script sem executá-lo.

## IA de leitura

[evaluate-agenda-ai.mjs](evaluate-agenda-ai.mjs) é o avaliador de oito casos readonly. Não suporta `--help`. A execução condicional está no [roteiro de avaliação](../docs/qualidade/roteiro-avaliacao-ia-leitura.md), com `--api`, `--date`, `--output`, `--synthetic-only` e `--model-version`; o token sintético vem de `AGENDA_AI_EVALUATION_TOKEN` e não deve ser gravado no Git ou exibido em logs.

A massa deve ser sintética e a API loopback. Ativação/runtime/modelo precisam estar autorizados e verificados antes de executar. `--synthetic-only` não comprova IA real nem dispensa essas condições; versão informada pelo executor também não prova um digest. [Contrato da IA de agenda](../docs/contratos/agenda/sdd-v2-assistente-agenda-local.md). O teste offline abaixo não executa inferência real.

## Testes e consumidores

Os quatro testes da fonte original são:

- [test_backup_restore.py](tests/test_backup_restore.py): backup/restauração em PostgreSQL descartável, cadeia histórica e esquema atual.
- [test_ui_qa_process.py](tests/test_ui_qa_process.py): identidade/ownership dos processos QA.
- [test_ui_qa_runner.py](tests/test_ui_qa_runner.py): isolamento e execução pelo runner.
- [evaluate-agenda-ai.test.mjs](tests/evaluate-agenda-ai.test.mjs): avaliador com respostas sintéticas, sem inferência real.

A [CI de aplicação](../.github/workflows/ci.yml) consome os testes Python, o teste offline Node, bootstrap Python e runner. O package.json do frontend declara `test:e2e`, usado pelo runner. A [jornada de demonstração](../frontend/e2e/demo-multicontext-real.spec.ts) consome o guard PowerShell. Os scripts de operação são consumidos pelo LaunchAgent/procedimentos próprios, não como deploy automático da CI.

```bash
python3 -m unittest discover -s scripts/tests -v
node --test scripts/tests/evaluate-agenda-ai.test.mjs
```

A descoberta Python inclui o teste de backup/restauração e requer seu Docker disponível; não equivale a uma inspeção passiva.

## Validação documental deste recorte

[validate-docs.py](validate-docs.py) valida o inventário e contrato documental, referências locais/fragmentos e proveniência dos snapshots. [test_documentation_validation.py](tests/test_documentation_validation.py) cobre o validador. A [CI documental](../.github/workflows/docs.yml) executa:

```bash
python3 -B scripts/tests/test_documentation_validation.py
python3 -B scripts/validate-docs.py --root . --contract docs/documentation-contract.json
```

A verificação não consulta URLs externas; referências históricas congeladas são analisadas no contexto de seu caminho/commit original e não aprovam links atuais. [Contrato documental](../docs/documentation-contract.json). Preservar todos os helpers, testes, scripts, migrations e evidências; documentação não autoriza alterar produção ou consumir IA paga.

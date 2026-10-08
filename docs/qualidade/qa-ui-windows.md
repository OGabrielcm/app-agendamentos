# QA de interface com API real no Windows

**Modo de demonstração multicontexto:** `start-ui-qa.ps1 -Demo` usa o mesmo isolamento/cleanup e duas contas fictícias para Alfa/Beta com papéis distintos. Manifesto identifica `local-synthetic`, UI QA mostra aviso explícito e IA permanece desligada. [Comandos/roteiro/guardas e execução](../operacao/demo-multicontexto-local.md), [plano prévio `565ed84`](../planejamento/plano-demo-multicontexto-local.md). Modo comum sem `-Demo` preservado; resultados históricos seguintes mantêm suas versões.

Estado: bootstrap/parada executados e verificados em 01/10/2026, incluindo duas jornadas com API/PostgreSQL reais em desktop/celular. Reutiliza a sequência de `scripts/start-ui-qa.py` com PowerShell 7.4+, SDK .NET 10 portátil, Node 22 portátil e Docker existentes. Não instala runtime, pacote ou navegador, não muda ACL/configurações de usuário/trust e não lê `.env`, UserSecrets, credenciais ou sessões reais. [Evidência da retomada](../evidencias/retomada-rodada-noturna-2026-10-01.md); parser/sintaxe continuam gates distintos da execução real.

## Entrada e isolamento

`scripts/start-ui-qa.ps1` recebe `RepoPath`, `PortableDotnet` e `PortableNode` como caminhos explícitos, `WorkDir` como diretório novo abaixo de `<RepoPath>/work/qa/` e `ApiPort`/`UiPort` opcionais. Porta zero seleciona porta livre em loopback; portas iguais, ocupadas ou inválidas são recusadas. Não reutiliza um diretório/sessão existente nem inicia shell de interface novo. API e Vite usam somente `127.0.0.1`, processos ocultos e portas exclusivas.

Antes de qualquer migration, criar PostgreSQL18.6 descartável com nome derivado de GUID e labels do projeto/sessão/repositório. Inspecionar essas identidades, o mapeamento de porta exclusivamente loopback e a saúde; só depois construir a connection string em memória. Migration/seed nunca recebem connection string externa. A API usa ambiente `Testing` para não carregar UserSecrets de Development; variáveis de processo sobrepõem explicitamente banco, JWT, CORS, fuso, host e IA. `PORT` herdada é removida. Não é garantia universal de segurança do CLI: os checks do bootstrap são o gate obrigatório.

A configuração `frontend/vite.qa.config.ts` usa `envDir:false`, loopback, porta variável com `strictPort` e nenhum proxy. `VITE_API_BASE_URL` aponta explicitamente para a API QA. A configuração mockada existente, sua porta fixa e suas rotas simuladas não são usadas.

## Fluxo

1. Conferir caminhos, versões existentes, DLL Release reconstruída, Vite instalado, diretório novo e portas livres. Não executar restore/install/build silenciosamente.
2. Criar/validar container próprio e rodar a DLL com `migrate`; provisionar gestor/profissional com senhas sintéticas por stdin; conceder gestão global/piloto somente na massa do banco QA novo.
3. Iniciar a mesma DLL HTTP oculta, aguardar GET `/health/ready`; fazer seed pela API real: cliente/serviço/reserva particular, empresa/espaço, convite aceito, cliente/serviço/reserva empresarial.
4. Iniciar Node/Vite oculto com configuração QA, aguardar GET da UI e escrever manifesto compatível com o Playwright existente. Registrar ownership/PIDs/starttime mesmo durante preparação para permitir stop depois de falha parcial.
5. Retornar somente status, URLs loopback, caminho de manifesto e container. Nenhum segredo, token ou resposta de login/seed é impresso.

Variáveis da API, nomes somente: `ConnectionStrings__Default`, `Jwt__Key`, `Jwt__Issuer`, `Jwt__Audience`, `Agenda__TimeZoneId`, `Session__SecureCookie`, `Cors__AllowedOrigins__0`, `AllowedHosts`, `ASPNETCORE_URLS`, `ASPNETCORE_ENVIRONMENT`, `DOTNET_ENVIRONMENT`, `AgendaAssistant__Enabled`. IA desabilitada; nenhum modelo real é chamado. O manifesto registra `agendaAiEnabled:false` (contrato dos novos E2E reais) e `agendaAssistantEnabled:false`. Ambiente filho remove configurações de aplicativo herdadas antes de definir esses valores. Variáveis da UI: `VITE_API_BASE_URL`, `QA_UI_PORT`; nenhum `.env` é carregado.

PG/JWT/senhas são gerados sinteticamente em memória, sem valores na linha de comando ou em arquivos de ambiente. **Exceção necessária ao contrato Playwright existente:** `environment.json` ignorado guarda apenas senhas sintéticas das duas contas QA; nunca PG/JWT/tokens ou credenciais reais. O diretório herda as permissões existentes; nenhuma ACL/ownership é alterada. Não imprimir o manifesto nem versionar `work/`; evidências devem ser sanitizadas antes de compartilhamento. Dados reais não são permitidos neste bootstrap.

Processos filhos recebem somente a allowlist e configuração sintética. `Start-Process -UseNewEnvironment` junto de `-Environment` descartou as variáveis neste host; a prova Node imprimiu `false` com essa combinação e `true` com o overlay. O bootstrap limpa as variáveis herdadas no overlay e não usa essa combinação. Arrays são passados por parâmetros nomeados e a resolução do Docker seleciona um único executável, inclusive se houver caminhos duplicados no PATH. Não alterar configuração persistente para contornar falhas do ambiente.

## Comandos de referência

```powershell
pwsh -File scripts/start-ui-qa.ps1 -RepoPath <repo> -PortableDotnet <dotnet.exe> -PortableNode <node.exe> -WorkDir <repo>/work/qa/<sessao-nova>
$env:QA_ENV_FILE = '<repo>/work/qa/<sessao-nova>/environment.json'
$env:QA_RESULTS_FILE = '<repo>/work/qa/<sessao-nova>/playwright-results.json'
# Na pasta frontend, com Node 22 existente no PATH:
npm run test:e2e
pwsh -File scripts/stop-ui-qa.ps1 -RepoPath <repo> -ManifestPath <repo>/work/qa/<sessao-nova>/environment.json
```

Os exemplos são parâmetros de referência, não resultados de execução. O coordenador define os casos reais novos de exportação/duplicidades/IA indisponível; nenhuma dessas rotas deve receber resposta `fulfill` simulada para declarar integração real. Playwright/Chromium já precisam estar disponíveis; este bootstrap não instala dependências. Novas variáveis são somente do processo, sem persistir configuração de usuário.

## Stop e preservação

`stop-ui-qa.ps1` aceita somente manifesto `environment.json` abaixo do mesmo `<RepoPath>/work/qa/`, esquema esperado e sessionId/nome/labels próprios. Antes de parar processos, compara executable path, criação/starttime, DLL/config em commandline e URLs/portas registradas; PID reutilizado ou divergência causa recusa. Antes de remover container, revalida labels/nome/porta loopback e ID registrado. Processos API/Vite são os únicos alvos; nunca Docker inteiro, shell pai, banco existente, volume externo ou diretório de evidências.

Stop não apaga arquivos nem executa TRUNCATE. Mantém manifesto/logs/evidências e marca a sessão encerrada; remoção futura de evidências precisa decisão própria. Falha parcial mantém ownership registrado para recuperação; não tentar novo bootstrap no mesmo diretório. Cleanup de container descarta apenas o banco sintético pertencente à sessão. Se identidade não confere, preservar recursos e reportar bloqueio sem matar processos alheios.

## Gate de verificação

Parser PowerShell aprovado; Vite sem `.env`/proxy; binding, isolamento e cleanup revisados. Bootstrap final retornou `running`, API `/health/ready` e UI saudáveis. `npm run test:e2e -- continuity-real.spec.ts`: **2/2 aprovados em 11,1s**, sem retries, com API/PostgreSQL reais e download em 1440px/390px. Stop final retornou `stopped`, removendo somente container próprio e encerrando API/Vite. A tentativa anterior que falhou por ausência de configuração também foi encerrada pelo stop, com evidência preservada. Nenhuma instalação/trust/deploy/migration de produção ocorreu. Legado que depende de `postgres.env` não foi executado nem teve seu contrato alterado nesta rodada.
# Revisão do CI e limite do ambiente — 01/10/2026

O job frontend Linux passa `QA_ENV_FILE` ao caminho `work/ui-qa/environment.json` produzido pelo bootstrap Python. Manifesto registra as duas features IA desligadas, e o processo da API recebe AgendaAi__Enabled/AgendaAssistant__Enabled=false. Guardas de massa sintética/loopback permanecem; workflow acrescenta testes Node, Chromium simulado e avaliador sintético. Coleta antes da correção falhava; depois seis specs existentes foram enumerados, sem execução real. O CI remoto do SHA `3e0d22b` continua terminal/failure; alteração local não torna aquele run verde.

Nesta manhã o motor Docker instalado não respondeu, e o Windows recusou iniciar com.docker.service. Não alterar ACL/ownership/segurança para contornar: integrações, backup/restauração e jornadas reais ficam pendentes. Nenhum container QA novo foi criado; comandos próprios de diagnóstico presos foram encerrados, recursos anteriores preservados. Procedimento abaixo permanece aplicável quando o motor estiver disponível.

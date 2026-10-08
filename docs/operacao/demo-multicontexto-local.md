# Demonstração multicontexto local com dados fictícios

Plano anterior ao código: `565ed84`, [aceite e limites](../planejamento/plano-demo-multicontexto-local.md), sobre checkpoint `600ee7d`. Esta fatia N0.3/A3 prepara uma demonstração reprodutível da aplicação existente; não altera API, autenticação, modelo/migrations ou regras de produto. Somente QA Windows/local, sem integração/publicação ou aceite acadêmico/UX presumido.

## O que foi implementado

`scripts/start-ui-qa.ps1 -Demo` reutiliza as duas contas fictícias do bootstrap e cria a massa seguinte pela API real. O modo comum continua disponível sem a opção. Diretório existente é recusado antes de criação/migration/seed; recomeçar usa outro diretório/banco descartável, preservando evidências anteriores.

| Persona | Alfa | Beta | Particular |
| --- | --- | --- | --- |
| A — Gestor QA (`staff`) | Proprietária | Atendente com as três funções padrão do contrato | Cliente, serviço e reserva próprios às 10h. |
| B — Profissional QA (`provider`) | Profissional com acordo 08–18 | Proprietária e profissional, com proposta/aceite explícitos 18–20 | Nenhum dado particular da A acessível. |

Alfa e Beta têm proprietários/cliente/catálogo/espaço/reserva distintos. Reservas empresariais às 11h/19h, respectivamente, para o dia seguinte no fuso America/Fortaleza; manifesto registra a data, IDs e ambiente `local-synthetic`. Acordos semanais não se sobrepõem. Piloto é administrativo somente no banco descartável, `AssinaturaAtiva=false`; não simula cobrança ou plano pago. E-mails/telefones são fictícios; senhas são as sintéticas já geradas pelo bootstrap, nunca credenciais reais ou contas externas.

UI servida pela configuração QA mostra **“AMBIENTE LOCAL DE TESTE — dados fictícios · IA desligada”**, somente no modo Demo. Vite normal/build de produção não recebe esse aviso. As duas flags IA ficam explicitamente desligadas na API/manifesto; nenhuma inferência real, resposta mockada ou instalação de modelo faz parte da demonstração.

## Guardas e reexecução

`scripts/assert-ui-qa-session.ps1` é readonly: recusa manifesto fora de `work/qa` do repo, caminho com reparse, status não ativo, flags/modelo de demonstração inválidos, URL externa ou com credenciais/query/fragmento, processo/executável/starttime divergentes, porta sem ownership, container/labels/ID/porta diferentes. Só consulta metadados do container identificado, sem ler sua configuração privada/env. Não autentica nem escreve no banco, não altera ACL, Docker, WSL ou configuração de usuário.

A spec valida o SHA256 dos mesmos bytes do manifesto que usará antes do login e impede redirecionamentos HTTP na API. Review identificou/corrigiu a possibilidade de validar outro snapshot do manifesto e seguir redirect na autenticação. Contexto/IDs não concedem acesso: os negativos exercitam o servidor real.

Reexecutar leituras e testes não cria clientes, empresas, reservas, espaços, vínculos ou convites; inventários dessas entidades antes/depois são comparados. Login abre sessões fictícias, portanto não alegar ausência de toda escrita. As duas contas do bootstrap são reutilizadas; não houve inventário global de todas as tabelas de identidade. Nova execução do bootstrap em diretório novo gera sessão/container/empresas distintos; no mesmo diretório é recusada.

## Comandos de referência

Com PowerShell7.4+, SDK10.0.400/Node22/Chromium/Docker/PostgreSQL18.6 e dependências/build já existentes. Usar caminhos absolutos de runtimes existentes; não instalar ou restaurar silenciosamente. `-Demo` só cria banco novo em `work/qa`, nunca recebe connection string externa.

```powershell
$repo = (Get-Location).Path
$dotnet = '<caminho absoluto do dotnet.exe existente>'
$node = '<caminho absoluto do node.exe existente>'
$work = Join-Path $repo ('work/qa/demo-' + [Guid]::NewGuid().ToString('N'))
pwsh -File scripts/start-ui-qa.ps1 -RepoPath $repo -PortableDotnet $dotnet -PortableNode $node -WorkDir $work -Demo
$manifest = Join-Path $work 'environment.json'
pwsh -File scripts/assert-ui-qa-session.ps1 -RepoPath $repo -ManifestPath $manifest
if ($LASTEXITCODE -ne 0) { throw 'Sessão QA não validada.' }
$env:QA_ENV_FILE = $manifest
$env:QA_RESULTS_FILE = Join-Path $work 'playwright-results.json'
Push-Location frontend
npm run test:e2e -- demo-multicontext-real.spec.ts
Pop-Location
pwsh -File scripts/stop-ui-qa.ps1 -RepoPath $repo -ManifestPath $manifest
```

O ambiente de sessão precisa colocar Node22/pwsh no PATH e informar o cache Chromium existente. O script não lê `.env`/UserSecrets ou credenciais reais. `environment.json` ignorado contém apenas as senhas fictícias necessárias ao QA já documentado; não imprimir/versionar/compartilhar o arquivo. Para demonstração manual, consultar localmente os dados de acesso fictícios desta sessão, sem copiar para slides/relatórios. Stop preserva logs/capturas e limpa apenas os recursos identificados; depois do stop a guarda deve recusar a sessão.

## Roteiro curto e critérios de defesa

1. Mostrar aviso de teste e versão local. Entrar com A; abrir Empresas e comparar Alfa “Proprietário”/Beta “Atendente”. Ambas aparecem legitimamente: vínculo permite consultar a empresa, não todos os recursos.
2. Alfa: consultar auditoria e prévia da data; mostrar que a reserva continua às 11h. Trocar para Beta: painel de auditoria/prévia exclusivo do dono não está disponível. As três funções padrão do atendente permitem agenda/clientes, sem delegação financeira/catálogo nova.
3. Entrar com B: comparar profissional Alfa/proprietário Beta; em Beta há atuação profissional aceita e reserva às 19h. Não demonstrar dono atendendo sem acordo.
4. Abrir agenda/cadastros no contexto correto e a reserva particular da A às 10h; explicar que B não consulta esse particular. Mostrar a evidência automatizada de IDs Alfa sob Beta (e inverso) respondendo404, apesar das duas contas serem membros legítimos de ambas.
5. D14: abrir a spec e seus resultados, a guarda de sessão e o [ensaio de restauração](../evidencias/ensaio-restauracao-v2-atual.md). Relacionar identidade/contexto, contrato de permissões, validação de banco e recuperação aos requisitos. Não apresentar prévia como fechamento efetivo, caixa local como e-mail enviado ou IA desligada como inferência.

Este roteiro curto comprova esses fluxos locais, sem executar integralmente D00–D14/defesa ou concluir N0.3/AV2. [Matriz acadêmica](../qualidade/matriz-entrega-academica-v2.md) e [roteiro geral](../qualidade/roteiro-demo-academica-v2.md) preservam financeiro/planos, ausência/fechamento efetivo, manutenção restante, privacidade/retenção, IA real/avaliação e demais lacunas. Não há prazo final/deploy público obrigatório presumidos.

## Evidência executada e revisão

- Parser PowerShell dos dois scripts, TypeScript/Vite e Prettier aprovados. Build normal não contém o banner QA.
- Primeira passagem **4/4** real, 16,7s; após correções de review, **4/4 final**, 18,6s, um worker/zero retries, sem mocks. Papéis, funções exatas, proprietários distintos, isolamento de recursos/particular, auditoria/prévia owner-only, gestão global403, negativas e recusa de reuso comprovados.
- Segunda criação independente: sessão/container/empresa diferentes e **1/1** caso de massa/permissões/isolamento/repetição aprovado em7,7s.
- Regressão sem `-Demo`, em terceira sessão QA nova: **8/8 jornadas existentes aprovadas**, 14,1s, sem retries/mocks. HTML servido no modo comum e build normal não contêm o banner Demo. Resultado em `work/evidence/demo-standard-regression.json`.
- Sessão Demo01 encerrada por stop validado; guarda após stop real retornou exit1, resultado esperado. Capturas1440/390 inspecionadas: aviso visível e contexto Beta/Atendente identificado, sem rolagem horizontal observada; não equivalem a aparelho físico/aceite humano.
- Review independente `gpt-6.1-sol/high` identificou P1/P2 e re-revisou correções, sem bloqueador remanescente. Revisor não executou Docker; execução real é do coordenador.

Evidências ignoradas: `work/evidence/demo-multicontext-real-final.json`, `demo-multicontext-second-session.json`, `demo-standard-regression.json`, `demo-post-stop-guard.log`; capturas em `work/qa/demo-multicontexto-01/demo-1440.png`/`demo-390.png`. Somente fonte/docs são commitados, sem manifestos/tokens/dumps. Backend/EF/backup anteriores permanecem vinculados ao mesmo código da aplicação, sem repetir suites quando nenhuma regra/modelo mudou. CI remoto novo continua pendente, sem push/PR/merge/deploy ou produção.

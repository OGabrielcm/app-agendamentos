# Entrega M2 — prévia de exceção pontual

Dev #01, 07/10/2026, America/Fortaleza. [PR #49 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/49), branch `feat/cloud-agenda-m2-2026-10-07`. [Contrato v0.1](contrato-m2-excecao-pontual-2026-10-07.md), API `m2-preview-v0.1`, publicado antecipadamente em `444514c2e99df572559fc2e9ba0328fbc2bbf4a8`.

## Resultado e limites

API e painel consultam um atendimento prospectivo fora do acordo habitual. Mostram a escala semanal atual, contexto/profissional/espaço/serviço, preço/duração prospectivos, intervalo/fuso, estado financeiro mínimo, impedimentos agregados e dois aceites explícitos ainda necessários. Opções próprias permitem consultar dias/espaços fora da escala contratada.

Consulta é PostgreSQL `RepeatableRead`/`READ ONLY`; credencial, autoridade atual e fatos são revalidados em contexto novo. Profissional consulta somente a si; proprietário atual/`AgendaGerir` atual consultam os profissionais da empresa. Histórico, catálogo/espaços e funções financeiras isoladas não abrem a funcionalidade. `AgendaGerir` não lê valores, versão financeira ou condição de ausência. Impedimentos globais não revelam a origem particular/outra empresa ou seus clientes.

Nenhuma reserva/proposta/hold/aviso/auditoria é criada. A prévia não altera acordo, catálogo ou capturas anteriores. `canPrepareException` é consultivo, `reservationCreated=false`, nenhum consentimento recebido. Alterações em confirmados continuam no fluxo de proposta/cliente vigente. Escrever M2 exige revisão do contrato e decisões críticas; nenhuma dessas transições foi antecipada.

## Base e preservação

Main inicial obtida por fetch: `f56c94dafd2b0c6ad6466cf32d6d6f5c2df5e8b8`. #44 integrada nesse SHA, fonte final `b9cb16d8821fa6a90a9cd0211bddc67ac6a77c4f`, fundação #42/`e87bdaa337eed71342d9615d0720722a65787ebd`. Reviews, comentários gerais/de linha e CI pós-merge `37614417598` consultados antes de consumir; verify/frontend aprovados. O registro antigo de #44 aberta/MERGE HOLD não foi usado como bloqueio de integração. Publicação/schema de produção continuam próprios, sem ação nesta tarefa.

G3 anterior preservado em `feat/cloud-agenda-g3-catalog-2026-10-05`, HEAD local `ce7e4a084cc91bfb68d6a7780b62724ecb2fe7d6`. #46 integrada em `36e493d2d1acfdad966e7870ccfb161d3758eea7`; #41 também está na base, parser corrigido não reaplicado. Nova branch no checkout existente, sem novo worktree/reset/force-push/merge/rebase. Nenhuma dependência fora da main foi composta.

Subagentes de implementação/inspeção configurados explicitamente com `gpt-6.1-sol`/`ultra`, conforme a preferência de Gabriel. Registro comprova a seleção, sem presumir identidade interna da execução. Exploração delegada e inspector final em contexto limpo; revisão readonly encontrou uma ambiguidade documental de convites, corrigida, e nenhum bug confirmado na aplicação.

## Verificação local

Baseline antes de código: build Release da main com zero avisos/erros; **80 PostgreSQL** no recorte reservas/acordos/saídas/propostas/séries/catálogo/capturas, zero falhas/skips; frontend Prettier, **25 Node** e build aprovados. Baseline não equivale a aprovação da implementação posterior.

A passagem final do recorte M2 aprovou **99 PostgreSQL**, sem falhas/skips, em 2m15s. A primeira suíte completa teve 587 aprovados/seis falhos de 593, sem skips. TRX conferido: **494 regressões da main aprovadas**, inclusive concorrência, e 93 casos M2 aprovados/seis falhos. As seis falhas eram fixtures do arquivo novo; somente esse arquivo foi corrigido, com aplicação e testes antigos preservados. A nova execução completa está em andamento; não se declara a primeira passagem completa aprovada nem se somam recortes sobrepostos.

Build Release (zero avisos/erros), format integral, **30 unitários**, **12 Python**, **três Node de IA sintética**, **25 Node frontend**, Prettier, typecheck/build frontend, EF sem drift e publish Release local aprovados. Interface: **113 mocks** completos em aproximadamente 3,9 minutos, zero retries; **duas jornadas com API/PostgreSQL reais** (1440/390), zero falhas/skips/flaky/não executados. Capturas desktop/mobile conferidas; painel exibe escala, resultado e aceites pendentes sem efetivação.

Artefatos locais ignorados: `work/qa/m2-20261007/` contém logs e TRXs de baseline, primeira passagem completa, recorte final, unitários, format/build/EF/publish/frontend/scripts. Resultado real sanitizado: `work/qa/ui-real-isolated/20261007T141013Z-804e234c/summary.json`, relatório por arquivo e `m2-preview-known.png` de cada viewport. Manifesto de credenciais permanece separado e ignorado. Referências de caminho não equivalem a upload de artefatos para GitHub.

Comandos executados com SDK .NET 10.0.400, Node 22.23.3 e Docker 28.4.0 disponíveis no PATH; Docker local explícito, TLS/proxy do ambiente preservados:

```text
dotnet tool restore
dotnet restore Agendamentos.slnx --locked-mode
dotnet build Agendamentos.slnx -c Release --no-restore
dotnet format Agendamentos.slnx --verify-no-changes --no-restore
dotnet test backend/Agendamentos.UnitTests -c Release --no-build --logger trx --results-directory work/qa/m2-20261007/unit
dotnet test backend/Agendamentos.IntegrationTests -c Release --no-build --logger trx --results-directory work/qa/m2-20261007/postgres
python3 -m unittest discover -s scripts/tests -v
node --test scripts/tests/evaluate-agenda-ai.test.mjs
```

Frontend: `npm ci`, `npm run format:check`, `npm test`, `npm run build`, suíte mocked e runner isolado real. Chromium 151 local já instalado; configuração apenas em `work/qa/m2-20261007/`, sem alterar configuração/dependência de produção ou baixar navegador por caminho alternativo.

```text
npm run test:mock -- --config ../work/qa/m2-20261007/playwright.mock.chromium.config.ts
python3 scripts/start-ui-qa.py --session m2-20261007
python3 scripts/run-ui-qa-tests.py --manifest work/ui-qa-m2-20261007/environment.json --config work/qa/m2-20261007/playwright.chromium.config.ts company-agreement-exception-preview-real.spec.ts
```

O recorte backend deriva todas as tabelas de entidades EF e compara o conteúdo completo antes/depois; também verifica modo transacional real e contexto novo nas revogações determinísticas. Jornadas reais comparam **20 tabelas de domínio**, incluindo linhas completas de contratos/períodos, catálogo, propostas, reservas/capturas, avisos, caixa e auditoria, antes/depois das opções e de cada POST de prévia. Estes inventários têm escopos distintos; o browser não serializa tabelas Identity/sessões/segredos em attachments.

Desktop 1440 e celular 390 exercitam intervalo fora do acordo, intervalo coberto, conflito com período/reserva de outra empresa e termos Known/Unknown, com autoridade/atores sintéticos próprios. Fixture cria profissional único por viewport através das APIs existentes e espera a captura do aviso da reserva de setup antes do inventário. Isso isola a consulta dos efeitos assíncronos do setup e permite preservar o banco entre arquivos/tentativas; não remove comparações.

### Falhas e correções preservadas

- Lançamentos iniciais de checks de scripts careciam de acesso ao socket Docker/PATH do SDK; corrigida a preparação do comando, sem alteração de código ou assertions. Passagem final Python: 12 aprovados.
- Formatter encontrou whitespace no serviço/teste novos; corrigidos somente esses arquivos, seguida de verificação integral limpa.
- Primeira passagem mocked interrompida após timeout de seletor exato por label de SELECT. Corrigidos os dois specs novos para papel `combobox`/nome exato. Recorte M2 posterior: 16 aprovados. Primeira passagem real também interrompida e não aprovada.
- Passagem real subsequente: dois falhos por expectativas `HH:mm:ss` diante do conversor vigente `HH:mm`; quatro expectativas corrigidas para valores exatos, sem normalização. Próxima passagem: dois falhos no setup financeiro por `currency` enviado à entrada estrita, que deriva BRL; removido somente esse campo, mantendo 201/200 e Known/privacidade/inventário obrigatórios.
- Primeira suíte PostgreSQL completa: quatro falhas por expectativas de horário com segundos e duas na fixture de revogação. Conceder `AgendaGerir=true` a atendente com default true normaliza/remove o override; o UPDATE posterior para false afetava zero linhas. Corrigida a fixture para usar a política real em contexto não observado, criar a negativa explícita e comprovar grant efetivo false/único override antes de exigir HTTP 404. Nenhuma alteração à autorização da aplicação; verificações readonly e supressão de dados preservadas.
- Passagem mocked completa concomitante ao PostgreSQL: 109 aprovados/quatro falhos no bootstrap, antes dos cenários. Capturas de três casos estão brancas; diagnóstico do quarto registra cinco módulos ESM com `net::ERR_NETWORK_CHANGED`, zero erros JavaScript e zero requests de API. Execução sequencial após o fim do Testcontainers aprovou os 113, sem alterar fonte, assertions, timeouts ou retries. A passagem incompleta permanece registrada e não é contada como aprovação.

Cada correção foi verificada novamente por inspector; não houve mudança de regra, assertion enfraquecida ou retry de Playwright. Recortes se sobrepõem aos gates completos e não são somados. IA usada no Node é transporte sintético, sem inferência paga/externa.

## Composição e operação

Arquivos novos: contratos/serviço/controlador M2, teste PostgreSQL dedicado, componente e dois specs UI. Compartilhados: `Program.cs` recebe uma DI; `ContextCalendarPage.tsx` recebe import/painel. Documentação central/vault recebem ponte atual, arquitetura e ADR técnico, com históricos preservados. Sem mudança de reserva/proposta geral, DTO legado, `DbContext`, schema/migration, parser, exportações, dependências ou comentários novos no código.

Credenciais, manifestos, payloads privados sintéticos e artefatos permanecem locais/ignorados em `work/`; não são registrados no Git. Attachments de UI contêm somente resultado/contagens/nomes das tabelas sanitizados. QA é loopback, PostgreSQL descartável e IA/assistente desligados. Publish local Release aprovado; não representa deploy. Sem produção, custos, e-mail externo ou QA global.

## Decisões e ponto de retomada

Pergunta concreta enviada a Gabriel, sem resposta considerada por silêncio: expirar no início pretendido; qualquer parte poder desistir antes do segundo aceite, com novos aceites se mudar fatos; pendência sem hold/disputa na validação final. Alternativas e impactos estão no contrato. Matriz do decisor empresarial deve ser revisada; permissão genérica não conta como consentimento. Duplo aceite e revalidação final já aprovados, sem importar prazo de 24h de outro fluxo.

Ao retomar: fetch da main, protocolo/contratos, #49 geral/reviews/linhas e CI da ponta exata; tratar pedidos técnicos aplicáveis com teste/push/resposta SHA. Somente após revisão e decisões críticas, proposta/decisões/efetivação M2 transacional. Depois, contrato M3 de ausências sem escrita dependente antecipada. M4 mantém quatro decisões do plano; G2.2 permanece readonly e G3 inteiro não é declarado concluído. Merge/fechamento exclusivos do orquestrador; comentários não acordam chat inativo.

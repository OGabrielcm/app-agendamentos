# Entrega M2 — prévia de exceção pontual

Dev #01, 07/10/2026, America/Fortaleza. [PR #49 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/49), branch `feat/cloud-agenda-m2-2026-10-07`. [Contrato v0.1](../contratos/agenda/contrato-m2-excecao-pontual-2026-10-07.md), API `m2-preview-v0.1`, publicado antecipadamente em `444514c2e99df572559fc2e9ba0328fbc2bbf4a8`. Fonte funcional inicial `682b6a1f3bdd16ed0d349ac1e7ee69643bfeed3b`; seletor exato corrigido em `d70bfbb3a28e131e2fba2e1652de2ff86963f583`; fonte corrigida do P2 `dddac3133c2083299bebec2a76eb9677cbc96ff4`. Composição M3 é somente documental.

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

Na fonte funcional anterior ao P2, a passagem completa local aprovou **593 PostgreSQL**, zero falhas/skips, em 15m34s, incluindo as 494 regressões da main e os 99 casos M2. TRX `work/qa/m2-20261007/postgres-final/_11410d167af0_2026-10-07_14_18_27_net10.0.trx`, SHA-256 `db3343c2d513e21424a8cbe27491b4bf4cee6d9a33d12a519c13a3426fbc5375`. O recorte M2 anterior já havia aprovado 99 em 2m15s; é subconjunto, não contagem adicional.

A primeira suíte completa teve 587 aprovados/seis falhos de 593, sem skips. TRX conferido: 494 regressões da main aprovadas, inclusive concorrência, e 93 casos M2 aprovados/seis falhos. As seis falhas eram fixtures do arquivo novo; somente esse arquivo foi corrigido naquele gate. Essa passagem continua registrada como falha, sem reescrever seu resultado.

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
- Lançamentos adicionais do EF tinham opção curta inadequada e conexão design-time ausente; logs preservados. Comando final usa `--configuration Release --no-build` e conexão sintética loopback somente para construir o modelo offline; não conecta ou migra produção.
- Formatter encontrou whitespace no serviço/teste novos; corrigidos somente esses arquivos, seguida de verificação integral limpa.
- Primeira passagem mocked interrompida após timeout de seletor exato por label de SELECT. Corrigidos os dois specs novos para papel `combobox`/nome exato. Recorte M2 posterior: 16 aprovados. Primeira passagem real também interrompida e não aprovada.
- Passagem real subsequente: dois falhos por expectativas `HH:mm:ss` diante do conversor vigente `HH:mm`; quatro expectativas corrigidas para valores exatos, sem normalização. Próxima passagem: dois falhos no setup financeiro por `currency` enviado à entrada estrita, que deriva BRL; removido somente esse campo, mantendo 201/200 e Known/privacidade/inventário obrigatórios.
- Primeira suíte PostgreSQL completa: quatro falhas por expectativas de horário com segundos e duas na fixture de revogação. Conceder `AgendaGerir=true` a atendente com default true normaliza/remove o override; o UPDATE posterior para false afetava zero linhas. Corrigida a fixture para usar a política real em contexto não observado, criar a negativa explícita e comprovar grant efetivo false/único override antes de exigir HTTP 404. Nenhuma alteração à autorização da aplicação; verificações readonly e supressão de dados preservadas.
- Passagem mocked completa concomitante ao PostgreSQL: 109 aprovados/quatro falhos no bootstrap, antes dos cenários. Capturas de três casos estão brancas; diagnóstico do quarto registra cinco módulos ESM com `net::ERR_NETWORK_CHANGED`, zero erros JavaScript e zero requests de API. Execução sequencial após o fim do Testcontainers aprovou os 113, sem alterar fonte, assertions, timeouts ou retries. A passagem incompleta permanece registrada e não é contada como aprovação.
- CI frontend da fonte funcional: M2 real dois aprovados e mocks 113 aprovados; teste existente `contexts.spec.ts:819` falhou porque o localizador parcial de botão `Atualizar` encontrou também `Atualizar opções da exceção`. Artefato remoto `11490836721`, diagnóstico local `work/qa/m2-20261007/ci-contexts-failure.log`. Seletor corrigido para nome exato do botão da agenda; aplicação, assertions, timeouts e retries preservados. Inspector confirmou a correção. Nova passagem aprovou os três contextos e dois M2, zero falhas/skips/flaky/não executados; summary local `work/qa/ui-real-isolated/20261007T143547Z-88f056f4/summary.json`. Os três contextos existentes combinam APIs reais e rotas simuladas próprias; não são classificados como três novos testes de persistência M2.

Cada correção foi verificada novamente por inspector; não houve mudança de regra, assertion enfraquecida ou retry de Playwright. Recortes se sobrepõem aos gates completos e não são somados. IA usada no Node é transporte sintético, sem inferência paga/externa.

## CI e consulta de revisão

Fatia funcional `682b6a1f3bdd16ed0d349ac1e7ee69643bfeed3b`, [CI primária da PR `37635759516`](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37635759516): job `verify` **success**, logs consultados em 07/10/2026. **593 PostgreSQL aprovados, zero falhas/skips**, em 7m21s; **30 unitários** aprovados, 12 Python aprovados e EF sem drift. Este é o gate completo remoto da fonte corrigida, distinto da primeira passagem local com seis fixtures falhas e do recorte final local de 99. Job frontend **failure**: 113 mocks aprovados; runner real com 52 aprovados/um falho/quatro skips condicionais de demo, zero flaky/não executados. M2 real passou; a única falha foi o seletor de contexto acima. CI completa dessa ponta não foi aprovada.

Comentários gerais, reviews e linhas de #49 consultados antes e depois da fatia funcional. Na consulta anterior não havia pedido externo; a consulta pré-publicação final recebeu o [P2 do orquestrador](https://github.com/OGabrielcm/app-agendamentos/pull/49#issuecomment-6040148389), tratado no recorte abaixo. Comentário próprio informa SHA/evidência e solicita revisão do contrato/matriz, sem pressupor aceite. Contrato M3 preparado somente após publicação e consulta. A ponta documental posterior exige consulta própria de CI e comprovação de inputs executáveis preservados; o sucesso da fonte `ddb169b` não é resultado de uma ponta documental ainda não executada. Merge/fechamento exclusivos do orquestrador.

## P2 de revalidação do acordo semanal

Pedido do orquestrador recebido antes do push final: aceite de emenda entre materialização final do vínculo e releitura financeira conserva a raiz, mas torna o convite semanal antigo `Superseded`. A referência antiga poderia sobreviver à equivalência do DTO.

Reprodução PostgreSQL real: quatro casos novos, dois de corrida (opções/prévia) e dois de ponteiro estático superseded. Passagem vermelha preservada em `work/qa/m2-20261007/p2-reproduction-red/` e `.log`: **dois falharam com Expected409/Actual200**, dois estáticos já passaram, zero skips. Antes do assert de resposta, ambos casos de corrida comprovaram gancho no segundo SELECT completo de vínculo no contexto final sem transação, aceite real da emenda, IDs/statuses atuais, raiz financeira original e inventário completo pós-aceite igual ao final. A escrita da emenda é fixture em contexto separado; o interceptor de M2 registra somente a consulta.

Correção localizada: após `ResolveForBookingAsync`, `CurrentAgreementAsync` exige que o ID usado pelo Reader ainda seja o `AcceptedInvitationId` atual do vínculo e que seu convite continue `Accepted`, na mesma empresa/profissional, com vínculo/conta elegíveis. Opções e prévia usam a verificação; divergência vira 409 genérico na revalidação final, sem dados da escala antiga. Não modificar o resolvedor financeiro global nem substituir duplo consentimento.

Inspector independente confirmou correção/gatilho/inventários, sem novo bug confirmado. Build Release com zero avisos/erros, format integral e 30 unitários aprovados na fonte corrigida. Recorte corrigido aprovou **103 PostgreSQL M2**, zero falhas/skips, em 1m45s, TRX/log `work/qa/m2-20261007/p2-postgres-m2/` e `.log`. Inclui os quatro novos casos; as duas corridas passam de 200 a 409, com raiz preservada e sem escrita de M2. EF sem drift e publish Release local aprovados na fonte corrigida. Suíte completa corrigida **597 PostgreSQL aprovados**, zero falhas/skips, em 13m24s; TRX `work/qa/m2-20261007/p2-postgres-full/_11410d167af0_2026-10-07_14_58_24_net10.0.trx`, SHA-256 `4484488ebf6cf26f9f394eefc11e5099dd904482c75f320aa6399ec885d0fe39`. Os 103 são subconjunto dos 597, sem soma. A [CI de `ddb169b`, run `37641327503`](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37641327503) concluiu **success**, head exato `ddb169b5488043acfc7e1f948f081eb087f81468`: verify com 597 PostgreSQL/30 unitários e EF sem drift; frontend com 113 mocks e runner de interface 53 aprovados/quatro skips condicionais de demo, zero falhas/flaky/não executados. Logs dos dois jobs e conclusão do run consultados. Os dois M2 reais e os três contextos passaram na CI; quatro skips da demo não são testes executados nem QA humano/global.

Verificação UI final da API corrigida: runner integrado reiniciou somente a API QA após terminar Testcontainers. **Dois M2 reais e três contextos existentes aprovados**, zero falhas/skips/flaky/não executados; summary `work/qa/ui-real-isolated/20261007T151215Z-37a4ced0/summary.json`, log `work/qa/m2-20261007/p2-frontend-real.log`. Os dois M2 exercitam API/PostgreSQL sem rotas simuladas; contextos conservam suas rotas simuladas existentes. A aplicação e os testes do commit `dddac31` são os mesmos em `ddb169b`; o fechamento posterior altera somente documentação.

## Composição e operação

Arquivos novos: contratos/serviço/controlador M2, teste PostgreSQL dedicado, componente e dois specs UI. Compartilhados: `Program.cs` recebe uma DI; `ContextCalendarPage.tsx` recebe import/painel; `frontend/e2e/contexts.spec.ts` torna exato um seletor do botão da agenda. Documentação central/vault recebem ponte atual, arquitetura e ADR técnico, com históricos preservados. Contrato M3 é somente documental. Sem mudança de reserva/proposta geral, DTO legado, `DbContext`, schema/migration, parser, exportações, dependências ou comentários novos no código.

Credenciais, manifestos, payloads privados sintéticos e artefatos permanecem locais/ignorados em `work/`; não são registrados no Git. Attachments de UI contêm somente resultado/contagens/nomes das tabelas sanitizados. QA é loopback, PostgreSQL descartável e IA/assistente desligados. Publish local Release aprovado; não representa deploy. Sem produção, custos, e-mail externo ou QA global.

## Decisões e ponto de retomada

Pergunta concreta enviada a Gabriel, sem resposta considerada por silêncio: expirar no início pretendido; qualquer parte poder desistir antes do segundo aceite, com novos aceites se mudar fatos; pendência sem hold/disputa na validação final. Alternativas e impactos estão no contrato. Matriz do decisor empresarial deve ser revisada; permissão genérica não conta como consentimento. Duplo aceite e revalidação final já aprovados, sem importar prazo de 24h de outro fluxo.

Ao retomar: fetch da main, protocolo/contratos, #49 geral/reviews/linhas e CI da ponta exata; tratar pedidos técnicos aplicáveis com teste/push/resposta SHA. Somente após revisão e decisões críticas, proposta/decisões/efetivação M2 transacional. [Contrato M3 v0.1](../propostas/contrato-m3-ausencias-2026-10-07.md) preparado após publicação funcional/consulta de feedback, revisado por inspector; propostas documentais de prévia de uma data, condição por raiz/data e matriz mínima, sem implementação ou aprovação presumida. Diferencia condição Known de monetário Unknown; conserva inventário autorizado após saída aprovada. Próxima fatia independente é a prévia M3 readonly após revisão do contrato/dependências, sem escrita antecipada. M4 mantém quatro decisões do plano; G2.2 permanece readonly e G3 inteiro não é declarado concluído. Merge/fechamento exclusivos do orquestrador; comentários não acordam chat inativo.

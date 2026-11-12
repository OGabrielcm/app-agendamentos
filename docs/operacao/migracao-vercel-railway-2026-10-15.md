# Migração da interface Vercel para Railway — 15/10/2026

> Atualização de 23/10: o projeto Vercel foi apagado por Gabriel e `vercel.json`, `frontend/vercel.json` e `frontend/.vercelignore` saíram do repositório. O staging usa `https://app-agendamento-staging.up.railway.app` (renomeado de `api-production-fdeca`), com `AllowedHosts` e `Cors__AllowedOrigins__0` ajustados. A produção da Railway segue só com a API até o corte autorizado.

> Atualização de 21/10: [ADR-79](../../ADR.md#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) substitui Wait for CI somente no staging por source.checkSuites=false e checagens locais registradas. Ligar VITE_PROFESSIONAL_MODE=true apenas depois do merge da #107. Produção e seu patch continuam intocados; registros datados abaixo conservam os valores históricos.


**Estado:** implementação em branch própria, sem integração ou publicação. Gabriel solicitou a migração completa. Este procedimento prepara o corte; CI, revisão e janela de produção continuam necessários conforme [AGENTS](../../AGENTS.md). A fila funcional dos três Devs permanece preservada em [PROGRESS](../../PROGRESS.md).

## Destino e escopo

Uma imagem contém React/Vite compilado e a API ASP.NET Core; o serviço `api` existente entrega ambos na porta `PORT`. PostgreSQL continua privado e separado. Não criar serviço, volume, banco, dependência de produção ou plano. [Dockerfile](../../Dockerfile), [host estático](../../backend/Agendamentos.Api/Configuration/FrontendHosting.cs) e ADR-74 definem o recorte.

O build usa Node 22.23.3, `npm ci`, lockfile e `VITE_API_BASE_URL` vazio; copia somente `dist` para `/app/wwwroot`. Vite usa `assetsInlineLimit: 0` para servir também fontes pequenas como arquivos da própria origem, compatíveis com a CSP sem `data:` em font-src. A imagem final mantém ASP.NET 10.0.11 e usuário não root. Arquivos `.env`, caches, dependências locais e relatórios não entram no contexto. O desenvolvimento Vite e seu proxy continuam disponíveis.

`/api` permanece no mesmo host do navegador, sem proxy Vercel. Origem HTTPS exata continua obrigatória em `Cors__AllowedOrigins__N`, inclusive para o guard de escrita; não confiar automaticamente em Host ou forwarded headers. JWT permanece em memória, cookie HttpOnly/Secure/Strict em `/api`, permissões e revogação no servidor. Cookies pertencentes ao domínio antigo não são transferidos: o primeiro acesso pelo novo domínio exige login.

A interface pública suporta GET/HEAD; HTML usa `no-store`, assets compilados `/assets` usam cache imutável anual. Ausência de arquivo não retorna HTML. Rotas `/api` e `/health`, inclusive diferenças de caixa, são excluídas do fallback público e do middleware estático; erros/autorização continuam JSON. CSP passa a permitir conexões somente à própria origem. O host entrega também nosniff, no-referrer, DENY, Permissions-Policy e HSTS antes fornecidos pela Vercel. Health checks e inicialização sem migration automática permanecem.

## Inventário de controle, somente leitura

Consulta MCP em 15/10/2026, sem leitura de valores secretos, tráfego funcional ou banco:

| Recurso | Estado observado |
| --- | --- |
| Projeto / ambiente | `app-agendamentos` / `production`; projeto `b2c204c8-7a3d-488c-9392-ba81f8b2c24f`, ambiente `ee2df3b6-4eda-4889-96f9-a20828e8207a`. |
| Serviço atual | `api`, ID `a42de6df-e54f-4ad1-b143-b014d436c9bf`; domínio `api-production-ef992.up.railway.app`, porta 8080. |
| Configuração live | Dockerfile raiz; `/health/ready`, timeout 180; preDeploy vazio; uma réplica em `iad`. Sem source Git no objeto live retornado. |
| Último deployment | `d3d74e83-9546-4127-8013-b25ce8becda4`, SUCCESS, criado em 14/10 às 22:33 UTC; metadata apenas `reason: redeploy`, sem commitHash. Não comprova SHA ou schema. |
| Alterações já pendentes | Patch `62fc9e15-d4d7-4912-a94b-337ca74807ad`, STAGED: source.repo, source.branch main e source.checkSuites true. Não aplicadas por esta tarefa. |
| Vercel | Capturas do usuário: Git conectado, produção main, Root Directory `/`; overrides de produção diferem do projeto. Hooks não confirmados. Guarda raiz da [PR #76](https://github.com/OGabrielcm/app-agendamentos/pull/76) ainda depende de CI/integração. |

O acesso OAuth do MCP não prova autorização da Railway GitHub App. O aviso do painel sobre acesso ao repositório continua uma pendência distinta do patch staged. Não aceitar todas as mudanças para testar a conexão: `accept-deploy` aplica o patch inteiro e dispara publicação.

## Sequência do corte

1. Gabriel escolheu em 15/10 usar inicialmente `https://api-production-ef992.up.railway.app` como domínio canônico. Preparar essa origem exata em Cors e preservar o host atual em AllowedHosts. Definir destino dos links antigos e janela antes da aprovação final de produção; não adquirir domínio.
2. Concluir CI/revisão da guarda #76 e conferir pós-merge antes de depender de main protegida contra publicação Vercel. A migração é preparada sobre essa branch; antes de integrar, compor a main efetiva e a identidade #64, preservando a sequência funcional e executando gates da nova fonte. Não publicar uma imagem com recortes não revisados por associação.
3. Concluir CI completo da fonte final, incluindo construção da imagem e presença de frontend/usuário não root. Runner `gabriel-pc-linux/agendamentos-ci` depende do PC ligado. Comparar testes de autenticação/saúde com baseline; validar navegador na imagem unificada com conta e PostgreSQL exclusivamente sintéticos. Isso é teste proporcional de hospedagem, não QA global.
4. Identificar SHA/imagem e schema efetivamente publicados. Obter backup recente com restauração comprovada e avaliar delta API/schema da imagem candidata. Esta mudança não cria migration; isso não prova que migrations anteriores da main já estejam em produção. Se houver diferença, parar antes de migration/startup de produção e preparar plano específico conforme [operação](operacao.md).
5. Revisar a configuração live/staged novamente. Preparar lista mínima de origens exatas, `AllowedHosts` com domínio final e healthcheck. Preservar fuso, conexão privada, emissor/audiência/chave JWT, cookie Secure, volume, healthcheck e preDeploy vazio. Remover gradualmente a origem antiga somente após a transição. Não rotacionar credenciais para migrar hospedagem. A configuração não deve depender de variáveis `VITE_` do painel.
6. Resolver acesso GitHub da Railway App na conta correta, sem tokens em chat. Decidir se o source Git staged deve continuar aguardando ou ser aplicado na janela; não presumir publicação automática segura apenas por Wait for CI. A aprovação de produção deve identificar patch, SHA, efeitos de cada campo, domínio e rollback revisados.
7. Somente na janela autorizada, publicar a imagem aprovada no serviço existente. Aguardar SUCCESS e conferir versão/readiness; não executar deploy de teste em produção. Verificar no novo domínio assets, CSP, health, login, restauração após recarga, logout, permissão negada e link sintético. Se exigir QA global, IA real ou e-mail externo, parar explicitamente antes dessa etapa.
8. Transferir referências públicas, scripts de diagnóstico/monitoramento, favoritos e documentação para o domínio verificado. Inventariar links antigos sem registrar segredos individuais. O token fica no fragmento; redirecionamentos devem preservar fragmento e caminho necessários sem enviá-los para logs. Testar isso no navegador com segredo fictício antes do corte.
9. Substituir a aplicação antiga por redirecionamento temporário somente se essa política for escolhida e validada; ele ainda depende da Vercel. Não chamar essa fase de retirada completa. O domínio `*.vercel.app` não pode ser levado ao Railway por troca DNS. Retirar definitivamente projeto/vínculos/hooks da Vercel apenas depois de resolver ou aceitar explicitamente a perda dos links antigos e confirmar o novo domínio. Preservar evidência privada necessária ao rollback; não apagar recursos por inferência.
10. Registrar configuração final, SHA, deployment, verificações e limites em PROGRESS. Encerrar a migração somente quando a interface não depender da Vercel e a retirada tiver evidência; PR ou imagem compilada são preparação.

## Retorno

Antes do corte, manter a versão conhecida da interface Vercel e o deployment Railway anterior identificados, com compatibilidade de schema confirmada. Esta migração não faz Down, restaura banco ou limpa volume. Se a hospedagem unificada falhar sem alteração de schema, restaurar a combinação compatível de API/interface e origens exatas na janela autorizada. Se schema mudar por outro recorte, não presumir que a imagem anterior aceite o banco atual: aplicar o procedimento específico de recuperação.

## Evidências e pendências

Os testes novos de hospedagem usam frontend fictício e HTTP real do TestServer, com guard/auth originais. Compilação, testes existentes, imagem, navegador, CI e publicação são evidências diferentes; resultados finais estão em [PROGRESS](../../PROGRESS.md). Construir a imagem no runner é um gate adicional, sem substituir verify/frontend/documentation. Credenciais, dados reais, IA real, e-mail externo e QA global ficam fora dos testes deste recorte.

### Verificação local de 15/10

Na branch `feat/railway-unified-hosting-2026-10-15`, baseada em #76/`e64aab1e4d265e14b88404d215cf7a2ab402c475`:

- SDK 10.0.400: restore locked, build Release sem avisos/erros e format verify aprovados; 30 unitários aprovados; EF sem drift.
- `dotnet test backend/Agendamentos.IntegrationTests -c Release --no-build --filter FullyQualifiedName~FrontendHostingTests`: 14 casos aprovados, cobrindo navegação, HEAD, cache, headers, arquivos ausentes, backend reservado e origem inválida.
- Filtro `FullyQualifiedName~BrowserSessionTests|FullyQualifiedName~HealthTests`: nove casos PostgreSQL aprovados nesta fonte e os mesmos nove na cópia temporária da base `e64aab1`, sem worktree ou modificação da branch-base.
- Node 22.23.3/npm 10.9.9: `npm ci`, format check, 25 testes e build Vite aprovados. O Node 24 preinstalado não foi usado como evidência final.
- Ensaio proporcional no Chromium instalado: publish Release + dist em wwwroot, API Kestrel local, PostgreSQL 18.6 descartável e conta fictícia; navegação, login, recarga, restauração e logout/revogação aprovados, zero erros de CSP, tráfego externo bloqueado. Recursos sintéticos encerrados pelo próprio ensaio. Não é teste da imagem Docker final ou do domínio público.
- Revisão de código/segurança: fallback exclui backend antes da seleção do endpoint anônimo; middleware estático não serve arquivos em `/api`; guard e configuração JWT/sessão permanecem iguais à base. Primeira execução detectou bloqueio da SPA pela política global e fontes inline incompatíveis; corrigidos pela rota pública delimitada e fontes externas de mesma origem, sem afrouxar autenticação ou CSP.
- YAML do workflow válido; passos/gates verify, frontend e documentation preservados; novo gate container-image usa o mesmo runner e remove somente a imagem identificada por SHA/run/tentativa.

A [PR #77](https://github.com/OGabrielcm/app-agendamentos/pull/77) publica a preparação sobre #76. O bot Vercel informou preview Git automático Ready; isso não comprova o domínio de produção nem a imagem Railway. Nenhum deploy manual ou corte de produção foi executado.

A tentativa de obter a imagem oficial do SDK no Docker local retornou `Forbidden` no download. O SDK oficial foi obtido pelo endpoint de pacotes permitido para a validação host; a imagem final ainda precisa passar no CI. Não contornar política de rede. O PostgreSQL Docker local funcionou. Runner externo aguardava o desktop do usuário, sem execução hospedada alternativa. Testes completos de CI, composição com a main final, pós-merge, versão/schema reais, plano dos links antigos e publicação permanecem pendentes.

## Staging sintético — autorização de 19/10

Esta autorização posterior é exclusiva do projeto `app-agendamentos-staging` (`aaa85d4b-ac94-409f-a4e9-d33d550f1fe9`). Seu ambiente padrão chama-se `production` (`aaaf302f-0be4-40c0-a56c-47df4449b394`), mas não é a produção do aplicativo. API `24084704-4808-4ffb-9acc-3b7774a3da5e`, PostgreSQL próprio `f396c9fb-3271-4cc9-9ba2-b0bb82d492eb` e origem `https://app-agendamento-staging.up.railway.app` (domínio atualizado em 23/10).

A configuração proposta está em `.railway/staging.ts`, com guarda de projeto/ambiente e parcial somente da API; não gerencia o banco ou o volume. Preservar `.railway/railway.ts`, scripts e domínio de produção. `source.checkSuites=true` é o Wait for CI; é preciso conferir o valor aplicado no provedor, não apenas o arquivo. A fonte deve acompanhar `main`, sem pin de commit após configurar o gate, e a publicação inicial exige CI verde da main efetiva, incluindo #98 e a correção da fixture M2.

Configuração exclusiva do staging:

- `ASPNETCORE_ENVIRONMENT=Staging`, `SyntheticStaging__Enabled=true`, `AgendaAssistant__Enabled=false`; transporte de comunicação continua exclusivamente local, sem provedor externo.
- Roteador da conversa (ADR-87): `AssistenteAnthropic__Enabled=true` liga o Claude Haiku 5.5 e exige a variável privada `ANTHROPIC_API_KEY`. Sem as duas, ou fora do staging sintético, a conversa usa o roteador local. O modelo recebe só a mensagem digitada e o esquema das ferramentas. Limite de 500 chamadas por dia, contado no banco pela auditoria `Assistente.ModeloConsultado`. Nunca configurar em produção.
- `VITE_SYNTHETIC_STAGING=true` é argumento de build do Dockerfile e inclui o aviso visível **AMBIENTE DE TESTE — dados fictícios**. Não é segredo; o padrão é `false`.
- `VITE_PROFESSIONAL_MODE=true` é argumento de build do Dockerfile e liga o modo profissional decidido em 21/10/2026: menu com Agenda, Clientes e serviços e Minha conta; sem telas de empresa, comunicação, planos e ciclos pagos; agenda só com atendimentos particulares. O backend não muda. Não é segredo; o padrão é `false`, que mantém a interface completa para a CI.
- Conexão e `SyntheticStaging__DatabaseHost` referenciam o mesmo `Postgres.PGHOST` deste projeto. Usar também PGPORT, PGDATABASE, PGUSER e PGPASSWORD desse PostgreSQL, com TLS. Nunca copiar a conexão de produção.
- JWT tem chave, emissor e audiência próprios; CORS e AllowedHosts incluem somente esta origem/healthcheck/loopback. Cookie Secure permanece ligado. As quatro senhas estão em variáveis privadas `SyntheticStaging__ManagerPassword`, `ProfessionalPassword`, `TesterOnePassword` e `TesterTwoPassword` (cada uma com o prefixo `SyntheticStaging__`). O Kit B, com empresa própria para um segundo testador, usa mais três: `KitBManagerPassword`, `KitBProfessionalPassword` e `KitBGuestPassword`, com o mesmo prefixo; sem elas o seed recusa a publicação e o staging anterior continua no ar. Não colocá-las em Git, relatórios, comandos literais ou logs.
- Pre-deploy somente do staging: `sh -c 'dotnet Agendamentos.Api.dll validate-staging --confirm-staging-synthetic && dotnet Agendamentos.Api.dll migrate && dotnet Agendamentos.Api.dll seed-staging --confirm-staging-synthetic'`. Falha interrompe a publicação. Start normal permanece `dotnet Agendamentos.Api.dll`; não inserir migrations no CMD de produção.

Adição autorizada em 21/10: `seed-staging` provisiona também `staging.independent.professional@synthetic.invalid`, sem CanManageUsers e sem qualquer vínculo, convite, propriedade ou período empresarial. A senha exige `SyntheticStaging__IndependentProfessionalPassword` privada, fora do Git; ausência/valor inválido bloqueia essa etapa. Marcador próprio torna a adição idempotente após os kits antigos; repetição preserva edições. Não remover o acordo 08h–18h da conta Kit B para liberar sua agenda. O autônomo é uma conta separada para testar o modo profissional.

Adição autorizada em 22/10: o `seed-staging` também registra para o autônomo um ciclo pago sintético de 365 dias (ID fixo `90000000-0000-4000-8000-000000000001`, origem `SyntheticTest`, evidência `staging-sintetico-profissional-autonomo`), para o Financeiro do modo profissional abrir no staging. A etapa roda a cada deploy, mesmo com o marcador do autônomo já gravado. Ciclo existente com outros dados interrompe o seed sem alteração; ciclo anulado não é recriado; ao vencer, não é renovado automaticamente. Ampliação de 22/10: o gestor `staging.manager@synthetic.invalid` recebe o mesmo tipo de ciclo pessoal (ID fixo `90000000-0000-4000-8000-000000000002`, evidência `staging-sintetico-gestor`), a pedido de Gabriel; as demais contas continuam no plano gratuito. Massa de demonstração de 22/10, a pedido de Gabriel: com marcador próprio (`80000000-0000-4000-8000-000000000004`, `Staging.MassaDemoGestorConcluida`), o seed cria uma única vez para o gestor 8 clientes e 5 serviços fictícios (telefones `00000000xxx`), 24 atendimentos nos 14 dias anteriores ao deploy (concluídos, faltas e um cancelado), 15 recebimentos com formas variadas, atendimentos agendados e alguns confirmados nos 10 dias seguintes, 2 bloqueios e uma chave Pix fictícia. A massa fica congelada na data do deploy e envelhece com o tempo. Horários já ocupados são pulados; conta desativada ou sem ciclo pago faz a etapa ser ignorada sem interromper o deploy.

Estados do plano para os QAs, 27/10, do [plano das 2 sprints](../planejamento/avaliacao-plano-mvp-2026-10-27.md): com `SyntheticStaging__PlanStatesPassword` privada, o `seed-staging` cria três contas sem vínculo nem CanManageUsers, cada uma com um cliente e um serviço fictícios: `staging.plan.free29@synthetic.invalid` (grátis, 29 atendimentos no mês seguinte ao deploy), `staging.plan.free30@synthetic.invalid` (grátis, 30 no mês seguinte) e `staging.plan.expired@synthetic.invalid` (ciclo pago sintético `90000000-0000-4000-8000-000000000003` vencido há 30 dias, volta ao gratuito). O "pago ativo" é o autônomo. Teste do Financeiro (ADR-88): a cada deploy, `free29` fica dentro do teste de 30 dias (conta criada há 1 dia) e `free30` fora dele (há 60 dias), para conferir o aviso de dias restantes e a tela bloqueada; a conta vencida também fica bloqueada. A cada deploy o mês seguinte é completado até 29 ou 30 pelo caminho real de criação; o que o QA acrescentou não é apagado. Sem a variável, a etapa é ignorada e o deploy segue.

Massa de demonstração do autônomo, 12/11: com `SyntheticStaging__IndependentDemo=true`, o `seed-staging` preenche `staging.independent.professional@synthetic.invalid` para visualizar o app com dados realistas:
- perfil de cabeleireira, WhatsApp e chave Pix fictícios;
- expediente de terça a sábado (9h–12h e 13h–19h);
- 40 clientes e 6 serviços;
- seis meses de atendimentos (concluídos, faltas e cancelamentos), quase todos com recebimento por formas variadas;
- quatro despesas por mês (aluguel, internet e material), pagas até a data de hoje;
- três semanas de agenda futura pelo caminho real de criação, com dois bloqueios.

A cada deploy, os atendimentos que eram futuros e já passaram recebem resultado e recebimento, e os dias que faltam são completados. Tudo é determinístico por data e horário, sem duplicar. O que o QA acrescentou não é apagado. Sem a variável, a etapa é ignorada.

O preflight `validate-staging` exige confirmação, ambiente Staging, IDs Railway exatos, habilitação explícita, IA desligada e o host privado fixo `postgres.railway.internal` correspondente ao pin; recusa outros destinos sem conectar ao banco, antes de iniciar migrations. O seed repete essas guardas antes de escrever e recusa contas preexistentes com privilégio global. Provisiona quatro contas `.synthetic.invalid` sem CanManageUsers, empresa piloto sintética, profissional vinculado, clientes/serviços e exemplos de atendimentos. Senhas são entregues ao Gabriel por arquivo privado, nunca no corpo da PR. A execução usa lock no PostgreSQL e não apaga dados. O seed concluído não deve reescrever o trabalho posterior dos testadores.

Para recriar integralmente os exemplos, usar um banco **novo e descartável no projeto sintético**, atualizar exclusivamente suas referências privadas e executar migrations/seed com as mesmas guardas. Conferir o novo banco/host antes; não restaurar dados de produção nem usar TRUNCATE sobre uma conexão presumida. Repetir o seed num banco já inicializado preserva os dados e não equivale a limpar o ambiente. Mudança de IDs de projeto/ambiente/serviço exige revisar as guardas em PR própria.

App Sleeping habilitado só passa a valer após um novo deploy. Exclusivamente no alvo sintético validado pelas mesmas guardas do preflight, os quatro workers pausam consultas após um minuto sem atividade HTTP e retomam juntos no próximo acesso; startup tem um minuto ativo e healthchecks não renovam a atividade. Regras SQL e loops de produção permanecem iguais. No staging o pool tem mínimo zero, conexões ociosas por até 60 segundos e nenhuma sonda keepalive. Durante inatividade/suspensão os trabalhos pendentes aguardam a retomada; não há promessa de execução no horário enquanto a API dorme. O primeiro acesso após suspensão pode demorar ou retornar 502. Conferir SLEEPING no provedor antes de afirmar economia observada. Estimativa deve indicar a janela de métricas observada e separar a franquia Hobby de US$ 5 do consumo de todo o workspace; o volume persistente continua tendo custo.

Publicação confirmada exige deployment SUCCESS, SHA da main nos metadados, readiness, aviso no navegador, login das contas sintéticas e isolamento da produção. Depois, Emmanuel/Marcela realizam a validação humana. Isso não abre IA real, e-mail externo, QA global, deploy/migration de produção nem autoriza aplicar seu patch staged.

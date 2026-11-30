# KNOWLEDGE.md — HD append-only do projeto

**Convenção:** append-only. Nada se apaga; entradas obsoletas ganham nota `[obsoleto: ...]`. Índice no topo é a única parte editável fora de append.

---

## Índice

1. Contexto e história do projeto
2. Glossário do domínio
3. Tentativas que falharam (e por quê)
4. Referências externas úteis
5. Revisão contratual de 2026-09-05
6. Fase 2 — exclusão restrita
7. Fase 3 — exceções transitórias do provider
8. Fase 4 — agenda global e testes isolados
9. Interface e publicação
10. QA reutilizado e agenda futura
11. Seleção de empresa e limpeza após timeout de navegador
13. Respostas privadas antes do MVC e projeções tipadas EF

---

## 1. Contexto e história do projeto

**Origem:** projeto de treinamento em equipe (3 pessoas), sem empresa/cliente real por trás — o objetivo declarado é aprender a modelar disponibilidade de agenda e conflito de horário sob concorrência real.

**Linha do tempo:**
- **2026-08-29 — PRD recebido:** `C:\Users\emman\Downloads\prd-servico-agendamento.md`.
- **2026-08-29 — Brainstorming e SDD:** sessão de esclarecimento (stack C#/.NET, EF Core, Railway, JWT, arquitetura em camadas, estratégia de concorrência via `EXCLUDE USING gist`) resultando em `SDD.md` e `RoadMap.md`. Decisões registradas em `ADR.md`.
- **2026-08-29 — Documentação de projeto:** réplica limpa (sem dados do projeto anterior) do sistema de documentação usado no `app-philipeia` — este arquivo, `ADR.md`, `ARCHITECTURE.md`, `PROGRESS.md`, `padroes/`, `skills/`.

**Time:** 2 pessoas no backend (C#), 1 no frontend, divididos por camada.

---

## 2. Glossário do domínio

| Termo | Significado |
|---|---|
| **Prestador** | Profissional que presta o serviço (ex: barbeiro, médico) |
| **Serviço** | Catálogo de algo que pode ser agendado (ex: Corte, Consulta), com duração fixa |
| **RequerPrestador** | Flag do Serviço: se `true`, o agendamento precisa de um Prestador vinculado; se `false`, o agendamento só vincula o serviço ao cliente (ex: Exame) |
| **ServicoDisponibilidade** | Janela de funcionamento de um Serviço num dia da semana (abertura/fechamento) |
| **Overlap / conflito de horário** | Dois agendamentos cujos intervalos `[hora_inicio, hora_fim)` se sobrepõem — o problema central do projeto |
| **EXCLUDE constraint** | Recurso do Postgres que impede fisicamente a existência de duas linhas cujos valores (aqui, faixas de horário) se sobrepõem, usado como garantia de concorrência (SDD §6) |
| **btree_gist** | Extensão do Postgres necessária para combinar igualdade (`PrestadorId =`) com overlap de range (`&&`) numa única constraint de exclusão |
| **JWT (JSON Web Token)** | Token assinado emitido no login, carregando claims (usuário, papel) — ver `docs/auth.md` |
| **Claim** | Um dado dentro do JWT (ex: `sub`, `papel`, `prestadorId`) |

---

## 3. Tentativas que falharam (e por quê)

*(Vazio — nenhuma implementação ainda. Regra: 2 correções falhas na mesma área → registrar a lição aqui antes de tentar de novo, ver `padroes/refatoracao.md` R12.)*

---

## 4. Referências externas úteis

*(Vazio — adicionar links conforme forem consultados durante a implementação, ex: documentação oficial de EXCLUDE constraints do Postgres, EF Core raw SQL migrations, ASP.NET Core JWT.)*


## 5. Revisão contratual de 2026-09-05

Gabriel autorizou revisar contratos antes de implementar e aprovou cinco decisões em sessão grill-me/grilling (ADR-10). ADR-11 distingue detalhes técnicos definidos na revisão. API e matriz de aceite foram adicionadas, RoadMap reorganizado por entregas e roteiro antigo preservado. Nenhum backend/frontend/teste executável foi criado.

A expressão “overlap impedido pelo banco” não implica validação de disponibilidade ou status de cadastros entre tabelas. Estas exigem leituras e escritas coordenadas; a estratégia especificada é Serializable com repetição integral limitada, ainda a comprovar em PostgreSQL real. PDF de requisitos ficou preservado como versão anterior; Markdown é o contrato vigente.


## 6. Fase 2 — teste de exclusão restrita (2026-09-08)

Duas correções no teste de exclusão foram necessárias. Com o dependente rastreado, o EF pode bloquear Remove antes do SQL: usar contexto limpo para provar a garantia do PostgreSQL. No PostgreSQL 18.6, DELETE bloqueado por ON DELETE RESTRICT retornou SQLSTATE 23001 (restrict_violation), não 23503 (foreign_key_violation). O teste confere o código específico, o nome da FK e a permanência da reserva; não enfraquecer a constraint para adaptar o teste. Referência: https://www.postgresql.org/docs/18/errcodes-appendix.html.

Verificação final da fase 2: 24 testes aprovados; migration aplicada, health checks confirmados e modelo sem drift. Resultado em docs/fase-2-validacao.md.


## 7. Fase 3 — exceções transitórias do provider (2026-09-08)

O teste com duas transações Serializable reais mostrou que Npgsql pode encapsular o SQLSTATE 40001 em InvalidOperationException → DbUpdateException → PostgresException. Reconhecer apenas a exceção direta/um nível não executava retry. UnitOfWork agora percorre a cadeia; os testes cobrem concorrência real, falha antes do commit e esgotamento sem gravação parcial.

Ao fabricar token inválido de teste, remover claims registradas herdadas antes de alterar aud/iss/exp/nbf: manter a audiência válida junto da incorreta testa um token com duas audiências, não uma audiência exclusivamente inválida.


## 8. Fase 4 — agenda global e testes isolados (2026-09-08)

As exclusões agora impedem que testes distintos deixem reservas no mesmo intervalo global. Cada cenário limpa somente seu banco efêmero; não afrouxar a constraint nem filtrar por serviço para contornar contaminação. A barreira dos testes fica antes da gravação, após as leituras, e as duas ordens de configuração versus criação são exercitadas. Reagendamento exige flush do cancelamento dentro da transação, sem commit; a falha após flush foi testada e restaura o original.

A aplicação local da migration sofreu interrupção de conexão durante recuperação do PostgreSQL. Após conferir histórico e retorno da disponibilidade, a reaplicação terminou e as duas constraints foram confirmadas. A causa da recuperação não foi atribuída sem diagnóstico. Evidências consolidadas em docs/fase-4-validacao.md.


## 9. Interface e publicação (08/09/2026)

Selects com opções foram localizados nos testes por papel combobox e nome; cabeçalhos repetidos foram escopados à lista, sem usar first para esconder ambiguidade. Diálogo nativo precisou de foco explícito após showModal. Contraste de textos secundários foi corrigido após axe. Resposta 2xx com JSON incompleto é tratada como resultado desconhecido, e não como sucesso.

Railway CLI não encontrou chave fora do diretório padrão; a chave pública dedicada foi registrada pela API documentada, sem mover ou publicar a privada. SSH sem TTY evita echo de senha. O Python local não tinha CA configurada; foi usado o repositório de certificados do sistema, mantendo validação TLS. Location absoluto refletiu HTTP do proxy; corrigido para relativo e comprovado no ambiente publicado.


## 08/09/2026 — conflito Serializable no COMMIT real

Um teste com duas leituras e dois FlushAsync concluídos antes de qualquer COMMIT reproduziu erro no UnitOfWork existente: NpgsqlTransaction já encerrada, seguida de RollbackAsync inválido. O mesmo padrão apareceu na nova gestão de contas. Não chamar rollback incondicional após COMMIT rejeitado. DisposeAsync libera a tentativa e desfaz apenas transação pendente; repetir sempre com contexto/transação novos e somente para 40001/40P01. Teste real preservado em CommitRetryTests; evidência anterior em TestResults/evolution/commit-before-fix.

## 24/09/2026 — repetir uma marcação no mesmo teste de interface

Após criar um atendimento, o calendário pode mudar a data inicial do formulário. A mudança limpa profissional, cadeira e horário, e selecionar novamente a cadeira sugere o início do período contratado. Ao iniciar uma segunda marcação no mesmo teste, selecionar novamente profissional e cadeira **e preencher explicitamente o horário esperado** antes de afirmar o resultado da prévia. Duas falhas consecutivas vieram de pressupor que essas escolhas anteriores permaneceriam no formulário, sem problema na validação da API.

## 24/09/2026 — migrations geradas no Windows e login nos testes de interface

O `dotnet-ef` local gerou uma migration com BOM UTF-8; o `dotnet format` da CI Linux recusou o arquivo por `.editorconfig` exigir UTF-8 sem BOM. Após gerar migrations no Windows, remover o BOM e verificar a formatação do arquivo antes do push. O `dotnet format` integral do checkout Windows reporta finais CRLF em arquivos antigos por `core.autocrlf`; verificar os arquivos alterados localmente e usar a CI Linux para o gate completo.

O teste visual adicional de compartilhamento fez login real e levou a suíte a exceder o limite por IP de tentativas, causando 429 em um teste posterior sem falha do fluxo de negócio. Para cenários visuais com dados inteiramente simulados, simular também a sessão e as leituras da página, sem consumir login real; manter os testes HTTP separados para validar autenticação e autorização no servidor.

## 2026-09-28 — prontidão de PostgreSQL nos ensaios de backup

O entrypoint de `postgres:18.6` inicia um servidor temporário com `listen_addresses=''` antes do servidor definitivo. `pg_isready` por socket pode retornar sucesso nesse intervalo e o `pg_restore` seguinte falhar porque o socket desaparece na troca. Nos restauradores descartáveis, verificar `pg_isready -h 127.0.0.1` antes de restaurar. A falha foi reproduzida com snapshots sintéticos v1/v2 durante a correção da PR #18; não usar retries de restauração para escondê-la.

## 10. QA reutilizado e agenda futura (29/09/2026)

O ambiente de navegador pode ser reutilizado por várias suítes e conservar atendimentos sintéticos futuros. Escolher um período de convite apenas comparando convites aceitos/pendentes não garante que a pessoa esteja livre: uma reserva já confirmada no mesmo dia/horário impede o aceite. `companies.spec.ts` falhou assim após os cenários de propostas e transferência, embora a API estivesse aplicando corretamente o conflito. Para selecionar período QA, cruzar os convites com os compromissos futuros da agenda unificada (em janelas de até 31 dias pela API); não afrouxar a regra de conflito nem presumir banco vazio. O cenário afetado passou após incluir os compromissos na escolha.

## 11. Seleção de empresa e limpeza após timeout de navegador (29/09/2026)

Na tela Empresas, a lista é carregada depois de abrir a página. O seletor `getByLabel("Empresa", { exact: true })` não localizou o `<select>` mesmo quando o elemento já estava visível; `getByRole("combobox", { name: "Empresa", exact: true })` localizou e selecionou o ID corretamente. Em testes, esperar a consulta da lista ou o papel/nome acessível antes de selecionar; não transformar esse timeout em defeito da regra de vínculos. Se o tempo total do Playwright expirar, seu `APIRequestContext` de fixture pode já estar fechado no `finally`; para limpeza de reserva QA, usar cliente independente e manter a desativação do piloto em um `finally` interno. A primeira tentativa da alteração de acordo foi limpa antes da reexecução bem-sucedida.

## 12. QA Windows: binding, executável e ambiente dos filhos (01/10/2026)

No bootstrap não commitado recuperado, splatting posicional de arrays deslocava argumentos de funções tipadas. Usar `-Arguments @(...)` e parâmetros nomeados para native/process calls. `Get-Command docker -CommandType Application` retornou duas resoluções neste PATH; selecionar uma antes de converter para filename.

Neste host, `Start-Process -UseNewEnvironment -Environment` descartou a configuração explícita e a API encerrou sem `ConnectionStrings:Default`. Probe Node sintético imprimiu false nessa combinação e true sem `UseNewEnvironment`. O launcher usa overlay que limpa variáveis herdadas e recoloca apenas a allowlist/configuração sintética. A sessão final rodou duas jornadas Chromium com API/PostgreSQL reais e o stop confirmou cleanup de recursos próprios. Não ajustar ACL, ownership ou trust para resolver essas falhas.

Docker CLI aceitou `npipe:////./pipe/dockerDesktopLinuxEngine`; o transporte atual de Testcontainers exigiu `npipe://./pipe/dockerDesktopLinuxEngine`. A tentativa inicial falhou antes dos testes; a final passou 173/173 com URI corrigida apenas no processo. Logs e falhas preservados em work/evidence, sem confundir infraestrutura com reprovação das regras. Restore .NET no sandbox também precisa TEMP/APPDATA isolados por processo para não consultar NuGet.Config pessoal, mesmo com configfile explícito. Detalhes em docs/retomada-rodada-noturna-2026-10-01.md.

## 13. Respostas privadas antes do MVC e projeções tipadas EF (05/10/2026)

O mesmo achado de cache apareceu nas fatias readonly de inventário/PR #37 e auditoria particular/PR #39: `[ResponseCache(NoStore = true)]` é aplicado pelo MVC e não cobre o 401 produzido antes do controller. Um middleware mínimo, registrado após routing e antes da autenticação, identifica somente o controller da própria fatia e registra `OnStarting` para impor `Cache-Control: no-store`/`Pragma: no-cache` também em erros. Não afrouxar autenticação global nem considerar o teste de 200 suficiente; verificar 400/401/409 reais. Registro exigido por E6 após repetição do achado.

O primeiro smoke/API PostgreSQL de V1.3 retornou 500 porque a projeção por construtor posicional de um record intermediário precedia Concat/Any/ordenação. A compilação C# não comprova tradução LINQ. Projeção MemberInit explícita resolveu a tradução no provider real, preservando DTO público e autorização. Quatro casos do primeiro subset reproduziram a falha; reexecução real passou os casos após a correção. Não trocar a consulta por avaliação em memória ou reduzir testes para esconder falha do provider.

## 14. F1 — ordem de confirmação e revogação, 07/10/2026

Serializable e uma leitura em contexto fresco não bastam para ordenar uma escrita em tabela diferente com revogação depois da última leitura. A F1 mantém FOR SHARE nas linhas existentes que comprovam credencial/sessão, recurso e autorização/ciclo escolhido até commit; mudanças anteriores são observadas ou geram conflito, posteriores aguardam. Checagem final usa a mesma fonte positiva bloqueada e um instante confiável único para prazo/ConfirmedAtUtc. Testes distinguem revogação antes da trava e revogação bloqueada após a trava, sem await circular dentro da confirmação.

A confirmação manual é uma declaração, não prova de liquidação externa. Uma resposta 2xx com JSON válido mas recibo incompleto também é incerta: validar o resultado antes de remover a chave recuperável. Digest opaco da tupla permite reconstrução idêntica após reload sem guardar preço/cliente; divergência permanece bloqueada e consultável. [Contrato e limites](docs/contratos/financeiro/contrato-f1-recebimento-manual-2026-10-07.md).

## Budget de PROGRESS na composição — 14/10/2026

Composição documental pode exceder os 20.000 bytes mesmo com pontas válidas. Verificar bytes UTF-8 antes de gravar/commitar e reconciliar a síntese por fontes/links, preservando a história no Git. Usar set -e nas verificações/mutações para impedir commit após gate falho. Um commit local inicial após falha foi corrigido no seguinte, sem reset/force-push; verificações posteriores bloquearam excessos antes do commit. Budget/validador e fontes permaneceram preservados.

## Coordenação e baseline observável — 15/10/2026

A expansão anunciada para três runners não comprova três executores online: conferir runner_name dos jobs/API antes de registrar capacidade efetiva. SHA aprovado na PR e CI de merge ref são evidências distintas; nova base exige recomposição e novo CI, mesmo com árvore idêntica. GitHub pode marcar uma PR ancestral como merged ao integrar sua composição; registrar justificativa depois do pós-merge, sem atribuir fechamento manual inexistente. [Coordenação e fontes](docs/planejamento/coordenacao-codex-claude-2026-10-15.md).

## Continuidade com integrador reserva — 15/10/2026

Gabriel autorizou commit/push por etapa funcional, draft desde o primeiro commit e bilhete ao fim de cada turno na PR. Claude integra como reserva somente quando a janela do Codex se esgotar e houver CI verde na ponta atual + revisão explícita do orquestrador; conserva SHA esperado, providers, pós-merge e limites de produto/produção. Ao renovar, reconciliar também comentários “integrado como reserva”. [Regras integrais](docs/planejamento/coordenacao-codex-claude-2026-10-15.md).

## Auditoria visível e inventário agregado têm contratos distintos — 16/10/2026

Excluir uma ação do leitor CompanyAuditService não exige excluí-la das contagens de PrivacyInventoryService. auditoria/autores_referenciados contam fatos e referências reais sem projetar nomes ou conteúdo. Ocultar essas dependências por analogia ao leitor deixaria o inventário incompleto. Na revisão A2 #85, preservar contagens genéricas e o bloqueio FINANCEIRO_NAO_INTEGRADO; eventual consumidor financeiro/retencão completo exige contrato próprio. [Inventário vigente](docs/contratos/privacidade/contrato-paralelo-privacidade-2026-10-05.md), [revisão](https://github.com/OGabrielcm/app-agendamentos/pull/85#issuecomment-6222175496).

## Trigger adiado e helpers de corrupção sintética — 16/10/2026

Adicionar uma constraint trigger adiada à reserva também muda a preparação de testes que desativam guardas específicas, corrompem referências e as reativam dentro da mesma transação. A CT_M2_BookingOrigin da #82 deixou eventos pendentes; ALTER TABLE de reativação falhou com SQLSTATE 55006, e a prova de snapshot devolveu 500 pela mesma preparação. O CI 38900459011 preserva as 16 falhas (785/801 PostgreSQL aprovados), sem confundi-las com ausência de guardas em produção. O helper de teste deve suspender/restaurar explicitamente essa nova guarda quando existir, incluindo schemas antigos de rollback; não remover a proteção da aplicação, relaxar assertions ou tratar o run falho como aprovado. Evidência de correção e fonte corrente ficam em [PROGRESS](PROGRESS.md) e na #82.

## Direitos padrão e testes de revogação — 16/10/2026

Restaurar uma permissão ao valor padrão do papel remove o override em CompanyService; não grava uma linha Permitida=true. Uma fixture da lista M2 tentou revogar o direito padrão de Atendente por UPDATE de overrides e não alterou nenhuma linha, produzindo um 200 correto em vez do 404 esperado. O teste passou a executar a revogação pela API existente durante o snapshot, mantendo a exigência de recusar a entrega após perder acesso. Não interpretar UPDATE sem linha afetada como revogação nem mudar autorização/assertions para satisfazer a fixture. Fonte e evidência estão em [PROGRESS](PROGRESS.md) e na #82.

## Prazo cruzado durante revalidação M2 — 16/10/2026

A leitura de EffectiveStatus antes das consultas não decide sozinha uma escrita posterior. A primeira implementação terminal reconhecia Expired na leitura inicial, mas podia atravessar StartsAtUtc antes de preencher TerminalAtUtc: tentava desistência tardia, a constraint preservava o domínio e a API devolvia 500. Um teste PostgreSQL com observador avançando o relógio durante a leitura reproduziu o defeito. A decisão agora reúne as observações e confere o instante final, vinculando classificação/registro à mesma referência; expiração prevalece, conserva causal no início e confirma antes do 409. Outro caso cobre o prazo cruzado na observação final da raiz. Não afrouxar a constraint, fabricar horário anterior ou reutilizar um diagnóstico temporal antigo como autorização. Fonte e evidências em [PROGRESS](PROGRESS.md) e na #82.

## Reconciliação M2 após COMMIT rejeitado — 16/10/2026

Um erro PostgreSQL 40001 durante COMMIT pode encerrar a transação Npgsql antes do catch. RollbackAsync nessa transação concluída mascara a concorrência e transforma o 409 contratado em 500. Três regressões com constraint trigger sintético diferido reproduziram o problema em criar/recusar/desistir. Liberar a transação via DisposeAsync antes do contexto novo desfaz a ativa e admite a já encerrada; preservar a busca da chave, credencial/visibilidade e ausência de retry automático. A correção pertence à M2 #82; F1 continua com seu relato/PR de correção separado. [Contrato M2 §8](docs/contratos/agenda/contrato-m2-excecao-pontual-2026-10-14-v0.4.md#8-idempotência-concorrência-e-reconciliação).

## Efetivação M2 e prova financeira histórica — 16/10/2026

Ao planejar o aviso de uma reserva nova, usar o cliente existente acompanhado pelo DbContext da transação: Add do job com navegação para cliente detached pode marcar esse cliente como novo e provocar 23505/PK_ClientesContextuais. Sete casos novos reproduziram o problema, mantendo as 85 regressões anteriores; corrigir tracking sem remover navegação, constraint ou assertion.

FinancialTermsState consentido na proposta descreve a criação. A reserva captura a versão financeira aceita aplicável à data; aceitar termos depois da proposta não reescreve esse fato histórico. Igualdade incondicional entre estados rejeitava a efetivação legítima com 500 no COMMIT. Diferença exige testemunha concreta da versão aceita do mesmo vínculo/raiz e igualdade de número, vigência, condição e valores; sem essa prova, a origem incoerente continua recusada. [Produtor](docs/contratos/agenda/contrato-m2-excecao-pontual-2026-10-14-v0.4.md), [consumidor](docs/contratos/auditoria/contrato-fatos-m2-f2-2026-10-14-v0.2.md).

## Recuperação incerta é específica do contrato — 17/10/2026

Não generalizar protocolo de uma frente para outra. F2 permite corrigir payload após GET NotFound, mantendo commandId e a precedência de divergência no servidor; um achado de revisão contrário foi retirado ao conferir a intenção e o contrato. M2 exige repetir o mesmo payload por ação do usuário após reconciliar resultado incerto. GET NotFound pode anteceder o commit original; trocar a chave silenciosamente pode criar duas propostas. Manter o comando recuperável e bloquear ações novas até resolver a tentativa. Fontes, correções e gates permanecem nas #82/#83/#88, sem atribuir teste local à composição posterior.

## Verificação de casos Node por saída nominal e permissão — 17/10/2026

No sandbox restrito, o runner `node --experimental-strip-types --test --test-reporter=spec tests/*.test.mjs` mostrou seis resumos por arquivo, sem listar os casos nominais; isso não comprovava seis testes nem a suíte completa. A execução aprovada do mesmo comando e a leitura da saída mostraram 33 casos Node nominais aprovados. Ao registrar evidência, contar casos identificados no output, não arquivos; associar o resultado ao SHA executado e distinguir sandbox restrito de execução aprovada. Não atribuir build, format ou mocks sem a saída correspondente.

Nos logs de Actions, conferir o SHA emitido por `git log -1 --format=%H` após checkout. `HEAD is now` durante a limpeza pode ser o commit de um job anterior, como 424c710 antes de 15f2650 no pós-merge A2; não atribuir testes a essa linha isolada.

## Fixture real precisa isolar seus titulares — 17/10/2026

O runner de UI reinicia a API entre arquivos, mas conserva o banco sintético. Um novo papel profissional com períodos nos sete dias altera o calendário global daquele titular, inclusive a busca de data livre e a primeira marcação de specs posteriores. O M2 isolado passou seis casos, mas sua fixture compartilhada deixou três regressões seguintes sem as precondições esperadas. Usar titulares e contexto próprios; validar a sequência dos arquivos afetados, preservando assertions e sem ocultar as falhas do run anterior. Artefato 12114114912 e revisão na #82 conservam o diagnóstico.

Uma proposta Effective sai de Aguardando após a atualização da lista. A jornada de resposta perdida deve consultar Encerradas antes de exigir o cartão terminal; não depender de um cartão transitório nem retirar as provas de comando aplicado e reserva única.

## Preencher histórico de migration respeita o ciclo de vida — 17/10/2026

A guarda A2 recusa INSERT de ciclo já anulado. Para provar preservação no upgrade M2, a fixture histórica registra o ciclo e o comando, insere anulação e marca na mesma transação e depois registra o substituto. Não desabilitar triggers nem relaxar assertions para copiar um estado final inválido como origem. Up/rollback vazio preservam ciclos, comandos e auditoria; migrations integradas não são reescritas.

## No-store antes do MVC em um único middleware — 30/11/2026

Complementa a entrada 13. Os cinco middlewares por fatia eram idênticos e viraram um só, `Shared/NoStoreResponseCache.cs`, com um conjunto de controllers ([PR #209](https://github.com/OGabrielcm/app-agendamentos/pull/209)). Uma fatia readonly nova com dado privado entra nesse conjunto, sem middleware próprio. Rotas cobertas por caminho seguem no filtro do `Program.cs` e no `AccountFeatureGuard`. Ao incluir um controller, testar os headers no 401 real produzido antes do MVC. Na revisão desta mudança, `CompanyAuditsController` e `PersonalDataExportController` apareceram fora do conjunto desde antes da consolidação; ficaram registrados para correção própria.

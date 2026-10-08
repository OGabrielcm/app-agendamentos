# Auditoria particular operacional — V1.3

Versão **1**, 05/10/2026. Maturidade: **implementado/testado localmente e revisão independente aprovada; CI/composição pendentes**. Contrato publicado antes do código em `ece3f05`; código verificado `f8ee4f0169ec59f1575f3d2616fa38197096d360`. Branch `feat/cloud-privacidade-auditoria-2026-10-05`, worktree isolada, base comum `c21acd7ce9ee2aa2532d5130eca4051c0d56641e`. Executor GPT-6.1 Sol, reasoning Ultra, configurado explicitamente no runtime de colaboração. A PR #36 está integrada; publicação e schema de produção não foram verificados. [Evidências locais](../../evidencias/entrega-auditoria-particular-2026-10-05.md).

Fontes: regras v2 §14.1, exportação pessoal schema 2, auditoria empresarial do proprietário e os eventos operacionais persistidos. Esta fatia não modifica contratos anteriores, schema, eventos ou autorização empresarial. Consultas não dependem de plano pago. A primeira PR de inventário readonly permanece em branch separada.

## API e autorização

`GET /api/v2/particular/auditoria?limit=50&cursor=...`, autenticado, `Cache-Control: no-store` e `Pragma: no-cache`, inclusive 400/401/409 antes do MVC. Middleware próprio reconhece somente este controller após routing e antes da autenticação; não altera política global. Somente o titular da credencial, sem parâmetro de pessoa/empresa alvo. Limite entre 1 e 100. Cursor versionado e vinculado ao titular/contexto, com data UTC e ID; cursor alheio ou inválido recebe 400. Página ordenada por `OccurredAt` e ID decrescentes, sem truncamento silencioso. Cada página possui seu snapshot; atualizar revela eventos recentes.

Resposta `{scope:"personal-operational",timeZoneId,queriedAtUtc,items,nextCursor}`. Cada item contém `{id,autorId,autor,acao,recursoTipo,recursoId,ocorridoEm}`. `autorId` é null ou o titular; nome é somente o nome do próprio titular. Nenhum motivo livre, contato, login, empresa, conteúdo de comunicação, hash, token ou navegação é projetado. A interface explica que apresenta operações particulares existentes, não auditoria empresarial ou relatório financeiro.

Um evento entra somente por combinação de ação exata e associação ao recurso particular próprio, com `EmpresaId == null`. `ActorId` sozinho nunca autoriza leitura. Eventos globais de conta/administração e ações desconhecidas são excluídos. Referências sem recurso particular próprio não concedem acesso. Associação própria contaminada por empresa, outro titular ou FK incoerente recebe 409 `AUDITORIA_DADOS_INCONSISTENTES`, sem página parcial. Autor não nulo diferente do titular em associação particular própria também é inconsistente; não consultar nome de terceiros.

## Ações e associações permitidas

- `AgendamentoContextual.Criado`, `.Cancelado`, `.Concluido`, `.NaoCompareceu`, `.Remarcado`, `AgendamentoCliente.LinkGerado`, `.Cancelado`: `ResourceId` aponta reserva própria particular; cliente e serviço devem ser particulares próprios, profissional deve ser o titular e espaço deve ser null.
- `PropostaAtendimento.Criada`, `.Revogada`, `.AceitaPeloCliente`, `.RecusadaPeloCliente`, `.Expirada`, `.Invalidada`: proposta própria particular, reserva/cliente coerentes, origem/destino profissional próprios e espaços null.
- `SerieParticular.Criada`: `ResourceId` é `SeriesId` existente em reservas próprias; todas as ocorrências com esse ID devem conservar o mesmo contexto particular próprio e suas referências válidas.
- `AgendaParticular.PrazoAlterado`: `ResourceId` é o titular.
- `ClienteContextual.Criado`, `.Atualizado`, `Comunicacao.DestinatarioCorrigido`: cliente particular próprio.
- `ServicoContextual.Criado`, `.Atualizado`: serviço particular próprio, sem profissional empresarial.
- `ClienteSemelhante.Detectado`, `.PessoasDiferentes`: revisão particular própria e ambos os clientes particulares próprios.
- `Comunicacao.ReenvioSolicitado`, `.FalhaPersistente`: job particular próprio com cliente e reserva/série/proposta particulares coerentes. Não projetar destinatário, assunto ou corpo.

Clientes/serviços inativos e todos os estados históricos entram. Autores null nas ações de cancelamento/remarcação/aceite/recusa explícitas pelo link aparecem como `Cliente via link`; expiração/falha persistente como `Procedimento do sistema`; demais null como `Autoria não registrada`. Não atribuir uma identidade de usuário ao cliente nem presumir autor na invalidação.

## Consistência e critérios

PostgreSQL `RepeatableRead` com `SET TRANSACTION READ ONLY`, consultas `AsNoTracking` e DTO explícito. Não executar `SaveChanges`, migration, auditoria persistida da leitura, aviso, chamada externa ou alteração de sessão. Antes da entrega, nova conexão revalida conta habilitada/não pendente, SecurityStamp, gestão global, expiração JWT e sessão original válida/não revogada; inválida recebe 401. 400 parâmetros inválidos, 409 referências inconsistentes. Credenciais não entram em URL, storage ou evidências.

Aceite: API/PostgreSQL reais com dois titulares/empresas, ações permitidas e desconhecidas, autores null, histórico/inativos, associação alheia/contaminada, autor externo, cursor alheio/malformado, paginação acima de 100 com empates/inserção nova, snapshot concorrente e revogação durante leitura; inventário/SQL demonstram readonly. Chromium real desktop/celular deve consultar, paginar, tratar erro recuperável e demonstrar isolamento, sem mocks como prova de persistência. Review independente e CI antes de finalizar a PR.

## Integração e limites

Contratos consumidos por leitura: financeiro `3877533`, versão 0.1, proposta de integração; agenda `22b7706`, versão 0.1, prévia G2.2 readonly. Não integrar código dessas branches. `debtState: Unknown` não é dívida zero; esta consulta não calcula financeiro, relatório, elegibilidade de transferência ou destruição.

Auditoria profissional é recorte seguinte: propostas preservam profissionais de origem/destino, convites preservam destinatário e saídas preservam vínculo; reservas transferidas exigem associação temporal antes de expor histórico. A regra §5.1 retira acesso empresarial após saída; preservação mínima não cria direito novo de consulta. Exportação empresarial, V2 dependente de financeiro/P3, política V4 e execução V3 continuam abertas.

Conexões compartilhadas mínimas em commit separado: registro DI em `Program.cs`, componente em `MyAccountPage.tsx`, etiquetas em `auditLabels.ts` e docs/vault afetados. Sem AppDbContext, snapshot, migrations, CSS ou dependências novas. Somente bancos e contas sintéticos próprios de QA; sem merge, publicação, dados reais, custos ou mensagens externas.

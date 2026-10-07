# Auditoria profissional temporal — contrato v1

07/10/2026. Maturidade: contrato publicado antes da implementação; consulta funcional testada localmente e revisão independente sem bugs pendentes; PR #51 em rascunho, CI integral `37631298377` aprovada na fonte `ccf09c2` com árvore sintética idêntica. Base efetivamente buscada `f56c94dafd2b0c6ad6466cf32d6d6f5c2df5e8b8`, #44 integrada; fundação #42 integrada em `e87bdaa337eed71342d9615d0720722a65787ebd`. CI pós-merge `37614417598` com verify/frontend aprovados, consultada nesta execução. Isso não comprova publicação/schema: o HOLD operacional permanece. Branch `feat/cloud-auditoria-profissional-2026-10-07`, checkout existente; trabalhos anteriores preservados.

GPT-6.1 Sol / Ultra foram selecionados explicitamente nas ferramentas de colaboração para reconhecimento e implementação. O identificador efetivo do modelo da orquestração raiz não é exposto; não se declara identidade verificável além dessa configuração.

## Consulta e autorização

`GET /api/v2/empresas/{companyId}/auditoria-profissional?limit=50&cursor=...`. Consulta própria, sem pessoa alvo. Exige credencial válida, vínculo atual Ativo/Profissional e cadeia aceita do acordo atual. Propriedade, serviço próprio, grants de agenda/financeiro e ActorId não substituem estes fatos. Atendente não recebe esta consulta; auditoria do dono continua separada. Não exige benefício pago. Saída encerra acesso; reentrada exige nova raiz e não recupera a lista anterior. Alterações semanais preservam a mesma raiz. Referências contraditórias/ambíguas falham fechadas.

Snapshot PostgreSQL RepeatableRead, SET TRANSACTION READ ONLY, AsNoTracking; nova conexão revalida credencial, vínculo, papel e raiz antes de entregar. Sem SaveChanges, evento de leitura, aviso, migration ou chamada externa. No-store/no-cache inclusive erros anteriores ao MVC. 401 credencial inválida; 404 sem acesso atual; 400 limit/cursor inválido; 409 dados inconsistentes. Limite 1–100, cursor limitado/versionado vinculado a pessoa/empresa/raiz, ordenação OccurredAt/Id decrescente. Cada página tem seu próprio snapshot e instante; paginação não promete snapshot entre requisições.

DTO: scope `professional-operational-partial`, empresaId, agreementInvitationId, timeZoneId, queriedAtUtc, coverage, items, nextCursor. Item somente id, acao, recursoTipo, recursoId, pessoaAfetadaId (titular), agreementInvitationId, ocorridoEm, categoriaAutor. Autor classificado como titular, outra pessoa, cliente via link, sistema ou não registrado, sem nome/ID de terceiros. Não retornar motivo, clientes, contato/login, corpo de mensagem, notas operacionais, segredos ou valores financeiros.

## Matriz ação / recurso / contexto / pessoa / tempo

| Classe | Prova requerida | Cobertura desta consulta |
| --- | --- | --- |
| ConviteEmpresa.Criado/Accepted/Declined/Revoked/LinkRenovado; AcordoEmpresa.AlteracaoProposta/AlteracaoAceita/AlteracaoRecusada/AlteracaoRevogada/AlteracaoInvalidadaPelaSaida | ResourceId é convite da empresa, InviteeId titular, papel Profissional; cadeia validada até a raiz atual; evento coerente com existência/decisão do recurso | Incluir somente fatos inequivocamente associados ao acordo atual; convites alheios/anteriores não entram |
| AgendamentoEmpresa.Criado | ResourceId é reserva empresarial; snapshot imutável registra empresa, originalProfessionalId titular, membershipId coerente e agreementInvitationId da raiz atual; tempos de criação/captura/evento coerentes, sem exigir igualdade entre leituras do relógio | Incluir criação comprovada mesmo se terceiro atuou ou profissional atual mudou; sem snapshot legado fica excluído |
| AgendamentoEmpresa.Transferido/Remarcado/Cancelado/Concluido/NaoCompareceu/SimultaneidadeConfirmada e séries | Profissional atual/ActorId não provam participação no instante | Excluir; não interpolar intervalos históricos |
| PropostaAtendimento.* | Proposta conserva origem/destino e horários, mas não raiz de acordo de cada participante | Excluir nesta versão; A→B→A não autoriza histórico inteiro a A nem atribuição retroativa a B |
| TermosFinanceiros.*, recebimentos, clientes/serviços/comunicações/saídas e eventos desconhecidos | Outra finalidade, raiz ausente ou classe não contratada | Excluir; não consultar valores nem recriar auditoria empresarial completa |

As raízes dos convites distinguem reentrada mesmo quando VinculoEmpresa.Id é reutilizado. Snapshot financeiro é consumido somente como prova imutável de associação original, sem preço/comissão/duração ou histórico financeiro. Propostas/saídas têm fatos parciais; não fabricar backfill. Metadados novos, producers/FKs/atomicidade/migration local exigem revisão de contrato própria antes de escrita. Sem mudança de schema nesta fatia.

## Coordenação de producers M2/F1 e transferências — proposta para review

Nenhum código de branches não revisadas é consumido. Esta whitelist não passa a incluir eventos novos automaticamente. Dev #01/agenda e Dev #02/financeiro deverão publicar, nas respectivas PRs/contratos versionados, ação exata, tipo/ID de recurso, empresa/contexto, pessoa afetada, raiz do acordo correspondente, instante causal e unidade transacional que grava recurso/evento/prova. Contrato consumidor revisto precede qualquer nova classe nesta consulta.

Para proposta/transferência, origem e destino precisam associação própria à raiz vigente de cada participante naquele fato, inclusive quando há A→B→A ou vínculo reutilizado; o autor não substitui a pessoa afetada. O timestamp de decisão do worker não é o prazo de expiração. M2 readonly não produz fato persistente por inferência. F1 financeiro usa finalidade/autorização própria: não acrescentar valores, recebimentos, dashboard ou grants financeiros a esta lista operacional.

Se novos campos forem indispensáveis, apresentar primeiro nomes/tipos/nullable para legado, FKs Restrict, imutabilidade e atomicidade do producer, além de migration/restore locais e provas de concorrência/rollback. Legado permanece sem prova, sem backfill fabricado. Este apêndice é pedido de contrato/review e não autoriza alteração de schema ou producers nesta fatia.

## Integração, testes e limites

Consumidos da main efetiva: contratos de privacidade v1, auditoria particular v1 (#39/dec0c027), exportação operacional v1 (#45/9dce9c8), financeiro v0.2 (#42/e87bdaa) e termos/snapshot v1 (#44/f56c94d). Preserve notificações e fixtures corrigidas. Conexões compartilhadas mínimas em commit separado: DI/middleware em Program, painel CompaniesPage, DTOs/etiquetas e documentação; sem AppDbContext/migration/producers financeiros ou de agenda.

Aceite: HTTP/PostgreSQL reais, terceiro afetando agenda própria, autoria própria com recurso alheio, dois profissionais/empresas, A→B→A com criação original preservada e transferências excluídas, saída/reentrada/papel/grants, legado/desconhecido, cursor/ref corrompidos, empates/paginação, revogação e mudanças concorrentes. Inventário idêntico antes/depois e prova RR/READ ONLY. UI Chromium desktop/celular, vazio/erro/permissão, lifecycle/respostas antigas. Baseline proporcional e gates obrigatórios da main, QA real pelo runner isolado integrado, revisão independente.

A interface declara cobertura parcial e classes excluídas; nenhuma contagem zero significa ausência de operações históricas. GET financeiro mínimo pós-saída é finalidade separada e não abre esta lista. Não se implementa transferência de propriedade, dívida, recebimento, relatório/exportação financeira, destruição, M4, IA real ou e-mail externo. Financeiro desconhecido permanece Unknown; retenção por finalidade e backups continuam necessários antes de qualquer destruição.

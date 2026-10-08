# Contrato paralelo — agenda e cadastros — 05/10/2026

Versão **0.1**. Maturidade: **contrato implementável para G2.2 somente leitura; confirmação persistente e integrações seguintes pendentes**. Branch `feat/cloud-agenda-2026-10-05`, base comum `c21acd7ce9ee2aa2532d5130eca4051c0d56641e`. A PR #36 foi integrada e seu [CI pós-merge](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37324840962) passou; descrições anteriores de PR aberta são históricas. Publicação e schema de produção não foram verificados.

Fontes: [regras aprovadas](../../produto/regras-negocio-v2.md), [G2.1](plano-g2-pendencias-clientes-2026-10-02.md), [retomada](../../evidencias/entrega-retomada-cloud-2026-10-02.md), [clientes contextuais](sdd-v2-clientes-contextuais.md). A autorização atual cobre implementação, testes locais, documentação, commits, push da própria branch e PR em rascunho. Não inclui merge, publicação nem migrations de produção.

## Primeira fatia utilizável: G2.2 prévia autorizada

Contato coincidente é indício, não comprovação de identidade. A pessoa autorizada parte de uma revisão `Pending`, escolhe qual dos dois cadastros sobreviveria e, separadamente, a origem de cada campo `name`, `email`, `mobile` e `active`. Não há escolha padrão, combinação implícita ou inferência pelo nome. A prévia exibe o cadastro resultante, as diferenças, contagens das associações preservadas e conflitos que exigiriam resolução antes de confirmar.

Esta fatia não grava clientes, revisões, reservas, propostas, links, avisos, auditoria ou lançamentos. Não resolve a revisão, não cria estado `Merged`, não bloqueia horários e não fornece botão ou endpoint de confirmação persistente. Um cliente inativo permanece candidato; a situação final é escolha explícita do campo `active`.

### HTTP e autorização

Bases `/api/v2/particular/clientes/revisoes` e `/api/v2/empresas/{companyId}/clientes/revisoes`.

`POST /{id}/previa-unificacao` recebe `{fingerprint,survivorCustomerId,fields:{name,email,mobile,active}}`. O fingerprint devolvido pela prévia é um resumo consultivo de escolhas/contagens/conflitos; não é token de confirmação nem detecta toda mudança de fatos que conserve as contagens. Cada fonte em `fields` é `First` ou `Second`, referindo-se aos dois cadastros da revisão, e todos os campos são obrigatórios. `survivorCustomerId` deve ser um deles. O fingerprint é o da revisão consultada; qualquer mudança no par ou na decisão exige nova leitura.

A resposta traz `{contractVersion,reviewId,survivorCustomerId,sourceCustomerId,result,differingFields,associations,conflicts,fingerprint}`. O contexto vem da rota; não há companyId adicional no DTO. `associations` contém customerId/bookings/proposals/links/notifications/failedNotifications/inboxEntries/reviews; conflitos contêm code/count/message. Identificadores e metadados necessários ao cliente não incluem tokens de links, contatos adicionais, detalhes financeiros, texto de avisos ou dados de outros contextos. Contagens e conflitos não ampliam a permissão de consulta de agenda; não expõem horários, profissionais ou IDs de atendimentos.

Somente titular particular, proprietário empresarial ou vínculo atual com `ClientesGerir` consulta a prévia. Validar autorização, contexto e ambas as referências antes de projetar dados, inclusive após as leituras. Empresa inativa pode consultar sua prévia, como nas demais leituras existentes; isso não autoriza futura escrita.

200 para prévia; 400 para entrada incompleta/fonte inválida/sobrevivente fora do par/fingerprint malformado; 404 para contexto, acesso ou revisão indisponível; 409 para revisão decidida, fingerprint desatualizado ou referências inconsistentes, preservando a convenção de G2.1. Respostas têm `Cache-Control: no-store`. Requisições HTTP de leitura usam snapshot consistente sem `SaveChanges`; falha ou disputa não produz gravação parcial.

### Associações e conflitos

Inventariar as referências existentes a cada cliente e suas reservas: `ContextBooking.CustomerId` em todos os estados, `BookingChangeProposal.CustomerId` em todos os estados, `NotificationJob.CustomerId` (incluindo avisos falhos), ambos os lados de `CustomerDuplicateReview` e entradas da caixa local pelos jobs. Links são `ContextBooking.CustomerLinkHash`; snapshots de serviço/preço/duração e histórico pertencem à reserva, sem tabela fictícia de snapshot de cliente. Original e versão de cada atendimento, série/índice, preço, duração, profissional/espaço, aceite individual e histórico permanecem intactos. O inventário não transforma snapshot histórico em dado atual.

A prévia identifica divergências de campos e sobreposição de reservas ativas dos dois cadastros; horário passado não resolve `Agendado`. Propostas pendentes e suas reservas alternativas precisam ser consideradas como associações preservadas e conflitos potenciais, sem concluir nem aceitar atendimento. Coincidência de contatos ou ausência de conflito não autoriza a unificação. Exceções de atendimento simultâneo existentes não são automaticamente aprovadas para o novo cadastro.

`Different` não é reaberto. Backfill de pares antigos, reabertura explícita, unificação de mais de dois clientes e escolha de campos novos exigem contrato próprio.

## Critérios da fatia

| Critério | Evidência exigida |
| --- | --- |
| Escolhas completas e explícitas, sobrevivente válido, 400/404/409 coerentes | Rotas reais em PostgreSQL, incluindo fingerprint alterado, revisão Different e referências contaminadas |
| Isolamento particular/empresa e autorização revogada | Testes PostgreSQL com clientes/revisões de contextos diferentes e vínculo atual |
| Nenhuma escrita por prévia | Inventário antes/depois de clientes, reservas, propostas, links, avisos, revisões e auditoria em banco real |
| Associações e conflitos preservados | Fixtures reais com reservas/snapshots, propostas e comunicação, incluindo atendimento Agendado passado |
| Interface desktop/celular e estados de erro | Jornada com API/PostgreSQL reais, escolhas, prévia, mudança de escolhas e troca de contexto; simulações complementares não comprovam persistência |
| G1.2/G2.1, exportação schema 2 e auditoria do proprietário preservados | Regressões proporcionais e revisão independente sobre o SHA final |

Estado: contrato publicado antes do código em `22b7706`; implementação e evidências verificadas localmente; [entrega e SHA](../../evidencias/entrega-agenda-g22-2026-10-05.md). Modelo solicitado: GPT-6.1 Sol, reasoning Ultra. A identidade do runtime e o esforço efetivamente usados só serão registrados se expostos pelo ambiente; a solicitação não comprova execução.

## Confirmação persistente: dependências antes de escrever

A próxima fatia precisa contratar a representação durável de origem/sobrevivente e a resolução da revisão; revalidar campos, conjunto de associações, permissões e conflitos em transação serializável; garantir corridas/rollback e recuperação de resultado incerto. Nenhum cliente/histórico pode ser apagado. Reservas, propostas, links existentes e avisos precisam continuar acessíveis com seus IDs/aceites, sem substituir snapshots históricos. Auditoria registra autor/contexto/recurso/instante e a decisão de campos sem copiar contatos desnecessariamente.

A frente financeira publica `docs/contrato-paralelo-financeiro-planos-2026-10-05.md` em `feat/cloud-financeiro-2026-10-05`. Contrato v0.1 consumido por fetch/leitura no SHA `387753372407e3751c33d659c81c7c55bcbbd6cc`: maturidade proposta de integração, interfaces em implementação, sem QA/cobrança. O diff remoto deste checkpoint contém somente o arquivo do contrato; não há referências financeiras implementadas para compor e provar sua preservação. Consumir por fetch/leitura da branch ou PR, sem editar a branch alheia. Antes de confirmar unificação, inventariar as FKs e referências financeiras reais acrescentadas por ela, preservando IDs, autoria, snapshots, condições/acordo, pagamentos manuais e correções. `ClientesGerir` não concede leitura financeira: preview pode indicar dependência/preservação sem detalhar valores ou lançamentos. Enquanto faltar contrato consumido e validação integrada, confirmação permanece pendente; dependência simulada não equivale a integração completa.

Arquivos compartilhados esperados nesta fatia: conexão mínima no componente de revisão já existente e documentação. Não são previstas migration, AppDbContext, snapshot, Program/DI ou alteração de navegação. Identificar qualquer conexão adicional separadamente para composição pelo coordenador.

## Sequência da frente e contratos pendentes

- **G3:** preservar catálogo e snapshots; mudança afeta reservas novas e alteração de confirmados exige proposta. Conferir variantes restantes de séries, preservando G1.2; profissional/serviço coletivos e transições incompatíveis não se expandem sem decisão.
- **M2:** exceção pontual requer ambos os aceites, revalidação, recusa/revogação/expiração e acordo recorrente preservado; depende do contrato comum de acordo/autorização e sua versão.
- **M3:** ausência depende de condições aceitas/versionadas do acordo e integração financeira; bloqueia novas reservas, enumera existentes a resolver e preserva espaço/aluguel conforme regras. Proposta pendente ou horário passado não resolve `Agendado`.
- **M4:** reutilizar prévia existente; confirmação/cancelamentos/avisos urgentes/remarcação com aceite/reabertura exigem contrato para atendimento iniciado, proposta entrando na data e resolução recusada/sem resposta. Reabertura não restaura cancelados. Fechamento gera pendência de ajuste financeiro manual; agenda não calcula desconto nem registra pagamento.

Fatos estáveis fornecidos à integração: IDs/contexto/profissional/status do atendimento, snapshots e versão do acordo. Direitos/capacidade/cota e versão/condições do acordo são consumidos da frente financeira. Estas etapas estão planejadas, sem alegação de entrega nesta prévia.

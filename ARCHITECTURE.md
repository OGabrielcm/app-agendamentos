# Arquitetura do app-agendamentos

## F1 — recebimento manual integral — 07/10/2026

Base efetiva `f56c94dafd2b0c6ad6466cf32d6d6f5c2df5e8b8` integra #42/#44; checkpoints anteriores abaixo conservam sua data. Na PR #50, `Finance/ManualBookingReceiptService` usa DTOs/controlador dedicados, validação interna compartilhada de captura, consulta estreita e transação Serializable com travas das provas de autorização. `ManualBookingReceipts` registra preço capturado, origem, profissional original, recebedor/autor, comando e instante; auditoria transacional referencia o evento. Não muda status da agenda nem captura ou catálogo.

`ManualReceiptsPanel` em Planos e financeiro funciona sem grants de agenda/dashboard para o confirmador autorizado, mostra expectativas e exige escolha explícita de recebedor. Metadados de pendência por ator e reconciliação protegem resposta incerta/reload, sem payload financeiro em storage. Headers no-store cobrem o prefixo financeiro antes da autenticação. Schema aditivo somente local; integração/publicação devem ser conferidas na PR. [Contrato F1 v1.2](docs/contrato-f1-recebimento-manual-2026-10-07.md), ADR-59, [coleção/FKs e limites consumidores](docs/inventario-f1-recebimentos-manuais-2026-10-07.md).

## Prévia M2 de exceção ao acordo — PR #49

Fatia implementada e verificada localmente na branch Dev #01, [contrato próprio](docs/contrato-m2-excecao-pontual-2026-10-07.md), sem integração/publicação. `CompanyBookingExceptionPreviewsController` expõe opções/POST de consulta; serviço dedicado utiliza snapshot PostgreSQL `RepeatableRead`/`READ ONLY` e revalidação da credencial/autoridade/fatos em contexto novo. Reusa direitos, saída, validação temporal e resolvedor de raiz/termos integrados da main, sem chamar criação de reserva ou prévia de série que exige estar dentro do acordo. DTO não expõe valores/versão financeira nem origem privada de conflito. Painel próprio do calendário invalida requisições/resultados por campos/contexto/API/sessão; sem conexão a efetivação, `DbContext`, schema ou avisos. [ADR-60](ADR.md#adr-60--prévia-m2-isola-a-consulta-fora-do-acordo) e [evidências/limites](docs/entrega-m2-excecao-pontual-2026-10-07.md).

## Termos monetários e snapshot — 05/10/2026

[PR #44 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/44), branch `feat/cloud-finance-terms-snapshot-2026-10-05`, dependente da fundação v0.2 da #42 no SHA `468651a`. Main consultada inicialmente `3278a45`/checkpoint #43; fetch final `367c9fa`, sem merge/rebase; fundação não integrada, **MERGE HOLD** por processo de migration antes do startup de produção não verificado. Recusa histórica já corrigida preservada, sem reaplicar P2. [Contrato v1](docs/contrato-termos-monetarios-snapshot-2026-10-05.md) publicado em `9c636d3`; [entrega e retomada](docs/entrega-termos-monetarios-snapshot-2026-10-05.md). Código `96c0c2e` implementado e verificado localmente; revisão/CI remotos pendentes. F1/F2 seguem em entregas separadas. Sem migration de produção, cobrança, custos ou merge próprio.

## Exportação empresarial operacional básica

`Companies/CompanyOperationalDataExportService` usa projeções dedicadas e snapshot PostgreSQL RepeatableRead/READ ONLY. Após serializar, revalida credencial e dono atual em contexto/transação novos. `CompanyOperationalDataExportsController` entrega JSON limitado sem truncamento; middleware específico registra no-store antes da autenticação, inclusive em erros. Configurações empresariais oferecem download apenas ao proprietário; o componente descarta respostas de empresa/sessão anteriores. Schema existente preservado. [Whitelist e invariantes](docs/contrato-exportacao-empresarial-operacional-2026-10-05.md), [evidências e estado](docs/entrega-exportacao-empresarial-operacional-2026-10-05.md). Financeiro e auditorias não são exportados nesta fatia.

## Prévia G2.2 — 05/10/2026

`CustomerDuplicateReviewService` parcial acrescenta a prévia de unificação nas rotas de revisão existentes, usando snapshot PostgreSQL RepeatableRead/READ ONLY, projeções explícitas, validação de contexto das associações e autorização de gestão reconsultada após o snapshot. `CustomerMergePreviewControl` integra o painel de revisão existente, exige todas as escolhas e invalida a resposta quando elas mudam. Sem entidades/migrations/DI, escrita, transporte externo ou confirmação. [Contrato](docs/contrato-paralelo-agenda-2026-10-05.md), ADR-52. Implementada e verificada localmente na branch própria; integração/publicação pendentes.

## Administração e privacidade — 05/10/2026

Base atual `c21acd7` confirma PR #36 integrada e [CI pós-merge aprovado](https://github.com/OGabrielcm/app-agendamentos/actions/runs/37324840962); descrições antigas de PR aberta são históricas. Primeira fatia readonly de inventário/prévia da conta e encerramento empresarial definitivo na [PR #37 em rascunho](https://github.com/OGabrielcm/app-agendamentos/pull/37), sem migration/escrita/destruição. Financeiro desconhecido, resolução de agenda e política/estratégia de retenção impedem declarar elegibilidade. [Contrato](docs/contrato-paralelo-privacidade-2026-10-05.md), [comportamento, evidências e pendências](docs/entrega-privacidade-inventario-2026-10-05.md). Sem merge/publicação desta fatia; produção não verificada.

## Auditoria particular operacional — V1.3

`Accounts/PersonalAuditService` projeta ações conhecidas por associação tipada ao recurso particular próprio, com `EmpresaId` nulo e validação das referências; ActorId não concede acesso. `PersonalAuditsController` retorna página explícita/no-store, cursor vinculado ao titular e classificação honesta de autores nulos. PostgreSQL RepeatableRead/READ ONLY; credencial novamente verificada em conexão nova pelo helper compartilhado com exportação pessoal, sem modificar schema/formato 2. `PersonalAudit` acrescenta leitura explícita/paginação em Minha conta, com descarte de respostas antigas. [Contrato](docs/contrato-auditoria-particular-2026-10-05.md), [validação/composição](docs/entrega-auditoria-particular-2026-10-05.md); branch suplementar/PR #39, sem integração/publicação.

## Fundação financeira verificada localmente — 05/10/2026

Branch `feat/cloud-financeiro-2026-10-05` sobre base integrada `c21acd7`. O domínio `Finance` separa ciclos pagos com origem/evidência de piloto e flags históricas, avalia capacidades por contexto/função/vigência e conecta a política às operações de agenda/cota/capacidade. Direitos de consulta/exportação permanecem distintos de criar lançamentos e gerar relatório pago. Não há integração de provedor ou rota que declare pagamento.

`FinancialTermsVersions` registra versões futuras de aprovação de ausência, aceite/recusa/revogação e autoria; `FinancialTermsNotices` persiste avisos locais com as decisões e auditoria na mesma transação serializável. Na fundação v0.2 original, valores/capturas estavam pendentes; esta fatia #44 os implementa conforme seção inicial, mantendo cálculo/lançamentos para F1/F3. Precisão/arredondamento/seleção temporal aprovados no ADR-55; dias de corte de acertos pendentes. A migration nova é aditiva e destinada apenas ao QA isolado desta frente; sua composição final será revista na integração. [Contrato e critérios](docs/contrato-paralelo-financeiro-planos-2026-10-05.md). Publicação/schema de produção não foram verificados.

## Continuidade cloud — 02/10/2026

G1.2 reutiliza propostas individuais com escolha explícita/preview pura/lote serializável; cancelamentos incluem leituras e invalidação na transação. G2.1 persiste pares de contatos coincidentes por contexto e decisão pessoas diferentes sem unificar, com nova tabela/FKs Restrict e exportação 2. [Contratos, estado, testes e limites](docs/entrega-retomada-cloud-2026-10-02.md), ADR-50/51. Autorização atual: código/testes/docs/vault/commits/push/PR própria; sem merge, publicação ou migrations de produção. Commits em inglês, nenhum comentário novo no código ou dependência de produção sem aprovação. Estados locais da branch não são integração à main nem publicação; histórico abaixo mantém suas datas.

## Estado integrado e evolução cloud — 02/10/2026

A PR #35 integra as adições de 01/10 em `main 66df678`; publicação não comprovada. G1.2 adiciona prévia e criação atômica de propostas explícitas para ocorrências futuras de uma série, reutilizando decisões individuais, snapshots e regras de reserva. Contrato e responsabilidade em [plano da retomada](docs/plano-retomada-cloud-2026-10-02.md); validação integrada ainda em execução. Sem schema/dependência de produção nova. Os checkpoints locais abaixo são históricos.

V1.2 local em validação: `Companies/CompanyAuditService` e `CompanyAuditsController` consultam eventos com EmpresaId apenas para o dono atual, em RepeatableRead/AsNoTracking por página. DTO explícito, cursor contextual/UTC/Id e ordenação/comparação de tupla PostgreSQL; LEFT JOIN preserva autores nulos/ausentes. Sem entidades, migration, escrita ou mudança da auditoria global. `CompanyAudit` em Empresas descarta respostas antigas e compartilha etiquetas com Operação. [Contrato/testes/limites](docs/entrega-auditoria-empresa.md); PostgreSQL novo pendente por Docker.

`Companies/CompanyClosurePreviewService` e controller dedicado acrescentam GET owner-only da data empresarial, em snapshot RepeatableRead/AsNoTracking. DTOs de atendimentos e propostas entrando/saindo usam snapshots e validam referências incluindo CompanyId vinculado pelo atendimento; inconsistência retorna 409. Sem escrita, entidades ou migration. `CompanyClosurePreview` aparece somente para o dono e descarta respostas antigas. [Contrato M4.1](docs/entrega-previa-fechamento-data.md).

## Acréscimos locais — 01/10/2026

`Contexts/SeriesCancellationService` valida gestão por ocorrência e produz fingerprint dos fatos e propostas em snapshot. A confirmação reconsulta em `Serializable` e envolve os cancelamentos individuais, auditoria/fila e commit na mesma transação/`AppDbContext`; erro desfaz todo o lote. Sem schema novo ou mudança do cancelamento público individual. Calendário próprio expõe `SeriesId/SeriesIndex`; UI exige confirmação e descarta respostas antigas. [Contrato e testes](docs/entrega-cancelamento-series.md).

`Accounts/PersonalDataExportService` produz DTOs explícitos do próprio perfil e domínio particular em snapshot PostgreSQL `RepeatableRead`, por `IDbContextFactory`. Valida propriedade e referências antes de projetar; limita cada coleção e a serialização UTF-8 antes do attachment. Uma nova conexão revalida a credencial após serializar. Não grava, não migra schema e não exporta entidades Identity, empresas, comunicação ou financeiro. Minha conta baixa o JSON por ação explícita; desmontagem/troca de conta aborta e descarta respostas antigas. [Contrato](docs/sdd-v2-exportacao-pessoal.md), ADR-49.

O diretório `AI/` implementa duas consultas autenticadas da própria agenda, com snapshot de leitura coerente em PostgreSQL e revalidação após inferência. A credencial original, sessão e acesso são reconsultados antes de publicar. O modelo recebe somente fatos agregados e horários sem clientes, nomes, contatos, preços, notas ou IDs de domínio. O cálculo de lacunas inclui reservas próprias, propostas vigentes e acordos aceitos; a janela diária é informada pela pessoa.

O adaptador chama Ollama exclusivamente em loopback HTTP, sem proxy ou redirecionamento. Sua resposta pode ordenar referências dos fatos: cada referência e classificação deve corresponder exatamente ao snapshot; a aplicação produz o texto final. Limites de entrada, saída, tempo e concorrência reduzem o trabalho solicitado. Nenhum serviço de IA grava no domínio; não há migration nova. A feature é desabilitada por padrão e a inferência real não foi comprovada neste ambiente. Consulta empresarial e avaliação humana continuam futuras. [Contrato](docs/sdd-v2-assistente-agenda-local.md) e [operação/limites](docs/entrega-assistente-agenda-local.md).

No frontend, avisos de possíveis duplicidades usam apenas a lista de clientes visível no contexto atual, sem consulta adicional, unificação ou bloqueio do cadastro. Carga, erro ou troca de contexto retiram sugestões antigas. A API e o payload de cadastro existentes são preservados. [Entrega](docs/entrega-alerta-duplicidades-visiveis.md).

**Estado em 29/09/2026:** base v2 `5614a97`, piloto `5aefd41`, gestão empresarial `a705e08`, cadastro por convite `681e9e5`, [comunicação local](docs/entrega-comunicacao-local.md) `bb28b1f` e [proposta de horário](docs/entrega-propostas-atendimento.md) `07e4298` publicados para teste interno. O protótipo foi retirado conforme ADR-36/37; sua arquitetura permanece apenas como histórico.

## Partes em execução

```text
React + Vite (uma agenda, seleção de atuação)
    │ HTTPS /api na Vercel; HTTP/proxy no QA
    ▼
ASP.NET Core Web API
    ├─ Auth, sessões e gestão de contas
    ├─ Empresas, vínculos e convites
    ├─ Clientes, serviços, agenda e links por contexto
    ├─ Comunicação: fila durável e caixa de testes, sem envio externo
    └─ Saúde, auditoria e operação
    │ EF Core / Npgsql
    ▼
PostgreSQL: Identity + operações + entidades contextuais
```

Os controladores validam a identidade e delegam a regra de negócio aos serviços de `Accounts/`, `Companies/` e `Contexts/`. O `AppDbContext` é criado por factory por requisição e aplica as configurações das entidades do assembly. `AppDbContextDesignFactory` cria somente o modelo de design para o CLI do EF; não inicia a API nem migra a base.

## Identidade e autorização

`Usuario` é uma conta Identity com nome, e-mail, estado de acesso e `CanManageUsers`. Login em `/api/auth/login` emite JWT de quatro horas; o navegador também recebe cookie opaco HttpOnly com hash salvo em `BrowserSessions`. Senha, SecurityStamp e sessão inválida revogam acesso. O claim `sub` identifica a pessoa; `manageUsers` controla apenas a administração global de contas. Convites por link e recuperação estão em `Accounts/`.

No cadastro por convite **publicado para teste interno**, um convite empresarial para pessoa sem conta cria identidade pendente e acordo na mesma transação. `AccountLinks.CompanyInvitationId` liga opcionalmente o segredo de ativação àquele acordo; links administrativos anteriores ficam sem referência. A definição de senha exige finalidade/estado válidos e não aceita o vínculo. O aceite empresarial continua autenticado e revalida períodos. A migration aditiva 17→18 foi aplicada e verificada; ver [SDD](docs/sdd-v2-cadastro-pelo-convite.md).

Autorização empresarial depende de `Empresa.ProprietarioId` ou `VinculoEmpresa` ativo e das funções efetivas em `PermissaoVinculo`. Serviços e controladores conferem a permissão atual no banco, por empresa e recurso. A mesma pessoa pode ter atuação particular e vínculos com empresas. Clientes e serviços particulares pertencem a `Usuario.Id`; recursos empresariais pertencem a `Empresa.Id`. O profissional sem função geral vê somente recursos relacionados aos próprios atendimentos.

## Agenda única de domínio

`AgendamentosContextuais` contém atendimentos particulares e empresariais. Cada linha tem exatamente um dono: `PersonalOwnerId` ou `CompanyId`. Aponta profissional (`Usuario.Id`), cliente/serviço contextual e espaço empresarial quando aplicável. Guarda data/hora, intervalo UTC, estado e snapshot de preço/duração. As constraints `excl_v2_profissional`, `excl_v2_espaco` e `excl_v2_cliente_empresa` protegem intervalos; serviços revalidam cota, vínculo, acordo, contexto e conflitos em transações serializáveis. Séries fazem prévia e criação integral.

`CompanyInvitation` propõe um ou mais `ContractedPeriod` semanais. Aceitar revalida conflitos e ativa o vínculo; períodos ativos bloqueiam agendamento particular no mesmo horário. A visão `/api/v2/minha-agenda` agrega somente os próprios compromissos e blocos aceitos. As rotas empresariais filtram por empresa/vínculo/função. Remarcação efetiva invalida o link individual do cliente; os horários e estado são tokens de concorrência no EF para não sobrescrever uma transição baseada no horário anterior. Links públicos guardam apenas SHA-256 do segredo e são limitados por IP.

**Integrado, ainda não publicado:** a alteração dos horários do acordo reutiliza `CompanyInvitation` como versão completa da escala semanal. `ReplacesInvitationId` liga proposta e acordo vigente sem editar períodos históricos. A proposta pendente reserva o destino, mas `VinculoEmpresa.AcceptedInvitationId` segue apontando ao acordo anterior até o aceite. O serviço lista reservas futuras afetadas e só troca o ponteiro quando todas estiverem resolvidas, revalidando espaços, agenda pessoal/externa e concorrência. A versão anterior vira `Superseded`; papel e permissões permanecem. Código na `main c4f7328`, porém API/banco publicados ainda estão na versão anterior. [Estado da publicação](docs/publicacao-acordo-horarios-pendente.md), [SDD](docs/sdd-v2-alteracao-acordo-horarios.md), ADR-45.

**Saída integrada, ainda não publicada:** merge `fc7eb0b` da [PR #33](https://github.com/emmanuelulb/app-agendamentos/pull/33) em 30/09/2026. `MembershipExitRequest` registra data e decisão sem reescrever o vínculo. Aprovação mantém `VinculoEmpresa` ativo para resolver reservas existentes, mas `MembershipExitPolicy` filtra opções e bloqueia novas reservas/séries e propostas cujo destino cai na data de saída ou depois. Propostas temporárias incompatíveis são invalidadas; atendimentos confirmados não mudam automaticamente. A consulta compartilhada `UnresolvedBookings` considera todos os atendimentos `Agendado` da empresa/profissional com data igual ou posterior à saída, mesmo com horário passado. Proposta pendente não resolve o original; conclusão/falta, cancelamento ou mudança aceita para destino compatível resolvem.

Conforme decisão confirmada no ADR-47, `MembershipExitWorker` conclui automaticamente na data aprovada ou depois, sem novo clique, somente com impacto vazio. Filtra pedidos aprovados e vencidos, com vínculo profissional ativo e sem pendências **antes** do limite de 100; transação serializável e `FOR UPDATE OF r SKIP LOCKED` protegem a seleção e a conclusão auditada. Revalida o impacto, encerra o vínculo e libera períodos sem apagar histórico. Conflito desfaz o lote e o próximo ciclo tenta novamente com outro contexto. Pedido sem resposta por sete dias segue pendente para análise manual. [SDD](docs/sdd-v2-saida-vinculo.md); ADR-46 preserva a decisão inicial, consolidada pelo ADR-47.

Na comunicação publicada, `NotificationPlanner` acrescenta jobs na mesma gravação da agenda; `LocalNotificationWorker` captura apenas jobs vencidos em `LocalInboxEntries`, após revalidar o atendimento. A captura usa bloqueio de linha, estado concorrente e chave única por job. `NotificationManagementService` filtra a caixa por atuação e permissões e audita reenvio/correção. O esquema aditivo foi aplicado; o `Down` é bloqueado para preservar histórico. Não há transporte de e-mail. [Contrato e limites](docs/sdd-v2-comunicacao-local.md), ADR-42.

**Primeira fatia de mudanças publicada:** `BookingChangeProposal` reserva tecnicamente uma alternativa sem criar outro atendimento confirmado. Exclusões GiST protegem propostas entre si; reservas comuns e propostas consultam a outra tabela em transações serializáveis para proteger a disputa entre elas. Aceite do cliente revalida regras e move o mesmo `ContextBooking`; recusa, revogação, expiração ou cancelamento liberam a alternativa. A comunicação local registra a proposta sem link secreto e a cancela quando ela deixa de estar pendente. A antiga rota de remarcação direta responde 409 sem escrita; o contrato anterior foi substituído. [Entrega](docs/entrega-propostas-atendimento.md), ADR-43.

**Transferência publicada para teste interno:** a mesma proposta e as mesmas exclusões agora reservam profissional/espaço de destino. Campos novos registram origem antes de mudar o atendimento no aceite; a migration os preencheu para propostas antigas antes das FKs/check. Trocar profissional exige `AgendaGerir`, acordo aceito no destino e serviço ativo do catálogo centralizado. A página do cliente e os avisos locais identificam origem/destino. Ver [entrega](docs/entrega-transferencia-atendimento.md), [SDD](docs/sdd-v2-transferencia-atendimento.md), ADR-44.

## Retirada do protótipo

A migration `RetireLegacyPrototype` remove `Agendamentos`, `Clientes`, `Servicos`, `Prestadores`, `ServicoDisponibilidades` e as colunas globais `AspNetUsers.Papel`/`PrestadorId`. `AspNetUsers`, sessões, links de acesso, auditoria e operações permanecem. Não existe API ou tela que escreva nas tabelas anteriores; migrations históricas continuam versionadas para criar um banco vazio antes de aplicar a migration de retirada. O ensaio com base populada e a ordem de publicação constam no [blueprint](docs/blueprint-cutover-v2.md).

O assistente local ligado às rotas antigas foi retirado. A nova função de IA foi definida como resumo da agenda e explicação de períodos livres por modelo local, somente de leitura; sua primeira fase de leitura foi integrada pela PR #35; inferência real e publicação permanecem não comprovadas. O formulário manual contextual continua disponível.

Na gestão empresarial publicada, o dono pode propor e aceitar seus próprios períodos profissionais sem alterar a propriedade da empresa. A manutenção de espaços usa transação serializável e protege atendimentos futuros e acordos; a UI apenas apresenta permissões, enquanto o serviço decide cada escrita. Não houve alteração de esquema neste recorte.

## Interface e operação

A SPA tem Agenda, Atuação, Empresas, Comunicação, Minha conta e, para gestor global, Contas da equipe/Operação. `#/agenda-v2` continua como alias de leitura para `#/agenda`; links públicos do atendimento usam rota própria sem login. A conta autenticada não carrega agenda antiga antes de abrir a v2. Empresa criada pela API começa em rascunho com `AssinaturaAtiva=false`; a CLI pode habilitar `PilotoAtivo` sem simular assinatura. `CompanyAccess` centraliza a operação por assinatura ou piloto; a auditoria guarda o motivo do procedimento.

Backend e PostgreSQL rodam no Railway; frontend estático na Vercel com encaminhamento `/api`. O corte da v1 e o piloto empresarial já foram publicados. `migrate` é comando administrativo: `Program` não altera schema no startup HTTP. O _pre-deploy_ automático foi retirado da configuração versionada da API; a migration destrutiva do corte foi executada somente depois de parar a instância antiga. Saúde, backup, restauração e monitoramento continuam separados; o agente operacional no Mac depende de computador ligado e conectado. Validação real e limites em [operação](docs/operacao.md).

## Consulta profissional temporal — implementação em revisão de 07/10/2026

`ProfessionalAuditService` usa factory para dois snapshots PostgreSQL RepeatableRead/READ ONLY: autorização/projeção por página e revalidação final da credencial/vínculo/raiz em nova conexão. Whitelist explícita une fatos de convites do acordo atual e criação de reservas ancorada no `BookingFinancialSnapshot` imutável. Nenhum valor financeiro é selecionado. Não reconstrói intervalos de transferências por profissional atual. Middleware contextual anterior à autenticação aplica no-store a erros; UI profissional invalida dados por conta/empresa/acordo/acesso. Sem mudança de modelo/migration, writers ou políticas globais. [Contrato](docs/contrato-auditoria-profissional-2026-10-07.md), PR #51.

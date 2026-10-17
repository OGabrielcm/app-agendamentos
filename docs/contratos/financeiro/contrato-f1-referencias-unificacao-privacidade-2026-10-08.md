# Contrato produtor F1 — referências financeiras na unificação e nos inventários

Versão **0.1**, 08/10/2026. Maturidade: **inventário factual de F1 integrada; contrato produtor para revisão dos consumidores; sem nova API, escrita ou autorização**. Consulta inicial: main **b61e147241795fabebc3a62e5cfb6d7632cb4a73**; a PR #57 foi integrada durante esta execução e avançou main para **1de69afdc54674824ec46502759270a3a6813620**, base da PR #58. A comparação das duas fontes mostrou somente sete arquivos documentais de retomada; os arquivos F1 abaixo permaneceram inalterados. A PR #50 foi integrada em **3007222d32818d74f6fde9dac500005ead930465**. Integração não comprova publicação ou schema de produção.

Este documento publica o que F1 realmente referencia e os limites que os consumidores devem preservar. Não altera o contrato de unificação, a prévia de privacidade, direitos, retenção, exportação ou a whitelist de auditoria. Implementação de clientes e seus consumidores continua pertencendo às frentes responsáveis.

## Inventário financeiro persistido observado

| Coleção | Fato armazenado | Referência direta a cliente | Estado |
| --- | --- | --- | --- |
| SubscriptionPaidCycles | ciclo particular/empresarial e evidência/origem de ciclo pago | nenhuma | fundação implementada |
| FinancialTermsVersions | versão de condições por vínculo/acordo, autoria e decisão | nenhuma | fundação implementada; campos monetários v1 |
| FinancialTermsNotices | aviso local e leitura ligados à empresa/vínculo/autor | nenhuma | fundação implementada |
| BookingFinancialSnapshots | captura imutável de atendimento, contexto, profissional, preço e versão de termos | nenhuma | fundação monetária implementada |
| ManualBookingReceipts | declaração manual positiva de recebimento integral após conclusão | CustomerId → ClientesContextuais.Id | F1 implementada |

ManualBookingReceipts é a única coleção financeira implementada que mantém FK direta para cadastro de cliente. BookingFinancialSnapshots liga-se ao atendimento por BookingId; não contém CustomerId. O atendimento também possui sua própria referência CustomerId, sob o contrato da agenda. F1 não adiciona coleções de saldo/dívida, comissão calculada, despesa, correção, devolução, acerto ou exportação financeira. AuditEvents é infraestrutura genérica existente, não uma nova coleção F1. A ausência dessas coleções não representa saldo zero nem quitação.

A composição de consumidores na main ainda não inclui F1: CustomerMergePreview lista associações de agenda, propostas, links, avisos e revisões, sem consultar ManualBookingReceipts. PrivacyInventoryService conserva o blocker FINANCEIRO_NAO_INTEGRADO e não conta diretamente recebimentos, capturas, ciclos ou termos. Alguns contadores genéricos de AuditEvents podem incluir eventos F1 segundo seus filtros de autoria/contexto, mas não formam inventário financeiro completo nem contagem de recebimentos. Referências e maturidade consumidas estão registradas na seção de fontes.

## Forma real da referência F1

ManualBookingReceipts tem 20 colunas: Id, CommandId, ActorId, BookingId, PersonalOwnerId, CompanyId, ReceiverKind, ReceiverUserId, ReceiverName, FinancialOwnerUserId, OriginalProfessionalId, CustomerId, CustomerName, ServiceId, ServiceName, PriceCents, Currency, SnapshotState, FinancialTermsVersionId e ConfirmedAtUtc. PersonalOwnerId, CompanyId, FinancialOwnerUserId e FinancialTermsVersionId são nullable conforme modalidade/contexto.

As 11 FKs reais usam ON DELETE RESTRICT:

| Coluna F1 | Principal |
| --- | --- |
| BookingId | AgendamentosContextuais.Id e BookingFinancialSnapshots.BookingId, duas FKs sobre a mesma coluna |
| ActorId | AspNetUsers.Id |
| ReceiverUserId | AspNetUsers.Id |
| PersonalOwnerId | AspNetUsers.Id |
| FinancialOwnerUserId | AspNetUsers.Id |
| OriginalProfessionalId | AspNetUsers.Id |
| CompanyId | Empresas.Id |
| CustomerId | ClientesContextuais.Id |
| ServiceId | ServicosContextuais.Id |
| FinancialTermsVersionId | FinancialTermsVersions.Id |

A migration ainda define PK, unicidade por BookingId e por (ActorId, CommandId), sete CHECKs de contexto, modalidade, identidade, nomes, versão conhecida, recebedor e preço/moeda, além dos índices descritos no [inventário de F1](inventario-f1-recebimentos-manuais-2026-10-07.md). As associações de contexto/proveniência também são verificadas pelo serviço; uma FK isolada não prova autorização nem titularidade.

## Unificação de clientes: preservação exigida ao consumidor

1. ManualBookingReceipts.CustomerId é a identidade contextual do cliente confirmada no recebimento; CustomerName conserva o nome exibido nessa declaração. A F1 não permite editar ou remapear esses campos para o cadastro sobrevivente.
2. BookingId identifica o atendimento e sua captura financeira. BookingFinancialSnapshots preserva contexto, profissional original, preço, autoria da captura e versão de condições. Não selecionar catálogo, acordo ou cliente atual para reescrever esses fatos.
3. FKs Restrict impedem apagar o cadastro referenciado enquanto existir um recebimento F1. A migração de identidade precisa preservar a linha de origem e seu ID enquanto a referência existir. Se o fluxo consumidor depender de apagar esse cadastro, a confirmação fica bloqueada até definir e revisar uma representação durável que preserve a identidade histórica e resolva a consulta. F1 não implementa alias, redirecionamento ou tabela de fusão.
4. Uma associação de unificação pode indicar qual cadastro é o sobrevivente, mas não altera o recebimento nem prova que duas identidades históricas eram equivalentes no instante da declaração. Consulta histórica não deve substituir CustomerId/CustomerName originais pelo cadastro atual, nem inferir identidade global por igualdade de IDs entre contextos.
5. O contrato e a prévia de agenda atuais são somente leitura e listam associações da agenda; não incluem as referências de recebimento descritas aqui. A composição persistente e a referência F1 real exigem revisão própria antes de qualquer escrita.

## Snapshots, imutabilidade e autoria

O recebimento é um evento manual declarado por uma pessoa, não confirmação de gateway nem prova de liquidação externa. A API não oferece atualização ou exclusão. A configuração EF marca as propriedades para rejeitar alterações depois do save; a migration Down falha em vez de apagar histórico. Isso descreve proteção da aplicação/migration e das FKs atuais, não afirma que uma escrita SQL administrativa fora da aplicação seja impossível.

O evento guarda os identificadores e nomes confirmados de cliente/serviço, preço BRL em centavos, modalidade e recebedor, contexto de origem, profissional original, estado/referência da captura e horário UTC. O snapshot do atendimento é independente e ligado por BookingId. Ambos são fontes históricas: não propagar uma troca de cliente da agenda para a referência F1 nem recalcular preço/condições correntes.

ActorId é a pessoa que declarou; a CHECK exige ReceiverUserId = ActorId. ReceiverName é o nome conservado do recebedor. PersonalOwnerId/CompanyId registram a origem do atendimento; FinancialOwnerUserId informa a titularidade financeira particular/direta; OriginalProfessionalId preserva o profissional da captura. CompanyId indica a origem empresarial mesmo quando o profissional recebe diretamente, e não prova que o caixa empresarial seja o titular. Esses campos não tornam o autor proprietário atual nem concedem direito a outro consumidor.

A auditoria genérica grava RecebimentoManual.Confirmado, ActorId, ResourceId = ManualBookingReceipts.Id, EmpresaId de origem quando aplicável e OccurredAt = ConfirmedAtUtc, na mesma transação do evento. Não há FK nova de AuditEvents para F1. A navegação tipada disponível é evento de auditoria → recebimento → BookingId e OriginalProfessionalId (e PersonalOwnerId no particular). O snapshot financeiro contém vínculo/raiz de acordo na marcação, mas não prova por si só a raiz vigente do autor do recebimento no instante da declaração. O contrato de auditoria profissional atual exclui F1; qualquer inclusão precisa de revisão produtor/consumidor e prova temporal própria, sem inferência pelo ActorId ou por vínculo atual.

## Limites de leitura e dos consumidores

F1 deve ser consultada conforme sua [matriz própria de autorização e histórico](contrato-f1-recebimento-manual-2026-10-07.md), com credencial válida, contexto e grant financeiro exato quando exigidos. Consulta histórica/resolução pode permanecer após encerramento do ciclo ou vínculo conforme o contrato F1; isso não preserva acesso por credencial revogada nem autoriza nova escrita. A consulta particular e a empresarial permanecem nos escopos e modalidades da matriz F1, sem misturar recebimentos particulares de terceiros à leitura da empresa.

ClientesGerir, permissão de agenda, propriedade histórica, autoria de AuditEvents, exportação pessoal/empresarial ou mera existência de FK não concedem leitura financeira. A tela/serviço de unificação não deve acessar ou expor preço, modalidade/recebedor, nome financeiro, instante ou outros campos F1 apenas porque o ator pode gerir clientes. O contrato F1 não define novo DTO de contagem/existência para esses consumidores; forma, finalidade, escopo e autorização de qualquer indicador agregado precisam ser contratados pelo consumidor antes de uso.

A prévia de privacidade v1 ainda marca financeiro como não integrado e permanece readonly. Este inventário informa quais coleções existem e suas chaves para a integração do consumidor; não acrescenta categorias, contagens, bloqueios destrutivos, direito de transferência ou elegibilidade de exclusão. O consumidor precisa determinar, em sua própria versão, como conta referências por titular/empresa, limita dados retornados e conserva resolução/histórico após encerramento. Nenhuma contagem zero ou falta de lançamento resolve dívida ou prova ausência de obrigação.

## Aprovado, pendente e critério para escrita futura

| Classificação | Registro |
| --- | --- |
| Fato implementado | F1 integral positiva, após Concluido, com CustomerId direto, FKs Restrict, snapshot/autoria/auditoria atômicos e histórico consultável conforme contrato. |
| Limite obrigatório | Recebimento, CustomerId/CustomerName e snapshot não são reescritos; a origem referenciada não pode ser apagada enquanto houver FK. |
| Contrato consumidor pendente | Representação da identidade sobrevivente e da origem preservada; saída mínima/autorizações para prévias de unificação e inventários; política e retenção de histórico. |
| Contrato consumidor pendente | Inclusão de fatos F1 na consulta temporal do auditor, se desejada, com associação causal/raiz comprovada. |
| Fora deste documento | Nova regra de negócio, novo direito, API de merge, escrita financeira, exportação, retenção destrutiva, cálculo ou dívida. |

Antes de escrever consumidor persistente, os testes proporcionais devem usar PostgreSQL real para provar a referência efetiva de CustomerId, bloqueio de exclusão por FK, ausência de mutação de recebimento/snapshot, resolução histórica após encerramento e isolamento de leitura entre contexto particular/empresa. A integração precisa verificar as políticas da API/consumidor e os efeitos antes/depois em banco; mocks não provam composição nem persistência. Nenhuma migration ou escrita de produção é autorizada por este contrato.

## Fontes consultadas em main b61e147; arquivos confirmados inalterados em main 1de69af

Main **b61e147241795fabebc3a62e5cfb6d7632cb4a73**; [PR #50 integrada](https://github.com/OGabrielcm/app-agendamentos/pull/50), merge **3007222d32818d74f6fde9dac500005ead930465**.

| Fonte | Caminho | Blob SHA consultado |
| --- | --- | --- |
| F1 entidade/configuração | backend/Agendamentos.Api/Features/Financeiro/ManualBookingReceipt.cs | 29fc7e532f6808f4b32f8d456e9eeb038c5fff32 |
| F1 migration | backend/Agendamentos.Api/Data/Migrations/20261007133522_AddManualBookingReceipts.cs | b211242c42c486237f1da35a1d5c869dc0944c0a |
| Snapshot financeiro | backend/Agendamentos.Api/Features/Financeiro/BookingFinancialSnapshot.cs | e5e0441d49ab70c950815966c6893c05eecbab2f |
| Atendimento | backend/Agendamentos.Api/Features/Agenda/ContextBooking.cs | e07071ba9c20387843fb7781becf326fe64036f2 |
| Prévia atual da unificação | backend/Agendamentos.Api/Features/Clientes/CustomerMergePreview.cs | 78a996eb4557a869c095ec631578d63bf353a0bd |
| Inventário atual de privacidade | backend/Agendamentos.Api/Features/Privacidade/PrivacyInventoryService.cs | fa746d4f2f4d8ac13eb0f5dc41c274ce64fed659 |
| Direitos/planos v0.2 | docs/contratos/financeiro/contrato-paralelo-financeiro-planos-2026-10-05.md | b7a9afbee92e9c3c35145299b1516c0cd51fac34 |
| Termos/snapshot v1 | docs/contratos/financeiro/contrato-termos-monetarios-snapshot-2026-10-05.md | 4d206dc8a667c3f34c334085372a7fecadf76bce |
| F1 v1.2 | docs/contratos/financeiro/contrato-f1-recebimento-manual-2026-10-07.md | cfd3a94ec0ef82a255e40549e75dead8ad72825d |
| Inventário F1 | docs/contratos/financeiro/inventario-f1-recebimentos-manuais-2026-10-07.md | ff3b37ed1ec4d45e2cee0d36cf42dd1c6ef3f190 |
| Unificação agenda v0.1 | docs/contratos/agenda/contrato-paralelo-agenda-2026-10-05.md | e42283bec517dd604bed07cb4cc5cb95603c46fb |
| Privacidade v1 | docs/contratos/privacidade/contrato-paralelo-privacidade-2026-10-05.md | 874ee974ed870984ba544a42efc6cdbb34042bb5 |
| Auditoria profissional v1 | docs/contratos/auditoria/contrato-auditoria-profissional-2026-10-07.md | 09f057a79021e6c0a0a766991e2e14a3bb305e63 |

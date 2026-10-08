# Contrato paralelo — financeiro e planos

Versão **0.2**, 05/10/2026; versão 0.1 publicada em `3877533`. Maturidade: fundação implementada e verificada localmente: 280 PostgreSQL, 30 unitários, duas jornadas reais e restauração aprovados, sem integração às frentes consumidoras ou cobrança processada. Branch `feat/cloud-financeiro-2026-10-05`, base `c21acd7ce9ee2aa2532d5130eca4051c0d56641e`. Consumidores: `feat/cloud-agenda-2026-10-05` e `feat/cloud-privacidade-2026-10-05`. Não alterar branches consumidoras.

## Direitos por contexto e vigência

`GET /api/v2/particular/direitos` consulta somente o titular autenticado. `GET /api/v2/empresas/{companyId}/direitos` exige proprietário ou vínculo ativo nessa empresa. A avaliação contém contexto, estado, instante UTC, ciclo pago verificável, capacidade, direitos individuais e razões de pendência. Direitos não dispensam a autorização atual de recurso/função no servidor.

Estados: `Free`, `Paid`, `AdministrativePilot`, `Unverified`, `Inactive`, `Expired`, `NeedsSpaceSelection`. Ciclos usam intervalo UTC semiaberto `[startsAtUtc, endsAtUtc)`, titular particular ou empresa, origem `ApprovedPayment`/`SyntheticTest`, evidência obrigatória e limite empresarial de 5/10/20 espaços. Exclusões PostgreSQL rejeitam sobreposição no mesmo contexto. Nenhuma rota pública permite declarar pagamento aprovado. Piloto administrativo e booleanos legados não comprovam assinatura paga. Flag legada sem ciclo/piloto não habilita novas reservas. Fatos sintéticos de QA não representam cobrança processada.

Capacidades separadas: `canCreateBookings`, `canCreateInvitations`, `canCreateFinancialEntries`, `canReadFinancialHistory`, `canExportFinancialData`, `canGeneratePaidFinancialReport`. Consulta, resolução e exportação de dados existentes permanecem após encerramento; relatório financeiro formatado exige direito pago. Exportação pessoal gratuita schema 2 permanece um contrato próprio e não será convertida em relatório pago.

A cota particular gratuita é 30 reservas por mês **da data do atendimento**, com as contagens/cancelamentos já aprovados. Empresa não consome cota particular. Benefício empresarial do proprietário inclui financeiro pessoal, sem presumir liberação da cota particular. Mudança de proprietário deve reavaliar o benefício na mesma transação da operação sensível; o ciclo pertence à empresa. Cancelamento/downgrade preserva consulta, exportação e resolução. Falta de escolha de espaços no momento da redução bloqueia novas operações.

`debtState` começa como `Unknown`: não significa ausência de débito, dívida zero nem autorização para transferência. Ciclo indisponível/inconsistente e direito desconhecido não concedem capacidade paga. A proteção existente do piloto continua operacional enquanto sua origem permanece claramente distinta de ciclo pago.

Preparação de empresa/convites sem ciclo mantém o fluxo de configuração já existente e não habilita reservas ou benefícios pagos. Depois de registrado um ciclo, fim da vigência ou excesso de espaços bloqueia novos convites/aceites de novos vínculos. Ajustes do acordo e propostas/aceites para **atendimentos existentes** são resolução preservada, com as demais validações atuais. Redução de capacidade não inativa espaços automaticamente: enquanto a quantidade ativa exceder o limite, operações novas ficam bloqueadas; desativação explícita conserva as proteções de acordos/reservas. Agendamento futuro de uma escolha completa de downgrade continua no P2 posterior.

## Termos financeiros versionados e ausência

Proposta, consulta e decisão serão por empresa/vínculo profissional. Somente função autorizada propõe; o profissional destinatário aceita ou recusa. Aceite, histórico, autoria, auditoria e aviso local devem ser persistidos na mesma transação, com revalidação de vínculo/estado. Vigência futura não modifica retroativamente versões aceitas nem atendimentos.

HTTP implementado: histórico/proposta em `/api/v2/empresas/{companyId}/vinculos/{membershipId}/termos-financeiros`, decisões `/{id}/aceitar`, `/recusar`, `/revogar`, consulta `/vigente?date=YYYY-MM-DD`. Proposta exige `{effectiveFrom,requiresAbsenceApproval}` explícitos e proprietário atual; aceite exige profissional ativo do acordo atual; destinatário histórico pode recusar proposta pendente como resolução preservada; proprietário revoga somente pendente. Campos monetários não suportados são rejeitados com 400. Ausência de condição vigente retorna 404 `TERMOS_SEM_VERSAO_VIGENTE`.

DTO inclui `agreementInvitationId`, raiz do acordo aceito, e `belongsToCurrentAgreement`: alteração semanal conserva a raiz; saída/reingresso não herda condições anteriores. Histórico continua consultável pelo dono atual ou próprio profissional, incluindo vínculo encerrado ou papel alterado; aceite exige elegibilidade atual; recusa histórica permanece disponível ao destinatário. `/api/v2/financeiro/meus-acordos` fornece somente os vínculos/versões do ator com referências mínimas à empresa, sem recuperar acesso empresarial após saída. Avisos próprios em `/api/v2/financeiro/avisos` e confirmação de leitura idempotente em `/{id}/lido`.

A primeira fundação independente registra a exigência de aprovação de ausência em uma versão aceita com vigência futura. Consumidores devem resolver a versão aceita válida na data relevante e tratar ausência de versão como **condição desconhecida**, sem presumir dispensa de aprovação. A versão capturada na marcação acompanha conclusão e recebimento: o PRD já exige conservar condições acordadas na marcação. Não recalcular usando automaticamente os termos atuais.

Os termos monetários futuros incluem valor/periodicidade de aluguel, percentual/base de comissão (`concluído` ou `recebido`) e periodicidade de acerto semanal/quinzenal/mensal. Não existe cobrança ou repasse automático. Ausência voluntária mantém aluguel; fechamento gera pendência de ajuste explícito. Proposta não aceita não autoriza ausência nem acerto.

Gabriel aprovou em 05/10/2026: BRL com valores em centavos, percentual de comissão com até quatro casas decimais e arredondamento por lançamento ao centavo mais próximo, com empate afastado de zero; versão financeira selecionada pela data do atendimento na marcação e preservada na conclusão/recebimento. Escolheu ciclos de acerto por calendário; **dias de corte ainda não definidos**. Esta fatia não inclui campos/cálculos monetários nem grava versão financeira no atendimento: o código dependente segue na próxima fatia, sem inventar os cortes. `PendingDecision` identifica a fundação monetária incompleta e a pendência restante de calendário, não revoga as decisões aprovadas.

## Integração e inventário

Agenda fornecerá fatos autorizados de atendimento, resultado, fechamento/reabertura e unificação. Financeiro consumirá IDs contextuais e snapshots, preservando autoria. Privacidade fornecerá propriedade atual e referências mínimas; o financeiro deve fornecer inventário contextual de ciclos, versões, lançamentos, correções, devoluções, despesas e acertos para exportação/transferência/retenção conforme cada coleção for implementada.

Contratos consultados por fetch/leitura em 05/10/2026: agenda versão 0.1, maturidade prévia G2.2 somente leitura, SHA `22b7706180da5d29aedd44ac37c94d22e8e594b5`; privacidade versão 1, maturidade inventários readonly em desenvolvimento, SHA `0ca05a32a559caf309a2d08eadb55d50ca6b09ad`. Reconsulta pós-publicação da [PR #42](https://github.com/OGabrielcm/app-agendamentos/pull/42): agenda 0.1 em `09c50a811eeb07e37e5ec969fa8e6fb578ed13bd`, G2.2 readonly verificado; privacidade 1 em `0629ddca9ed27e468aca3386769e64ecc3874725`, inventários readonly verificados/PR draft. Nenhum desses estados comprova resolução de atendimento, unificação persistente, transferência de propriedade ou integração financeira. Esta fundação não acrescenta FK para cliente; ciclos referenciam conta/empresa, termos e avisos referenciam empresa/vínculo/autores. Inventário das coleções efetivamente implementadas e evidências estão na [entrega](../../evidencias/entrega-financeiro-planos-fundacao-2026-10-05.md).

Evento assíncrono não substitui revalidação de autorização ou integridade. Operações compostas devem compartilhar transação quando a regra exige atomicidade. APIs de dívida, ciclo ou direito indisponíveis não devem ser transformadas em respostas favoráveis. Contratos alheios serão consultados por fetch/leitura sem escrita na branch do responsável.

## Critérios da primeira fatia

1. PostgreSQL real comprova intervalos de ciclo, isolamento particular/empresa, origem piloto distinta de pagamento, benefício do proprietário revogado e fim do ciclo pago.
2. Criar, consultar histórico, exportar dados e emitir relatório pago são direitos distintos; consultas autorizadas continuam após expiração.
3. Proposta futura de aprovação de ausência exige aceite destinatário; concorrência, recurso cruzado, vínculo revogado e vigência inválida não deixam escrita parcial.
4. Auditoria e aviso local são transacionais. Histórico aceito e exportação schema 2 são preservados.
5. UI usa API real, mostra estados pendente/erro/permissão e é exercitada em jornada com PostgreSQL. Mocks só verificam apresentação.
6. Revisão independente, formatação, build, testes proporcionais e modelo/migration sem drift antecedem PR em rascunho. Migrations somente em QA descartável; composição final pertence à integração.

## Execução e limites

Implementação delegada configurada com `gpt-6.1-sol`, reasoning `ultra`; essa configuração não atesta inferência de IA do aplicativo. O runtime não expõe identificação verificável do modelo do orquestrador. A skill `cloud-environment-onboarding:setup` não está no catálogo disponível nem no repositório; setup usa README e `cloud-environment-runtime`. Não reaproveitados caches/processos/manifestos/credenciais de conversas anteriores.

Autorizados código, testes, docs/vault, commits em inglês, push próprio e PR em rascunho. Sem merge, publicação, migrations de produção, custos, download de modelos, exclusão de dados reais, mudança de permissões/credenciais existentes, comentários novos no código, dependências de produção novas ou mensagens externas.

Em 05/10/2026, Gabriel ativou o orquestrador e autorizou respostas técnicas na própria PR com SHA/evidência. Protocolos publicados lidos na main `80c9c20d735a47c73dc0d20898acc14efe58d6e6`: [orquestração](https://github.com/OGabrielcm/app-agendamentos/blob/80c9c20d735a47c73dc0d20898acc14efe58d6e6/docs/orquestracao-cloud-2026-10-05.md) e [consulta/retomada](https://github.com/OGabrielcm/app-agendamentos/blob/80c9c20d735a47c73dc0d20898acc14efe58d6e6/docs/protocolo-revisao-cloud-2026-10-05.md). Merge/fechamento permanecem com o orquestrador. Pedido de continuar até o próximo ponto seguro preserva esta branch/base, sem merge/rebase agora. Consultar contratos e comentários gerais/reviews/linhas da própria PR antes/depois de publicação e na retomada; comentário não acorda chat inativo.

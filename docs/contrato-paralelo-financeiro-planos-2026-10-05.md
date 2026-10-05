# Contrato paralelo — financeiro e planos

Versão **0.1**, publicada para revisão em 05/10/2026. Maturidade: proposta de integração; interfaces em implementação, sem comprovação de QA ou cobrança. Branch `feat/cloud-financeiro-2026-10-05`, base `c21acd7ce9ee2aa2532d5130eca4051c0d56641e`. Consumidores: `feat/cloud-agenda-2026-10-05` e `feat/cloud-privacidade-2026-10-05`. Não alterar branches consumidoras.

## Direitos por contexto e vigência

`GET /api/v2/particular/direitos` consulta somente o titular autenticado. `GET /api/v2/empresas/{companyId}/direitos` exige proprietário ou vínculo ativo nessa empresa. A avaliação contém contexto, estado, instante UTC, ciclo pago verificável, capacidade, direitos individuais e razões de pendência. Direitos não dispensam a autorização atual de recurso/função no servidor.

Estados propostos: `Free`, `Paid`, `AdministrativePilot`, `Unverified`, `Expired`. Ciclos usam intervalo UTC semiaberto `[startsAtUtc, endsAtUtc)`, titular particular ou empresa, origem explícita e limite empresarial de 5/10/20 espaços. Nenhuma rota pública permite declarar pagamento aprovado. Piloto administrativo e booleanos legados não comprovam assinatura paga. Fatos sintéticos de QA não representam cobrança processada.

Capacidades separadas: `canCreateBookings`, `canCreateInvitations`, `canCreateFinancialEntries`, `canReadFinancialHistory`, `canExportFinancialData`, `canGeneratePaidFinancialReport`. Consulta, resolução e exportação de dados existentes permanecem após encerramento; relatório financeiro formatado exige direito pago. Exportação pessoal gratuita schema 2 permanece um contrato próprio e não será convertida em relatório pago.

A cota particular gratuita é 30 reservas por mês **da data do atendimento**, com as contagens/cancelamentos já aprovados. Empresa não consome cota particular. Benefício empresarial do proprietário inclui financeiro pessoal, sem presumir liberação da cota particular. Mudança de proprietário deve reavaliar o benefício na mesma transação da operação sensível; o ciclo pertence à empresa. Cancelamento/downgrade preserva consulta, exportação e resolução. Falta de escolha de espaços no momento da redução bloqueia novas operações.

`debtState` começa como `Unknown`: não significa ausência de débito, dívida zero nem autorização para transferência. Ciclo indisponível/inconsistente e direito desconhecido não concedem capacidade paga. A proteção existente do piloto continua operacional enquanto sua origem permanece claramente distinta de ciclo pago.

## Termos financeiros versionados e ausência

Proposta, consulta e decisão serão por empresa/vínculo profissional. Somente função autorizada propõe; o profissional destinatário aceita ou recusa. Aceite, histórico, autoria, auditoria e aviso local devem ser persistidos na mesma transação, com revalidação de vínculo/estado. Vigência futura não modifica retroativamente versões aceitas nem atendimentos.

A primeira fundação independente registra a exigência de aprovação de ausência em uma versão aceita com vigência futura. Consumidores devem resolver a versão aceita válida na data relevante e tratar ausência de versão como **condição desconhecida**, sem presumir dispensa de aprovação. A versão capturada na marcação acompanha conclusão e recebimento: o PRD já exige conservar condições acordadas na marcação. Não recalcular usando automaticamente os termos atuais.

Os termos monetários futuros incluem valor/periodicidade de aluguel, percentual/base de comissão (`concluído` ou `recebido`) e periodicidade de acerto semanal/quinzenal/mensal. Não existe cobrança ou repasse automático. Ausência voluntária mantém aluguel; fechamento gera pendência de ajuste explícito. Proposta não aceita não autoriza ausência nem acerto.

Decisões pendentes apresentadas ao usuário antes de código dependente: moeda BRL/centavos, precisão percentual/arredondamento por lançamento; seleção de versão pela data de atendimento na marcação quando datas atravessam mudança; marco de início dos ciclos de acerto. Até resposta, cálculo monetário e acertos recorrentes permanecem bloqueados; a fundação de direitos e aprovação de ausência pode avançar.

## Integração e inventário

Agenda fornecerá fatos autorizados de atendimento, resultado, fechamento/reabertura e unificação. Financeiro consumirá IDs contextuais e snapshots, preservando autoria. Privacidade fornecerá propriedade atual e referências mínimas; o financeiro deve fornecer inventário contextual de ciclos, versões, lançamentos, correções, devoluções, despesas e acertos para exportação/transferência/retenção conforme cada coleção for implementada.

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

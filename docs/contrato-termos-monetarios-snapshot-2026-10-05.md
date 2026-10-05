# Contrato — termos monetários e snapshot de marcação

Versão **1**, 05/10/2026. Maturidade inicial: contrato publicado antes do código; implementação/QA desta fatia ainda pendentes. Branch `feat/cloud-finance-terms-snapshot-2026-10-05`, dependência explícita da fundação financeira v0.2 no candidato `468651acbe29e8ec58fe1a63d43fa260e9b61dc3` da [PR #42](https://github.com/OGabrielcm/app-agendamentos/pull/42). Main efetiva consultada: `3278a454ea9ff4697d19d16b86faa011a02bb3a9`; checkpoint da PR #43 lido por fetch. O checkout anterior permanece preservado. Não presumir fundação/contrato v0.2 presentes na main.

**MERGE HOLD herdado:** processo real de migration antes do startup de produção ainda não verificado. #42 permanece draft: backend verify aprovado, frontend cancelado sem executar etapas nas duas tentativas consultadas. Esta fatia pode ser verificada em QA sintético, mas não resolve esse gate. Merge/fechamento e composição pertencem ao orquestrador; nenhuma migration de produção, nova dependência, cobrança real ou custo autorizados.

## Fatia e representação

Estender a versão existente de condição de ausência com `monetaryTerms` opcional, preservando proposta, aceite, recusa histórica corrigida, revogação, raiz do acordo, auditoria e avisos locais transacionais. Não recriar o P2 ou ampliar o acesso empresarial após saída. Condição antiga sem valores continua **desconhecida**, sem supor aluguel/comissão zero.

`monetaryTerms` contém `rentCents`/`rentPeriod` e/ou `commissionPercent`/`commissionBasis`, mais `settlementPeriod`. Pares completos ou ambos nulos; pelo menos aluguel ou comissão explícitos. Períodos: `Weekly`, `Fortnightly`, `Monthly`; base: `Concluded` ou `Received`. Moeda fixa `BRL`, valores inteiros em centavos não negativos, percentual entre 0 e 100 com até quatro casas decimais. Zero explícito difere de ausência de condições. Valores seguem a capacidade decimal de preço existente; limites e checks devem concordar na API e no banco.

O objeto é proposta completa, sem alteração parcial/mescla implícita. Quando o acordo já tem uma versão monetária aceita, uma nova proposta precisa informar as condições monetárias completas: alterar somente a aprovação de ausência não pode apagar termos conhecidos silenciosamente. Uma nova raiz de acordo não herda valores da anterior. Condições são metadados do acordo, não lançamentos financeiros ou comprovantes de assinatura; aceite próprio não exige plano pessoal pago. Lançamentos futuros terão autorização e direito próprios.

Acertos por calendário foram aprovados; **dias de corte permanecem pendentes**. Guardar periodicidade aceita não gera datas, aluguel, comissão, saldo, débito ou repasse. Arredondamento por lançamento ao centavo mais próximo, empate afastado de zero, já aprovado; cálculos de lançamentos pertencem ao F1/F3 posterior.

## Snapshot persistido

Cada nova marcação, inclusive cada ocorrência de série, captura na mesma transação serializável a data original, contexto, profissional original, preço em centavos e versão aceita vigente na **data do atendimento** para a raiz atual. Capturar referência da versão e valores imutáveis. Proposta pendente ou versão aceita posterior à captura não altera marcações existentes. Não depender da data da confirmação/recebimento para selecionar novamente.

Contexto particular não tem acordo empresarial: estado `Personal`. Contexto empresarial com valores aceitos: `Known`; sem versão/sem valores: `Unknown`, sem inferir zeros. Marcações anteriores à migration não recebem backfill fictício: consulta retorna `LegacyUnknown`. Conclusão, falta, cancelamento e remarcação mantêm a captura original. A captura não gera receita/comissão por falta/cancelamento nem confirmação de pagamento.

Transferência conserva a origem histórica; profissional atual diferente do capturado retorna `attributionNeedsReview:true`. Não atribuir condições do profissional anterior ao destino nem recalcular silenciosamente. F1/acertos desse caso dependem do contrato consumidor de transferência antes de lançamento; esta fatia não resolve essa política por inferência. M2/M3, fechamento/reabertura e inventários/exportação/retensão mantêm seus contratos próprios.

Consulta estreita prevista: `GET /api/v2/financeiro/atendimentos/{bookingId}/snapshot`. Somente titular particular, proprietário empresarial atual, profissional original da captura (histórico mínimo próprio) ou função financeira de leitura atualmente delegada. Não colocar aluguel/comissão no DTO geral da agenda, acessível por `AgendaGerir`. Resposta no-store, sem contato/cliente/horários alheios; direitos não substituem autorização. Consulta e histórico autorizados permanecem após fim do ciclo/vínculo. Conta/credencial revogada não conserva acesso por inferência.

## Inventário e consumidores

Fundação consumida v0.2 em `468651a`: `SubscriptionPaidCycles`, `FinancialTermsVersions`, `FinancialTermsNotices`. Esta fatia prevê adicionar campos monetários à versão e coleção `BookingFinancialSnapshots` referenciando atendimento, contexto, profissional, raiz/versão e autoria da captura. FKs Restrict; valores imutáveis na aplicação; migration aditiva local com Down protegido. Inventário será reconciliado com as entidades efetivamente implementadas; previsão não equivale a tabela pronta.

Agenda v0.1 e privacidade v1 consumidos na main `3278a45`: G2.2 e inventários são readonly; confirmação persistente/transferência/destruição não integradas. Exportação pessoal schema 2 e auditoria do proprietário preservadas. Exportação financeira é recorte futuro, sem correção solicitada no P2. Dívida permanece `Unknown`, nunca zero ou elegibilidade destrutiva.

## Critérios de entrega

- PostgreSQL real: precisão/pares completos, isolamento e papéis atuais, raiz/reingresso, aceite concorrente e integridade de versão/aviso/auditoria.
- Captura real em marcação simples/séries; versões por data, preço exato, Unknown/legado sem backfill, alteração posterior/conclusão/remarcação sem reescrita; atribuição de transferência explicitamente pendente.
- Consulta estreita não concede valores por permissão de agenda e conserva histórico próprio mínimo; dados empresariais gerais não se abrem após saída.
- UI/API reais em desktop/celular: comparar proposta e aceitar, mostrar valores/periodicidade/base e cortes pendentes, capturas distintas antes/depois de nova versão, estados desconhecidos/erros e recusa histórica preservada.
- Restore preenchido e inventário idêntico, modelo EF sem drift, builds/formatação e regressões proporcionais. Revisão independente antes da publicação da fatia.

F1 recebimento integral após conclusão, correção auditada/devolução real e F2 despesa única serão entregas seguintes separadas. Recorrência/acertos aguardam cortes; relatórios/cobrança/exportação financeira, IA real, e-mail externo e QA global permanecem fora desta fatia.

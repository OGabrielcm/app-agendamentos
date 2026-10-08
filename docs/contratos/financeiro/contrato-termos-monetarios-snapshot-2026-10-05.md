# Contrato — termos monetários e snapshot de marcação

**Consulta posterior:** a [revisão isolada da PR #44](../../evidencias/revisao-pr44-2026-10-05.md) reconcilia fonte, nova base documental, CI primária e HOLD atuais; as consultas abaixo preservam o histórico da entrega.

Versão **1**, 05/10/2026. Maturidade: implementado e verificado localmente no código `96c0c2ea38b7a18e683fa2201f1f06bfcc91ac08`; contrato prévio `9c636d3`, revisão/CI remoto e integração pendentes. Branch `feat/cloud-finance-terms-snapshot-2026-10-05`, dependência explícita da fundação financeira v0.2 no candidato `468651acbe29e8ec58fe1a63d43fa260e9b61dc3` da [PR #42](https://github.com/OGabrielcm/app-agendamentos/pull/42). Main efetiva consultada: `3278a454ea9ff4697d19d16b86faa011a02bb3a9`; checkpoint da PR #43 lido por fetch. Nova consulta de main confirmou `367c9fafa3d1ed6c5e8d3ab92e798e2451544783`; instruções/protocolo relidos, sem composição/merge/rebase. Fixtures e registro da correção `842514f` da #42 foram consumidos, mantendo o mesmo código de produção `468651a`. O checkout anterior permanece preservado. Não presumir fundação/contrato v0.2 presentes na main.

**MERGE HOLD herdado:** processo real de migration antes do startup de produção ainda não verificado. #42 permanece draft: backend verify aprovado, frontend cancelado sem executar etapas nas duas primeiras tentativas; terceira tentativa revelou falhas de mocks corrigidas em `842514f`. CI desse novo HEAD exige consulta separada. Esta fatia pode ser verificada em QA sintético, mas não resolve esse gate. Merge/fechamento e composição pertencem ao orquestrador; nenhuma migration de produção, nova dependência, cobrança real ou custo autorizados.

## Fatia e representação

Estender a versão existente de condição de ausência com `monetaryTerms` opcional, preservando proposta, aceite, recusa histórica corrigida, revogação, raiz do acordo, auditoria e avisos locais transacionais. Não recriar o P2 ou ampliar o acesso empresarial após saída. Condição antiga sem valores continua **desconhecida**, sem supor aluguel/comissão zero.

`monetaryTerms` contém `rentCents`/`rentPeriod` e/ou `commissionPercent`/`commissionBasis`, mais `settlementPeriod`. Pares completos ou ambos nulos; pelo menos aluguel ou comissão explícitos. Períodos: `Weekly`, `Fortnightly`, `Monthly`; base: `Concluded` ou `Received`. Moeda fixa `BRL`, valores inteiros em centavos não negativos, percentual entre 0 e 100 com até quatro casas decimais. Zero explícito difere de ausência de condições. Limite exato: `999999999999` centavos (`9.999.999.999,99`), armazenado em bigint/long; API e CHECK SQL concordam, sem int32. Comissão com precisão excedente é recusada antes de qualquer arredondamento do banco.

O objeto é proposta completa, sem alteração parcial/mescla implícita. Quando o acordo já tem uma versão monetária aceita, uma nova proposta precisa informar as condições monetárias completas: alterar somente a aprovação de ausência não pode apagar termos conhecidos silenciosamente. Uma primeira versão monetária não pode anteceder uma versão já aceita sem valores na mesma raiz, pois isso faria a seleção voltar a desconhecida depois: usar vigência posterior à última dessas versões, sem substituí-las ou mesclar valores implicitamente. Uma nova raiz de acordo não herda valores da anterior. Condições são metadados do acordo, não lançamentos financeiros ou comprovantes de assinatura; aceite próprio não exige plano pessoal pago. Lançamentos futuros terão autorização e direito próprios.

Acertos por calendário foram aprovados; **dias de corte permanecem pendentes**. Guardar periodicidade aceita não gera datas, aluguel, comissão, saldo, débito ou repasse. Arredondamento por lançamento ao centavo mais próximo, empate afastado de zero, já aprovado; cálculos de lançamentos pertencem ao F1/F3 posterior.

## Snapshot persistido

Cada nova marcação, inclusive cada ocorrência de série, captura na mesma transação serializável a data original, contexto, profissional original, preço em centavos e versão aceita vigente na **data do atendimento** para a raiz atual. Capturar referência da versão e valores imutáveis. Proposta pendente ou versão aceita posterior à captura não altera marcações existentes. Não depender da data da confirmação/recebimento para selecionar novamente.

Contexto particular não tem acordo empresarial: estado `Personal`. Contexto empresarial com valores aceitos: `Known`; sem versão/sem valores: `Unknown`, sem inferir zeros. Marcações anteriores à migration não recebem backfill fictício: consulta retorna `LegacyUnknown`. Conclusão, falta, cancelamento e remarcação mantêm a captura original. A captura não gera receita/comissão por falta/cancelamento nem confirmação de pagamento.

Transferência conserva a origem histórica; profissional atual diferente do capturado ou qualquer transferência de profissional já aceita no histórico retorna `attributionNeedsReview:true`, inclusive ida e volta A→B→A. Igualdade atual de IDs não autoriza acerto nem herança de uma nova raiz. Não atribuir condições do profissional anterior ao destino nem recalcular silenciosamente. F1/acertos desse caso dependem do contrato consumidor de transferência antes de lançamento; esta fatia não resolve essa política por inferência. M2/M3, fechamento/reabertura e inventários/exportação/retenção mantêm seus contratos próprios.

Consulta estreita implementada: `GET /api/v2/financeiro/atendimentos/{bookingId}/snapshot`. Somente titular particular, proprietário empresarial atual, profissional original da captura (histórico mínimo próprio) ou permissão exata `FinanceiroDashboardLer` atualmente delegada. Snapshot readonly consistente e revalidação final da credencial/propriedade/permissão atuais antes de entregar valores; permissão de agenda ou exportação não substitui essa autorização. Não colocar aluguel/comissão no DTO geral da agenda, acessível por `AgendaGerir`. Resposta no-store, sem contato/cliente/horários alheios; direitos não substituem autorização. Consulta e histórico autorizados permanecem após fim do ciclo/vínculo. Conta/credencial revogada não conserva acesso por inferência.

### Matriz da consulta financeira

| Identidade ou grant atual                                                                  | Captura particular  | Captura empresarial                            |
| ------------------------------------------------------------------------------------------ | ------------------- | ---------------------------------------------- |
| Titular particular                                                                         | Própria             | Não concede acesso                             |
| Proprietário atual da empresa                                                              | Não concede acesso  | Própria empresa                                |
| Profissional original capturado                                                            | Não concede acesso  | Histórico mínimo próprio, inclusive após saída |
| Vínculo ativo com `FinanceiroDashboardLer` permitido                                       | Não concede acesso  | Empresa do grant                               |
| `AgendaCompletaLer`, `AgendaGerir`, `ClientesGerir`, `EspacosGerir`, `CatalogoGerir`       | Não concedem acesso | Não concedem acesso                            |
| `FinanceiroPagamentosConfirmar`, `FinanceiroDespesasGerir`, `FinanceiroRelatoriosExportar` | Não concedem acesso | Não concedem acesso                            |

Grants são independentes; papel Atendente padrão contém somente agenda/clientes, sem leitura financeira. `LegacyUnknown` exige titular particular, proprietário atual, profissional atual do atendimento ou grant ativo de leitura financeira; profissional atual serve apenas para autorização, nunca preenche o original desconhecido. Conta, sessão e credencial devem continuar válidas em todos os casos. A leitura verifica referências/contexto/versão copiada, preço e proveniência pelas propostas aceitas; inconsistência ou cadeia ambígua responde 409 sem valores.

## Inventário e consumidores

Fundação consumida v0.2 em `468651a`: `SubscriptionPaidCycles`, `FinancialTermsVersions`, `FinancialTermsNotices`. Esta fatia implementa campos monetários na versão e coleção `BookingFinancialSnapshots` referenciando atendimento, contexto, profissional, raiz/versão e autoria da captura. FKs Restrict; valores imutáveis na aplicação; migration aditiva local com Down protegido. Inventário reconciliado com `FinancialTermsVersion`, `BookingFinancialSnapshot` e a migration `20261005220758_AddMonetaryTermsAndBookingFinancialSnapshots`: seis campos monetários na versão, tabela de capturas com oito FKs Restrict e cinco CHECKs, além do CHECK monetário da versão. Nenhuma coleção de recebimentos/despesas/devoluções/acertos criada.

Agenda v0.1 e privacidade v1 consumidos na main `3278a45`: G2.2 e inventários são readonly; confirmação persistente/transferência/destruição não integradas. Exportação pessoal schema 2 e auditoria do proprietário preservadas. Exportação financeira é recorte futuro, sem correção solicitada no P2. Dívida permanece `Unknown`, nunca zero ou elegibilidade destrutiva.

## Critérios de entrega

- PostgreSQL real: precisão/pares completos, isolamento e papéis atuais, raiz/reingresso, aceite concorrente e integridade de versão/aviso/auditoria.
- Captura real em marcação simples/séries; versões por data, preço exato, Unknown/legado sem backfill, alteração posterior/conclusão/remarcação sem reescrita; atribuição de transferência explicitamente pendente.
- Consulta estreita não concede valores por permissão de agenda e conserva histórico próprio mínimo; dados empresariais gerais não se abrem após saída.
- UI/API reais em desktop/celular: comparar proposta e aceitar, mostrar valores/periodicidade/base e cortes pendentes, capturas distintas antes/depois de nova versão, estados desconhecidos/erros e recusa histórica preservada.
- Restore preenchido e inventário idêntico, modelo EF sem drift, builds/formatação e regressões proporcionais. Revisão independente antes da publicação da fatia.

F1 recebimento integral após conclusão, correção auditada/devolução real e F2 despesa única serão entregas seguintes separadas. Recorrência/acertos aguardam cortes; relatórios/cobrança/exportação financeira, IA real, e-mail externo e QA global permanecem fora desta fatia.

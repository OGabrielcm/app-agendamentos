# M3 — ausências do profissional no acordo empresarial

Contrato **v0.1 proposto para revisão**, Dev #01, 07/10/2026, America/Fortaleza. Documento preparado após publicar a prévia funcional M2 na [PR #49](https://github.com/OGabrielcm/app-agendamentos/pull/49), fonte `682b6a1f3bdd16ed0d349ac1e7ee69643bfeed3b`, e consultar geral/reviews/linhas/CI. **M3 não está implementado**: nenhuma rota, entidade, bloqueio, proposta, decisão, aviso ou migration de ausência é entregue aqui.

## Fonte e dependências

Main efetiva consultada: `f56c94dafd2b0c6ad6466cf32d6d6f5c2df5e8b8`, com #42/#44 integradas. [Fundação financeira](../contratos/financeiro/contrato-paralelo-financeiro-planos-2026-10-05.md) e [termos monetários/capturas](../contratos/financeiro/contrato-termos-monetarios-snapshot-2026-10-05.md) são consumíveis nessa main; referências antigas de MERGE HOLD nesses documentos conservam sua data. Integração não comprova produção/schema.

Regras normativas: [§4.1 e §17.4](../produto/regras-negocio-v2.md#41-ausência-e-fechamento) e [plano M3](../planejamento/plano-rodada-noturna-2026-10-01.md#m---mudanças-ausência-e-fechamento). [M2 v0.1](../contratos/agenda/contrato-m2-excecao-pontual-2026-10-07.md) é readonly e permanece fora da main enquanto #49 está em revisão. A primeira consulta M3 pode ser independente da escrita M2; não consumir sua branch como representação durável de proposta/reserva. Escrita futura deverá compor a proteção de criação/aceite M2 quando efetivamente integrada e revisada, além das reservas/séries/propostas já existentes.

## Regras aprovadas que devem ser preservadas

- Reserva do espaço não exige presença, salvo condição expressa do acordo. Condição aceita que dispensa aprovação permite ao profissional bloquear novos atendimentos; empresa é avisada e compromissos existentes precisam ser resolvidos.
- Ausência não libera cadeira, não permite empréstimo do espaço e não apaga/modifica os períodos recorrentes contratados.
- Ausência voluntária não suspende aluguel. Ajuste financeiro exige acordo explícito das partes, válido dali em diante; ausência não cria desconto, despesa, recebimento ou cálculo automático.
- Reservas e suas capturas históricas permanecem; remarcação/transferência continua exigindo a proposta e o aceite do cliente previstos no fluxo vigente. Não cancelar, concluir ou mover confirmados automaticamente.
- Quando a condição exige aprovação, o fluxo/decisor/aceite deve estar explicitamente definido antes da escrita. Duplo aceite de M2 não define automaticamente a aprovação de ausência.

## Primeira fatia proposta: prévia de uma data, somente leitura

Consultar uma data permite verificar a condição efetiva e inventariar o impacto sem decidir o formato durável da ausência. O recorte de uma data limita essa primeira consulta, sem restringir por regra nova a duração de ausências futuras.

Entrada proposta: empresa, vínculo profissional atual e `date=YYYY-MM-DD`, com o fuso vigente da agenda empresarial, obtido de `AgendaClock`/`Agenda:TimeZoneId` (configuração integrada, sem adicionar campo de fuso por empresa). Data obrigatória, atual/futura, sem prazo arbitrário de antecedência. A proposta não implementa ausência retroativa; inventário histórico/resolução já existente permanece próprio. Se uma escrita futura aceitar o dia corrente, deverá definir o tratamento do horário já iniciado antes de implementar.

Endpoint **planejado, inexistente nesta entrega**: `GET /api/v2/empresas/{companyId}/vinculos/{membershipId}/ausencias/previa?date=YYYY-MM-DD`. Sem token de confirmação, fingerprint de escrita ou botão de efetivar. Cache `no-store`, snapshot PostgreSQL readonly e verificação posterior em contexto novo de credencial/autoridade/acordo/condição/fatos, nos moldes de consultas existentes. Não executar expiração, jobs, auditoria ou avisos durante a leitura.

Matriz mínima proposta para revisão, sem criar concessão nova:

| Ator atual                                                                         | Consulta proposta                                                        | Escrita nesta entrega |
| ---------------------------------------------------------------------------------- | ------------------------------------------------------------------------ | --------------------- |
| Profissional ativo desse vínculo                                                   | Sua condição e compromissos empresariais acessíveis                      | Nenhuma               |
| Proprietário atual da empresa                                                      | Condição e impacto nessa empresa                                         | Nenhuma               |
| AgendaGerir, atendente, CatalogoGerir ou função financeira isolada                 | Sem concessão por inferência; eventual delegação exige contrato revisado | Nenhuma               |
| Profissional de outro vínculo/empresa, ex-proprietário ou ator com acesso revogado | Negada                                                                   | Nenhuma               |

Ser dono não equivale a declarar a ausência de outra pessoa. A regra aprovada de bloqueio sem aprovação pertence ao próprio profissional; iniciadores empresariais e delegação futura precisam de revisão específica. Histórico de vínculos/financeiro não restaura autorização operacional atual. Direitos de plano e permissões têm verificações distintas: consulta de compromissos existentes não é concessão de operação nova nem de relatório pago; efeitos de bloqueio/resolução sob direito inativo devem ser explicitados no contrato de escrita.

## Seleção temporal da condição

Resolver vínculo profissional ativo, convite aceito atual e **raiz atual do acordo**. Saída aprovada é impedimento `SAIDA_APROVADA` de elegibilidade na data de saída ou depois; enquanto o vínculo/autoridade atual permitir a consulta, conservar o inventário autorizado dos compromissos ainda pendentes nessa data. Não recusar todo o inventário por um bloqueio de operação nova. Vínculo encerrado não recupera acesso operacional por esse mecanismo; histórico/resolução seguem seus contratos próprios. Alteração semanal conserva a raiz conforme a fundação; saída/reingresso não herda condição de raiz antiga. Proposta de condição pendente/recusada não é versão aceita.

Usar o resolvedor integrado de termos: versão `Accepted` da mesma raiz/vínculo com `EffectiveFrom <= date`, maior vigência e ordem versionada. A data relevante para a condição é a data da ausência consultada. Não usar versão atualmente vigente no relógio, nem a captura financeira de uma reserva como autorização geral de ausência. Preço e versão financeira capturados nas reservas continuam intactos.

| Situação resolvida                                        | `absenceConditionState` proposto | `requiresApproval` proposto | Interpretação                                                              |
| --------------------------------------------------------- | -------------------------------- | --------------------------- | -------------------------------------------------------------------------- |
| Versão aceita efetiva com `RequiresAbsenceApproval=false` | `Known`                          | `false`                     | Dispensa conhecida; não cria bloqueio nesta prévia                         |
| Versão aceita efetiva com `RequiresAbsenceApproval=true`  | `Known`                          | `true`                      | Aprovação necessária; fluxo futuro ainda precisa de contrato               |
| Nenhuma versão aceita efetiva na raiz/data                | `Unknown`                        | `null`                      | Não presumir dispensa, exigência já acordada, dívida zero ou elegibilidade |

**Known da condição de ausência é independente de Known monetário.** Uma versão legada aceita com `Currency=null` ainda tem `RequiresAbsenceApproval` explícito e pode fornecer condição conhecida; valores monetários desconhecidos não apagam esse fato. Versão monetária aceita da mesma raiz também fornece a condição. Ausência de versão permanece desconhecida. Se ausência abranger várias datas, resolver cada data e segmentar mudanças de vigência; não copiar a condição do primeiro dia para todo o intervalo.

DTO mínimo proposto: versão do contrato, empresa/vínculo/profissional, data/fuso/instante UTC, convite atual/raiz e períodos contratados relevantes, estado/boolean nullable da condição, impedimentos e reservas/propostas afetadas acessíveis. Referência da versão que fundamenta a condição serve à revalidação técnica de atores autorizados; não expor valores monetários, contatos/tokens de cliente, dados particulares ou de outra empresa. Não abrir a API financeira geral por permissão de agenda.

Para compromissos empresariais existentes, conservar IDs contextuais, estado, intervalo e nome/preço/duração **capturados**, índices de série e identificação de propostas vigentes. Exibir reservas da data ainda pendentes mesmo se já iniciadas, sem assumir conclusão pelo relógio. Propostas com destino nessa data e original em outra precisam ser listadas separadamente; o original não é automaticamente afetado por cancelamento. Quantidades completas, ordenação estável e nenhuma truncagem silenciosa.

Fatos de agenda particular/outra empresa não são inventário acessível empresarial. A prévia de ausência não libera período empresarial para marcação particular, não cancela compromisso externo e não demonstra disponibilidade global por ausência de reservas locais.

Respostas propostas: 400 para entrada inválida; 404 para contexto/vínculo sem autorização atual; 409 para raiz/fatos alterados durante a consulta ou referência inconsistente. Condição desconhecida retorna inventário autorizado com impedimento explícito e `requiresApproval=null`, sem converter desconhecido em dispensa. Nenhuma resposta significa bloqueio efetivado.

## Antes de representar ou escrever ausência

Estados e transições abaixo são **questões de contrato**, não implementação autorizada por este documento:

1. Representação durável do período/data e escopo do bloqueio; relação com vínculo/raiz/versão da condição, autoria, histórico e revisão concorrente. Não usar um cancelamento de reserva como ausência.
2. Quando aprovação é exigida: iniciador/decisor atual, consentimento explícito, validade da pendência, recusa, desistência/revogação e fatos alterados. Não importar as 24h de propostas de reserva ou os dois aceites de M2.
3. Efeito temporal exato: início/fim, hoje/horário iniciado, término/reversão e eventual mudança de condição aceita antes da efetivação. Não inventar prazo nem apagar ausência histórica.
4. Resolução de reservas/séries/propostas e eventual pendência M2: bloquear novas operações somente no escopo aprovado, preservar original/capturas e conduzir cliente pelo fluxo vigente. Não invalidar/cancelar em massa por inferência.
5. Transação e concorrência entre ausência, nova reserva, série, proposta/aceite, saída, mudança de raiz e revisão de condição. Leitura readonly/revalidação não substitui trava/integridade na escrita; nenhum caminho pode criar reserva dentro do bloqueio efetivo na disputa.

Ao implementar uma transição aprovada, revalidar ator/sessão, autoridade, profissional/espaço/acordo/data, condição aceita, direitos aplicáveis e fatos na mesma fronteira transacional. Perda de vínculo/papel ou troca de raiz invalida a autoridade antiga; não reaproveitar consentimento histórico. Definir uma identidade da operação para idempotência e impossibilidade de dupla decisão, sem criar essa infraestrutura nesta fatia documental.

Aviso empresarial, histórico e produção futura de auditoria temporal serão atômicos com a transição que os exige. O contrato do Dev #03 deverá receber associação à empresa/vínculo/raiz válida no instante do evento e referências mínimas à operação, sem gerar evento de escrita pela simples prévia ou copiar ramo não revisado. Condições e referências financeiras reais permanecem preservadas, sem recálculo ou novos lançamentos.

## Critérios de implementação futura

- PostgreSQL real: isolamento entre empresas/particular, próprio profissional/dono atual, negativa a grants genéricos/históricos, revogação durante leitura e troca de raiz/saída aprovada.
- Condição por data: true/false conhecidos, nenhuma versão, só proposta pendente, versão legada com monetário Unknown mas ausência Known, virada de vigência e múltiplas datas sem herança indevida.
- Inventário de reservas/séries/propostas completo; nomes/preço/duração/versionamento capturados preservados após alteração/inativação do catálogo ou nova versão financeira; referências financeiras não reescritas.
- Comparação completa das tabelas de domínio e EF antes/depois da consulta; transação readonly real e nenhuma emissão de avisos/auditoria/jobs. UI desktop/celular com API real e descarte de resposta obsoleta por data/contexto/vínculo/sessão.
- Escrita somente após contrato/decisões: aprovação quando exigida, bloqueio sem aprovação quando conhecido dispensado, concorrência/rollback/idempotência, avisos locais e resolução explícita sem liberar espaço/suspender aluguel/alterar confirmados silenciosamente.

## Ponto de retomada e composição

Próximo passo independente: revisar este contrato e implementar a prévia M3 estreita em fatia própria, após fetch da main efetiva e consulta das revisões/dependências; não escrever ausência, proposta ou decisão antes da representação e dos contratos acima. Verificar estado de #49 antes de consumir qualquer código M2. Nenhuma migration é necessária para este documento; eventual migration aditiva será somente local e própria da futura escrita autorizada.

[Entrega M2 e evidências](../evidencias/entrega-m2-excecao-pontual-2026-10-07.md) registra SHAs, gates e limites. G2.2 segue readonly; G3 inteiro não é declarado concluído. [M4](../contratos/agenda/plano-m4-fechamento-data-2026-10-01.md#decisões-e-contratos-antes-da-escrita) conserva suas quatro decisões de hoje/passado, representação de remarcação após cancelamento, resolução de pendência urgente e proposta entrando na data. IA real, e-mail externo, QA global e produção ficam no fechamento coordenado. Merge/fechamento da PR são do orquestrador; comentários não acordam um chat inativo.

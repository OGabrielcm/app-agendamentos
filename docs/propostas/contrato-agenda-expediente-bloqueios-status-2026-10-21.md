# Agenda do profissional — expediente, bloqueios, status e observação — proposta v1.0

21/10/2026. Maturidade: **proposta para revisão do Codex**, com implementação na mesma PR. Base: branch da PR do Financeiro (`2e852d4`). Segue o [ADR-79](../../ADR.md#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge) (só profissional autônomo; concorrência exige contrato e revisão Codex) e o [protótipo da Agenda](https://claude.ai/artifact/WpR3ebvKMestikZFR1tfNZ). Não muda o contrato do F1 nem o fluxo de proposta de remarcação.

## Decisões de Gabriel consumidas — 21/10/2026

1. Expediente por dia da semana em Minha conta, com valor padrão seg–sáb 09:00–19:00 e domingo fechado. O profissional muda quando quiser.
2. Até 2 intervalos por dia. O padrão tem só 1 intervalo; o profissional adiciona o 2º se quiser.
3. Mudar o expediente não move nem cancela atendimentos. Atendimento fora do novo horário continua na agenda com aviso.
4. Fora do expediente a tela só avisa; o servidor não recusa.
5. Confirmado e Em atendimento não viram status novos: são datas no atendimento `Agendado`.
6. Remarcar continua sendo proposta com aceite do cliente (ADR-79).
7. Bloqueio: dia, início, fim e motivo; não sobrepõe atendimento, proposta pendente nem outro bloqueio.
8. Não existe página pública de agendamento. O conflito no servidor protege as sessões do profissional e o aceite de proposta pelo cliente.

## 1. Expediente

Tabela `HorariosAtendimento`: `UserId` (FK Restrict), `DayOfWeek` (0 = domingo a 6), `Position` (1 ou 2), `StartTime`, `EndTime`. Chave `(UserId, DayOfWeek, Position)`. Checks: dia 0–6, posição 1–2, `StartTime < EndTime`.

`ConfiguracoesAgendaParticular` ganha `WorkingHoursSavedAtUtc` (anulável). Nulo significa "nunca salvou": a API devolve o padrão. Depois de salvo, dia sem linha é dia fechado.

- `GET /api/v2/particular/horario-atendimento` → `{configured, days: [{dayOfWeek, intervals: [{startTime, endTime}]}]}`, sempre com os 7 dias.
- `PUT` com `{days}`: cada dia aparece no máximo uma vez; 0 a 2 intervalos; horários múltiplos de 15 minutos; início antes do fim; o 2º intervalo começa no fim do 1º ou depois. Fora disso responde 400. Substitui todas as linhas do titular na mesma transação e grava `WorkingHoursSavedAtUtc`.
- Sem auditoria global, como a chave Pix.
- O expediente não é usado em nenhuma regra do servidor nesta versão. A tela usa para hachura, horários livres, ocupação e avisos.

## 2. Bloqueio

Tabela `BloqueiosHorario`: `Id`, `OwnerId` (FK Restrict), `Date`, `StartTime`, `EndTime`, `StartsAtUtc`, `EndsAtUtc`, `TimeRange` (`tstzrange` calculado), `Reason` varchar(60), `CreatedAtUtc`.

- Checks: período válido no mesmo dia; motivo de 1 a 60 caracteres sem espaço nas pontas.
- Exclusão `excl_bloqueio_dono`: `EXCLUDE USING gist ("OwnerId" WITH =, "TimeRange" WITH &&)`.
- `GET /api/v2/particular/bloqueios?from&to` (até 31 dias), `POST` com `{date, startTime, endTime, reason}`, `DELETE /{id}`.
- Criar exige início no futuro (`HORARIO_INVALIDO`, mesmo validador do atendimento). Remover funciona em qualquer data.
- Bloqueio sobre atendimento não cancelado do profissional responde 409 `HORARIO_OCUPADO`. Sobre proposta pendente responde 409 `HORARIO_EM_PROPOSTA`. Sobre outro bloqueio responde 409 `HORARIO_BLOQUEADO`.
- Bloqueio não conta no limite do plano gratuito.
- Auditoria do titular: `BloqueioHorario.Criado` e `BloqueioHorario.Removido`, fora da lista exibida na auditoria particular (sem mudar aquele contrato).

## 3. Conflito no servidor

| Caso | Proteção |
| --- | --- |
| atendimento × atendimento | já existe (`excl_v2_profissional`) |
| atendimento × proposta pendente | já existe (`BookingProposalHoldPolicy`) |
| bloqueio × bloqueio | nova `excl_bloqueio_dono` |
| atendimento × bloqueio | conferência nas duas pontas, em transação `Serializable` |

`BookingProposalHoldPolicy.EnsureAvailableAsync` passa a recusar com 409 `HORARIO_BLOQUEADO` quando o contexto é particular (`companyId` nulo) e há bloqueio do profissional no intervalo. Essa conferência cobre os quatro caminhos que gravam horário particular: criar atendimento, criar série, criar proposta e aceitar proposta. A prévia de série também mostra `HORARIO_BLOQUEADO` na ocorrência.

**Variação da proposta aprovada:** a proposta citava trava consultiva por profissional. Todos os caminhos acima e a criação de bloqueio já rodam em `Serializable`; o PostgreSQL detecta a gravação cruzada entre as duas tabelas e aborta uma das transações (40001), que a API devolve como 409 `CONCORRENCIA_REPETIR`. A trava extra não acrescenta proteção. Um teste com PostgreSQL real dispara as duas gravações ao mesmo tempo e exige que só uma fique.

Atendimentos de empresa não conferem o bloqueio pessoal (empresa congelada no ADR-79).

## 4. Status do atendimento

`AgendamentosContextuais` ganha `ConfirmedAtUtc`, `ArrivedAtUtc` (anuláveis, tokens de concorrência) e `Note` varchar(500). O enum `ContextBookingStatus` não muda.

| Na tela | No banco |
| --- | --- |
| Agendado | `Agendado`, sem as datas novas |
| Confirmado | `Agendado` + `ConfirmedAtUtc` |
| Em atendimento | `Agendado` + `ArrivedAtUtc` |
| Finalizado | `Concluido` (o mesmo do F1 e do Financeiro) |
| Não compareceu | `NaoCompareceu` |
| Cancelado | `Cancelado`; sai da agenda |

- `PUT /api/v2/particular/agendamentos/{id}/confirmar`: exige `Agendado` sem chegada. Repetir não muda nada.
- `PUT .../{id}/chegou`: exige `Agendado` e data do atendimento igual a hoje no fuso da agenda (`CHEGADA_FORA_DO_DIA`). Repetir não muda nada.
- `PUT .../{id}/concluir` passa a aceitar também atendimento futuro quando o cliente já chegou. Sem chegada, continua `ATENDIMENTO_FUTURO`.
- `PUT .../{id}/nao-compareceu` com chegada registrada responde 409 `TRANSICAO_INVALIDA`.
- Aceitar proposta de remarcação limpa `ConfirmedAtUtc` e `ArrivedAtUtc`.
- Auditoria: `AgendamentoContextual.Confirmado` e `AgendamentoContextual.ClienteChegou`, fora da lista da auditoria particular.
- Nenhum aviso ao cliente nesta versão. A interface marca o ponto de integração do WhatsApp sem enviar.

`CreateContextBookingInput` ganha `note` opcional (até 500, espaços nas pontas removidos, vazio vira nulo). `ContextBookingDto` acrescenta `note`, `confirmedAtUtc` e `arrivedAtUtc`.

## 5. Migration

Aditiva: 2 tabelas, 3 colunas anuláveis no atendimento e 1 na configuração. Nenhuma linha é reescrita. O `Down` é recusado quando houver expediente salvo, bloqueio, observação, confirmação ou chegada.

## 6. Interface (PR própria, Claude)

Agenda do modo profissional conforme o protótipo: visões Dia (grade e lista lado a lado), Semana (seg–sáb) e Mês (quantidade, ocupação, 3 primeiros horários); no celular, faixa de dias e Lista | Grade | Mês. Novo agendamento com avisos antes de salvar; detalhe com ações por status; Remarcar abre a proposta existente; Registrar pagamento abre o painel do Financeiro; Bloquear horário. Painel Horário de atendimento em Minha conta.

## 7. Critérios de aceite

1. PostgreSQL real: expediente padrão sem configuração; gravação substitui as linhas; 3 intervalos, sobreposição, horário fora de 15 minutos ou fim antes do início respondem 400.
2. Bloqueio: cria, lista e remove; passado responde 400; sobre atendimento, proposta pendente ou outro bloqueio responde 409; outro usuário não vê nem remove.
3. Atendimento sobre bloqueio responde 409 `HORARIO_BLOQUEADO` ao criar, na série, ao criar proposta e ao aceitar proposta.
4. Corrida real entre criar atendimento e criar bloqueio no mesmo horário: só um grava.
5. Confirmar e chegou gravam as datas; chegou fora do dia responde 409; concluir antes do início funciona após a chegada; não compareceu após a chegada responde 409; aceite de proposta limpa as datas.
6. A migration é aditiva e o `Down` é recusado com dados novos.
7. A interface com a flag desligada não muda; as jornadas com mocks continuam passando.

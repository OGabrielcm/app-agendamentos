# Recorte v2: criação de série na agenda da empresa

Atualização G3 de 05/10/2026: o gerador da interface exige quantidade **inteira de 2 a 120** e bloqueia frações sem arredondar; a API preserva a lista explícita de 1–120 ocorrências escolhidas e o aceite de redução. [Contrato desta fatia](contrato-agenda-g3-series-2026-10-05.md), em revisão, sem publicação.

Atualização local de 01/10/2026: [G1.1](../../evidencias/entrega-cancelamento-series.md) cancela este e próximos com gestão por ocorrência e confirmação atômica; transferência sem permissão recusa todo o lote antes de mostrar dados. Sem schema/publicação; edição futura aberta. Limites seguintes históricos; [API atual](../api.md).


Estado: implementação em branch empilhada para revisão. Não houve publicação nem alteração adicional do banco; usa os campos de série introduzidos no recorte particular.

## Fluxo

No formulário da empresa, a pessoa escolhe cliente, serviço, profissional e cadeira ou sala, além da primeira data e do horário. A mesma geração de datas da agenda particular oferece semanal, vários dias por semana, duas semanas no mesmo dia, quinze dias corridos e mensal. Uma opção explícita decide o que fazer no mês sem o dia escolhido. A interface exibe todas as ocorrências, permite ajustar data ou horário, retirar uma ocorrência ou adicionar outra e mostra o término calculado. Se confirmar menos atendimentos que pediu, precisa aceitar a quantidade reduzida.

`POST /api/v2/empresas/{id}/agendamentos/serie/previa` recebe `{customerId,serviceId,professionalId,spaceId,occurrences:[{date,startTime,confirmSimultaneous}]}` com 1–120 ocorrências escolhidas. Cada linha informa disponibilidade ou motivo do conflito. O servidor confere assinatura, identidade, permissão de agenda, vínculo profissional ativo, catálogo e cliente da empresa, espaço ativo e período contratado aceito **para cada data**. Também confere a ocupação global do profissional, a cadeira da empresa e a agenda do cliente naquela empresa. A consulta não expõe compromissos particulares ou de outra empresa e não reserva horários.

Se o cliente já tiver outro atendimento no mesmo horário, a ocorrência só fica disponível quando a empresa permite a exceção e o operador a confirma especificamente para aquela data. Isso não libera colisão de profissional ou espaço. A confirmação fica registrada no atendimento e na auditoria.

`POST /api/v2/empresas/{id}/agendamentos/serie` revalida a lista completa em transação serializável. Se alguma data não estiver válida, devolve 409 `SERIE_REVISAR` sem criar parte da série; conflitos de concorrência também retornam 409. Quando todas passam, grava os atendimentos com `SeriesId` comum e `SeriesIndex` sequencial e responde 201 com `{seriesId,bookings}`. Cada atendimento mantém preço, duração, estado e cancelamento próprios. O frontend exige nova prévia após alteração ou conflito e não repete uma escrita de resultado incerto sem conferência da agenda.

## Limites e verificação

A primeira data precisa permitir a escolha inicial do profissional e do espaço. Datas seguintes podem ter outros dias da semana, mas somente entram quando o acordo aceito cobre o mesmo espaço no horário proposto. O recorte não cria exceção fora do acordo, não altera o vínculo e não envia e-mail ao cliente. Edição ou cancelamento de “este e os próximos”, confirmação inicial agregada e lembretes individuais dependem dos próximos recortes. A agenda do MVP continua sem reconciliação com a agenda v2.

Testes HTTP/PostgreSQL cobrem autorização, conflito por ocorrência sem escrita parcial, associação estável da série, data fora do acordo e confirmação da simultaneidade apenas na ocorrência afetada. Navegação automatizada cobre a prévia, ajuste de horário, revalidação após conflito tardio e confirmação. O gate da CI executa compilação, formatação, testes e interface.

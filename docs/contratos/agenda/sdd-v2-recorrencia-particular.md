# Recorte v2: criação de série na agenda particular

Atualização G3 de 05/10/2026: o gerador da interface exige quantidade **inteira de 2 a 120** e bloqueia frações sem arredondar; a API preserva a lista explícita de 1–120 ocorrências escolhidas e o aceite de redução. [Contrato desta fatia](contrato-agenda-g3-series-2026-10-05.md), em revisão, sem publicação.

Atualização local de 01/10/2026: [G1.1](../../evidencias/entrega-cancelamento-series.md) acrescenta cancelamento de este e próximos com prévia/confirmação atômica e sem migration. Edição/propostas futuras ainda abertas. Os limites seguintes registram o recorte original; [API atual](../api.md) inclui seus sucessores.


Estado: implementação em branch empilhada para revisão. Não houve publicação nem migração da base publicada.

## Fluxo

No formulário particular, a pessoa escolhe o primeiro dia, o horário, a quantidade e uma frequência: semanal; vários dias por semana; a cada duas semanas no mesmo dia; a cada quinze dias corridos; ou mensal. No mês sem o dia escolhido, ela decide entre usar o último dia e pular o mês. O navegador monta as datas para **revisão**, mostra o término, permite alterar dia/hora de uma ocorrência, retirá-la ou adicionar outra data. Quando confirma menos ocorrências que a quantidade inicial, exige aceite explícito dessa redução.

`POST /api/v2/particular/agendamentos/serie/previa` recebe cliente, serviço e uma lista **explícita** de 1 a 120 ocorrências `{date,startTime}`. Retorna cada ocorrência com posição, fim calculado e problema identificado, se houver. A consulta verifica identidade, titularidade e atividade do catálogo, horário futuro no fuso da agenda, períodos empresariais contratados, colisões do profissional nos contextos v2 e cota particular de 30 por mês. A resposta não revela de qual empresa veio uma indisponibilidade. A prévia não reserva horários nem altera dados.

`POST /api/v2/particular/agendamentos/serie` recebe a mesma lista escolhida. Em transação serializável, repete a validação e grava **todas ou nenhuma**. Se um conflito aparecer entre a prévia e a confirmação, devolve 409 `SERIE_REVISAR`, `HORARIO_INDISPONIVEL` ou `CONCORRENCIA_REPETIR`; a interface pede nova conferência, sem salvar parcialmente. Cada atendimento conserva seu próprio preço/duração, estado e transições. As linhas recebem `SeriesId` compartilhado e `SeriesIndex` para permitir operação sobre a sequência em recorte posterior. A migração `AddBookingSeries` acrescenta apenas colunas opcionais, restrição de integridade e índice único filtrado; reservas antigas permanecem sem série.

## Limites deste recorte

A criação de série empresarial, a edição/cancelamento de “este e os próximos”, o e-mail inicial agregado e lembretes individuais seguem para recortes posteriores. Atendimentos da série já podem ser consultados e transicionados individualmente pelas rotas existentes. A interface informa que a comunicação automática ao cliente ainda não está ativa. A agenda legada não participa da prévia: contas com `PrestadorId` antigo continuam impedidas de criar atendimento particular v2 até reconciliação. Nenhuma migração é aplicada à base publicada por esta branch.

## Verificação

Testes HTTP/PostgreSQL devem provar prévia sem escrita, conflito em uma data sem criação parcial, associação estável da série, cota mensal, bloqueio de período empresarial e duas criações concorrentes disputando as mesmas datas. Navegação automatizada verifica geração de quinze dias corridos e de mês sem dia 31, revisão de conflito e confirmação da lista ajustada. Build, formatação, modelo EF e aplicação da migração em PostgreSQL ficam no gate da CI.

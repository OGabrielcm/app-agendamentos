Fonte histórica: [a92f7ff / docs/agendamentos.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/docs/agendamentos.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# Agendamentos — operação histórica da API v1

As rotas e entidades deste documento foram retiradas do código ativo no corte v2 autorizado em 28/09/2026. Ver [contrato HTTP atual](../../contratos/api.md) e [blueprint](../transicao-v1-v2/blueprint-cutover-v2.md). Os passos abaixo são registro da implementação antiga.

A API oferece consulta de horários, criação, consulta de detalhe, cancelamento, reagendamento e conclusão. Não há interface visual nesta fase. Autenticação e contas: [../../contratos/auth.md](../../contratos/auth.md); DTOs completos: [../../contratos/api.md](../../contratos/api.md).

## Antes de agendar

Aplicar as migrations com o procedimento do README. A migration PreventBookingOverlap adiciona a coluna calculada FaixaHorario e as duas constraints GiST. Se um banco anterior já contiver sobreposições, a migration falha; não cancela nem apaga registros automaticamente. Revisar os conflitos antes de repetir.

Atendente precisa estar autenticado. Cadastre cliente e serviço ativos e, se exigido, um prestador ativo. Configure a janela do serviço no dia da semana desejado. O fuso é o configurado para a unidade; o navegador não decide a validade dos horários.

## Fluxo mínimo

1. Consultar `GET /api/servicos/{id}/horarios-disponiveis?data=YYYY-MM-DD&prestadorId=UUID`. Omitir prestadorId para serviço sem profissional; fornecê-lo quando obrigatório.
2. A resposta contém `fusoHorario` e `horarios`, cada um com `horaInicio`/`horaFim`. Serviço inativo, dia sem janela ativa ou ausência de horários resulta em lista vazia; parâmetros inválidos geram erro.
3. Criar em `POST /api/agendamentos` com clienteId, servicoId, prestadorId quando exigido, data e horaInicio. Não enviar horaFim, status ou ID. O término é calculado pelo servidor.
4. Sucesso: 201 com DTO e Location para GET do detalhe. Conflito: 409 HORARIO_INDISPONIVEL; atualizar a lista antes de escolher novamente.

A grade começa na abertura e avança pela duração do serviço. O início precisa estar no futuro, o término no mesmo dia e dentro da janela. Endpoints locais ambíguos/inexistentes por mudança de fuso/horário de verão são recusados. Horários de entrada usam HH:mm.

## Cancelar e reagendar

`PUT /api/agendamentos/{id}/cancelar`, sem body, cancela e libera o intervalo. Repetir cancelamento não tem novo efeito. Concluídos não podem ser cancelados.

Para reagendar, consultar os horários com `reagendamentoDe=ID_ORIGINAL`: o cálculo ignora somente essa reserva Agendado do mesmo serviço. Essa consulta não autoriza POST a ignorar conflitos.

`PUT /api/agendamentos/{id}/reagendar` recebe data, horaInicio e prestadorId quando exigido. Cliente e serviço permanecem os originais. A resposta contém `agendamentoOriginalId` e `novoAgendamento`, com outro ID. O original é cancelado e a substituta criada na mesma transação. Inclusive reutilizar o próprio intervalo é permitido; falha em qualquer ponto restaura o original. Repetir sobre original já cancelado retorna 409, sem criar outra reserva.

Quando o resultado de uma chamada ficou desconhecido por falha de rede, consultar a agenda antes de repetir uma criação/reagendamento; não há chave de idempotência de requisição neste MVP.

## Concluir

`PUT /api/agendamentos/{id}/concluir`, sem body, é exclusivo do atendente e só é aceito depois do horário final (no instante exato do fim ainda é recusado). Não há conclusão automática. Concluídos não cancelam/reagendam; repetir a conclusão mantém o estado. Cancelados não podem ser concluídos.

## Concorrência

- Mesmo prestador: intervalos sobrepostos são proibidos, mesmo em serviços diferentes.
- Sem prestador: todos os serviços compartilham a mesma capacidade global.
- Profissionais diferentes podem coincidir; o grupo sem prestador não bloqueia os grupos com profissional.
- Intervalos adjacentes são permitidos: um termina exatamente quando o próximo começa.
- A constraint continua protegendo o banco quando duas pré-checagens passam simultaneamente. Somente as constraints conhecidas são traduzidas para HORARIO_INDISPONIVEL.
- Criar, cancelar, reagendar, concluir e alterar cadastros/disponibilidade usam a unidade transacional. Mudança de configuração versus criação precisa respeitar uma ordem válida: rejeitar a operação incompatível ou, no caso de disponibilidade, cancelar os futuros afetados.

O flush intermediário do reagendamento libera o intervalo original dentro da transação, sem commit. Testes injetam falha após esse flush e verificam que a reserva original é restaurada. A repetição de serialização reexecuta todas as leituras e escritas em contexto novo.

## Verificação

Testes de banco inserem SQL diretamente e conferem 23P01, limites adjacentes, independência dos grupos e reversão/reaplicação da nova migration. Testes HTTP usam barreiras antes da gravação para provar disputa real e controlar ambas as ordens nas alterações de disponibilidade/cadastro. Dados são isolados por cenário porque serviços sem prestador compartilham a agenda global.

A validação com interface e o ambiente publicado continuam nas fases 5–7.

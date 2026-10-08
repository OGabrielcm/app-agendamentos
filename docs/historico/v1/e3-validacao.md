Fonte histórica: [a92f7ff / docs/e3-validacao.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/docs/e3-validacao.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# E3 — semana e histórico do cliente

Interface com Dia/Semana, sete dias, filtro de profissional/status e criação por dia. Dias vazios informam ausência de agendamentos, não prometem disponibilidade. As opções reais continuam dependendo do serviço e da consulta atualizada. Visão semanal usa uma consulta de até sete dias; prestador permanece limitado ao próprio vínculo.

Clientes têm próximos/em andamento e histórico, com25 registros por página. Cancelados/concluídos permanecem visíveis; cliente inativo continua tendo histórico. A consulta não muda status nem oferece escrita sobre atendimentos terminais. A agenda recarrega ao recuperar foco/visibilidade e inclui orientação de preparação quando vazia.

182 testes backend aprovados:37 unitários +145 integração. Seis novos casos medem equivalência dia/semana, limites, escopo, partição temporal, cliente inativo e paginação. Evidências em TestResults/evolution/e3-full. Corrigida ordenação SQL antes da construção do DTO; sem carregar a lista inteira para paginar em memória.

UI validou semana, filtros, histórico, restrição do prestador, layout móvel e axe no calendário/diálogo. Revisão visual corrigiu contraste do botão selecionado ao passar o mouse e limitou a altura interna dos dias cheios, mantendo todos os registros acessíveis por rolagem. Capturas e resultados em work/qa/evolution-20260908-1958. Publicação permanece no fechamentoE5.

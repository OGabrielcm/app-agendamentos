# Recorte v2: calendário de leitura por contexto

Estado: implementação em branch de revisão empilhada sobre a API de agenda empresarial. Nenhuma alteração foi aplicada ao ambiente publicado.

## Resultado

- `GET /api/v2/minha-agenda?from=YYYY-MM-DD&to=YYYY-MM-DD` reúne os atendimentos particulares da pessoa e os próprios atendimentos nas empresas em que ainda é profissional ativo, com o nome do contexto. Também expande os períodos semanais do acordo atualmente aceito como reservas visíveis mesmo sem cliente. O intervalo máximo é de 31 dias; outro usuário nunca pode ser indicado como filtro.
- Depois do encerramento de um vínculo, os atendimentos empresariais e períodos daquela empresa deixam de aparecer na consulta pessoal. O histórico empresarial permanece na empresa, sob as permissões dela.
- A agenda da empresa já existente passa a retornar nome do profissional e do espaço em cada atendimento; isto evita que a interface exiba apenas IDs. O servidor continua filtrando pela permissão `AgendaCompletaLer`/`AgendaGerir` ou pelo próprio profissional.
- `GET /api/v2/fuso-horario` informa o fuso da agenda configurado no servidor para a escolha do dia atual na interface.
- O menu **Calendário v2** oferece dia/semana, navegação por data, visão pessoal unificada e visão de uma empresa selecionada. Na visão pessoal, mostra blocos contratados e atendimentos. Na visão empresarial, mostra atendimentos que a pessoa pode ver e permite filtrar pelos profissionais com atendimento no período.
- As páginas v2 de empresas, atuação e calendário abrem sem depender de uma consulta à agenda legada; uma conta nova sem prestador do MVP pode acessar esses contextos.

## Limites

Este SDD descreve a base de leitura. A interface ganhou [criação particular](../../historico/v2/primeiros-recortes/sdd-v2-operacao-particular.md), [criação empresarial](sdd-v2-marcacao-empresa.md) e [registro de resultado empresarial](../../historico/v2/primeiros-recortes/sdd-v2-resultado-empresa.md) em recortes posteriores. Remarcação, cancelamento, notificações e comunicação com o cliente ainda precisam da experiência completa. A visão empresarial mostra atendimentos, não os períodos vazios de todos os profissionais; o filtro lista apenas profissionais com atendimento no intervalo carregado. O calendário v2 não incorpora reservas da tabela antiga. A reconciliação de dados e conflitos entre MVP e v2 continua obrigatória antes de ativar o fluxo para usuários reais.

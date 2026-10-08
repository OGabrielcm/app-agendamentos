# Recorte v2: marcação empresarial no calendário

Estado: interface em branch de revisão empilhada sobre a consulta de opções empresariais. Não houve publicação.

## Fluxo implementado

- Ao escolher uma empresa no **Calendário v2**, o formulário consulta, em paralelo, clientes e serviços empresariais visíveis ao usuário e a política de simultaneidade. A data consulta os profissionais, espaços e períodos do acordo vigente pela [API de opções](sdd-v2-opcoes-agenda-empresa.md).
- Profissional sem `AgendaGerir` escolhe apenas a própria opção retornada pelo servidor. O proprietário ou membro com essa função pode escolher os profissionais visíveis da empresa. A leitura de serviços inclui todos os serviços da empresa para quem tem `AgendaGerir`, mas não lhe concede edição do catálogo. A tela limita o catálogo ao modelo da empresa: serviço central no catálogo centralizado ou serviço daquele profissional no catálogo individual.
- A pessoa escolhe profissional, espaço/período, cliente, serviço e hora de início. A interface mostra preço e duração, confere se o atendimento inteiro cabe na janela contratada e se o horário está no futuro. A resposta da consulta não é tratada como vaga livre: `POST /api/v2/empresas/{id}/agendamentos` revalida todos os critérios sob transação.
- Se a API responder `CLIENTE_OCUPADO` e a política permitir a exceção, a tela oferece uma confirmação explícita de simultaneidade antes de tentar novamente. Uma recusa por horário ou espaço ocupado permanece uma recusa, sem sobreposição forçada. Resposta incerta por falha de conexão/servidor exige conferir a agenda atualizada antes de nova tentativa.
- Depois de criar, o calendário da empresa recarrega. A tela informa que ainda não envia e-mail ao cliente; a equipe precisa avisá-lo pelo canal habitual.

## Verificação e limites

O teste de navegação com API simulada cobre escolha de acordo, catálogo, corpo enviado, conflito de cliente, confirmação explícita e atualização do calendário. O backend tem testes HTTP/PostgreSQL de escopo e conflitos na [agenda empresarial](../../historico/v2/primeiros-recortes/sdd-v2-agenda-empresa.md). A CI verifica build e formatação.

Ainda não há escolha guiada de vagas livres, agendamento recorrente, remarcação/cancelamento na interface nem comunicação automática. A empresa criada pela API permanece em rascunho até existir contratação; não ativar a assinatura manualmente. A agenda v2 continua separada da tabela do MVP, e a reconciliação dos conflitos entre ambas é obrigatória antes de uso real.

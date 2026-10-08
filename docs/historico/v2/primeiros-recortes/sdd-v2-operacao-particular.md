Fonte histórica: [a92f7ff / docs/sdd-v2-operacao-particular.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/docs/sdd-v2-operacao-particular.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# Recorte v2: operação inicial da agenda particular na interface

**Documento histórico da primeira interface particular.** O fluxo foi publicado e depois ganhou link do cliente, comunicação local e propostas com aceite. Limites de e-mail e rotas atuais: [API](../../../contratos/api.md) e [entrega de propostas](../../../evidencias/entrega-propostas-atendimento.md).

## Resultado

- A visão **Minha agenda · todas as atuações** oferece um formulário para criar atendimento **particular** com cliente e serviço ativos da própria atuação. A data inicial acompanha a data selecionada no calendário (ou o dia atual, se ele estiver mostrando o passado). A tela mostra duração e preço antes de salvar e envia `customerId`, `serviceId`, `date` e `startTime` à API existente.
- O servidor continua sendo a fonte da disponibilidade: valida horário futuro, bloqueios de empresas, choque de profissional e limite de 30 atendimentos particulares no mês. A interface mostra o motivo retornado quando recusa a marcação e atualiza o calendário após sucesso.
- Em atendimentos particulares já iniciados e ainda agendados, o profissional pode registrar **concluído** ou **não compareceu**. A interface exige uma segunda confirmação e lembra que o pagamento é separado; a falta continua consumindo a cota mensal. O componente de resultado passou a ser compartilhado com a [agenda empresarial](sdd-v2-resultado-empresa.md), mantendo a mensagem e a rota próprias deste contexto.
- Se o resultado de uma escrita ficar incerto por falha de conexão ou resposta, a tela atualiza a agenda e impede repetição automática. O usuário precisa conferi-la antes de habilitar nova tentativa.
- O teste de navegação usa a mesma sessão para cobrir abertura do calendário, isolamento dos cadastros, envio do formulário e registro de falta. As regras de servidor já têm testes de integração no recorte da agenda particular.

## Limites e sequência

Não há sugestões automáticas de horários neste formulário. Criação, remarcação e cancelamento ainda não disparam e-mail ao cliente; a tela informa que o contato deve ocorrer pelo canal habitual. Por isso, este recorte expõe criação e registro de resultado, mas não acrescenta botões de remarcação/cancelamento antes do fluxo de comunicação aprovado. O financeiro continua separado. A interface empresarial de marcação, convites, e-mails e reconciliação entre agenda legada e v2 seguem pendentes antes de operar com usuários reais.

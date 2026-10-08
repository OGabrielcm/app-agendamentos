# Comunicação v2 — fila durável e caixa de testes local

**Estado:** publicado para teste interno em `bb28b1f`; [entrega e evidências](../../evidencias/entrega-comunicacao-local.md). Regras: [negócio v2](../../produto/regras-negocio-v2.md) §9.1 e [roadmap](../../planejamento/roadmap-execucao-v2.md). Gabriel escolheu uma caixa de testes local, sem contratação de serviço ou envio externo.

## Resultado

Reservar um atendimento cria, na mesma transação, uma confirmação imediata e lembretes individuais para 24 horas e 1 hora antes, somente quando esses instantes ainda estiverem no futuro. Uma série cria **uma** confirmação com todas as datas, além dos lembretes de cada ocorrência. Remarcar cancela mensagens futuras com data antiga, cria aviso de alteração e recalcula lembretes. Cancelar pela equipe ou pelo link do cliente cancela lembretes e registra aviso de cancelamento. Falha na comunicação nunca desfaz atendimento confirmado.

A primeira implantação **não envia e-mail**. Um processador no backend move mensagens vencidas da fila para uma caixa de testes persistida, consultável somente por pessoa autorizada; a interface diz “capturado na caixa de testes”, jamais “enviado”. O pacote posterior escolherá provedor/verificação de endereço antes de qualquer envio real. WhatsApp continua manual.

## Modelo e processamento

- `NotificationJob` pertence exatamente a uma atuação particular ou empresa, referencia cliente e atendimento (ou série inicial), e guarda somente e-mail, assunto, texto mínimo, tipo, data de execução, estado, tentativas e horários técnicos. Não guarda celular, senha, token de link, preço ou dados financeiros. `LocalInboxEntry` referencia o job sem duplicar o conteúdo pessoal.
- Criação/alteração de agenda e seus jobs compartilham `SaveChanges`/transação. Um conflito ou falha de agendamento não deixa mensagens órfãs. Cancelamento e remarcação invalidam jobs ainda não capturados. O processador revalida o estado/horário do atendimento antes de capturar lembrete, inclusive sob corrida com cancelamento.
- Processador hospedado no serviço API percorre jobs devidos em lotes limitados; bloqueio de linha com `SKIP LOCKED` e índice por estado/data evitam captura dupla se houver mais de uma instância. Cada captura é transacional e idempotente por `JobId` único na caixa. Nenhuma migration roda no startup HTTP.
- Conflitos PostgreSQL de serialização (`40001`) ou deadlock (`40P01`) desfazem a transação e propagam ao worker. O próximo ciclo, após 30 segundos, usa novo contexto; uma transação rejeitada não consome tentativa de captura nem registra `LOCAL_CAPTURE_FAILED`. Duas instâncias devem preservar captura única, mesmo quando uma delas precisa de outro ciclo. [Revisão e regressão determinística](../../evidencias/revisao-concorrencia-notificacoes-2026-10-05.md).
- Em falha transitória, persistir apenas código técnico seguro, nunca mensagem de exceção nem corpo/e-mail em log. Tentar novamente após 1 e 5 minutos; na terceira falha, marcar `Falhou` e mostrar pendência. Reenvio manual zera o ciclo automático e é auditado. Corrigir destinatário atualiza o cadastro contextual e os jobs ainda não capturados do mesmo cliente no contexto autorizado, sem modificar mensagens já capturadas.
- A interface filtra fila, capturados e falhas, com paginação. Atuação particular: somente dono. Empresa: proprietário ou função `AgendaGerir` para leitura/reenvio; correção do cadastro exige também `ClientesGerir`. Toda mutação revalida contexto e autorização no servidor.

## API e experiência

Rotas protegidas em `/api/v2/particular/comunicacao` e `/api/v2/empresas/{companyId}/comunicacao`: lista paginada com status/contexto, `POST /{jobId}/reenviar` para falha persistente e `PUT /{jobId}/destinatario` para corrigir e reenviar. A tela **Comunicação** mostra data, tipo, destinatário, estado, tentativas e prévia; a caixa de testes mostra a captura local. Nunca expor mensagens de outra atuação. Não oferecer link de acesso do cliente automaticamente nessa mensagem: o segredo individual continua com compartilhamento manual próprio.

## Critérios de aceite

1. Confirmação singular ou única da série e lembretes 24h/1h corretos em UTC para o fuso configurado; horários já transcorridos não são enfileirados.
2. Criação/serie/remarcação/cancelamento nos dois contextos, inclusive cancelamento pelo cliente, preservam agenda e histórico; nenhuma mensagem futura obsoleta é capturada.
3. Duas instâncias/processos não capturam o mesmo job; falha transitória usa backoff e falha final gera pendência. Reenvio e correção funcionam com auditoria e sem perder atendimento.
4. Conta particular, proprietário, funcionário com/sem permissão e usuário de outra empresa veem apenas o escopo autorizado. Campos inválidos/erro de rede não alegam captura ou envio.
5. Testes HTTP/PostgreSQL, relógio controlado, corrida, navegador e restauração do backup após migration passam. A interface publicada explica claramente que a caixa é de testes. Nenhum custo ou serviço novo.

Propostas com aceite do cliente e avisos de fechamento ainda não existem como eventos de domínio; sua comunicação entra junto com esses fluxos no pacote “Mudanças e resolução”, reutilizando a fila. Não simular esse comportamento agora.

**Limite operacional:** a caixa local preserva histórico sem política automática de retenção. Definir prazo e procedimento no pacote de privacidade antes de uso amplo; acompanhar volume e pendências no piloto interno. Captura local não verifica titularidade do e-mail cadastrado e não comprova entrega ao cliente.

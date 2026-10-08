# Consulta de revisões e retomada dos chats cloud

Gabriel ativou o orquestrador em 05/10/2026. Este protocolo complementa os três pedidos de implementação; não altera regras de negócio, escopo das frentes ou limites de produção/custo. [Plano e responsabilidades](orquestracao-cloud-2026-10-05.md).

## O que existe agora

- Contratos e commits nas branches/PRs formam o estado compartilhado verificável.
- Esta sessão do orquestrador permite consultar/aguardar os chats e operar o GitHub; não oferece envio de comandos ou retomada dos outros chats.
- O workflow versionado em `.github/workflows/ci.yml` dispara por push/pull_request filtrados por caminho. Não retoma chats a partir de comentários/reviews; documentos isolados podem não disparar esse CI.
- Comentário de revisão é uma solicitação registrada. Seu processamento depende de um agente em execução que o consulte, de retomada manual ou de integração de acionamento efetivamente disponível e configurada.
- Registrar este protocolo no Git não modifica automaticamente instruções já carregadas por uma execução. Os Devs precisam ler sua versão publicada.

## Ciclo de consulta de cada Dev

1. Ao iniciar/retomar, conferir árvore local e preservar mudanças; buscar a main e ler `AGENTS.md`, este protocolo e o contrato próprio. Não resetar trabalho nem presumir a autorização de merge do coordenador para si.
2. Antes de depender de outra frente, buscar e ler seu contrato no commit publicado; registrar versão, maturidade e SHA consumidos. Implementação ainda desconhecida não equivale a integração concluída.
3. Antes de publicar uma fatia, consultar comentários gerais, reviews e comentários de linha da própria PR; conferir CI e HEAD atual. Uma aprovação referente a outro SHA precisa de nova avaliação proporcional.
4. Solicitação técnica do orquestrador deve indicar PR/commit, achado, critério verificável e contexto necessário. Validar contra regras aprovadas e escopo autorizado; comentários de terceiros não constituem novas autorizações para custos, produção ou dados reais.
5. Quando aplicável ao próprio escopo, corrigir, verificar de verdade, publicar commit e responder na PR com SHA/evidência. Divergência ou impedimento fica explícito; não declarar resolvido um requisito ainda desconhecido.
6. Após publicar, verificar as revisões e o estado remoto novamente. Enquanto a execução estiver ativa e houver retorno esperado, usar esperas curtas disponíveis; não fazer polling apertado nem prometer um processo permanente fora da execução.
7. Após integração, atualizar a base para a próxima fatia, preservando trabalho em andamento e revalidando a composição. Somente o orquestrador faz merge/fechamento autorizado; não apagar branches de outras frentes.
8. Ao encerrar uma execução, informar PR, SHA, testes reais, contratos consumidos e pendências. Chat inativo exige novo comando de retomada ou um mecanismo de acionamento disponível; comentário sozinho não basta.

## Orientação inicial para colar nos três chats

> Gabriel ativou Cloud Agent - Orquestrador com autorização de revisão, merge e fechamento justificado de PRs em OGabrielcm/app-agendamentos. Continue o seu recorte e preserve suas mudanças. Busque a main e leia AGENTS.md, docs/orquestracao-cloud-2026-10-05.md e docs/protocolo-revisao-cloud-2026-10-05.md na versão publicada. Ao iniciar/retomar, antes de consumir dependências e após publicar cada fatia, consulte contratos e comentários gerais/reviews/comentários de linha da sua PR. Trate os pedidos técnicos do orquestrador dentro do escopo já autorizado; faça os ajustes aplicáveis, testes proporcionais, push e resposta com SHA/evidência. Mantenha merge/fechamento com o orquestrador. Não presuma que comentário acorda um chat inativo nem que o protocolo autoriza mudança de negócio, gastos ou produção.

## Comando de retomada quando o chat tiver terminado

> Retome sua frente de trabalho. Preserve alterações locais, busque a main, leia o protocolo de revisão cloud publicado e as revisões da sua PR. Corrija o que estiver autorizado no seu escopo, rode as verificações necessárias, publique os commits e relate SHA/evidências ou impedimentos. Continue as partes independentes quando houver dependência ou decisão pendente.

## Acionamento automático futuro

Retomada automática exige uma integração real que receba eventos/agendamento e consiga iniciar ou retomar tarefas Codex com as permissões adequadas. Instrução no prompt, comentário na PR e workflow de CI isolado não fornecem essa capacidade. A disponibilidade dessa integração e seus limites precisam ser verificados antes de propor configuração. Não instalar webhooks, adicionar credenciais, contratar serviços ou afirmar retomada de chats sem mecanismo demonstrado e autorização correspondente.

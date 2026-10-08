Fonte histórica: [a92f7ff / docs/entrega-evolucao.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/docs/entrega-evolucao.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# Entrega técnica da evolução E1–E5

**Histórico de 09/09/2026.** O assistente e as rotas de agendamento desta entrega pertencem ao protótipo retirado em 28/09; a decisão atual está no [ADR-36](../../../ADR.md). Contas, sessões e operação foram aproveitadas no código v2.

Atualizada em 09/09/2026. Aplicação publicada 2424497; branch feat/gabriel-evolucao-ia. Verificação publicada versionada em 86bbaf2 e CI aprovado: https://github.com/emmanuelulb/app-agendamentos/actions/runs/34305490266.

## O que está disponível

- IA local real para interpretar pedidos, sugerir horários reais e preparar formulário com confirmação humana.
- Contas da equipe: convites, links de recuperação, bloqueio, permissão de gestor e troca da própria senha.
- Sessão após recarga, com encerramento no servidor ao sair.
- Agenda semanal e histórico do cliente.
- Auditoria de alterações e painel de operação.
- Monitor no Mac a cada 15 minutos, backup diário e retenção de 7 dias, com restauração conferida.

Site: https://app-agendamentos-alpha.vercel.app. Gabriel mantém seu e-mail/senha e agora pode gerenciar contas. A IA foi mantida somente no ambiente local por decisão do usuário; não há consumo de API paga nem novo serviço contratado.

## Verificação executada

187 testes backend aprovados (37 unitários, 150 integração). Nove testes de UI passaram em Chromium, Firefox e WebKit; IA real foi executada em teste separado, além de 19/20 casos de interpretação com 5/5 intenções restritas corretas. A avaliação de IA é um conjunto de regressão utilizado no ajuste, não uma estimativa de acurácia em pedidos inéditos.

No domínio publicado: cookie HttpOnly/Secure/Strict na mesma origem, recarga, convite de prestador, permissões, criação, conflito 409, cancelamento, histórico, auditoria, operação e logout confirmados. API deployment c5d4eb7d-c1f7-407f-a77b-cfbed49f63f7; Vercel dpl_BzxpjSqZSWWnozdFDv9qGCoUUQX7.

Backup da versão nova restaurado em banco isolado com 17 tabelas e duas constraints conferidas. A base ativa não foi sobrescrita. O monitor foi instalado e seu primeiro ciclo automático terminou sem falhas. Dados e contas sintéticos de QA permanecem identificados; a reserva pública final está cancelada e seus catálogos inativos.

## Aceite pendente

A implementação técnica está concluída, mas o objetivo permanece aberto enquanto a parte humana de E5 não for executada ou formalmente adiada: uso em celular físico e observação de atendente/prestador. Também falta confirmação humana de recebimento da notificação de teste. WebKit automatizado não deve ser descrito como Safari nativo em aparelho físico.

As perguntas de validação foram apresentadas a Gabriel; ausência de resposta não foi tratada como aprovação. O relatório de QA permanece INCONCLUSIVO apenas quanto a esse aceite global, sem falha técnica aberta nos cenários executados.

## Operação e limitações

O Mac precisa estar ligado/conectado; Docker é necessário para conferir restauração. Scripts e instruções em docs/operacao-automatizada.md. O tamanho informado no painel é do banco, não todo o volume. Custos da hospedagem existente não foram recalculados. IA local pode exigir tempo de carregamento e esclarecimento de pedido genérico.

Não houve merge automático em main. A evolução e suas provas foram enviadas à branch autorizada. Credenciais, arquivos de backup e evidências privadas permanecem fora do Git.

# Revisão da madrugada e continuação local — 01/10/2026

Correções em `d53db83`; aplicação V1.2 em `2470624`, somente locais. [Relatório final](relatorio-manha-2026-10-01.md) fixa os resultados e separa esta manhã da madrugada. Check específico de modelo não executou por EF CLI não restaurado no ambiente isolado; não houve mudança de entidade/migration.

## Estado enviado e autorização

Gabriel autorizou especificamente enviar os commits da madrugada para `emmanuelulb/app-agendamentos`, branch `feat/gabriel-rodada-noturna`. Push normal, sem force, confirmado por `git ls-remote` e API GitHub: **3e0d22b961aaf51b63c9e7651e3273a5c0f19701**. Main remota conferida em **78891ef1f54d823bb0292a0c234d82f33d574742**. Os commits novos da manhã permanecem locais. Nenhum PR, merge, deploy, migration de produção ou alteração de credenciais/permissões foi executado.

O workflow existente contém somente verificações backend/frontend, com `contents: read`, sem job de deploy. Não houve registro GitHub de deployment desse SHA. Hooks retornaram 404 por escopo administrativo ausente; não ampliar autenticação. Configurações externas de Railway/Vercel não foram administradas nem comprovadas como desabilitadas. Essas leituras não autorizam publicação.

[CI 36853941018](https://github.com/emmanuelulb/app-agendamentos/actions/runs/36853941018) terminou **completed/failure**: job verify aprovado; frontend falhou ao coletar specs reais novos sem `QA_ENV_FILE`. Não declarar CI verde com a correção ainda local. A [entrega noturna](relatorio-consolidado-rodada-noturna-2026-10-01.md) permanece evidência histórica da versão anterior; não substituir os seus testes pelos resultados desta manhã.

## Revisão independente e correções

Três revisores `gpt-6.1-sol/high` examinaram autenticação/exportação/IA, séries/fechamento e frontend/QA/próxima etapa, contra a main remota conferida. Revisão estática não equivale a teste executado.

1. **CI/QA (P1):** manifesto exigido pelos specs não era exportado no job; o bootstrap Python também não declarava IA desligada. Workflow agora informa o caminho gerado pelo bootstrap, inclui Node, Chromium simulado e avaliador sintético; bootstrap registra `agendaAiEnabled=false`/`agendaAssistantEnabled=false` e força as opções correspondentes no processo da API. Guardas de loopback/massa sintética permanecem. Antes, coleta das três specs falhava; depois, seis casos foram enumerados com o manifesto sintético existente. Isso prova coleta, sem executar jornadas reais ou provar o workflow Linux completo.
2. **Fechamento M4.1 (P2):** FK global de profissional podia apontar pessoa de outro contexto e projetar seu nome. Serviço agora valida dono ou vínculo não pendente da própria empresa, no mesmo snapshot, antes dos DTOs. Vínculos encerrados permanecem elegíveis para histórico. Dois casos de contaminação e dois de vínculo encerrado acrescentados. Revisor também identificou proposta inválida numa massa passada; corrigida para passado sem proposta e futuro com validade compatível. PostgreSQL desses quatro casos ainda pendente.
3. **Auditoria em desenvolvimento (P2):** ações sem etiqueta ficavam indistinguíveis. Helper compartilhado conserva o fallback anterior em Operação; painel empresarial usa a ação registrada quando não há etiqueta, permitindo identificar qualquer evento histórico. Regressão Chromium específica aprovada. Aceite humano de UX permanece futuro.

Não foram encontrados outros bloqueadores concretos na revisão estática de séries, exportação, IA readonly e API de auditoria. A cobertura de inferência/adaptador real não foi comprovada; mocks e avaliador sintético não são inferência.

## Bloqueio do ambiente

Docker Desktop já instalado foi iniciado, sem instalação nova. Motor Linux não respondeu; diagnóstico limitado expirou após 15 segundos. Serviço `com.docker.service` permaneceu Stopped; `Start-Service` foi recusado pelo Windows com “Cannot open 'com.docker.service' service”. Não houve configuração de ownership, ACL, segurança, WSL ou ampliação de permissões. Comandos próprios de diagnóstico presos foram encerrados após validação de PID/linha de comando; Docker Desktop/backend, WSL e containers anteriores foram preservados.

Teste Python de backup/restauração falhou antes do exercício por acesso ao pipe Docker. Tentativa PostgreSQL de revisão falhou na inicialização da fixture, sem casos de aplicação executados. **Não contar essas tentativas como aprovação nem atribuir a falha à regra de negócio.** PostgreSQL completo/schema, backup/restauração e jornadas com API real precisam ser executados quando o motor estiver disponível.

## Continuação autorizada

Próxima etapa independente de IA real/preços/produção: [V1.2, auditoria empresarial do dono](../contratos/auditoria/plano-v1-auditoria-empresa-2026-10-01.md), plano antes do código em `18b1500`. Implementação e estado de validação em [entrega](entrega-auditoria-empresa.md). Não marcar o recorte concluído sem PostgreSQL e jornadas reais.

Evidências locais ignoradas em `work/evidence/`: `morning-remote-check.json`, `morning-ci-before.log`, `morning-ci-after-collection.log`, `morning-final-real-collection.log`, builds, formatters, unitários, Node, avaliador e Chromium. O relatório final fixa os commits locais e os resultados aplicáveis; não versionar manifestos com credenciais sintéticas, dumps ou capturas de dados reais.

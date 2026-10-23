# Guarda do deploy Git da main na Vercel — 14/10/2026

> **Histórico desde 23/10/2026:** o projeto Vercel foi apagado e o `vercel.json` da raiz saiu do repositório. A guarda deixou de ser necessária.

**Estado em 15/10:** ajuste corrigido para o Root Directory `/` mostrado por Gabriel; revisão/CI/integração pendentes. Não comprova pausa aplicada no provedor nem versão/schema de produção. Escopo: impedir publicação automática de frontend pela main enquanto integração de código e publicação de API/schema seguem gates separados de AGENTS.

## Campos observados nesta retomada

Imagens fornecidas por Gabriel, sem acesso autenticado aos providers neste ambiente:

- Vercel: Connected Git Repository OGabrielcm/app-agendamentos, Production Branch Tracking main e associação automática dos domínios habilitada. Painel informa Production Deployment a cada commit na main. A captura posterior mostra Root Directory `/` (raiz do repositório), Framework Preset Other nos Project Settings e Vite em Production Overrides; configuração da produção difere dos campos atuais do projeto. Não copiar overrides nem mudar build/root/domínios. Existência de Deploy Hooks não informada.
- Railway: Source Repo conectado, branch main em production. Tooltip de Auto deploy unavailable informa falta de acesso de membro ao repositório pela integração GitHub/Railway. Wait for CI está ligado na captura mais recente (desligado na anterior). Isso descreve o estado observado, não pausa permanente ou promessa de deploy após CI.

Hooks/deployments GitHub retornaram 403 em sessões anteriores. Não usar isso como ausência de acionadores. Sem deploy de teste, tokens solicitados, inspeção de dados reais ou operação manual de produção.

## Alteração preparada

Acrescentar a `vercel.json` na raiz somente `git.deploymentEnabled.main = false`, porque esse é o Root Directory configurado. A regra previamente preparada em `frontend/vercel.json` permanece para aquele root, sem substituir a guarda efetiva na raiz. A [documentação oficial](https://vercel.com/docs/project-configuration/git-configuration#gitdeploymentenabled) define o mapa por branch e mantém as não especificadas habilitadas. Nenhuma configuração de domínio, framework, buildCommand, outputDirectory, cabeçalho/CSP ou rewrite é alterada. Não adicionar regra wildcard true que possa prevalecer sobre main=false.

A captura confirma o root efetivo. O arquivo da raiz contém apenas a guarda Git e não copia framework/build/output/headers/rewrites do frontend nem overrides do painel. O workflow CI inclui `vercel.json` nos filtros push/PR para que alterações futuras dessa configuração conservem os gates existentes. Executor, steps e timeouts permanecem iguais. Não reaplicar rascunho antigo.

A guarda trata apenas do acionamento Git da main. CLI, hooks ou publicação manual conservam seus limites; não disparar nem alterar esses caminhos. Previews de outras branches seguem o comportamento atual. Não desligar associação de domínios ou desconectar repositório para aplicar a guarda.

## Gates e integração

1. Root Directory `/` conferido pela captura; validar os dois JSONs, diff e preservação dos campos. Essa leitura de configuração não prova versão/schema em produção.
2. CI padrão da fonte efetiva, review e merge desta guarda antes da aplicação que poderia publicar. Nenhum gate suprimido; runner gabriel-pc-linux/agendamentos-ci vigente.
3. Conferir main/árvore e CI pós-merge. Compor #64 com a guarda; revalidar seu novo HEAD e CI. Não atribuir os checks do HEAD antigo a uma árvore alterada.
4. Integração de #64 e fila preservada não libera publicação: migration/schema/backup e produção mantêm janela/autorização próprias. Observar pela fonte/painel somente leitura; não provar pausa com deploy de teste.

Reverter a regra habilita novamente publicação Git da main; exige conferir compatibilidade do frontend/API/schema na janela de publicação correspondente. Remoção não é limpeza automática ao terminar uma PR.

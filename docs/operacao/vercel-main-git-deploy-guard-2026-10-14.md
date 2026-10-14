# Guarda do deploy Git da main na Vercel — 14/10/2026

**Estado:** ajuste específico preparado; revisão/CI/integração e leitura do Root Directory corrente pendentes. Não comprova pausa aplicada no provedor nem versão/schema de produção. Escopo: impedir publicação automática de frontend pela main enquanto integração de código e publicação de API/schema seguem gates separados de AGENTS.

## Campos observados nesta retomada

Imagens fornecidas por Gabriel, sem acesso autenticado aos providers neste ambiente:

- Vercel: Connected Git Repository OGabrielcm/app-agendamentos, Production Branch Tracking main e associação automática dos domínios habilitada. Painel informa Production Deployment a cada commit na main. Root Directory ainda não fornecido na preparação; existência de Deploy Hooks não informada.
- Railway: Source Repo conectado, branch main em production. Tooltip de Auto deploy unavailable informa falta de acesso de membro ao repositório pela integração GitHub/Railway. Wait for CI está ligado na captura mais recente (desligado na anterior). Isso descreve o estado observado, não pausa permanente ou promessa de deploy após CI.

Hooks/deployments GitHub retornaram 403 em sessões anteriores. Não usar isso como ausência de acionadores. Sem deploy de teste, tokens solicitados, inspeção de dados reais ou operação manual de produção.

## Alteração preparada

Acrescentar a frontend/vercel.json apenas `git.deploymentEnabled.main = false`. A [documentação oficial](https://vercel.com/docs/project-configuration/git-configuration#gitdeploymentenabled) define o mapa por branch e mantém as não especificadas habilitadas. Nenhuma configuração de domínio, framework, buildCommand, outputDirectory, cabeçalho/CSP ou rewrite é alterada. Não adicionar regra wildcard true que possa prevalecer sobre main=false.

Essa configuração só vale se o projeto carregar este arquivo; conferir Root Directory corrente antes de depender da guarda. Não alterar nem duplicar configuração de outro root por inferência. O diff preserva todos os demais campos da versão atual da main, sem reaplicar rascunho antigo.

A guarda trata apenas do acionamento Git da main. CLI, hooks ou publicação manual conservam seus limites; não disparar nem alterar esses caminhos. Previews de outras branches seguem o comportamento atual. Não desligar associação de domínios ou desconectar repositório para aplicar a guarda.

## Gates e integração

1. Conferir Root Directory e aplicar o ajuste no arquivo efetivo. Validar JSON/diff e preservação dos campos.
2. CI padrão da fonte efetiva, review e merge desta guarda antes da aplicação que poderia publicar. Nenhum gate suprimido; runner gabriel-pc-linux/agendamentos-ci vigente.
3. Conferir main/árvore e CI pós-merge. Compor #64 com a guarda; revalidar seu novo HEAD e CI. Não atribuir os checks do HEAD antigo a uma árvore alterada.
4. Integração de #64 e fila preservada não libera publicação: migration/schema/backup e produção mantêm janela/autorização próprias. Observar pela fonte/painel somente leitura; não provar pausa com deploy de teste.

Reverter a regra habilita novamente publicação Git da main; exige conferir compatibilidade do frontend/API/schema na janela de publicação correspondente. Remoção não é limpeza automática ao terminar uma PR.

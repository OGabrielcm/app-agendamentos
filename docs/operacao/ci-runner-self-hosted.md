# Runner self-hosted da CI

Procedimento criado em 14/10/2026 ([ADR-64](../../ADR.md#adr-64--ci-usa-runner-self-hosted-enquanto-a-franquia-actions-estiver-bloqueada)). Os workflows [ci](../../.github/workflows/ci.yml) e [docs](../../.github/workflows/docs.yml) passam a exigir os rótulos `self-hosted`, `linux`, `x64` e `agendamentos-ci`. Os passos, gates, timeouts e artefatos continuam os mesmos; muda somente a máquina que executa.

## Motivo e limites

A franquia de GitHub Actions da conta esgotou e os jobs em `ubuntu-latest` falham antes dos steps com anotação de cobrança/limite de gasto. Runner self-hosted não consome minutos hospedados. Não houve aumento de limite, contratação ou mudança de plano. Se a cobrança voltar a bloquear também jobs self-hosted, ou se o GitHub passar a cobrar por minuto self-hosted, a decisão volta para Gabriel.

O runner executa código das branches do repositório privado em um container Linux privilegiado na máquina do Gabriel. Só colaboradores do repositório publicam branches; não habilitar o runner em repositório público ou para forks. Sem segredos de produção, deploy ou dados reais: os jobs usam bancos descartáveis e massa sintética, como na CI hospedada.

## Imagem

[Dockerfile](../../infra/ci-runner/Dockerfile) parte de `mcr.microsoft.com/playwright:v1.63.0-noble` (Ubuntu 24.04, mesma versão do Playwright do frontend), acrescenta Docker Engine para Testcontainers/QA e o actions/runner com checksum SHA-256 conferido no build. [entrypoint.sh](../../infra/ci-runner/entrypoint.sh) inicia o Docker interno, registra o runner uma única vez e executa `run.sh`. .NET e Node continuam instalados pelos `setup-*` dos workflows a partir de `global.json` e da versão declarada.

## Operação

Comandos de referência a partir da raiz do repositório, com Docker Desktop aberto e `gh` autenticado:

```bash
docker build -t agendamentos-ci-runner infra/ci-runner
docker run -d --name agendamentos-ci-runner --privileged --shm-size=2g --restart unless-stopped -v agendamentos-ci-docker:/var/lib/docker -e RUNNER_REPOSITORY_URL=https://github.com/OGabrielcm/app-agendamentos -e RUNNER_NAME=gabriel-pc-linux agendamentos-ci-runner
gh api -X POST repos/OGabrielcm/app-agendamentos/actions/runners/registration-token --jq .token | docker exec -i agendamentos-ci-runner sh -c 'umask 077; cat > /run/runner-registration-token'
gh api repos/OGabrielcm/app-agendamentos/actions/runners --jq '.runners[] | [.name, .status, .busy] | @tsv'
```

O volume `agendamentos-ci-docker` é obrigatório: sem ele o Docker interno grava camadas sobre o overlay do container e falha ao extrair imagens (`failed to convert whiteout file`). Ele também conserva imagens baixadas entre jobs.

O token de registro expira em uma hora, não é impresso nem gravado em Git e é apagado do container após o registro. A credencial própria do runner fica dentro do container. Para remover: `docker rm -f agendamentos-ci-runner`, `docker volume rm agendamentos-ci-docker` e excluir o runner em Settings → Actions → Runners.

Com o PC desligado ou o Docker fechado, os jobs ficam na fila até o runner voltar. Um único runner executa os jobs em série. Check verde nesse runner tem o mesmo valor de gate da CI hospedada para a fonte executada; não comprova produção, publicação ou schema remoto.

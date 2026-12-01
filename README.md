# app-agendamentos

Agenda contextual v2 para atuação particular e empresarial. Backend C#/.NET 10 com ASP.NET Core, EF Core/Npgsql e PostgreSQL; frontend React, Vite e TypeScript. Controladores encaminham operações aos serviços do contexto; o banco impõe as regras de concorrência.

## Documentação e continuidade

| Para encontrar | Fonte |
| --- | --- |
| Documentação por finalidade e maturidade | [Índice documental](docs/README.md) |
| Situação corrente, fila e evidências | [PROGRESS](PROGRESS.md) |
| Instruções e autorização de agentes | [AGENTS](AGENTS.md) |
| Produto e regras aprovadas | [PRD v2](PRD-v2.md), [regras de negócio](docs/produto/regras-negocio-v2.md) |
| Sistema implementado e decisões | [Arquitetura](ARCHITECTURE.md), [ADR](ADR.md), [KNOWLEDGE](KNOWLEDGE.md) |
| Contratos HTTP, autenticação e sessão | [API](docs/contratos/api.md), [auth](docs/contratos/auth.md), [contas e sessões](docs/contratos/contas-e-sessoes.md) |
| Publicação, backup e recuperação | [Operação](docs/operacao/operacao.md) |
| Interface e memória Obsidian | [DESIGN](DESIGN.md), [mapa do vault](vault-app-agendamentos/00%20Inicio.md) |
| Mudanças e registros anteriores | [CHANGELOG](CHANGELOG.md), [snapshot integral desta entrada](docs/historico/continuidade/2026-10-08/README.md) |

PROGRESS distingue planejamento, implementação, integração/CI e publicação. Contratos e propostas não comprovam entrega; merge e CI não comprovam o schema ou a versão em produção. Registros datados mantêm suas fontes, SHAs e limites de autorização. O MVP v1, seus requisitos e SDDs permanecem como histórico, sem representar a API atual.

## Setup local (macOS/Linux, Bash ou Zsh)

Pré-requisitos: Git, .NET SDK **10.0.400** (patches da mesma faixa conforme `global.json`), Docker com Compose e daemon ativo. Testes de integração precisam de Docker mesmo com banco local ligado. A interface exige Node.js 22 e npm.

Na raiz:

```bash
cp -n .env.example .env
```

Edite `.env` com segredos locais aleatórios e mantenha a senha do PostgreSQL igual à da connection string. `openssl rand -hex 32` pode gerar cada segredo. O arquivo não é versionado. Configure o fuso IANA da unidade; `America/Fortaleza` no exemplo é configuração de desenvolvimento. As três variáveis JWT são obrigatórias: chave aleatória, emissor e audiência.

```bash
set -a
source .env
set +a

docker compose up -d --wait
dotnet tool restore
dotnet restore Agendamentos.slnx --locked-mode
dotnet build Agendamentos.slnx -c Release --no-restore
dotnet ef database update --project backend/Agendamentos.Api --configuration Release --no-build
dotnet run --project backend/Agendamentos.Api -c Release --no-build
```

O .NET não lê `.env` automaticamente. No PowerShell, defina as variáveis em `$env:ConnectionStrings__Default`, `$env:Agenda__TimeZoneId`, `$env:ASPNETCORE_URLS` e as variáveis JWT antes de executar dotnet; o Compose lê `.env` por conta própria. Não execute `source` em arquivo de origem desconhecida.

API local em `http://127.0.0.1:5080`, PostgreSQL em `127.0.0.1:55432`. Alterar a porta exige ajustar `POSTGRES_PORT` e a connection string. Não há migration automática no startup nem usuário/senha de aplicação pré-cadastrado; crie uma conta pelo [fluxo de autenticação](docs/contratos/auth.md).

Em outro terminal:

```bash
curl --fail http://127.0.0.1:5080/health/live
curl --fail http://127.0.0.1:5080/health/ready
```

Ambas retornam `Healthy` após aplicar o schema. `live` verifica o processo; `ready` exige conexão e ausência de migrations pendentes, retornando 503 quando indisponível. São rotas anônimas de infraestrutura, sem dados de negócio ou detalhes internos.

Para parar, Ctrl+C na API e `docker compose stop`. O volume preserva os dados. `docker compose down -v` remove os dados locais e não é uma parada normal. Alterar a senha no `.env` não altera a senha de um banco já inicializado: preserve a configuração ou faça uma alteração administrativa consciente.

## Interface local

### Mensagens de conta locais

A fila de mensagens de conta usa somente transporte local e fica desligada por padrão (`Email:AccountMessages=false`). Para testes sintéticos isolados, configure `Email:AppName`, `Email:Sender`, `Email:FrontendOrigin` e `Email:SyntheticRecipientDomain`; o remetente e os destinatários devem pertencer ao domínio sintético configurado, terminado em `.invalid`. A origem deve ser HTTPS exata ou HTTP de loopback, sem caminho. O transporte aceito é apenas `Email:Transport=local`; nenhum provedor externo está implementado.

O worker reserva no PostgreSQL antes do transporte, com até três tentativas por job e fencing de respostas atrasadas. A captura persiste somente o identificador da tentativa e a data: corpo, destinatário e link não são gravados na captura nem em logs. Esta etapa ainda não expõe endpoints de verificação, recuperação ou cadastro. A migration é aditiva e sua reversão é bloqueada; correções seguem para frente ou exigem restauração validada. Não habilitar no staging ou em produção por inferência.

### Módulo de empresa

Empresa está congelada na interface ([ADR-79](ADR.md#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge)) e desligada no servidor por padrão ([ADR-100](ADR.md#adr-100--módulo-de-empresa-desligado-no-servidor-por-padrão)): com `Companies:Enabled=false`, as rotas `api/v2/empresas`, `api/v2/convites-empresa`, `api/v2/administracao/empresas`, `api/v2/financeiro/avisos` e `api/v2/financeiro/meus-acordos` respondem 404, e o worker de expiração das propostas M2 não roda. O worker de saída de vínculo segue ligado, porque libera a agenda pessoal de quem já saiu. Para exercitar empresa localmente (QA de interface, demo com duas empresas), defina `Companies__Enabled=true`. Não ligue no staging ou na produção por inferência.

Com a API iniciada:

```bash
cd frontend
npm ci
npm run dev
```

O Vite mostra a URL local e encaminha `/api` à API .NET. Para build com API separada, configure `VITE_API_BASE_URL` com a origem HTTPS da API; nunca coloque segredos em variáveis `VITE_`. Na imagem unificada Railway preparada nesta branch, o build mantém essa variável vazia e a API serve também o frontend em `/`; veja o [procedimento de migração](docs/operacao/migracao-vercel-railway-2026-10-15.md), ainda sem corte de produção. Na configuração Vercel anterior, a variável fica ausente/vazia e `frontend/vercel.json` encaminha `/api` ao Railway na mesma origem. JWT fica em memória; restauração por cookie HttpOnly e revogação em Sair estão no [contrato de sessões](docs/contratos/contas-e-sessoes.md).

```bash
npm run build
npm run format:check
npm test
```

## Testes e verificação

Na raiz, após build Release e com Docker ativo:

```bash
dotnet format Agendamentos.slnx --verify-no-changes --no-restore
dotnet test Agendamentos.slnx -c Release --no-build --logger trx --results-directory TestResults
python3 -m unittest discover -s scripts/tests -v
dotnet ef migrations has-pending-model-changes --project backend/Agendamentos.Api --configuration Release --no-build
```

Integração usa bancos/containers próprios com senhas aleatórias, sem `.env` ou remoção do banco de desenvolvimento. Cobre schema, autorização, CRUD, reserva, transições, rollback e concorrência em PostgreSQL real. Classes são executadas uma por vez para evitar disputa entre containers; requisições concorrentes dentro de cada cenário permanecem simultâneas. Consulte os [critérios v2](docs/produto/criterios-aceite-v2-fundacao.md); a [matriz MVP](docs/historico/v1/criterios-aceite.md) é histórica.

A suíte Python verifica backup/restauração na v1, coexistência e após o corte, rejeitando snapshots sem constraints obrigatórias. Reversão de `RetireLegacyPrototype` é bloqueada; recuperação exige backup validado em ambiente separado.

[CI versionada](.github/workflows/ci.yml) verifica lockfiles, formatação, build Release, testes de backend/frontend e modelo/migration. Filtros de caminhos podem deixar alterações exclusivamente documentais sem execução automática. O workflow de CI não executa deploy; acionamentos de provedores exigem verificação própria antes de integrar mudanças que possam publicar.

Se Testcontainers não encontrar Docker Desktop, confira `docker info`. Quando o socket padrão não estiver disponível, use `export DOCKER_HOST="$(docker context inspect --format '{{.Endpoints.docker.Host}}')"`. Não desative a limpeza do Testcontainers para esconder falhas.

## Teste de interface reproduzível

Procedimento geral, sem declarar uma campanha executada: na raiz, com Docker e backend Release prontos:

```bash
python3 scripts/start-ui-qa.py
cd frontend
npx playwright install chromium
npm run test:e2e
```

O bootstrap usa banco, contas e atendimentos sintéticos isolados. Somente no QA, ativa piloto empresarial para exercitar a agenda, sem simular assinatura ou contratar serviço. O manifesto privado em `work/ui-qa` informa URLs efetivas; ambiente só é reutilizado se saudável. Não limpa o banco de desenvolvimento. Evidências em `work/qa` são ignoradas pelo Git. [QA Windows](docs/qualidade/qa-ui-windows.md) e [demo com duas empresas](docs/operacao/demo-multicontexto-local.md) registram sessão, guardas e encerramento; a demo usa IA desligada e não prepara produção.

## Operação e instalações existentes

Endereços documentados: [staging sintético](https://app-agendamento-staging.up.railway.app), com interface e API na mesma imagem Railway, e [saúde da API de produção](https://api-production-ef992.up.railway.app/health/ready). A antiga interface na Vercel foi retirada em 23/10/2026; a produção volta a ter interface quando o corte para a imagem única for autorizado. A existência destes links não é uma nova inspeção de disponibilidade. Credenciais são entregues separadamente ao responsável, nunca no Git. Consulte [operação](docs/operacao/operacao.md) e as evidências indicadas em PROGRESS para versão, schema, backup e janela autorizada.

Em banco local descartável, a cadeia de migrations cria o esquema anterior e o retira, deixando a v2. `RetireLegacyPrototype` elimina cadastros/reservas fictícios do protótipo e preserva contas/sessões. Antes de aplicá-la fora de QA, siga o ensaio e a janela de manutenção em operação; executar `database update` automaticamente na publicação antiga não é seguro.

## Estrutura e contribuição

`backend/` reúne API e suítes xUnit/Testcontainers; `frontend/` contém interface e testes reais/mockados; `infra/postgres/` inicializa `btree_gist`; `.github/workflows/` contém CI. O mapa detalhado está em [ARCHITECTURE](ARCHITECTURE.md). Autorização e checklist de contribuição estão em AGENTS; padrões são carregados sob demanda.

Time: três pessoas, duas dedicadas ao backend e uma ao frontend. Projeto de treinamento para uso interno.

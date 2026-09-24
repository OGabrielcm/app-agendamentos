# app-agendamentos

Sistema de agendamento de serviços. O MVP funcional ainda usa uma operação interna com atendente e prestador; a evolução v2 aprovada amplia o produto para atuação particular e empresas com espaços, vínculos e permissões separados. A transição acontece em etapas, preservando os dados e a proteção de conflitos existentes.

## Status atual

**MVP original concluído; evolução v2 em desenvolvimento.** React/Vite, login, cadastros, disponibilidade e fluxo de agendamento existentes foram integrados à `main` com as regras aprovadas. O [CI da integração](https://github.com/emmanuelulb/app-agendamentos/actions/runs/35917379052) passou. A fundação v2 ainda não é uma experiência completa e não foi publicada. Evidências anteriores em [entrega final](docs/entrega-final.md); estado atual em [PROGRESS.md](PROGRESS.md).

## Documentação para continuar o projeto

| Tema | Documento |
| --- | --- |
| Produto v2 e regras aprovadas | [PRD v2](PRD-v2.md), [regras](docs/regras-negocio-v2.md), [critérios de aceite](docs/criterios-aceite-v2-fundacao.md) |
| Ordem de implementação e recortes atuais | [plano v2](docs/plano-implementacao-v2.md), [SDD da fundação](docs/sdd-v2-fundacao.md), [SDD dos clientes por contexto](docs/sdd-v2-clientes-contextuais.md), [SDD dos serviços por contexto](docs/sdd-v2-servicos-contextuais.md), [SDD da agenda particular](docs/sdd-v2-agenda-particular.md), [SDD dos convites](docs/sdd-v2-convites-horarios.md), [SDD da agenda empresarial](docs/sdd-v2-agenda-empresa.md), [SDD do calendário](docs/sdd-v2-calendario.md), [SDD da operação particular](docs/sdd-v2-operacao-particular.md), [SDD das opções empresariais](docs/sdd-v2-opcoes-agenda-empresa.md), [SDD da marcação empresarial](docs/sdd-v2-marcacao-empresa.md), [SDD do resultado empresarial](docs/sdd-v2-resultado-empresa.md), [SDD da série particular](docs/sdd-v2-recorrencia-particular.md), [SDD da série empresarial](docs/sdd-v2-recorrencia-empresa.md), [progresso](PROGRESS.md) |
| Estado do código e decisões | [arquitetura](ARCHITECTURE.md), [ADR](ADR.md), [histórico de mudanças](CHANGELOG.md) |
| Integração das branches v2 à `main` | [revisão de integração](docs/revisao-integracao-v2.md), [progresso](PROGRESS.md) |
| API e acesso | [contratos HTTP](docs/api.md), [autenticação](docs/auth.md), [contas e sessões](docs/contas-e-sessoes.md) |
| Instalação, variáveis e problemas | [setup abaixo](#setup-local-macoslinux-bash-ou-zsh), [exemplo de ambiente](.env.example), [operação e recuperação](docs/operacao.md), [falhas de acesso](docs/auth.md#falhas-e-limites) |

As instruções para agentes estão em [AGENTS.md](AGENTS.md); o checklist de documentação anterior aos commits está lá. O [SDD anterior](SDD.md), [requisitos do MVP](REQUISITOS.md) e [RoadMap anterior](RoadMap.md) permanecem como contratos históricos dos fluxos ainda não migrados. A área **Atuação v2** cadastra clientes e serviços por contexto; **Calendário v2** consulta os novos atendimentos, permite criar atendimentos particulares e empresariais nos acordos aceitos, criar séries em ambos os contextos após prévia e registrar conclusão ou falta conforme a permissão. O [primeiro recorte de comunicação](docs/sdd-v2-link-cliente.md) permite compartilhar manualmente um link individual e ao cliente consultar ou cancelar sem conta. E-mail automático e demais avisos seguem pendentes. A agenda anterior permanece separada.

## Evolução disponível

Contas e sessões, agenda semanal, histórico de clientes e painel de operação pertencem ao MVP publicado. A função de IA existente é experimental e será redesenhada após os fluxos principais da v2. [Entrega técnica e validação anterior](docs/entrega-evolucao.md).

## Acesso publicado

- [Abrir Agenda](https://app-agendamentos-alpha.vercel.app)
- [Saúde da API](https://api-production-ef992.up.railway.app/health/ready)

A conta inicial e sua senha são entregues separadamente ao responsável, nunca no Git. Operação, publicação e recuperação em [docs/operacao.md](docs/operacao.md).

## Interface local

Requisitos adicionais: Node.js 22 e npm. Depois de iniciar a API em 127.0.0.1:5080 pelo procedimento abaixo:

```bash
cd frontend
npm ci
npm run dev
```

A URL exibida pelo Vite serve a interface. O proxy local encaminha /api à API .NET. Para build com API separada, definir VITE_API_BASE_URL com a origem HTTPS da API; nunca colocar segredos em variáveis VITE_. Na publicação atual da Vercel, deixar essa variável ausente ou vazia: `frontend/vercel.json` encaminha `/api` ao Railway na mesma origem. JWT fica em memória. Na evolução E2, cookie HttpOnly restaura o acesso após recarga por até quatro horas; Sair revoga a sessão. Ver docs/contas-e-sessoes.md.

```bash
npm run build
npm run format:check
```

## Teste de interface reproduzível

Na raiz, com Docker ativo e backend compilado em Release:

```bash
python3 scripts/start-ui-qa.py
cd frontend
npx playwright install chromium
npm run test:e2e
```

O script cria banco e contas isolados, mantém manifesto privado em work/ui-qa e imprime as URLs efetivas. Reutiliza o ambiente apenas se estiver saudável; nunca limpa o banco de desenvolvimento. Evidências ficam em work/qa, ignoradas pelo Git. Ver docs/operacao.md para publicação e recuperação.

## Setup local (macOS/Linux, Bash ou Zsh)

Pré-requisitos: Git, .NET SDK **10.0.400** (aceita patches da mesma faixa via global.json), Docker com Compose e daemon em execução. Os testes usam containers temporários e precisam de Docker mesmo quando o banco local já estiver ligado.

Na raiz do repositório:

```bash
cp -n .env.example .env
```

Edite `.env`: substitua os placeholders por segredos locais aleatórios, mantendo a senha do PostgreSQL igual à da connection string. Pode gerar cada segredo com `openssl rand -hex 32`. O arquivo não é versionado. Configure o fuso IANA da unidade; `America/Fortaleza` no exemplo é apenas configuração de desenvolvimento. As três variáveis JWT agora são obrigatórias para iniciar a API. Configure chave aleatória, emissor e audiência.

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

O .NET não lê `.env` automaticamente. No PowerShell, defina as variáveis correspondentes em `$env:ConnectionStrings__Default`, `$env:Agenda__TimeZoneId` e `$env:ASPNETCORE_URLS` antes dos comandos dotnet; o Compose lê `.env` por conta própria. Não execute `source` em arquivo de origem desconhecida.

API local em `http://127.0.0.1:5080`, banco em `127.0.0.1:55432`. Porta do banco alterada exige ajustar tanto POSTGRES_PORT quanto a connection string. Não há migração automática na inicialização: alterações de schema são aplicadas pelo comando explícito acima. Não há usuário/senha de aplicação pré-cadastrado.

Em outro terminal:

```bash
curl --fail http://127.0.0.1:5080/health/live
curl --fail http://127.0.0.1:5080/health/ready
```

Ambas retornam `Healthy` após aplicar o schema. `live` verifica o processo; `ready` exige conexão e ausência de migrations pendentes e retorna 503 quando indisponível. São rotas de infraestrutura anônimas, sem dados de negócio nem detalhes internos na resposta. Os endpoints do fluxo de agendamento estão disponíveis conforme [docs/api.md](docs/api.md). Crie primeiro uma conta usando [docs/auth.md](docs/auth.md); não há credencial padrão.

Para parar: Ctrl+C na API e `docker compose stop`. O volume preserva os dados. Não use `docker compose down -v` para uma parada normal: ele remove os dados locais. Alterar a senha no `.env` não altera a senha de um banco já inicializado; preserve a configuração existente ou faça uma alteração administrativa consciente.

## Testes e verificação

```bash
dotnet format Agendamentos.slnx --verify-no-changes --no-restore
dotnet test Agendamentos.slnx -c Release --no-build --logger trx --results-directory TestResults
dotnet ef migrations has-pending-model-changes --project backend/Agendamentos.Api --configuration Release --no-build
```

Os testes de integração criam e removem seus próprios bancos/containers com senha aleatória; não usam `.env` nem apagam o banco de desenvolvimento. Os unitários verificam configuração e cálculo temporal; integração cobre schema, autenticação, CRUD, reserva, transições, rollback, constraints e disputas de gravação em PostgreSQL real. Cada cenário limpa apenas seu banco efêmero. As classes de integração são executadas uma por vez para evitar disputa de recursos entre containers; as requisições concorrentes dentro de cada teste continuam simultâneas. Os [critérios da fundação v2](docs/criterios-aceite-v2-fundacao.md) delimitam o recorte atual; a [matriz do MVP](docs/criterios-aceite.md) permanece como referência histórica.

CI em `.github/workflows/ci.yml`: restore com lockfiles, formatação, build Release, testes e comparação modelo/migration. Sem deploy automático nesta fase. O workflow roda nas alterações publicadas no GitHub; os comandos também podem ser verificados localmente.

Se Testcontainers não encontrar o Docker Desktop, confirme `docker info`. Em instalações que não expõem o socket padrão, use `export DOCKER_HOST="$(docker context inspect --format '{{.Endpoints.docker.Host}}')"` no terminal de testes. Não desative a limpeza do Testcontainers para esconder falhas de infraestrutura.

## Estrutura implementada

```text
Agendamentos.slnx
backend/
  Agendamentos.Api/
    Configuration/    # JWT, erros, serialização e comandos administrativos
    Controllers/      # Rotas autenticadas
    DTOs/             # Entradas e respostas
    Interfaces/       # Contratos de serviços e persistência
    Services/         # Autenticação, cadastros e agenda de leitura
    Repositories/     # Consultas e unidade de trabalho transacional
    Data/             # DbContext, mapeamentos e migrations
    Models/           # Entidades e enums; Usuario usa Identity
    Health/           # Disponibilidade do banco/schema
    Program.cs
  Agendamentos.UnitTests/
  Agendamentos.IntegrationTests/
frontend/             # Interface React/Vite e testes de navegação
infra/postgres/       # Inicialização idempotente de btree_gist
.github/workflows/    # CI de backend e frontend
```

Services/Repositories/Controllers desta fase já existem; toda escrita de cadastro usa a unidade transacional com contexto novo por tentativa. O frontend do MVP existe em `frontend/`; a fundação v2 ainda não foi publicada. O núcleo de reservas reutiliza a unidade transacional; operação em [docs/agendamentos.md](docs/agendamentos.md). Validação operacional da autenticação e instruções administrativas estão em [docs/auth.md](docs/auth.md).

## Atualização de uma instalação anterior

Recarregue o .env com JWT configurado, restaure as dependências, compile e aplique `database update` pelos comandos acima. A migration UniqueUserEmail exige e-mails normalizados únicos: se houver duplicados criados manualmente, resolva-os antes; a migration não apaga contas automaticamente. PreventBookingOverlap também exige que não existam reservas não canceladas sobrepostas no mesmo grupo; ela não corrige registros automaticamente.

## Stack

- **Backend:** C# / .NET 10 (LTS) + ASP.NET Core Web API (Controller → Service → Repository) + Entity Framework Core (Npgsql)
- **Banco:** PostgreSQL, com a extensão `btree_gist` para a constraint de concorrência (SDD §6)
- **Auth:** ASP.NET Core Identity + JWT
- **Testes:** xUnit + Testcontainers
- **Frontend:** React, Vite e TypeScript
- **Deploy:** Railway (backend + Postgres) + Vercel (frontend)

## Time

3 pessoas — 2 dedicadas ao backend, 1 ao frontend, divididos por camada.

## Licença

Projeto de treinamento — uso interno.

Fonte histórica: [a92f7ff / RoadMap-historico-2026-09-01.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/RoadMap-historico-2026-09-01.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# Histórico — roteiro anterior à revisão de 2026-09-05

Documento preservado para rastrear etapas e responsabilidades antigas. O plano vigente está em [RoadMap.md](RoadMap.md); regras antigas conflitantes não orientam novas entregas.

# RoadMap — Sistema de Agendamento de Serviços (app-agendamentos)

> Baseado no [SDD.md](SDD.md), que por sua vez traduz o PRD. Este roadmap divide o projeto em etapas sequenciais (algumas paralelizáveis). Para cada etapa: o que entregar, nível de complexidade de implementação, e qual modelo Claude usar ao pedir ajuda de código nessa etapa — a lógica é gastar menos (Haiku) onde é repetitivo/mecânico e mais (Opus) exatamente onde um erro custa caro (a parte de concorrência/conflito de horário, que é o próprio objetivo de aprendizado do projeto).

**Time:** 2 pessoas no backend (C#), 1 pessoa no frontend. Etapas de backend e frontend em fases distintas rodam em paralelo quando indicado.

**Critério de modelo:**
- **Haiku** — tarefas mecânicas/repetitivas, padrão já estabelecido, baixo risco se sair levemente diferente do esperado (CRUD repetido, scaffolding, configuração).
- **Sonnet** — implementação padrão do dia a dia: segue uma especificação clara do SDD, exige atenção mas não é uma decisão de design nova nem código de alto risco.
- **Opus** — pontos onde a correção é crítica e/ou o raciocínio é sutil: a parte de concorrência (o núcleo técnico do projeto), segurança de autenticação, e o teste que prova que a concorrência realmente funciona.

---

## Etapa 0 — Setup do ambiente e infraestrutura
**Complexidade:** Baixa
**Modelo recomendado:** Haiku
**Quem:** Qualquer um dos 2 do backend (não paraleliza — é um único setup compartilhado)

**Entregáveis:**
- Monorepo criado (`/backend`, `/frontend` vazio por enquanto) e primeiro commit.
- Solution .NET 10 com projeto `Agendamentos.Api` (Web API) dentro de `/backend`.
- `docker-compose.yml` com Postgres local (para desenvolvimento, espelhando a versão do Railway) + extensão `btree_gist` habilitada no script de init.
- Projeto criado no Railway, Postgres provisionado lá, variáveis de ambiente (`ConnectionStrings__Default`) documentadas num `.env.example`.
- Pipeline básico de CI (GitHub Actions): `dotnet build` + `dotnet test` a cada push/PR (sem deploy ainda).

**Por que Haiku:** é configuração mecânica, sem decisão de design — o SDD já define a stack inteira (seção 2).

---

## Etapa 1 — Modelagem de entidades e primeira migration
**Complexidade:** Média
**Modelo recomendado:** Sonnet
**Quem:** 1 pessoa do backend

**Entregáveis:**
- Classes de `/Entities` conforme SDD seção 4.1 (`Prestador`, `Servico`, `ServicoDisponibilidade`, `Cliente`, `Agendamento`, `Usuario`), com os enums `DiaSemana`, `StatusAgendamento`, `PapelUsuario`.
- `AppDbContext` com `DbSet` de cada entidade, `Fluent API` configurando a chave única composta `(ServicoId, DiaSemana)` em `ServicoDisponibilidade` (SDD 4.2).
- Primeira migration (`dotnet ef migrations add InitialCreate`) e `database update` rodando local contra o Postgres do docker-compose.
- **Ainda sem a constraint de exclusão** (isso é a Etapa 5, de propósito — separar "schema básico" de "garantia de concorrência" facilita revisão e ensino).

**Por que Sonnet:** exige atenção correta a nullability (`PrestadorId` opcional, `Preco` opcional) e aos relacionamentos, mas segue diretamente o que já está especificado no SDD — não é uma decisão nova.

---

## Etapa 2 — Autenticação (Identity + JWT)
**Complexidade:** Alta (não pela dificuldade técnica em si, mas porque é conceito novo para todo o time)
**Modelo recomendado:** Opus
**Quem:** 1 pessoa do backend (idealmente a que vai depois explicar pro resto do time)

**Entregáveis:**
- Documento curto (pode ser uma seção deste próprio repo, `/backend/docs/jwt-explicado.md`) explicando: o que é um JWT, o que são claims, por que a assinatura impede alteração, como e quando ele expira — escrito para quem nunca usou JWT.
- ASP.NET Core Identity configurado para `Usuario` (senha com hash).
- Endpoint `POST /api/auth/login` (SDD seção 8/9): valida credenciais, emite JWT com claims `sub`, `papel`, `prestadorId`.
- Middleware `[Authorize]` protegendo todos os endpoints exceto login.
- Teste de integração: login com credenciais corretas retorna 200 + token; credenciais erradas retorna 401; endpoint protegido sem token retorna 401.

**Por que Opus:** segurança tolera pouco erro (chave de assinatura, expiração, validação), e como ninguém do time já viu isso, o material explicativo gerado precisa estar correto e didático na primeira tentativa — não é o lugar para economizar revisão.

---

## Etapa 3 — CRUD de Prestador, Cliente, Serviço + Disponibilidade
**Complexidade:** Média (3a) / Baixa (3b)
**Modelo recomendado:** Sonnet para 3a, Haiku para 3b
**Quem:** pode paralelizar entre os 2 do backend depois que 3a define o padrão

### 3a — Prestador (define o padrão para o resto)
- `IPrestadorRepository` + `PrestadorRepository` (EF Core), `IPrestadorService` + `PrestadorService`, `PrestadorController` com os 4 endpoints (SDD seção 3 e 9).
- Regra: prestador inativo não pode ser desativado se tiver agendamentos futuros ativos — decisão de UX simples, mas é a primeira vez que a regra "ativo/inativo" aparece, então serve de modelo.
- Testes unitários do Service.
- **Modelo: Sonnet** — é a primeira vez que o padrão Controller→Service→Repository é escrito de verdade; vale a pena um modelo mais cuidadoso para o time copiar depois.

### 3b — Cliente, Serviço e ServicoDisponibilidade (repete o padrão de 3a)
- Mesma estrutura de 3a, aplicada a `Cliente` (CRUD simples) e a `Servico`+`ServicoDisponibilidade` (CRUD + validação de no máximo 1 janela por dia da semana, SDD 4.2).
- **Modelo: Haiku** — é literalmente repetir o padrão já validado em 3a com campos diferentes; baixo risco, alta repetição.

---

## Etapa 4 — Algoritmo de cálculo de horários disponíveis
**Complexidade:** Alta
**Modelo recomendado:** Sonnet
**Quem:** 1 pessoa do backend

**Entregáveis:**
- `AgendaService.CalcularHorariosDisponiveis(servicoId, data)` implementando exatamente os 5 passos da SDD seção 5.
- Endpoint `GET /api/servicos/{id}/horarios-disponiveis`.
- Testes unitários cobrindo os critérios de aceite do PRD (seção 8) que dependem só do cálculo (não da persistência concorrente): geração de slots de 30 min até o fechamento, serviço inativo no dia retorna vazio, remoção de slots conflitantes.

**Por que Sonnet:** é lógica com vários casos de borda (arredondamento de slots, filtro por prestador vs. global), mas o algoritmo já está inteiramente descrito passo a passo no SDD — é tradução de especificação para código, não pesquisa de solução nova.

---

## Etapa 5 — Constraint de concorrência no Postgres (o núcleo do projeto)
**Complexidade:** Muito Alta
**Modelo recomendado:** Opus
**Quem:** 1 pessoa do backend (a mais confortável com SQL, para depois explicar pro time)

**Entregáveis:**
- Migration manual com o SQL exato da SDD seção 6.1 (`CREATE EXTENSION btree_gist`, coluna gerada `FaixaHorario`, as duas `EXCLUDE USING gist`).
- Tratamento da exceção `PostgresException` (`SqlState == "23P01"`) no Repository, traduzindo para uma mensagem de negócio (SDD 6.2).
- Teste de integração manual (via `psql` ou script) inserindo dois agendamentos conflitantes diretamente no banco para provar que a constraint rejeita — **antes** de qualquer código C# de aplicação usar isso, para validar a constraint isoladamente.

**Por que Opus:** é SQL avançado (GIST + range types + exclusion constraints) que o EF Core não gera sozinho, com pouquíssima margem de erro — um `WHERE` errado nessas constraints derrota o propósito inteiro do projeto (permitir silenciosamente um double-booking). É também a parte que mais vale a pena entender fundo para a apresentação.

---

## Etapa 6 — Criação, cancelamento e reagendamento de Agendamento
**Complexidade:** Alta
**Modelo recomendado:** Opus
**Quem:** 1 pessoa do backend (idealmente quem fez a Etapa 5)

**Entregáveis:**
- `AgendamentoService.Criar`: integra o cálculo da Etapa 4, as validações da SDD seção 7 (serviço exige prestador → prestador obrigatório; prestador ativo; dentro da disponibilidade), a pré-checagem de overlap, e captura o erro da constraint (Etapa 5) como fallback.
- `AgendamentoService.Cancelar` e `Reagendar` (cancela + cria novo atomicamente, numa transação).
- `ServicoDisponibilidadeService`: cancelamento em cascata quando a disponibilidade muda (SDD 6.3), na mesma transação da atualização.
- Endpoints correspondentes (SDD seção 9).

**Por que Opus:** é onde todas as regras de negócio do PRD convergem num único fluxo; um bug aqui compromete exatamente a garantia que o projeto existe para provar.

---

## Etapa 7 — Testes de integração completos (Testcontainers)
**Complexidade:** Alta
**Modelo recomendado:** Opus
**Quem:** os 2 do backend (dividem os cenários)

**Entregáveis:**
- Suite de testes de integração com Postgres real (Testcontainers) implementando literalmente os critérios de aceite do PRD (seção 8), listados na SDD seção 10.
- **Teste de concorrência real**: duas chamadas HTTP/Service em paralelo (`Task.WhenAll`) para o mesmo horário — exatamente uma deve suceder e a outra deve receber o erro de negócio, não uma exceção não tratada.

**Por que Opus:** escrever um teste de concorrência que realmente prova a garantia (e não só parece provar) é sutil — é fácil escrever um teste que "passa" sem de fato exercitar a corrida entre as duas transações.

---

## Etapa 8 — Decisão do framework de frontend
**Complexidade:** Baixa (é decisão, não implementação)
**Modelo recomendado:** Sonnet
**Quem:** a pessoa do frontend, com input do time

**Entregáveis:**
- Comparação curta entre React+Vite, Next.js e Blazor à luz do que já foi decidido (backend em C# separado, hospedagem Vercel, time com pouca experiência prévia declarada) — decisão registrada como atualização da SDD seção 12.
- Protótipo de tela no Figma (já previsto pelo usuário) usado como referência visual antes de codar.

---

## Etapa 9 — Setup do frontend e integração com autenticação
**Complexidade:** Média
**Modelo recomendado:** Sonnet
**Quem:** a pessoa do frontend (pode começar em paralelo com as Etapas 4–7 do backend, usando endpoints mockados até o backend estar pronto)

**Entregáveis:**
- Projeto de frontend criado conforme decisão da Etapa 8, com cliente HTTP configurado para a API.
- Tela de login consumindo `POST /api/auth/login`, armazenando o JWT (local storage ou memória, decisão a fechar aqui) e anexando `Authorization: Bearer` nas chamadas seguintes.
- Rota protegida básica (redireciona para login se não autenticado).

---

## Etapa 10 — Telas de CRUD (Prestadores, Serviços, Clientes)
**Complexidade:** Baixa/Média, repetitivo
**Modelo recomendado:** Haiku
**Quem:** a pessoa do frontend

**Entregáveis:**
- Listagem + formulário de criação/edição para cada uma das 3 entidades, consumindo os endpoints da Etapa 3.

**Por que Haiku:** três telas com a mesma estrutura (lista + formulário), baixo risco, alta repetição.

---

## Etapa 11 — Tela de agendamento
**Complexidade:** Alta
**Modelo recomendado:** Sonnet
**Quem:** a pessoa do frontend

**Entregáveis:**
- Fluxo completo do PRD seção 9: escolher cliente → serviço → data → ver horários calculados (Etapa 4) → escolher prestador se exigido → confirmar.
- Tratamento visual do erro de conflito vindo do backend (mensagem de negócio da Etapa 6/9, não um erro genérico).
- Visualização da agenda do dia filtrável por prestador (RF07).

**Por que Sonnet:** é a tela com mais estados e mais dependência de dados assíncronos calculados no backend; merece mais cuidado que o CRUD repetitivo da Etapa 10, mas ainda é implementação direta de um fluxo já bem especificado no PRD/SDD.

---

## Etapa 12 — Deploy de produção
**Complexidade:** Baixa
**Modelo recomendado:** Haiku
**Quem:** 1 pessoa (qualquer)

**Entregáveis:**
- Backend + Postgres publicados no Railway (produção), com a migration da Etapa 5 aplicada e a extensão `btree_gist` confirmada no ambiente.
- Frontend publicado na Vercel, apontando para a URL de produção do backend.
- Variáveis de ambiente (JWT secret, connection string) configuradas nos dois ambientes, nunca commitadas.

---

## Etapa 13 — Hardening e revisão final
**Complexidade:** Média
**Modelo recomendado:** Sonnet
**Quem:** os 3, revisão cruzada

**Entregáveis:**
- Revisão de segurança básica: JWT secret fora do código, CORS configurado só para o domínio do frontend, mensagens de erro não vazando detalhes internos.
- Checklist dos critérios de aceite do PRD (seção 8) validado manualmente na aplicação publicada, não só nos testes automatizados.
- README do repositório com instruções de setup local (docker-compose, migrations, como rodar os testes) — essencial para a apresentação do projeto.

---

## Visão Geral de Paralelização

```
Etapa 0 (setup) → Etapa 1 (entidades) → Etapa 2 (auth) → Etapa 3a (padrão CRUD)
                                                              |
                                          Etapa 3b ───────────┤
                                          Etapa 4 (cálculo)   ├── podem rodar em paralelo
                                          Etapa 8 (frontend)  ┘   entre os 2 do backend
                                                              |
                                          Etapa 5 (concorrência) → Etapa 6 (agendamento) → Etapa 7 (testes)
                                                              |
                                          Etapa 9 → Etapa 10 → Etapa 11 (frontend, em paralelo com 4-7)
                                                              |
                                          Etapa 12 (deploy) → Etapa 13 (hardening)
```

A pessoa do frontend pode iniciar a Etapa 8 assim que a Etapa 2 (auth) estiver definida (precisa saber o formato do JWT), sem esperar o backend inteiro terminar.

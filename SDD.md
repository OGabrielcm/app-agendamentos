# SDD — Sistema de Agendamento de Serviços (app-agendamentos)

> Spec-Driven Development. Este documento traduz o PRD (`prd-servico-agendamento.md`) em decisões técnicas concretas: arquitetura, modelo de dados, contratos de API, estratégia de concorrência e não-funcionais. É a fonte de verdade técnica do projeto — qualquer implementação deve seguir o que está aqui; qualquer mudança de decisão técnica deve atualizar este arquivo primeiro.

## 1. Visão Técnica

Projeto de treinamento em equipe (3 pessoas: 2 no backend, 1 no frontend). O objetivo técnico principal — reforçado ao longo de todo este SDD — é modelar corretamente **disponibilidade de agenda e conflito de horário sob concorrência real**, não construir um produto de negócio completo.

## 2. Stack

| Camada | Tecnologia | Observação |
|---|---|---|
| Backend | C# / .NET 10 (LTS), ASP.NET Core Web API | Projeto único, arquitetura em camadas (não Clean Architecture completa) |
| Acesso a dados | Entity Framework Core (Npgsql provider) | LINQ para CRUD; SQL bruto apenas na constraint de concorrência (via migration) |
| Banco de dados | PostgreSQL | Hospedado no Railway |
| Autenticação | ASP.NET Core Identity + JWT | Ver seção 8 |
| Frontend | **A decidir** (React+Vite, Next.js ou Blazor) | Prototipação em Figma já prevista; decisão técnica é uma etapa própria do Roadmap |
| Hospedagem backend + DB | Railway | Suporta Docker/.NET nativamente + Postgres gerenciado |
| Hospedagem frontend | Vercel | Independente da escolha de framework |
| Testes backend | xUnit (unitário) + Testcontainers (integração com Postgres real) | Foco nos cenários de overlap do PRD (seção 8) |
| Repositório | Monorepo (`/backend`, `/frontend`) | Time pequeno, facilita revisão cruzada |

## 3. Estrutura de Projeto (backend)

```
/backend
  /Controllers      → endpoints HTTP, tradução request/response, sem regra de negócio
  /Services         → regras de negócio (RN da seção 7 do PRD), orquestra Repositories
  /Repositories     → acesso a dados via EF Core (DbContext)
  /Interfaces       → contratos de Service e Repository (IServicoService, IAgendamentoRepository, etc.)
  /Entities         → classes mapeadas pelo EF Core
  /DTOs             → objetos de entrada/saída da API (nunca expor Entities diretamente)
  /Data             → AppDbContext, Migrations/
  /Validators       → validação de entrada (ex: FluentValidation ou DataAnnotations)
  Program.cs        → composição de DI, pipeline HTTP, autenticação
```

Regra de dependência: `Controllers → Services → Repositories → Data`. Nenhuma camada pula a anterior (ex: Controller nunca chama Repository direto).

## 4. Modelo de Dados

### 4.1 Entidades

```csharp
class Prestador {
    Guid Id;
    string Nome;
    bool Ativo;
}

class Servico {
    Guid Id;
    string Nome;
    int DuracaoMinutos;
    decimal? Preco;
    bool RequerPrestador;
}

class ServicoDisponibilidade {
    Guid Id;
    Guid ServicoId;
    DiaSemana DiaSemana;       // enum: Segunda..Domingo
    TimeOnly HorarioAbertura;
    TimeOnly HorarioFechamento;
    bool Ativo;                // false = serviço não funciona nesse dia
}

class Cliente {
    Guid Id;
    string Nome;
    string Telefone;
}

class Agendamento {
    Guid Id;
    Guid? PrestadorId;         // null quando Servico.RequerPrestador == false
    Guid ClienteId;
    Guid ServicoId;
    DateOnly Data;
    TimeOnly HoraInicio;
    TimeOnly HoraFim;          // sempre derivado, nunca setado manualmente pelo caller
    StatusAgendamento Status;  // Agendado, Cancelado, Concluido
}

class Usuario {
    Guid Id;
    string Nome;
    string Email;
    string SenhaHash;
    PapelUsuario Papel;        // Atendente, Prestador
    Guid? PrestadorId;         // preenchido só quando Papel == Prestador
}
```

### 4.2 Relacionamentos e regras de integridade
- `Agendamento.PrestadorId` é `NOT NULL` **condicional**: aplicado em nível de aplicação (Service valida `Servico.RequerPrestador` antes de salvar) — Postgres não expressa NOT NULL condicional nativamente sem um `CHECK` cruzando tabelas, então a validação fica no Service (RN, seção 7 do PRD) com teste de integração cobrindo o caso.
- `Usuario.PrestadorId` é FK opcional para `Prestador.Id`. Quando um usuário com papel Prestador é criado, o fluxo de cadastro exige que ele também exista como `Prestador` (o Service de cadastro de usuário cria ou vincula o registro de Prestador correspondente).
- `ServicoDisponibilidade` tem chave única composta `(ServicoId, DiaSemana)` — um serviço tem no máximo uma janela por dia da semana (conforme escopo do MVP, seção 3 do PRD).

## 5. Cálculo de Horários Disponíveis (RF04, RF08, item 8 do PRD)

Algoritmo (executado no Service, não no banco):
1. Buscar `ServicoDisponibilidade` do serviço para o dia da semana da `Data` pedida. Se `Ativo == false` ou não existir registro, retornar lista vazia.
2. Gerar slots começando em `HorarioAbertura`, em passos de `Servico.DuracaoMinutos`, enquanto `slot + duracao <= HorarioFechamento`.
3. Buscar agendamentos ativos (status ≠ Cancelado) da mesma `Data` que sejam relevantes:
   - Se `RequerPrestador == true`: agendamentos do mesmo prestador (todos os serviços, pois um prestador não pode estar em dois lugares).
   - Se `RequerPrestador == false`: todos os agendamentos sem prestador (de qualquer serviço), conforme RN da seção 7.
4. Remover da lista de slots qualquer horário cujo intervalo `[inicio, fim)` sobreponha algum agendamento ativo relevante.
5. Retornar os slots restantes.

Este cálculo é **apenas para exibição** — a validação definitiva acontece no momento de salvar (seção 6), conforme exigido pelo PRD ("revalidado no servidor").

## 6. Concorrência e Integridade (o núcleo técnico do projeto)

### 6.1 Garantia de banco (fonte de verdade)

Duas constraints de exclusão no Postgres, usando a extensão `btree_gist` e um tipo `tsrange` derivado de `HoraInicio`/`HoraFim`:

```sql
CREATE EXTENSION IF NOT EXISTS btree_gist;

ALTER TABLE "Agendamentos"
  ADD COLUMN "FaixaHorario" tsrange
  GENERATED ALWAYS AS (
    tsrange(
      ("Data" + "HoraInicio")::timestamp,
      ("Data" + "HoraFim")::timestamp,
      '[)'
    )
  ) STORED;

-- Overlap por prestador (serviços que exigem prestador)
ALTER TABLE "Agendamentos"
  ADD CONSTRAINT "excl_overlap_por_prestador"
  EXCLUDE USING gist (
    "PrestadorId" WITH =,
    "FaixaHorario" WITH &&
  )
  WHERE ("PrestadorId" IS NOT NULL AND "Status" <> 'Cancelado');

-- Overlap global (serviços que não exigem prestador)
ALTER TABLE "Agendamentos"
  ADD CONSTRAINT "excl_overlap_global"
  EXCLUDE USING gist (
    "FaixaHorario" WITH &&
  )
  WHERE ("PrestadorId" IS NULL AND "Status" <> 'Cancelado');
```

Esta migration é a **única parte do projeto com SQL manual** — criada via `dotnet ef migrations add` seguida de edição manual do arquivo gerado (o EF não sabe gerar `EXCLUDE USING gist` sozinho).

### 6.2 Comportamento da aplicação
- O `AgendamentoService` faz uma pré-checagem (mesma lógica do passo 3–4 da seção 5) **antes** de tentar o `INSERT`, para devolver uma mensagem de erro de negócio clara ("Horário indisponível para este prestador").
- Se, mesmo assim, duas requisições concorrentes passarem pela pré-checagem ao mesmo tempo, o Postgres rejeita a segunda no `INSERT` com uma violação da constraint de exclusão. O Repository captura essa exceção específica (`PostgresException` com `SqlState == "23P01"`) e a traduz para a mesma mensagem de negócio — o usuário nunca vê um erro técnico de banco.
- Isso garante a exigência do PRD (seção 7): "dois agendamentos conflitantes não sejam salvos simultaneamente mesmo sob concorrência", sem depender de locks manuais que alguém no time possa esquecer de usar.

### 6.3 Cancelamento em cascata por mudança de disponibilidade
Quando `ServicoDisponibilidade` é atualizada de forma que desativa um dia ou reduz a janela:
1. Dentro da mesma transação da atualização, o `ServicoDisponibilidadeService` busca todos os `Agendamento` futuros e ativos daquele serviço, naquele dia da semana, cujo horário caia fora da nova janela.
2. Esses agendamentos têm `Status` alterado para `Cancelado`.
3. Não há reagendamento automático (conforme PRD) — a resposta da API retorna a lista de agendamentos cancelados para o atendente contatar os clientes manualmente.

## 7. Regras de Negócio → Onde Vivem no Código

| Regra (PRD seção 7) | Implementação |
|---|---|
| Overlap por prestador / overlap global | Constraint de banco (6.1) + pré-checagem (6.2) |
| `RequerPrestador == true` exige `PrestadorId` | Validação no `AgendamentoService.Criar` |
| Agendamento só em dia/horário de `ServicoDisponibilidade` ativa | Validação no `AgendamentoService.Criar`, reusando o algoritmo da seção 5 |
| `HoraFim` derivado, não editável | DTO de entrada não tem campo `HoraFim`; calculado no Service |
| Cancelamento libera horário | Natural pela constraint filtrar `Status <> Cancelado` |
| Prestador inativo não recebe agendamento | Validação no `AgendamentoService.Criar` |
| Revalidação no servidor | Toda escrita passa pelo Service, nunca confia em payload do cliente para horários calculados |
| Cancelamento em cascata por mudança de disponibilidade | `ServicoDisponibilidadeService.Atualizar` (seção 6.3) |

## 8. Autenticação (RF09)

- ASP.NET Core Identity gerencia usuários e hash de senha.
- Login (`POST /api/auth/login`) valida credenciais e emite um **JWT** assinado (HMAC-SHA256, chave via variável de ambiente), contendo claims: `sub` (UsuarioId), `papel`, `prestadorId` (se houver), e expiração curta (ex: 4h) — sem refresh token no MVP (fora de escopo, adiciona complexidade sem valor de aprendizado imediato).
- Frontend guarda o token (localStorage ou memória, a decidir na etapa de frontend) e envia em `Authorization: Bearer <token>` em toda chamada.
- Middleware `[Authorize]` protege todos os endpoints exceto `/api/auth/login`.
- **Nota para o time**: como ninguém trabalhou com JWT antes, o Roadmap tem uma etapa dedicada só para explicar o conceito (o que é um token, o que são claims, por que ele não pode ser alterado sem invalidar a assinatura, como expira) antes de implementar essa parte.

## 9. Contratos de API (principais endpoints)

| Método | Rota | Descrição |
|---|---|---|
| POST | `/api/auth/login` | Autentica, retorna JWT |
| GET/POST/PUT/DELETE | `/api/prestadores` | CRUD de prestadores |
| GET/POST/PUT/DELETE | `/api/servicos` | CRUD de serviços + disponibilidade |
| GET/POST/PUT/DELETE | `/api/clientes` | CRUD de clientes |
| GET | `/api/servicos/{id}/horarios-disponiveis?data=YYYY-MM-DD` | Calcula horários livres (seção 5) |
| POST | `/api/agendamentos` | Cria agendamento (valida seção 6/7) |
| PUT | `/api/agendamentos/{id}/cancelar` | Cancela |
| PUT | `/api/agendamentos/{id}/reagendar` | Cancela o atual + cria novo, atomicamente |
| GET | `/api/agendamentos?data=YYYY-MM-DD&prestadorId=` | Agenda do dia, filtrável (RF07) |

Todas as respostas de erro de validação de negócio usam um formato padrão `{ "codigo": "...", "mensagem": "..." }` para o frontend distinguir erro de negócio de erro técnico (500).

## 10. Testes

- **Unitários (xUnit)**: `AgendamentoService`, `ServicoDisponibilidadeService` — cobrem as regras da seção 7 isoladamente (Repository mockado via interface).
- **Integração (xUnit + Testcontainers, Postgres real)**: recriam literalmente os critérios de aceite do PRD (seção 8):
  - Barba 8h20–8h40 bloqueia Corte 8h30 mesmo prestador.
  - Exame 10h rejeitado por Retorno sobreposto (sem prestador).
  - Duas Consultas 10h com médicos diferentes: permitido.
  - Exame inativo numa segunda: nenhum horário oferecido.
  - Cancelamento libera o intervalo.
  - Geração de slots de 30 min até o limite de fechamento.
  - **Teste de concorrência real**: duas chamadas paralelas (`Task.WhenAll`) tentando o mesmo horário — exatamente uma deve ter sucesso.

## 11. Fora de Escopo (herdado do PRD, seção 3)

Autoatendimento do cliente, notificações automáticas, multi-tenant, pagamentos, relatórios, horário individual por prestador, múltiplas janelas por dia, refresh token, modelo de "visita a cliente".

## 12. Decisões em Aberto (a fechar no Roadmap)

- Framework de frontend (React+Vite / Next.js / Blazor) — etapa própria no Roadmap, antes de iniciar UI.
- Onde o JWT fica armazenado no frontend (depende da escolha acima).

## 13. Time

3 pessoas: 2 dedicadas ao backend (C#), 1 dedicada ao frontend. Divisão por camada — cada etapa do Roadmap indica quantas pessoas podem trabalhar nela em paralelo.

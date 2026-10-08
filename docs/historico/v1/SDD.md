Fonte histórica: [a92f7ff / SDD.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/SDD.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# SDD — Sistema de Agendamento de Serviços (app-agendamentos)

> Este SDD é o contrato técnico histórico dos endpoints do MVP ainda não migrados. O produto v2 aprovado tem [PRD próprio](../../../PRD-v2.md) e [SDD da fundação](../../contratos/empresas/sdd-v2-fundacao.md); conflitos e transição estão em [ADR-22](../../../ADR.md) e na [revisão final](../../evidencias/revisao-final-regras-v2.md). Não aplicar decisões antigas de papel global ou cancelamento automático aos novos fluxos v2.

> Spec-Driven Development. Este documento traduz o PRD (`prd-servico-agendamento.md`) em decisões técnicas concretas: arquitetura, modelo de dados, contratos de API, estratégia de concorrência e não-funcionais. É a fonte de verdade técnica do projeto — qualquer implementação deve seguir o que está aqui; qualquer mudança de decisão técnica deve atualizar este arquivo primeiro.

**Revisão contratual:** 2026-09-05. Decisões de produto aprovadas por Gabriel (ADR-10); detalhamento técnico em ADR-11. Schema implementado na fase 2; fase 3 adiciona login, cadastros, disponibilidade e consulta da agenda em 2026-09-08. Núcleo de reservas, horários e exclusão de overlap implementado na fase 4, verificado localmente. Contratos HTTP completos em [../../contratos/api.md](../../contratos/api.md) e critérios verificáveis em [criterios-aceite.md](criterios-aceite.md). O PRD externo não foi inspecionado nesta revisão; as novas decisões têm origem na aprovação registrada, sem atribuí-las ao PRD original.

## 1. Visão Técnica

Projeto de treinamento em equipe (3 pessoas: 2 no backend, 1 no frontend). O objetivo técnico principal — reforçado ao longo de todo este SDD — é modelar corretamente **disponibilidade de agenda e conflito de horário sob concorrência real**, não construir um produto de negócio completo.

## 2. Stack

| Camada | Tecnologia | Observação |
|---|---|---|
| Backend | C# / .NET 10 (LTS), ASP.NET Core Web API | Projeto único, arquitetura em camadas (não Clean Architecture completa) |
| Acesso a dados | Entity Framework Core (Npgsql provider) | LINQ para CRUD; SQL bruto apenas na constraint de concorrência (via migration) |
| Banco de dados | PostgreSQL | Hospedado no Railway |
| Autenticação | ASP.NET Core Identity + JWT | Ver seção 8 |
| Frontend | React + Vite + TypeScript | SPA com sessão em memória; DESIGN.md e ADR-16 |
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
  /Models           → classes mapeadas pelo EF Core
  /DTOs             → objetos de entrada/saída da API (nunca expor entidades diretamente)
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
    bool Ativo;
}

class ServicoDisponibilidade {
    Guid Id;
    Guid ServicoId;
    DiaSemana DiaSemana;       // enum: Domingo=0..Sabado=6
    TimeOnly HorarioAbertura;
    TimeOnly HorarioFechamento;
    bool Ativo;                // false = serviço não funciona nesse dia
}

class Cliente {
    Guid Id;
    string Nome;
    string Telefone;
    bool Ativo;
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

class Usuario : IdentityUser<Guid> {
    // Id, Email e PasswordHash são gerenciados pelo Identity.
    string Nome;
    PapelUsuario Papel;        // Atendente, Prestador
    Guid? PrestadorId;         // preenchido só quando Papel == Prestador
}
```

### 4.2 Relacionamentos e regras de integridade
- `Agendamento.PrestadorId` é obrigatório se `Servico.RequerPrestador == true` e deve ser nulo se for `false`. O Service valida ambos os sentidos. A FK continua opcional; não usar CHECK que consulte outra tabela. A constraint de overlap protege os intervalos segundo o vínculo efetivamente gravado, não substitui essa validação.
- `Usuario.PrestadorId` é FK opcional para `Prestador.Id`. Quando um usuário com papel Prestador é criado, o procedimento administrativo vincula um `Prestador` já existente. Atendente não tem `PrestadorId`. Não há cadastro público nem endpoint de administração de usuários no MVP.
- `ServicoDisponibilidade` tem chave única composta `(ServicoId, DiaSemana)` — um serviço tem no máximo uma janela por dia da semana (conforme escopo do MVP, seção 3 do PRD).

- `Ativo` de Prestador, Servico e Cliente inicia como `true`. Consultas de histórico incluem vínculos inativos; seletores de novos agendamentos usam apenas cadastros ativos.
- FKs de Agendamento para Cliente/Servico/Prestador e de Usuario para Prestador usam restrição de exclusão, sem apagar histórico em cascata. Ao excluir um serviço sem reservas, suas janelas podem ser removidas na mesma transação. Prestador vinculado a usuário não pode ser excluído sem resolver esse vínculo pelo procedimento administrativo.
- `Status` deve ser persistido como texto (`Agendado`, `Cancelado`, `Concluido`), NOT NULL, com conversão explícita no EF Core e CHECK de valores; isso é pré-requisito do SQL da seção 6.1. DiaSemana deve ter mapeamento explícito compatível com `DayOfWeek` (Domingo=0 até Sábado=6).
- `Data`, `HoraInicio`, `HoraFim` são NOT NULL; CHECK `HoraInicio < HoraFim`. `DuracaoMinutos` inteira positiva, CHECK entre 1 e 1439; preço nulo ou não negativo, até 9999999999,99 e no máximo duas casas decimais, persistido como numeric(12,2); CHECK de abertura menor que fechamento. Essas validações também existem no Service.

### 4.3 Tempo, histórico e alterações (ADR-10)

- A unidade tem um único fuso IANA configurado em `Agenda__TimeZoneId`, obrigatório no ambiente. Não inferir o fuso pelo navegador ou pelo servidor. O identificador concreto é configuração de instalação; não há multiunidade no MVP.
- Instantes de autenticação usam UTC. Datas/horas de agenda são locais da unidade e usam precisão de minutos; segundos diferentes de zero são inválidos. O servidor compara com um relógio injetável, convertido para o fuso configurado.
- Novas reservas e destinos de reagendamento devem ter início estritamente maior que o instante atual e terminar no mesmo dia, sem virada de meia-noite. A consulta histórica da agenda continua permitida. Intervalos com início ou fim local inexistente/ambíguo em mudanças de fuso/horário de verão não são oferecidos e são rejeitados na escrita; conversão não pode escolher um offset silenciosamente.
- Para as regras de cadastro e cascata, reserva futura é `Status == Agendado` com início maior que agora. Intervalos já iniciados não são cancelados automaticamente por mudança de disponibilidade. Cada operação usa o mesmo instante de referência para seus predicados; ao repetir uma transação, obtém novo instante.
- Duração e `RequerPrestador` só mudam se não houver reservas futuras do serviço. Nome/preço podem mudar. Horários e vínculos de reservas existentes nunca são recalculados por edição de cadastro; o MVP não mantém versões de nomes/preços nem comprovantes financeiros.
- DELETE de Cliente/Servico/Prestador só é permitido sem qualquer reserva vinculada, inclusive cancelada/concluída, respeitando as demais FKs. Com histórico, usar `Ativo=false`. Inativação é bloqueada enquanto houver reservas futuras: o atendente deve resolvê-las primeiro. Reativação é permitida. Inativar cadastro e desativar disponibilidade são operações diferentes: a segunda mantém a cascata da seção 6.3.
- Nenhum agendamento é apagado fisicamente pela API. Concluídos não podem ser cancelados ou reagendados.

## 5. Cálculo de Horários Disponíveis (RF04, RF08, item 8 do PRD)

Contrato: `AgendaService.CalcularHorariosDisponiveis(servicoId, data, prestadorId?, reagendamentoDe?)`. O último parâmetro é opcional e só permite desconsiderar uma reserva Agendado do mesmo serviço para a consulta de reagendamento (../../contratos/api.md); nunca relaxa a validação do POST de criação. Atendente seleciona o prestador **antes** de consultar horários quando o serviço exigir. Serviço inexistente retorna 404; prestador obrigatório ausente ou vínculo indevido retorna 400; prestador inexistente retorna 404; prestador inativo retorna 409. Serviço inativo ou data passada retorna lista vazia.

Algoritmo (executado no Service, não no banco):
1. Buscar `ServicoDisponibilidade` do serviço para o dia da semana da `Data` pedida. Se `Ativo == false` ou não existir registro, retornar lista vazia.
2. Gerar slots começando em `HorarioAbertura`, em passos de `Servico.DuracaoMinutos`, enquanto `slot + duracao <= HorarioFechamento`.
3. Buscar agendamentos ativos (status ≠ Cancelado) da mesma `Data` que sejam relevantes:
   - Se `RequerPrestador == true`: agendamentos do mesmo prestador (todos os serviços, pois um prestador não pode estar em dois lugares).
   - Se `RequerPrestador == false`: todos os agendamentos sem prestador (de qualquer serviço), conforme RN da seção 7.
4. Remover horários passados, iguais ao instante atual, intervalos com início ou fim local ambíguo/inexistente e qualquer intervalo `[inicio, fim)` que sobreponha um agendamento relevante. Validar a duração positiva antes de iterar; não permitir overflow de TimeOnly ou passagem para outro dia.
5. Retornar os slots restantes em ordem crescente, com início e fim (../../contratos/api.md). Na escrita, o início precisa pertencer à grade ancorada na abertura, além de respeitar a janela e os conflitos. No reagendamento, a validação interna desconsidera somente a própria reserva original, nunca reservas de terceiros.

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
- Se, mesmo assim, duas requisições concorrentes passarem pela pré-checagem ao mesmo tempo, o Postgres rejeita a segunda no `INSERT` com uma violação da constraint de exclusão. A camada de persistência reconhece `PostgresException` com `SqlState == "23P01"` (inclusive como exceção interna de `DbUpdateException`) e, para as duas constraints conhecidas de overlap, a traduz para `HORARIO_INDISPONIVEL` (HTTP 409) — o usuário nunca vê um erro técnico de banco.
- Isso garante a exigência do PRD (seção 7): "dois agendamentos conflitantes não sejam salvos simultaneamente mesmo sob concorrência", sem depender de locks manuais que alguém no time possa esquecer de usar.

### 6.3 Cancelamento em cascata por mudança de disponibilidade
Quando `ServicoDisponibilidade` é atualizada de forma que desativa um dia ou reduz a janela:
1. Dentro da mesma transação da atualização, o `ServicoDisponibilidadeService` busca todos os `Agendamento` futuros e ativos daquele serviço, naquele dia da semana, cujo intervalo não caiba integralmente na nova janela; se o dia for desativado, todos os futuros desse dia da semana são afetados.
2. Esses agendamentos têm `Status` alterado para `Cancelado`.
3. Não há reagendamento automático (conforme PRD) — a resposta da API retorna a lista de agendamentos cancelados para o atendente contatar os clientes manualmente.

### 6.4 Coordenação das escritas e repetição (ADR-11)

Todas as transações de escrita de cadastros, disponibilidade e agendamentos usam isolamento `Serializable`, incluindo as leituras que decidem se a escrita é permitida. Consultar fora da transação não serve como validação definitiva. A exclusão GiST é implementada na migration PreventBookingOverlap como garantia independente para overlap.

O Service orquestra uma fronteira transacional por operação, exposta por interface e implementada na persistência; Repositories participantes compartilham o mesmo contexto/transação da tentativa, sem commits autônomos. Reagendamento, cascata e validação de cadastros não podem ser repartidos em transações distintas. Não é necessário introduzir um projeto/camada adicional.

Falha de serialização (`40001`) ou deadlock (`40P01`) exige rollback e repetição da operação completa, inclusive leituras, em novo contexto/transação. Limite: três tentativas totais, com pequeno atraso entre tentativas. Persistência trata também falhas do commit, não apenas de SaveChanges. Ao esgotar, responder 409 `CONCORRENCIA_REPETIR`; não reaproveitar a transação abortada nem repetir apenas o INSERT. Falhas de rede com resultado de commit desconhecido não recebem repetição automática cega. Nenhum efeito externo ocorre dentro de uma tentativa.

Testes devem provar criação versus redução/desativação de janela, versus mudança de duração/vínculo, versus inativação/exclusão de cadastros e disputas de transição de status. Resultado após commits equivale a uma ordem válida: a nova reserva fica válida, é cancelada pela cascata quando cabível ou a operação é rejeitada; nunca sobra reserva futura inválida por causa da corrida. Garantias entre tabelas dependem deste protocolo em todos os escritores; acesso SQL administrativo que o ignore não está coberto.

A escolha de isolamento e repetição é um detalhamento técnico para o volume pequeno do MVP. Referência: [PostgreSQL — Serializable](https://www.postgresql.org/docs/current/transaction-iso.html#XACT-SERIALIZABLE). A arquitetura deve ser reavaliada com evidências se a contenção se tornar um problema, sem remover garantias.

### 6.5 Cancelamento, reagendamento e conclusão

| Estado atual | Ação | Resultado |
|---|---|---|
| Agendado | Cancelar | Cancelado, libera o intervalo; operação manual do atendente |
| Cancelado | Cancelar novamente | Retorna o estado atual, sem novo efeito |
| Agendado | Reagendar | Cancela original + cria nova reserva na mesma transação |
| Cancelado ou Concluido | Reagendar | 409 `TRANSICAO_INVALIDA` |
| Agendado | Concluir, após o horário final | Concluido, mantém o histórico |
| Agendado | Concluir antes ou no instante final | 409 `ATENDIMENTO_NAO_TERMINADO` |
| Concluido | Concluir novamente | Retorna o estado atual, sem novo efeito |
| Cancelado | Concluir | 409 `TRANSICAO_INVALIDA` |
| Concluido | Cancelar | 409 `TRANSICAO_INVALIDA` |

Conclusão é manual pelo atendente; não há job automático. O destino do reagendamento obedece a todas as regras de criação e mantém cliente e serviço da reserva original; trocar cliente/serviço usa cancelamento e criação explícitos. Validar o estado original dentro da transação; persistir seu cancelamento antes da inserção substituta, ainda sem commit, para liberar o próprio intervalo na constraint (`IRepository.FlushAsync`, sem commit). Falha em qualquer ponto restaura a reserva original por rollback. Em duas tentativas de reagendar a mesma reserva, no máximo uma gera substituta. O sucesso só é devolvido após commit.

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
| Cancelamento em cascata por mudança de disponibilidade | `ServicoDisponibilidadeService.Atualizar` (seções 6.3–6.4) |
| Cadastros ativos, alterações e exclusão com histórico | Services de cadastro + FKs (seção 4.3) |
| Início futuro, duração positiva e término no mesmo dia | Validação temporal compartilhada (seções 4.3 e 5) |
| Transições de status e reagendamento atômico | `AgendamentoService` (seção 6.5) |
| Prestador lê somente a própria agenda | Autorização no servidor (seção 8.1) |

## 8. Autenticação (RF09)

- ASP.NET Core Identity gerencia usuários e hash de senha.
- Login (`POST /api/auth/login`) valida credenciais e emite um **JWT** assinado (HMAC-SHA256, chave via variável de ambiente), contendo claims: `sub` (UsuarioId), `papel`, `prestadorId` (se houver), e expiração de 4h — sem refresh token no MVP (fora de escopo, adiciona complexidade sem valor de aprendizado imediato).
- Frontend guarda o token somente em memória e envia em `Authorization: Bearer <token>` em toda chamada.
- Middleware/políticas protegem todos os endpoints de negócio exceto `/api/auth/login`. `/health/live` e `/health/ready` são exceções de infraestrutura (ADR-13), sem dados de negócio.
- **Nota para o time**: como ninguém trabalhou com JWT antes, o Roadmap tem uma etapa dedicada só para explicar o conceito (o que é um token, o que são claims, por que ele não pode ser alterado sem invalidar a assinatura, como expira) antes de implementar essa parte.

Implementação operacional, comandos e limites: [../../contratos/auth.md](../../contratos/auth.md). Login tem lockout de cinco falhas por 15 minutos e rate limit de 20 requisições/minuto/IP por processo (ADR-14).

### 8.1 Autorização e provisionamento

- Políticas explícitas para `Atendente` e `Prestador`; mapear a claim `papel` para papel/policy, sem supor que o nome é reconhecido automaticamente. Ver [ASP.NET Core — autorização por papel](https://learn.microsoft.com/en-us/aspnet/core/security/authorization/roles?view=aspnetcore-10.0).
- Apenas Atendente acessa cadastros, horários livres e comandos de agenda. Prestador pode somente consultar a própria agenda por data. Identidade e vínculo vêm do token validado/contexto autenticado, nunca de um papel enviado no body.
- Na agenda, Prestador sem filtro recebe somente seu vínculo. Filtro de outro prestador recebe 403; ausência de vínculo válido também recebe 403. Atendente pode consultar todos ou filtrar. A matriz por rota está em ../../contratos/api.md.
- Validar assinatura, algoritmo permitido, emissor, audiência e expiração. A implementação inclui `jti`, `iat` e `sst` para identificar emissão e revogar tokens via SecurityStamp; senha redefinida invalida tokens anteriores. Chave fora do código. Ausência/token inválido retorna 401; identidade autenticada sem permissão retorna 403. Não registrar senhas ou tokens em logs.
- Procedimento administrativo restrito ao operador do ambiente cria o primeiro atendente e demais contas usando Identity/UserManager. É idempotente por e-mail, sem senha padrão, sem reset de senha de conta existente ao reiniciar a API, sem expor credenciais em argumentos/logs versionados. Senha fornecida por entrada segura/segredo temporário; documentar criação e recuperação no setup de autenticação.
- Prestador precisa de cadastro prévio para vincular a conta; cliente não recebe conta. Não adicionar tela, registro público ou endpoint de gestão de usuários nesta versão. O procedimento administrativo não roda automaticamente em cada inicialização.

## 9. Contratos de API (principais endpoints)

| Método | Rota | Descrição |
|---|---|---|
| POST | `/api/auth/login` | Autentica, retorna JWT |
| GET/POST | `/api/prestadores` | Listar/criar cadastro |
| GET/PUT/DELETE | `/api/prestadores/{id}` | Consultar/editar/excluir conforme regras de histórico |
| GET/POST | `/api/servicos` | Listar/criar cadastro |
| GET/PUT/DELETE | `/api/servicos/{id}` | Consultar/editar/excluir conforme regras de histórico |
| GET/POST | `/api/clientes` | Listar/criar cadastro |
| GET/PUT/DELETE | `/api/clientes/{id}` | Consultar/editar/excluir conforme regras de histórico |
| GET | `/api/servicos/{id}/horarios-disponiveis?data=YYYY-MM-DD&prestadorId=UUID&reagendamentoDe=UUID` | Calcula horários livres; parâmetros opcionais/condicionais conforme seção 5 |
| GET | `/api/servicos/{id}/disponibilidades` | Lista janelas semanais |
| PUT | `/api/servicos/{id}/disponibilidades/{diaSemana}` | Cria/atualiza janela, com cascata quando cabível |
| POST | `/api/agendamentos` | Cria agendamento (valida seção 6/7) |
| PUT | `/api/agendamentos/{id}/cancelar` | Cancela |
| PUT | `/api/agendamentos/{id}/reagendar` | Cancela o atual + cria novo, atomicamente |
| PUT | `/api/agendamentos/{id}/concluir` | Conclusão manual pelo atendente, após o término |
| GET | `/api/agendamentos?data=YYYY-MM-DD&prestadorId=` | Agenda do dia, filtrável (RF07) |

A tabela acima é um resumo: rotas por ID, disponibilidade, DTOs, respostas e permissões estão em [../../contratos/api.md](../../contratos/api.md), parte normativa deste contrato. Todas as respostas de erro de validação de negócio usam um formato padrão `{ "codigo": "...", "mensagem": "..." }` para o frontend distinguir erro de negócio de erro técnico (500).

## 10. Testes

A matriz completa e rastreável está em [criterios-aceite.md](criterios-aceite.md). Os cenários abaixo são a base original preservada; autenticação/autorização, transições, limites temporais, histórico e concorrência entre configurações e reservas também são obrigatórios. Testes são entregues com cada comportamento, não apenas ao fim.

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

Autoatendimento do cliente, notificações automáticas, multi-tenant, pagamentos, relatórios, tela/API pública de gestão de usuários, atendimentos que atravessam meia-noite, horário individual por prestador, múltiplas janelas por dia, refresh token, modelo de "visita a cliente".

## 12. Decisões em Aberto (a fechar no Roadmap)

- Frontend decidido: React/Vite/TypeScript (ADR-16).
- JWT somente em memória, descartado em logout/401/expiração e recarga.
- Versões da base fixadas em ADR-13/global.json/csproj/lockfiles; revisá-las de forma coordenada nas atualizações. Antes da publicação: fornecer fuso IANA da unidade, domínios e segredos. São decisões técnicas/configurações das fases seguintes, não regras de negócio em aberto.

## 13. Time

3 pessoas: 2 dedicadas ao backend (C#), 1 dedicada ao frontend. O roteiro atual é organizado por entregas e dependências, sem atribuição individual. A divisão antiga permanece no histórico de PROGRESS.md.

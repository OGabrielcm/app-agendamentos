---
name: agendamentos-conventions
description: Project conventions, patterns, and business rules for the app-agendamentos scheduling system. Use this skill whenever working on any backend code in this project — Controllers, Services, Repositories, Entities, or the concurrency/overlap logic. Provides the layered architecture template (Controller to Service to Repository), EF Core patterns, JWT auth check pattern, and the canonical business rules from SDD.md section 7. Trigger this even when the user does not mention "conventions" explicitly — any code change in this codebase should consult this skill before writing or editing.
---

# app-agendamentos — Conventions and Patterns

Living reference of the project's architectural patterns. The canonical source of truth is `SDD.md` at the project root; this skill condenses the operational patterns you reach for every day.

> **Contract revision 2026-09-05:** the code templates below are historical teaching sketches, not implementation-ready recipes. Follow SDD §§4–9 and docs/api.md for current behavior: role authorization (not only authentication), output DTOs, 409 for conflicts, a shared Serializable transaction per operation, persistence-owned database error translation and whole-operation retries. Do not copy the per-Repository save / Service database catch / universal 400 mapping as a complete implementation. Phase numbers 0–13 below refer to the historical RoadMap, mapped in the current RoadMap.

## When to consult the SDD vs. this skill

- **This skill**: when implementing or reviewing code — needs the template, the pattern, the rule.
- **SDD.md**: when you need the full data model, exhaustive endpoint spec, or the rationale behind a decision (see also `ADR.md`).

If something here contradicts the SDD, the SDD wins — flag the inconsistency.

## Stack snapshot

C# / .NET 10 (LTS) · ASP.NET Core Web API · single project, layered (Controller -> Service -> Repository, interfaces + DI) · Entity Framework Core (Npgsql) · PostgreSQL (Railway) · ASP.NET Core Identity + JWT · xUnit + Testcontainers. No Clean Architecture split (decided in ADR-01).

## Dependency rule

`Controllers -> Services -> Repositories -> Data`. No layer skips the one before it — a Controller never calls a Repository directly, a Service never touches `DbContext` outside its own Repository.

## Repository template

```csharp
public interface IServicoRepository
{
    Task<Servico?> GetByIdAsync(Guid id);
    Task<IReadOnlyList<Servico>> ListAsync();
    Task AddAsync(Servico servico);
}

public class ServicoRepository : IServicoRepository
{
    private readonly AppDbContext _db;
    public ServicoRepository(AppDbContext db) => _db = db;

    public Task<Servico?> GetByIdAsync(Guid id) =>
        _db.Servicos.Include(s => s.Disponibilidades).FirstOrDefaultAsync(s => s.Id == id);

    public async Task<IReadOnlyList<Servico>> ListAsync() =>
        await _db.Servicos.AsNoTracking().ToListAsync();

    public async Task AddAsync(Servico servico)
    {
        _db.Servicos.Add(servico);
        await _db.SaveChangesAsync();
    }
}
```

## Service template

```csharp
public class AgendamentoService : IAgendamentoService
{
    private readonly IAgendamentoRepository _agendamentos;
    private readonly IServicoRepository _servicos;

    public AgendamentoService(IAgendamentoRepository agendamentos, IServicoRepository servicos)
    {
        _agendamentos = agendamentos;
        _servicos = servicos;
    }

    public async Task<Agendamento> CriarAsync(CriarAgendamentoDto dto)
    {
        var servico = await _servicos.GetByIdAsync(dto.ServicoId)
            ?? throw new NegocioException("SERVICO_NAO_ENCONTRADO", "Servico nao encontrado.");

        if (servico.RequerPrestador && dto.PrestadorId is null)
            throw new NegocioException("PRESTADOR_OBRIGATORIO", "Este servico exige um prestador.");

        // ... validacoes de disponibilidade e overlap (SDD secao 5, 7) ...

        var agendamento = new Agendamento { /* ... */ };

        try
        {
            await _agendamentos.AddAsync(agendamento);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23P01" })
        {
            throw new NegocioException("HORARIO_INDISPONIVEL", "Horario indisponivel para este prestador.");
        }

        return agendamento;
    }
}
```

**Why this shape:** business validations happen before the write attempt (cheap, rejects early); the database constraint (SDD section 6.1) is the definitive fallback, never the only mechanism.

## Controller template

```csharp
[ApiController]
[Route("api/agendamentos")]
[Authorize]
public class AgendamentosController : ControllerBase
{
    private readonly IAgendamentoService _service;
    public AgendamentosController(IAgendamentoService service) => _service = service;

    [HttpPost]
    public async Task<IActionResult> Criar(CriarAgendamentoDto dto)
    {
        try
        {
            var agendamento = await _service.CriarAsync(dto);
            return CreatedAtAction(nameof(Criar), new { id = agendamento.Id }, agendamento);
        }
        catch (NegocioException ex)
        {
            return BadRequest(new { codigo = ex.Codigo, mensagem = ex.Message });
        }
    }
}
```

The Controller never contains business rules — only the HTTP <-> Service translation and mapping `NegocioException` to the standard error format (SDD section 9).

## Business rules (SDD section 7 — memorize these)

| Rule | Lives in |
|---|---|
| Overlap by provider / global overlap | Database constraint (SDD 6.1) + pre-check in the Service |
| `RequerPrestador == true` requires `PrestadorId` | `AgendamentoService.CriarAsync` |
| Appointment only inside an active `ServicoDisponibilidade` window | `AgendamentoService.CriarAsync`, reuses the schedule calculation (SDD section 5) |
| `HoraFim` is derived, never from the client payload | Input DTO has no `HoraFim` field |
| Inactive provider cannot receive appointments | `AgendamentoService.CriarAsync` |
| Cascading cancellation on availability change | `ServicoDisponibilidadeService.AtualizarAsync` (SDD 6.3) |

## Authentication — always start with this

Every endpoint except `/api/auth/login` has `[Authorize]`. To check role/provider inside a Service:

```csharp
var papel = User.FindFirstValue("papel");
var prestadorId = User.FindFirstValue("prestadorId");
```

See `docs/auth.md` for the full claim/expiration details.

## Known gotchas

*(Empty — no implementation yet. Fill in as the team hits something worth recording, following `padroes/refatoracao.md` R12 / `padroes/engenharia.md` E6.)*

## When to deviate from convention

Always for a clear reason — record it in the PR and consider updating this skill if the new pattern is better. The worst outcome is silent drift.

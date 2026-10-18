---
name: agendamentos-conventions
description: Current v2 conventions for backend changes in app-agendamentos. Consult the contextual services, Controller to Service to EF Core architecture, current authorization, PostgreSQL concurrency rules and approved v2 contracts before editing Controllers, Services, entities or scheduling logic.
---

# app-agendamentos — Current conventions

Use [ARCHITECTURE.md](../../../ARCHITECTURE.md) for the implemented structure, [PRD-v2.md](../../../PRD-v2.md) and [approved business rules](../../../docs/produto/regras-negocio-v2.md) for product behavior, [HTTP contracts](../../../docs/contratos/api.md) for routes and DTOs, and [ADR.md](../../../ADR.md) for decisions. The [documentation index](../../../docs/README.md) separates current contracts, proposals, operation and evidence.

The former Repository templates and global role model are preserved in the [integral guide snapshot](../../../docs/historico/continuidade/2026-10-08/.claude/skills/agendamentos-conventions/SKILL.md). They describe the retired prototype and are not current implementation recipes. Resolve an actual contract conflict through the documented decision process; do not infer a new product rule from a historical sketch.

## Stack and dependency direction

C# / .NET 10, ASP.NET Core Web API, ASP.NET Core Identity, JWT and browser sessions, EF Core/Npgsql, PostgreSQL, xUnit and Testcontainers. The frontend is React/Vite/TypeScript.

`Controller -> contextual/domain Service -> EF Core (AppDbContext/factory) -> PostgreSQL`.

Controllers bind authenticated identity and HTTP inputs, delegate rules and return explicit DTOs. Controllers and services live together per area under `Features/` (`Contas/`, `Empresas/`, `Agenda/`, `Clientes/`, `Financeiro/`, `Auditoria/`, `Comunicacao/`, `Privacidade/`, `Operacoes/`), keeping their previous namespaces; services use the existing `AppDbContext` or `IDbContextFactory<AppDbContext>`. There is no required Repository layer. Keep the existing module boundaries and DI; do not add a parallel persistence abstraction as a routine feature change.

Follow existing implementations instead of copying a teaching template:

- [ContextBookingsController](../../../backend/Agendamentos.Api/Features/Agenda/ContextBookingsController.cs) and [ContextBookingService](../../../backend/Agendamentos.Api/Features/Agenda/ContextBookingService.cs).
- [CompanyBookingExceptionPreviewsController](../../../backend/Agendamentos.Api/Features/Agenda/ExcecoesEmpresa/CompanyBookingExceptionPreviewsController.cs) and [CompanyBookingExceptionPreviewService](../../../backend/Agendamentos.Api/Features/Agenda/ExcecoesEmpresa/CompanyBookingExceptionPreviewService.cs) for the M2 readonly contract.
- [AppDbContext](../../../backend/Agendamentos.Api/Data/AppDbContext.cs), entity configurations and the migrations under `backend/Agendamentos.Api/Data/Migrations/` for the actual schema.

## Transactions, projection and errors

Mutations preserve the existing operation-level transaction: affected bookings, proposals, notifications and audit must commit or roll back together. Preserve Serializable isolation and the concurrency protections of the affected operation. Retry a complete operation only through its documented retry policy; never save independent pieces of a booking through separate Repository calls.

PostgreSQL exclusion constraints and application checks protect the contextual agenda. Inspect the current professional, space and customer policies before changing a predicate. Preserve the real PostgreSQL concurrency regressions; a mock cannot prove an exclusion constraint or ordering with revocation.

Sensitive snapshot queries follow their own contracts. M2, privacy previews and exports use real PostgreSQL snapshots with READ ONLY and final current-access checks; `AsNoTracking` alone does not establish that contract. A preview must not call a write path to obtain its data.

Project authorized fields into explicit DTOs. Do not return EF/Identity entities, reconstruct captured values from the current catalog, or expose another context through a conflict. [ApiExceptionHandler](../../../backend/Agendamentos.Api/Configuration/ApiExceptionHandler.cs) maps `BusinessException.Status` to the documented error response; expected conflicts are not universally HTTP 400. Follow each endpoint's 400/401/403/404/409 and cache policy.

## Identity and authorization

Identity is a personal account. `sub` identifies the person; credential validation includes the account state and current SecurityStamp. The browser keeps JWT in memory and restores an opaque HttpOnly session without extending its absolute validity. Password changes, invalid sessions and disabled accounts revoke access. Read [authentication](../../../docs/contratos/auth.md) and [accounts/sessions](../../../docs/contratos/contas-e-sessoes.md).

Company authority comes from current ownership or active membership and effective grants in the database. `manageUsers`/`CanManageUsers` concerns global account administration and does not grant company agenda or finance access. Historical `papel` and `prestadorId` claims are not the v2 authority model. Validate context, resource ownership, rights and membership in the affected service; hiding UI controls is not authorization.

Protected endpoints use the configured authentication and authorization. Login/logout, health and public account/customer-link flows have their own anonymous contracts, rate limits and opaque-token checks. Do not apply the old rule that login is the only anonymous endpoint. Revalidate credential and current authority at the point required by a sensitive read/write contract.

## Approved contracts and partial delivery

| Area | Contract and limit |
| --- | --- |
| Clients/catalog | Context ownership and current access; editing/inactivation preserves existing booking and proposal snapshots. |
| Agenda | One contextual booking model; time zone, professional, space, agreement and conflicts come from the current services. Price/duration are captured at creation. |
| Changes/series | Use the existing proposal/acceptance and series contracts. Direct rescheduling is rejected; preserve originals and any destination holds required by existing proposals. |
| M2 | [Readonly exception preview](../../../docs/contratos/agenda/contrato-m2-excecao-pontual-2026-10-07.md): no booking, proposal, hold or consent write; the two future consents are not implemented. |
| Finance | [F1](../../../docs/contratos/financeiro/contrato-f1-recebimento-manual-2026-10-07.md) delivers the first positive manual receipt; zero, correction, refund and F2 remain separate decisions/slices. |
| Audit/privacy | Preserve the declared coverage, current access and whitelist; absence of an event or unknown finance is not proof of eligibility. |
| Proposals | [M3](../../../docs/propostas/contrato-m3-ausencias-2026-10-07.md) and [ownership transfer](../../../docs/propostas/contrato-transferencia-propriedade-2026-10-07.md) are proposed documents, not implemented endpoints. |

Do not convert an approved business principle into an unreviewed write endpoint or treat CI/integration evidence as production deployment. For current delivery state, use the indexed checkpoint and its exact source SHA.

## Verification and recording

Apply [pr-checks](../pr-checks/SKILL.md) and the affected contracts' checks. Use real PostgreSQL for persistence/concurrency and real API journeys for the implemented frontend behavior; distinguish these from mocks and human acceptance. Record technical lessons in append-only KNOWLEDGE and decisions in ADR according to the project patterns.

A justified implementation variation belongs in the review and affected current documents. Preserve the session's English commits, existing-checkout workflow and limits on production, dependencies and new code comments.

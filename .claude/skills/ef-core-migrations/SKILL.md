---
name: ef-core-migrations
description: Standardized end-to-end workflow for creating, applying, and verifying an Entity Framework Core migration in the app-agendamentos backend. Use this skill whenever the user wants to add or alter an entity, column, index, or the concurrency exclusion constraint - or any time a database schema change is implied. Trigger phrases include "create migration", "new migration", "add column", "alter entity", "add EXCLUDE constraint", or any change that affects the schema.
---

# EF Core Migration — Workflow

A migration in this project is not "add the property and move on" — schema drift and a forgotten review of the generated SQL are the two ways this goes wrong. Follow the steps in order.

## Pre-flight

1. **What entity changes?** New entity, new property, new relationship, new index? Is it additive (safe) or destructive (rename/drop/type change)?
2. **Does EF Core know how to express this?** Most changes: yes, via the entity class + Fluent API in `AppDbContext`. PostgreSQL exclusion constraints require reviewed SQL rather than automatic EF generation; consult the current agenda architecture and migrations (see Step 3).

If destructive: confirm with the user before proceeding.

## Step 1 — Change the entity / Fluent API

Edit the class in `/backend/Entities/` and, if needed, the `OnModelCreating` configuration in `/backend/Data/AppDbContext.cs`.

## Step 2 — Generate the migration

Run the EF Core CLI's "migrations add" command from `/backend`, with a descriptive PascalCase name.

Naming guidance: imperative + entity + change. Good: `AddPrecoToServico`, `CreateServicoDisponibilidadeTable`. Avoid: `Update1`, `Fix`.

## Step 3 — Review the generated file (mandatory, never skip)

Open the generated file under `/backend/Data/Migrations/`. EF Core's guess at `Up()`/`Down()` is not always what you want — check nullability, default values, and cascade behavior on foreign keys.

**For concurrency constraints:** EF Core does not generate `EXCLUDE USING gist`. Consult [ARCHITECTURE.md](../../../ARCHITECTURE.md), the current entity configurations and migrations under `backend/Agendamentos.Api/Data/`, and the affected v2 contract before writing SQL. Review predicates and `Up()`/`Down()` against the applicable ADR; do not copy the retired SDD v1 SQL into the contextual model or assume every migration permits rollback.

## Step 4 — Apply locally

Make sure the local Postgres (docker-compose) is running, then apply the migration to the local database via the EF Core CLI's "database update" command.

If it fails: read the error. Most failures are constraint violations against existing local data (safe to drop and re-apply on a dev database) or a typo in hand-written SQL.

## Step 5 — Write/update tests

- Entity/relationship change → update the relevant xUnit fixture builder.
- The concurrency constraint migration → preserve/add the affected v2 PostgreSQL integration regression (conflicting rows must be rejected with SqlState `23P01`) **before** application code depends on the changed constraint.

## Step 6 — Run the test suite

Run the full test suite. If an unrelated test breaks, the schema change has cross-cutting impact — investigate before continuing.

## Step 7 — Commit

Commit the migration files together with the entity/config change and the test.

## Step 8 — Pre-PR

Run the `pr-checks` skill before opening a PR.

## Common failure modes and fixes

| Symptom | Likely cause | Fix |
|---|---|---|
| EF Core CLI command not found | Tool not installed globally | Install the `dotnet-ef` global tool |
| Migration applies locally but fails on Railway | `btree_gist` extension not enabled in the Railway database | Enable the extension once against the Railway Postgres, or include it as its own migration step guarded by an existence check |
| "Pending model changes" reported after apply | Entity/Fluent API changed after the migration was generated | Regenerate the migration, or amend if not yet committed |
| Generated migration is empty | No actual model change detected | Check `AppDbContext` — the property/config change may not be wired up |

## Anti-patterns

- **Editing an already-applied migration file directly**: never — create a new migration instead. Editing breaks teammates and CI.
- **Skipping the manual SQL review**: EF Core's guesses on cascade/nullability are not always correct; always open the generated file before applying.
- **Writing the concurrency constraint's integration test "later"**: later never comes; this is the test that proves the entire project's premise.

## When in doubt

Cross-reference [ARCHITECTURE.md](../../../ARCHITECTURE.md), [approved v2 rules](../../../docs/produto/regras-negocio-v2.md), [ADR.md](../../../ADR.md), the current `AppDbContext`/entity configurations and affected v2 contracts in the [documentation index](../../../docs/README.md). SDD.md is the historical prototype, not the canonical contextual schema. Preserve applied migrations and reconcile the affected current documents. The [integral former guide](../../../docs/historico/continuidade/2026-10-08/.claude/skills/ef-core-migrations/SKILL.md) preserves its original references.

---
name: ef-core-migrations
description: Standardized end-to-end workflow for creating, applying, and verifying an Entity Framework Core migration in the app-agendamentos backend. Use this skill whenever the user wants to add or alter an entity, column, index, or the concurrency exclusion constraint - or any time a database schema change is implied. Trigger phrases include "create migration", "new migration", "add column", "alter entity", "add EXCLUDE constraint", or any change that affects the schema.
---

# EF Core Migration — Workflow

A migration in this project is not "add the property and move on" — schema drift and a forgotten review of the generated SQL are the two ways this goes wrong. Follow the steps in order.

## Pre-flight

1. **What entity changes?** New entity, new property, new relationship, new index? Is it additive (safe) or destructive (rename/drop/type change)?
2. **Does EF Core know how to express this?** Most changes: yes, via the entity class + Fluent API in `AppDbContext`. The concurrency exclusion constraint (SDD section 6.1) is the one exception — EF Core cannot generate `EXCLUDE USING gist` on its own; that migration is edited by hand (see Step 3).

If destructive: confirm with the user before proceeding.

## Step 1 — Change the entity / Fluent API

Edit the class in `/backend/Entities/` and, if needed, the `OnModelCreating` configuration in `/backend/Data/AppDbContext.cs`.

## Step 2 — Generate the migration

Run the EF Core CLI's "migrations add" command from `/backend`, with a descriptive PascalCase name.

Naming guidance: imperative + entity + change. Good: `AddPrecoToServico`, `CreateServicoDisponibilidadeTable`. Avoid: `Update1`, `Fix`.

## Step 3 — Review the generated file (mandatory, never skip)

Open the generated file under `/backend/Data/Migrations/`. EF Core's guess at `Up()`/`Down()` is not always what you want — check nullability, default values, and cascade behavior on foreign keys.

**For the concurrency constraint specifically (SDD section 6.1, RoadMap Etapa 5):** EF Core will not generate `EXCLUDE USING gist`. Add a manual `migrationBuilder.Sql(...)` call with the exact SQL from SDD section 6.1 inside `Up()`, and the corresponding drop inside `Down()`. This is the **only** migration in the project with hand-written SQL.

## Step 4 — Apply locally

Make sure the local Postgres (docker-compose) is running, then apply the migration to the local database via the EF Core CLI's "database update" command.

If it fails: read the error. Most failures are constraint violations against existing local data (safe to drop and re-apply on a dev database) or a typo in hand-written SQL.

## Step 5 — Write/update tests

- Entity/relationship change → update the relevant xUnit fixture builder.
- The concurrency constraint migration → add the integration test described in RoadMap Etapa 5 (insert two conflicting rows directly via SQL, expect the second to fail with SqlState `23P01`) **before** any C# application code depends on it.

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

Cross-reference `SDD.md` section 4 (schema) and section 6 (concurrency). The SDD has the canonical model — your migration must remain consistent with it, or the SDD must be updated as part of the change.

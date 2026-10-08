---
name: pr-checks
description: Pre-merge / pre-PR quality gate for the app-agendamentos project. Use this skill whenever the user is preparing to open a pull request, merge to main, ship a change, or do a final sanity check before commit/push. Trigger phrases include "ready to PR", "open a PR", "before merge", "pre-flight", "shipping this", "final check", "ready to commit". Runs build, format check, unit and integration tests, and a migration-drift check in the right order, with clear pass/fail reporting at each stage.
---

# Pre-PR / Pre-Merge Quality Gate

Single responsibility: make sure nothing obviously broken slips into `main`. Fast-fail — stop and report at the first hard failure.

## When to run this

- Just finished a feature or fix, about to commit
- About to open a PR or merge to `main`
- After resolving merge conflicts / after a rebase
- Before deploying manually to Railway/Vercel

## What to run (in order)

### 1. Git sanity (5s)

Check the working tree status. No unintended files staged, no leftover debugging artifacts. Ask the user before committing anything that looks accidental.

### 2. Build (10-60s, cheap)

Build the backend project. Catches broken references and type drift after entity changes. Fix before continuing.

### 3. Format / analyzers (5-15s, cheap)

Run the formatter in verify-only mode. If it fails, run it again in fix mode and re-verify.

### 4. Unit tests (10-60s)

Run the xUnit suite filtered to non-integration tests. Covers Services in isolation (Repository mocked via interface) — SDD section 7 business rules.

### 5. Integration tests (30s-3min, requires Docker for Testcontainers)

Run the xUnit suite filtered to integration tests. Covers Repositories against a real Postgres (Testcontainers), the concurrency exclusion constraint, and the acceptance criteria from PRD section 8 / SDD section 10 — **including the real-concurrency test**. This is the most valuable check in the whole project.

**If the concurrency test fails after a migration change:** the exclusion constraint's WHERE clause or column mapping likely regressed. Do not relax the test — fix the constraint.

### 6. Migration drift check (5s)

Check whether the EF Core model has pending changes not captured in a migration — see the `ef-core-migrations` skill.

### 7. Publish build verification (30s-2min)

Build in Release configuration. Catches things that only fail outside Debug mode. Skip only for pure test/markdown changes.

### 8. Frontend checks (once the frontend exists — Etapa 9+)

*(Placeholder — fill in once the framework is decided in Etapa 8: typecheck, lint, unit, e2e commands go here.)*

### 9. Code review (mandatory before merge)

- Diff local, no PR yet -> run `/code-review` on the branch.
- PR already open -> run `/review <PR number>`.
- Change touches a sensitive area (auth, concurrency constraint, agendamento flow — see `CLAUDE.md`) -> also run `/security-review`.

CONFIRMED findings are fixed or explicitly justified in the PR before merge — never silently ignored.

## Reporting format

Report each step as pass or fail with a one-line summary. Stop at the first failure unless the user says "keep going".

## Anti-patterns

- **Skipping integration tests because Docker/Testcontainers is slow**: this is where the concurrency guarantee is actually proven. Worth the wait.
- **Treating analyzer warnings as informational**: many hint at real bugs (nullable reference warnings especially, given how much of this project depends on `PrestadorId` being correctly nullable).
- **Skipping the Release build check**: Debug mode can hide configuration issues that only surface in the Release build used for deployment.

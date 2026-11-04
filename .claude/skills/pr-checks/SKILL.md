---
name: pr-checks
description: Pre-PR and pre-merge checks for app-agendamentos. Use the current backend and frontend CI commands, exact source and checkout evidence, and the documentation-only checks appropriate to the change before commit, push or merge.
---

# Pre-PR / Pre-Merge Quality Gate

Decision of 21 October 2026 ([ADR-79](../../../ADR.md#adr-79--foco-no-autônomo-e-verificação-local-antes-do-merge)) takes precedence: merge requires proportional local checks recorded by the integrator, not green GitHub CI. Workflows run manually only. Run the complete real-browser/PostgreSQL battery once before any production publication, which remains unauthorized. Frozen PRs #97/#103–#106 must not resume without Gabriel explicitly requesting it.

Fast-fail on a hard failure and report the cause; continue unrelated checks only when that is authorized and useful. Preserve assertions, concurrency coverage and existing gates. [AGENTS.md](../../../AGENTS.md), the [documentation index](../../../docs/README.md), [backend/frontend CI](../../../.github/workflows/ci.yml) and [documentation CI](../../../.github/workflows/docs.yml) define the current scope. The [former guide](../../../docs/historico/continuidade/2026-10-08/.claude/skills/pr-checks/SKILL.md) is preserved as a snapshot.

## When to run this

- Before preparing a commit or PR, and before merging its final source.
- After composing main or resolving conflicts that affect the tested tree.
- Before an independently authorized deployment; passing this gate does not authorize production.

## Documentation-only changes

For documentation, navigation, snapshots and reference reconciliation, use the dedicated documentation checks from the repository root:

```bash
python3 -B scripts/tests/test_documentation_validation.py
python3 -B scripts/validate-docs.py --root . --contract docs/documentation-contract.json
```

Review the diff, snapshot provenance, current versus historical states and the affected links. Application builds/tests are not required merely to edit Markdown. Changes to the validator or workflow also need their own regressions and configuration review. Workflows are workflow_dispatch only; record documentation validation locally.

## Application checks

### 1. Git sanity

Inspect status, diff and the exact source. Preserve changes owned by other work; do not stash, reset or commit them as cleanup. Follow the current [Git rules](../../../padroes/git.md): English commits, existing checkout, no worktrees/reset/force-push. Confirm that the intended branch and changes are the ones being reviewed.

### 2. Restore and Release build

From the repository root:

```bash
dotnet tool restore
dotnet restore Agendamentos.slnx --locked-mode
dotnet build Agendamentos.slnx -c Release --no-restore
```

Fix build errors and warnings before proceeding. This is the Release configuration used by CI.

### 3. Format / analyzers

```bash
dotnet format Agendamentos.slnx --verify-no-changes --no-restore
```

If verification fails, correct the affected files and re-verify without formatting unrelated work.

### 4. Unit tests

```bash
dotnet test backend/Agendamentos.UnitTests -c Release --no-build --logger trx --results-directory TestResults
```

These exercise the current policy/calculation helpers; there is no Repository-mock architecture requirement.

### 5. Integration and script tests

```bash
python3 -m unittest discover -s scripts/tests -v
dotnet test backend/Agendamentos.IntegrationTests -c Release --no-build --logger trx --results-directory TestResults
```

Integration uses real PostgreSQL/Testcontainers for services, HTTP authorization, constraints and synchronized concurrency. Consult the affected v2 contracts for meaningful regressions. Do not relax a test to hide a migrated constraint or revoked-access failure. CI runs both xUnit projects through `dotnet test Agendamentos.slnx` and retains TRX artifacts.

### 6. Migration drift

```bash
dotnet ef migrations has-pending-model-changes --project backend/Agendamentos.Api --configuration Release --no-build
```

For a schema change, also follow [ef-core-migrations](../ef-core-migrations/SKILL.md), review SQL and preserve applied migrations.

### 7. Release verification

The Release build above satisfies the build check for that source. Repeat it if subsequent code changes invalidate the result. A successful build is not a deploy or proof of a production schema.

### 8. Frontend checks

The frontend already exists. In `frontend/`, run the commands actually declared in package.json and CI:

```bash
npm ci
npm run format:check
npm test
npm run build
npm run test:mock
```

From the repository root, the frontend CI also checks the offline evaluator and runs real API/PostgreSQL journeys through the isolated QA runner:

```bash
node --test scripts/tests/evaluate-agenda-ai.test.mjs
python3 scripts/start-ui-qa.py
python3 scripts/run-ui-qa-tests.py
```

Use the existing .NET/Node/Docker/Playwright prerequisites and the [isolated QA runbook](../../../docs/qualidade/qa-real-isolado-2026-10-05.md). CI provisions Chromium in its own job. The real runner restarts the QA API between files, keeping one worker and zero retries; a shared manual `npm run test:e2e` session is not a substitute for the full runner. Report mocks, real journeys and conditional skips separately; never sum overlapping subsets or infer real IA from the offline evaluator.

### 9. Code review and merge evidence

Code review remains mandatory before merge. Use `/code-review`, `/review` and a security review for sensitive authorization/concurrency changes when those tools are available; otherwise perform the corresponding source review and record its evidence. Fix confirmed findings or explicitly justify the disposition.

Verify required CI against the final source and the checkout/tree actually tested. A synthetic merge, local subset and post-merge run are distinct evidence. New composition requires proportional local checks; earlier runs do not certify a changed head. Merge authority and deployment limits remain those in AGENTS and the user's current instructions.

## Reporting

For each applicable check, report pass/fail/not-run, source SHA, relevant counts and evidence. State the reason for an inapplicable check. Stop at an unresolved hard failure unless independent work is authorized; do not label pending CI, skipped journeys or an unavailable environment as approved.

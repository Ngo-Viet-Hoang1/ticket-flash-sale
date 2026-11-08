---
name: tdd-and-review
description: >-
  Enforce strict TDD (Red-Green-Refactor) and two-axis adversarial code review
  (Spec/Concurrency vs AGENTS.md Standards). Use whenever implementing, testing,
  or reviewing any phase, flow, or feature in TicketFlashSale.
---

# TDD & Two-Axis Adversarial Review Standard

Shared engineering quality standard for all implementers, QA testers, and reviewers in this repository.

## Part 1 — Strict TDD Execution (Implementer & QA)

1. **Spec-Driven Test Matrix:** Every item in the spec's *TDD Verification Matrix* must have a concrete automated test before the slice is considered complete.
2. **Red → Green → Refactor:**
   - Write failing tests for each invariant and edge case first (Red).
   - Implement the minimal, simplest production code to make them pass (Green).
   - Clean up duplication or dead code introduced by your own edits without altering contracts (Refactor).
3. **Repository & Windows Execution Guards:**
   - Always run `.NET` builds/tests with `-c Release` (external `TicketFlashSale.API` may lock `bin/Debug/*.dll`; never kill user processes).
   - NEVER run two `dotnet build` or `dotnet test` commands concurrently against the same working directory.
   - Keep changes strictly surgical; never overwrite or touch unrelated uncommitted files.
   - NEVER run `git add`, `git commit`, or destructive git commands.

## Part 2 — Two-Axis Adversarial Review (Independent Reviewer)

Inspect the actual diff and full touched files in a clean context. Do not trust summaries without verifying code and assertions.

### Axis 1 — Spec, Correctness & Concurrency
- **Contract fidelity:** Endpoints, HTTP status codes, DTO fields, validation rules, RFC 7807 `extensions.code`, and edge cases match `docs/specs/<slug>.md` verbatim.
- **Concurrency & Data Integrity:** Verify `oversell_count = 0`, lock ordering (no `40P01` cycles), transaction boundaries + Postgres savepoints, isolation levels, `affected == 1` assertions on `Order` transitions before releasing seats, non-empty collection guards before `affected == count` CAS checks, distinct terminal outcomes (`AlreadyPaid`/`RefundRequired`/`AlreadyRefunded`), explicit `.SetProperty(x => x.UpdatedAt, now)` on every `ExecuteUpdateAsync`, lazy-expiry consistency, payment/seeder idempotency, and zero-lag startup guards.
- **Test Strength:** Confirm integration/concurrency tests genuinely exercise real contention, race conditions, and failure paths rather than trivial happy-path mocks.

### Axis 2 — Standards, Clean Code & Simplicity (`AGENTS.md`)
- No `ApiResponse<T>`, no `DbContext` in Controllers, no Repository/UoW wrappers, no cross-module SQL or DbContext access.
- Strict `internal` encapsulation inside modules (`ModuleBoundaryTests` compliance).
- Primary constructors, `Riok.Mapperly`, `CancellationToken ct` propagation, `TimeProvider` / `AuditableEntityInterceptor`, private EF parameterless constructors.
- **Simplicity & Anti-Bloat:** Flag speculative endpoints, unused tables, internal/technical UI blocks exposed to the wrong persona (e.g., internal audit logs on customer checkout), and excessive micro-file splitting (`< 15`-line single-use files). Balance clarity and readability over extreme DRY.
- **Backend Hygiene:** Flag bundled multi-feature/multi-config files, MediatR wrappers around `IOptions`/sync checks, `Guid.Empty`-only validators on authenticated/route-bound queries, duplicate enums or unread DTO flags, speculative gateway interfaces/tables, ambiguous `ToDto` Mapperly method names, dead entity mutators unused by `ExecuteUpdateAsync`, and empty/comment-only `catch` blocks.
- **Frontend Hygiene:** Flag hand-written API DTO interfaces not derived from `@/shared/api/schema`, cross-feature `utils/` imports, unsplit `*Queries.ts` files containing HTTP/mutations, lifted modal `open` state that belongs in `<DialogTrigger asChild>`, countdown retry/manual-refresh bloat on zero-lag endpoints, speculative mount mutations, and custom `toast.error` callers missing `meta: { suppressToast: true }`.

### Severity Classification & Merge Gate
Classify every finding with file path + line range:
- **Blocker:** Correctness bug, race condition, broken invariant, spec mismatch, or security/boundary violation.
- **Major:** Missing required TDD test case, `AGENTS.md` rule violation, over-engineered bloat/wrong-persona UI, or unhandled high-risk edge case.
- **Nit:** Optional minor style or naming polish.

**Pass Condition:** `Blocker == 0` AND `Major == 0`, followed by a fresh `-c Release` verification run after the last edit.

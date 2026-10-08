# AGENTS.md — TicketFlashSale

> **AI Assistants & Developers:** Read this file BEFORE writing any code.
> This is the single source of truth for repository rules and architecture governance.
> Violating these rules will result in rejected changes.

---

## 1. Project Overview

**TicketFlashSale:** High-throughput, crash-resistant, anti-scalping flash-sale ticketing system.

- **Architecture:** **Lightweight Modular Monolith** — 1 project per module (`Identity`, `Events`, `Reservations`, `Orders`, `Payments`, `Tickets`) with internal Vertical Feature Slices.
- **Backend:** ASP.NET Core (.NET 10 LTS), C# 14, file-scoped namespaces, nullable enabled.
- **Database:** PostgreSQL 16 (EF Core 10) — dedicated `DbContext` and isolated schema per module (`reservations.*`, `events.*`, etc.).
- **Data Access:** Direct Module `DbContext` (**NO Repository Pattern, NO Unit of Work**).
- **Concurrency Control:** Atomic CAS (`ExecuteUpdateAsync` with version check). **NO `SELECT FOR UPDATE`** (except V0 baseline).
- **Error Handling:** Custom Domain Exceptions (`ConflictException`, `NotFoundException`, `ValidationException`) mapped to **RFC 7807 ProblemDetails** via `GlobalExceptionHandler`. (**NO `ErrorOr` / Result wrapper**).
- **Mapping:** **Riok.Mapperly** source generators (compile-time, zero reflection).
- **Auth:** **ASP.NET Core Identity** + JWT Bearer tokens.
- **Messaging:** MassTransit 8.x — V0: InMemory transport | V1: RabbitMQ transport.
- **Frontend:** Next.js 16 (App Router, React 19, TypeScript) in `frontend/` — see [frontend/AGENTS.md](frontend/AGENTS.md) for frontend conventions.

---

## 2. Karpathy's LLM Engineering Constraints

Derived from Andrej Karpathy's observations on AI coding pitfalls:

Behavioral guidelines to reduce common LLM coding mistakes, derived from [Andrej Karpathy's observations](https://x.com/karpathy/status/2015883857489522876) on LLM coding pitfalls.

**Tradeoff:** These guidelines bias toward caution over speed. For trivial tasks, use judgment.

## 1. Think Before Coding

**Don't assume. Don't hide confusion. Surface tradeoffs.**

Before implementing:

- Inspect relevant existing code, project conventions, and architecture before making changes.
- State your assumptions explicitly. If uncertain, ask.
- If multiple interpretations exist, present them - don't pick silently.
- If a simpler approach exists, say so. Push back when warranted.
- Understand affected components, dependencies, and existing contracts.
- If something is unclear, stop. Name what's confusing. Ask.

## 2. Simplicity First

**Minimum code that solves the problem. Nothing speculative.**

- No features beyond what was asked.
- No abstractions for single-use code.
- No "flexibility" or "configurability" that wasn't requested.
- No unnecessary dependencies or infrastructure.
- No error handling for impossible scenarios.
- Do not compromise security, data integrity, or correctness for convenience.
- If you write 200 lines and it could be 50, rewrite it.

Ask yourself: "Would a senior engineer say this is overcomplicated?" If yes, simplify.

## 3. Surgical Changes

**Touch only what you must. Clean up only your own mess.**

When editing existing code:

- Don't "improve" adjacent code, comments, or formatting.
- Don't refactor things that aren't broken.
- Match existing style, even if you'd do it differently.
- Preserve existing behavior and contracts unless explicitly asked to change them.
- If you notice unrelated dead code, mention it - don't delete it.

When your changes create orphans:

- Remove imports/variables/functions that YOUR changes made unused.
- Don't remove pre-existing dead code unless asked.
- Never overwrite or discard unrelated user changes.

The test: Every changed line should trace directly to the user's request.

## 4. Goal-Driven Execution

**Define success criteria. Loop until verified.**

Transform tasks into verifiable goals:

- "Add validation" → "Write tests for invalid inputs, then make them pass"
- "Fix the bug" → "Write a test that reproduces it, then make it pass"
- "Refactor X" → "Ensure tests pass before and after"
- Identify relevant build, test, lint, and type-check commands before implementation.

For multi-step tasks, state a brief plan:

1. [Step] → verify: [check]
2. [Step] → verify: [check]
3. [Step] → verify: [check]

After implementation:

- Run the relevant verification commands.
- Do not claim tests or builds passed unless they were actually executed.
- Distinguish pre-existing failures from failures introduced by your changes.
- Never hide errors, warnings, or failed checks.
- If verification cannot be completed, explicitly state why.
- Report what changed, what was verified, and what remains unresolved.

Strong success criteria let you loop independently. Weak criteria ("make it work") require constant clarification.

## 5. Git Safety

**Never take ownership of the developer's Git workflow.**

- NEVER run `git commit`, `git add`, or `git stage`.
- Leave all changes unstaged for developer review.
- Never discard user changes or run destructive Git commands without explicit authorization.
- Do not amend, reset, rebase, or rewrite Git history unless explicitly requested.
- Never overwrite uncommitted user work.

---

## 3. Modular Monolith & Boundary Rules

### 3.1 Solution Structure (1 Project Per Module)

```
backend/
├── src/
│   ├── API/
│   │   └── TicketFlashSale.API/                      (WebAPI host, Controllers, Swagger/Scalar)
│   ├── Shared/
│   │   └── TicketFlashSale.Shared/                   (Building blocks, Entity, Exceptions, Behaviors)
│   └── Modules/
│       ├── Identity/TicketFlashSale.Modules.Identity/
│       ├── Events/TicketFlashSale.Modules.Events/
│       ├── Reservations/TicketFlashSale.Modules.Reservations/ (⭐ CORE THESIS)
│       ├── Orders/TicketFlashSale.Modules.Orders/
│       ├── Payments/TicketFlashSale.Modules.Payments/
│       └── Tickets/TicketFlashSale.Modules.Tickets/
└── tests/
    ├── Architecture.Tests/                           (NetArchTest)
    ├── Unit.Tests/
    └── Integration.Tests/                            (Testcontainers PostgreSQL)
```

### 3.2 Cross-Module Communication

1. **Sync Queries (In-process):** Send MediatR Query.
2. **Async Events:** Publish MassTransit Integration Event (`public record` in `Module/IntegrationEvents/`).
3. **Database Isolation:** Each module owns its schema. **NEVER** query or join another module's database tables.
4. **Encapsulation:** Internal logic, DbContext, and handlers are `internal`. Only integration events and module DI extension methods (`Add{Module}Module()`) are `public`.

---

## 4. Core Concurrency: Atomic CAS

```csharp
// ✅ CORRECT: Atomic CAS UPDATE via EF Core ExecuteUpdateAsync
var affected = await db.EventSeats
    .Where(es => es.Id == seatId
              && es.Status == EventSeatStatus.Available
              && es.Version == expectedVersion)
    .ExecuteUpdateAsync(s => s
        .SetProperty(e => e.Status, EventSeatStatus.Held)
        .SetProperty(e => e.HeldBy, userId)
        .SetProperty(e => e.HoldUntil, DateTimeOffset.UtcNow.AddMinutes(10))
        .SetProperty(e => e.Version, e => e.Version + 1), ct);

if (affected == 0)
    throw new ConflictException("Seat.Conflict", "One or more seats are no longer available");

// ❌ WRONG: SELECT FOR UPDATE (locks DB rows, causes pool exhaustion)
```

- **Reservation State Machine:** Immediately inserts as **`HELD`** (NO `PENDING` state). Transitions to `CONFIRMED`, `CANCELLED`, or `EXPIRED`.
- **System Invariant I1:** `oversell_count = 0` at all times.

---

## 5. API, Controller & Exception Handling

```csharp
// ✅ CORRECT: Thin controller, returns DTO directly on 2xx. Exceptions handled globally.
[HttpPost]
public async Task<IActionResult> CreateReservation(
    [FromBody] CreateReservationRequest request, CancellationToken ct)
{
    var dto = await sender.Send(
        new CreateReservationCommand(CurrentUserId, request.EventId, request.Seats), ct);

    return CreatedAtAction(nameof(GetReservation), new { id = dto.ReservationId }, dto);
}

// ❌ WRONG: ApiResponse<T> wrapper (redundant, prohibited)
return Ok(new { success = true, data = dto }); // FORBIDDEN
```

| Exception                                | HTTP Status               | Format                   |
| ---------------------------------------- | ------------------------- | ------------------------ |
| `NotFoundException`                      | 404 Not Found             | RFC 7807 ProblemDetails  |
| `ConflictException` (CAS conflict)       | 409 Conflict              | RFC 7807 ProblemDetails  |
| `ForbiddenException`                     | 403 Forbidden             | RFC 7807 ProblemDetails  |
| `ValidationException` (FluentValidation) | 400 Bad Request           | ValidationProblemDetails |
| Unhandled `Exception`                    | 500 Internal Server Error | RFC 7807 ProblemDetails  |

---

## 6. Boundary Rules — ALWAYS / ASK FIRST / NEVER

### ✅ ALWAYS

- Propagate `CancellationToken ct` to all asynchronous operations.
- Return DTO/Entity `T` directly for HTTP 2xx — **NEVER use `ApiResponse<T>`**.
- Throw Domain Exceptions for business errors — **`GlobalExceptionHandler` translates to ProblemDetails**.
- Use **Primary Constructors** for dependency injection.
- Use **Riok.Mapperly** source generators for mapping.
- Keep module implementations `internal`, expose only `public` contracts and extension methods.
- Run `dotnet build` and `dotnet test` before finishing backend changes; run `pnpm --prefix frontend run lint` and `pnpm --prefix frontend run build` before finishing frontend changes.

### ⚠️ ASK FIRST

- Adding new NuGet packages outside `Directory.Packages.props` or new npm dependencies in `frontend/package.json`.
- Altering database schema or table migrations.
- Changing API contracts or route signatures.

### ❌ NEVER

- **NEVER run `git commit` or `git add`** — leave changes unstaged for user review.
- **NEVER use `ApiResponse<T>` wrapper**.
- **NEVER use `SELECT FOR UPDATE`** for seat holds (CAS only).
- **NEVER inject `DbContext` directly into Controllers**.
- **NEVER query or join tables across module boundaries**.
- **NEVER introduce Repository Pattern or Unit of Work wrappers**.
- **NEVER use `Thread.Sleep()`** (use `await Task.Delay()`).
- **NEVER swallow exceptions**.

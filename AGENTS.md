# AGENTS.md — TicketFlashSale

> **AI Assistants & Developers:** Read this file BEFORE writing any code.
> This is the single source of truth for repository rules and architecture governance.
> Violating these rules will result in rejected changes.

---

## 1. Project Overview

**TicketFlashSale:** High-throughput, crash-resistant, anti-scalping flash-sale ticketing system.

- **Architecture:** **Lightweight Modular Monolith** — 4 Bounded Contexts (`Identity`, `Events`, `Booking`, `Payments`), 1 project per module with internal Vertical Feature Slices.
- **Backend:** ASP.NET Core (.NET 10 LTS), C# 14, file-scoped namespaces, nullable enabled.
- **Database:** PostgreSQL 17 (EF Core 10) — dedicated `DbContext` and isolated schema per module (`identity.*`, `events.*`, `booking.*`, `payments.*`).
- **Data Access:** Direct Module `DbContext` (**NO Repository Pattern, NO Unit of Work**).
- **Concurrency Control:** Atomic Conditional Update (`ExecuteUpdateAsync` state-predicate CAS). **NO `SELECT FOR UPDATE`** (except V0 baseline).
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
│       ├── Identity/TicketFlashSale.Modules.Identity/        (Auth, JWT, Refresh Tokens)
│       ├── Events/TicketFlashSale.Modules.Events/            (Venue, Section, Seat, Event, TicketTier)
│       ├── Booking/TicketFlashSale.Modules.Booking/          (⭐ CORE THESIS: EventSaleWindow, EventSeat, Order, OrderItem, Ticket)
│       └── Payments/TicketFlashSale.Modules.Payments/        (Gateway, Idempotent Webhooks, Refunds)
└── tests/
    ├── TicketFlashSale.ArchitectureTests/                    (NetArchTest)
    ├── TicketFlashSale.UnitTests/
    └── TicketFlashSale.IntegrationTests/                     (Testcontainers PostgreSQL 17)
```

### 3.2 Cross-Module Communication & Architecture Decision Records

1. **Sync Read Composition:** API Composition at `TicketFlashSale.API` (BFF/Gateway composing `Events` + `Booking`) keeps modules independent and `Shared` clean.
2. **Sync Queries / Commands (In-process):** Send MediatR Query/Command (only through public contracts or API orchestration).
3. **Async Events:** Publish MassTransit Integration Event (`public record` in `Module/IntegrationEvents/`).
4. **Database Isolation:** Each module owns its schema. **NEVER** query or join another module's database tables.
5. **Encapsulation:** Internal logic, DbContext, and handlers are `internal`. Only integration events, public contracts, and module DI extension methods (`Add{Module}Module()`) are `public`.
6. **ADRs:** Key architectural decisions are documented in [docs/adr/README.md](docs/adr/README.md).

---

## 4. Core Concurrency: Atomic Conditional Update (State-Predicate CAS)

```csharp
// ✅ CORRECT: Atomic Conditional UPDATE via EF Core ExecuteUpdateAsync
// Do NOT require client-supplied expectedVersion or internal Version columns on HoldSeat
// (avoids false 409 conflicts and seamlessly reclaims expired holds via state-predicate CAS).
var affected = await db.EventSeats
    .Where(es => es.Id == seatId
              && es.EventId == eventId
              && (es.Status == EventSeatStatus.Available
                  || (es.Status == EventSeatStatus.Held && es.HeldUntil <= now)))
    .ExecuteUpdateAsync(s => s
        .SetProperty(e => e.Status, EventSeatStatus.Held)
        .SetProperty(e => e.OwnerUserId, userId)
        .SetProperty(e => e.HeldUntil, now.AddMinutes(5))
        .SetProperty(e => e.CurrentOrderId, orderId), ct);

if (affected == 0)
    throw new ConflictException("Seat.Conflict", "One or more seats are no longer available");

// ❌ WRONG: SELECT FOR UPDATE (locks DB rows, causes pool exhaustion)
```

- **Unified Order Hold State Machine:** Order inserts directly as `Pending` (5-minute hold + checkout window) and transitions to `Paid`, `Cancelled`, `Expired`, `RefundRequired`, or `Refunded`. `event_seats` is the single source of truth for seat state; `order_items` is an immutable receipt snapshot without a `status` column.
- **System Invariant I1:** `oversell_count = 0` at all times.
- **Public DTOs:** Do NOT expose sensitive aggregates (`TotalHeld`, `TotalSold`) or seat ownership fields (`OwnerUserId`) on public storefront DTOs.

---

## 5. API, Controller & Exception Handling

```csharp
// ✅ CORRECT: Thin controller, returns DTO directly on 2xx. Exceptions handled globally.
[HttpPost]
public async Task<IActionResult> CreateOrder(
    [FromBody] CreateOrderRequest request, CancellationToken ct)
{
    var dto = await sender.Send(
        new CreateOrderCommand(CurrentUserId, request.EventId, request.Seats), ct);

    return CreatedAtAction(nameof(GetOrder), new { id = dto.OrderId }, dto);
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
- **Root-Cause & Industry Research First:** For non-trivial bugs or architectural/domain decisions, research real-world high-scale system practices first and discuss tradeoffs with the user before proposing temporary workarounds.
- **Pagination & Currency:** Pass `(int pageNumber, int pageSize)` directly to `ToSliceResultAsync` (Load More / storefront, 1 SQL query without `COUNT(*)`) or `ToPagedResultAsync` (admin tables needing total counts). Do not introduce wrapper abstractions (`PaginationParams`, `IPaginatedQuery`, `Map<TResult>`). Standard currency is `"USD"`.
- **Auditing & DbContext Pooling:** Rely on `AuditableEntityInterceptor` (`TimeProvider`) for `CreatedAt`/`UpdatedAt` instead of calling `DateTimeOffset.UtcNow` or passing `utcNow` into entity state methods. Keep pooled `DbContext` stateless and use EF Core default `poolSize` unless tuned with benchmark data.
- **Event Lifecycle Consistency (Hybrid):** Catalog/Search (`GetEvents`) filters/reads indexed `e.Status` directly (reconciled by `EventLifecycleSyncWorker`); Event Details (`GetEventDetails`) and Write Gates (`CreateOrder`) evaluate deterministic `Event.ResolveEffectiveStatus(...)` (0 ms lag) and return `ServerTime`.
- **EF Core 10 Schema & Entity Discipline:**
  - Keep EF Core parameterless constructors `private` (never `public`) so callers cannot bypass domain constructor guards.
  - Avoid redundant columns on hot tables: keep event-level `Currency` on `EventSaleWindow` (1 row/event) and financial headers (`Order`), not on `EventSeat` or `OrderItem`.
  - Enforce multi-state DB `CHECK` constraints where applicable (e.g., `ck_event_seats_state_invariant` covering `Available`/`Held`/`Sold`) and pass **both** an explicit logical index name `HasIndex(x => ..., "ux_...")` and `.HasDatabaseName("ux_...")` whenever configuring multiple indexes on overlapping column tuples (unnamed `HasIndex` calls overwrite each other in EF Core 10).
  - Keep dev-seed DTOs in dedicated `{Module}SeedContracts.cs` files separate from public query/API `{Module}Contracts.cs`.
- **Backend File Structure & Anti-Bloat Conventions:**
  - Enforce **1 Feature = 1 Folder = 1 File** (`Features/<Name>/<Name>Query|Command.cs`) and **1 Entity = 1 Configuration File** (`Data/Configurations/<Entity>Configuration.cs`); keep background workers concise in a single file (`EventLifecycleSyncWorker`, `OrderExpirationScanner`).
  - Do not wrap trivial `IOptions<T>` reads or 1-line sync checks in MediatR queries, write `Guid.Empty`-only validators for `[Authorize]`/route-bound queries, duplicate identical enums/DTOs or keep unread DTO flags, or build speculative gateway interfaces/tables (isolate dev/load mocks under `/mock/...` with a non-dev startup fail-fast guard).
  - Use direct EF Core `.Select(x => new Dto(...))` SQL projections instead of anonymous-object double mapping; name `Riok.Mapperly` module mapper methods explicitly (`ToPaymentRecordDto`, `ToOrderDetailsDto` — never ambiguous `ToDto`), and prefer nested cross-module BFF objects (`EventBriefDto? Event`) over repeated flat fields in API composition (`EventCompositionService`, `OrderCompositionService`, `TicketCompositionService`).
  - Do not leave unused entity mutator methods when state transitions execute via `ExecuteUpdateAsync` CAS, and never write empty/comment-only `catch` blocks (guard `OperationCanceledException` with `when (stoppingToken.IsCancellationRequested)` and `logger.LogDebug(...)`).
  - **Order + Seat Transactional Discipline:** Wrap coordinated `Order` + `EventSeat` transitions (`ConfirmOrder`, `CancelOrder`) in a single `ReadCommitted` transaction with `SELECT ... FOR UPDATE` on the order row (+ Postgres savepoint before seat CAS when compensating), guard against empty `OrderItems` before `affected == count`, assert `updated == 1` on `Order` updates before releasing seats, and distinguish terminal outcomes explicitly (`AlreadyPaid` vs `RefundRequired` vs `AlreadyRefunded`).
- **Module Startup & Migration Conventions:**
  - Expose uniform `IServiceProvider` extensions (`Migrate{Module}SchemaAsync`, `Seed{Module}...Async`) per module; keep environment guards (`IsDevelopment() || EF.IsDesignTime`) solely in `TicketFlashSale.API/Extensions/DevelopmentSetupExtensions.cs` so modules never depend on `WebApplication`.
  - **Idempotent Multi-Event Seeding:** Seed all events on the single flagship football stadium (40 standard blocks) with `EventSaleWindows` and `EventSeats` (via binary `COPY` + chunked `Paid` orders/items/tickets for `SoldOut`/`Ended`) for 100% of non-draft events in `Dev`, scale active `OnSale` capacity across those same 40 blocks via `Seeding:Profile = Benchmark` + SQL historical seed for load tests, and guard seeders (`AnyAsync` / existing-ID filtering) so restarts never duplicate rows.
  - Scaffold module migrations with `--output-dir Migrations` (and `--configuration Release` if Debug DLLs are locked) so migrations stay in `TicketFlashSale.Modules.{Module}.Migrations` and satisfy `ModuleBoundaryTests`.
- **Commit Guidance (Read-only — NEVER run `git add`/`git commit`):** When suggesting commit breakdowns, group changes as **vertical slices** (Controller → Service → Query/Handler → Tests), place independent/low-impact commits first, use Angular conventional messages, and space timestamps **chronologically across days** rather than clustering on one timestamp.
- Follow **Tiered Verification** (run once per task — never duplicate identical suites across parent and subagent unless code changed afterward):
  - **Fast loop (small/iterative edits):** Backend: `dotnet test backend/tests/TicketFlashSale.UnitTests --filter <Feature>` (`dotnet test` already builds; use `-c Release` if a running `Debug` API locks DLLs; skip `ArchitectureTests` when module boundaries/references are unchanged). Frontend: `pnpm --prefix frontend run typecheck` and `eslint` on touched files (skip `next build` unless routes, Server/Client boundaries, `next.config.ts`, or Cache Components/PPR changed).
  - **Full check (completing a Task/Epic, cross-layer contract changes, or before committing):** Backend: full `UnitTests` + `ArchitectureTests` (plus `IntegrationTests` when changing EF Core/DB/CAS/migrations). Frontend: `pnpm --prefix frontend run lint` and `pnpm --prefix frontend run build`.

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

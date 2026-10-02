# CODE_STYLE.md — TicketFlashSale

> **Scope:** All C# code in the solution.
> **Enforcement:** `dotnet format` + `.editorconfig` + `TreatWarningsAsErrors`.

---

## 1. General C# 14 & .NET 10 Standards

### 1.1 File-Scoped Namespaces
Always use file-scoped namespaces:
```csharp
namespace TicketFlashSale.Modules.Reservations.Features.CreateReservation;

public class CreateReservationCommandHandler { }
```

### 1.2 Primary Constructors
Use primary constructors for dependency injection:
```csharp
public class CreateReservationCommandHandler(
    ReservationsDbContext db,
    ILogger<CreateReservationCommandHandler> logger)
    : IRequestHandler<CreateReservationCommand, ReservationDto>
{
    public async Task<ReservationDto> Handle(CreateReservationCommand command, CancellationToken ct)
    {
        // ...
    }
}
```

### 1.3 Immutability & Types
- **Commands, Queries, DTOs, Integration Events:** `record` (immutable).
- **Domain Entities:** `class` with private setters and rich behavior methods.
- **Async Methods:** Suffix `Async` with `CancellationToken ct` as the final parameter.
- **Nullability:** Nullable reference types enabled across all projects (`<Nullable>enable</Nullable>`).

---

## 2. Architecture & Vertical Feature Slices

Organize each module (`TicketFlashSale.Modules.{Name}`) by vertical feature slices:
```
TicketFlashSale.Modules.Reservations/
├── Domain/              ← Reservation.cs, EventSeat.cs, ValueObjects/
├── Features/            ← Grouped by use case
│   ├── CreateReservation/
│   │   ├── CreateReservationCommand.cs
│   │   ├── CreateReservationCommandHandler.cs
│   │   └── CreateReservationValidator.cs
├── Persistence/         ← ReservationsDbContext.cs, Configurations/
├── IntegrationEvents/   ← Public integration event records
└── ReservationsModuleExtensions.cs
```

---

## 3. Data Access: Direct Module DbContext & Atomic CAS

No Repository or Unit of Work wrappers. Use the module `DbContext` directly:

```csharp
// Atomic CAS UPDATE (Zero Lock Contention)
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

var reservation = Reservation.Create(userId, eventId, seatId, idempotencyKey);
db.Reservations.Add(reservation);
await db.SaveChangesAsync(ct);
```

- **Queries:** Always use `.AsNoTracking()` for read queries.

---

## 4. Error Handling: Domain Exceptions to ProblemDetails

Do NOT use `ErrorOr` or custom result wrappers. Throw domain exceptions for business conflicts:

```csharp
// Handlers throw domain exceptions on failure:
if (eventEntity is null)
    throw new NotFoundException("Event", command.EventId);

if (affected == 0)
    throw new ConflictException("Seat.Conflict", "Seat already held by another user");
```

`GlobalExceptionHandler` automatically translates exceptions into RFC 7807 `ProblemDetails`:
- `NotFoundException` $\rightarrow$ 404 Not Found
- `ConflictException` $\rightarrow$ 409 Conflict
- `ValidationException` $\rightarrow$ 400 Bad Request
- `ForbiddenException` $\rightarrow$ 403 Forbidden
- Unhandled Exception $\rightarrow$ 500 Internal Server Error

---

## 5. API Controllers

Controllers must remain thin. They forward requests to MediatR and return resources directly:

```csharp
[ApiController]
[Route("api/v{version:apiVersion}/[controller]")]
public class ReservationsController(ISender sender) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<ReservationDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateReservation(
        [FromBody] CreateReservationRequest request, CancellationToken ct)
    {
        var dto = await sender.Send(new CreateReservationCommand(request.EventId, request.Seats), ct);
        return CreatedAtAction(nameof(GetReservation), new { id = dto.ReservationId }, dto);
    }
}
```

---

## 6. Object Mapping: Riok.Mapperly

Use **Riok.Mapperly** source generators for compile-time safe, reflection-free mapping:

```csharp
using Riok.Mapperly.Abstractions;

[Mapper]
public static partial class ReservationMapper
{
    public static partial ReservationDto ToDto(this Reservation reservation);
    public static partial IReadOnlyList<ReservationDto> ToDtoList(this IEnumerable<Reservation> reservations);
}
```

---

## 7. Testing Standards

- **Unit Tests:** xUnit + Moq + FluentAssertions (`v7.2.0`). Test naming: `{Method}_Should{Expected}_When{Condition}`.
- **Integration Tests:** Testcontainers PostgreSQL for real database verification.
- **Architecture Tests:** NetArchTest to enforce module boundaries and isolation.

```csharp
[Fact]
public async Task Handle_ShouldThrowConflictException_WhenSeatIsAlreadyHeld()
{
    // Arrange & Act
    var act = () => handler.Handle(command, CancellationToken.None);

    // Assert (FluentAssertions)
    await act.Should().ThrowAsync<ConflictException>()
        .WithMessage("*already held*");
}
```

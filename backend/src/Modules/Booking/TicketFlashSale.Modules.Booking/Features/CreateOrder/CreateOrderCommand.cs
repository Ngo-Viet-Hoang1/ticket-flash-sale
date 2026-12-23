using System.Data;
using System.Diagnostics;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Modules.Booking.Data.Entities;
using TicketFlashSale.Modules.Booking.Features.Common;
using TicketFlashSale.Modules.Booking.Options;
using TicketFlashSale.Modules.Booking.Services;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.Modules.Booking.Features.CreateOrder;

public sealed record CreateOrderCommand(
    Guid UserId,
    Guid EventId,
    IReadOnlyList<Guid> EventSeatIds) : IRequest<OrderDetailsDto>;

internal sealed class CreateOrderCommandValidator : AbstractValidator<CreateOrderCommand>
{
    public CreateOrderCommandValidator()
        : this(Microsoft.Extensions.Options.Options.Create(new BookingOptions()))
    {
    }

    [ActivatorUtilitiesConstructor]
    public CreateOrderCommandValidator(IOptions<BookingOptions> options)
    {
        int maxSeats = options.Value.MaxSeatsPerUserPerEvent;

        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithMessage("User ID is required.");

        RuleFor(x => x.EventId)
            .NotEmpty()
            .WithMessage("Event ID is required.");

        RuleFor(x => x.EventSeatIds)
            .NotEmpty()
            .WithMessage("At least one seat must be selected.");

        RuleFor(x => x.EventSeatIds)
            .Must(ids => ids.Count <= maxSeats)
            .WithMessage($"You cannot select more than {maxSeats} seats per order.")
            .Must(ids => ids.All(id => id != Guid.Empty))
            .WithMessage("Seat IDs cannot contain empty GUIDs.")
            .Must(ids => ids.Distinct().Count() == ids.Count)
            .WithMessage("Duplicate seat IDs are not allowed.")
            .When(x => x.EventSeatIds is { Count: > 0 });
    }
}

internal sealed class CreateOrderCommandHandler(
    BookingDbContext db,
    ISeatHoldStrategy seatHoldStrategy,
    BookingMetrics metrics,
    IOptions<BookingOptions> options,
    TimeProvider timeProvider)
    : IRequestHandler<CreateOrderCommand, OrderDetailsDto>
{
    private sealed record SeatSnapshot(
        Guid Id,
        string SectionName,
        string RowLabel,
        int SeatNumber,
        string TierName,
        decimal UnitPrice,
        EventSeatStatus Status,
        DateTimeOffset? HeldUntil);

    public async Task<OrderDetailsDto> Handle(CreateOrderCommand request, CancellationToken ct)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        Guid[] seatIdsInLockOrder = ResolveLockOrder(request.EventSeatIds);

        string currency = await EnsureEventOnSaleAsync(request.EventId, now, ct);
        List<SeatSnapshot> seatSnapshots = await LoadClaimableSeatsAsync(
            request.EventId,
            seatIdsInLockOrder,
            now,
            ct);

        await using IDbContextTransaction transaction =
            await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
            await EnforceUserQuotaAsync(request.EventId, request.UserId, seatIdsInLockOrder.Length, now, ct);
            await DeferCurrentOrderForeignKeyAsync(ct);

            Guid orderId = Guid.CreateVersion7();
            DateTimeOffset expiresAt = now.AddMinutes(options.Value.HoldDurationMinutes);

            long holdStart = Stopwatch.GetTimestamp();
            string holdResult = BookingMetrics.HoldResultError;
            try
            {
                await seatHoldStrategy.HoldSeatsAsync(
                    request.EventId,
                    request.UserId,
                    orderId,
                    seatIdsInLockOrder,
                    now,
                    expiresAt,
                    ct);
                holdResult = BookingMetrics.HoldResultSuccess;
            }
            catch (ConflictException)
            {
                holdResult = BookingMetrics.HoldResultConflict;
                metrics.RecordOrderHoldConflict(
                    options.Value.HoldStrategy,
                    BookingMetrics.ConflictReasonLockOrCas);
                throw;
            }
            finally
            {
                double elapsedMs = Stopwatch.GetElapsedTime(holdStart).TotalMilliseconds;
                metrics.RecordSeatHoldDuration(elapsedMs, options.Value.HoldStrategy, holdResult);
            }

            Order order = BuildPendingOrder(
                orderId,
                request.UserId,
                request.EventId,
                currency,
                expiresAt,
                seatIdsInLockOrder,
                seatSnapshots);

            db.Orders.Add(order);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return BookingMapper.ToOrderDetailsDto(order, now);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private Guid[] ResolveLockOrder(IReadOnlyList<Guid> requestedSeatIds) =>
        options.Value.EnableDeterministicLockOrdering
            ? [.. requestedSeatIds.OrderBy(id => id)]
            : [.. requestedSeatIds];

    private async Task<string> EnsureEventOnSaleAsync(
        Guid eventId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var saleWindow = await db.EventSaleWindows
            .AsNoTracking()
            .Where(window => window.EventId == eventId)
            .Select(window => new
            {
                window.Status,
                window.SaleStartAt,
                window.SaleEndAt,
                window.EventDate,
                window.Currency
            })
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Event.NotFound", $"Event '{eventId}' was not found.");

        if (EventSaleWindow.ResolveEffectiveStatus(
                saleWindow.Status,
                now,
                saleWindow.SaleStartAt,
                saleWindow.SaleEndAt,
                saleWindow.EventDate) != SaleWindowStatus.OnSale)
        {
            throw new BusinessRuleException("Event.NotOnSale", "Event is not currently on sale.");
        }

        return saleWindow.Currency;
    }

    private async Task<List<SeatSnapshot>> LoadClaimableSeatsAsync(
        Guid eventId,
        Guid[] seatIdsInLockOrder,
        DateTimeOffset now,
        CancellationToken ct)
    {
        List<SeatSnapshot> seatSnapshots = await db.EventSeats
            .AsNoTracking()
            .Where(seat => seat.EventId == eventId && seatIdsInLockOrder.Contains(seat.Id))
            .Select(seat => new SeatSnapshot(
                seat.Id,
                seat.SectionName,
                seat.RowLabel,
                seat.SeatNumber,
                seat.TierName,
                seat.UnitPrice,
                seat.Status,
                seat.HeldUntil))
            .ToListAsync(ct);

        if (seatSnapshots.Count != seatIdsInLockOrder.Length)
        {
            throw new NotFoundException(
                "Seat.NotFound",
                "One or more selected seats do not exist for this event.");
        }

        if (options.Value.EnablePreTransactionFastFail)
        {
            bool hasUnavailableSeat = seatSnapshots.Any(snapshot =>
                snapshot.Status == EventSeatStatus.Sold ||
                (snapshot.Status == EventSeatStatus.Held && snapshot.HeldUntil > now));

            if (hasUnavailableSeat)
            {
                metrics.RecordOrderHoldConflict(
                    options.Value.HoldStrategy,
                    BookingMetrics.ConflictReasonFastFail);
                throw new ConflictException(
                    "Seat.Conflict",
                    "One or more selected seats are no longer available.");
            }
        }

        return seatSnapshots;
    }

    private async Task EnforceUserQuotaAsync(
        Guid eventId,
        Guid userId,
        int requestedSeatCount,
        DateTimeOffset now,
        CancellationToken ct)
    {
        long lockKey = AdvisoryLockKeyGenerator.ForEventUser(eventId, userId);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock({lockKey});",
            ct);

        int activeSeatCount = await db.EventSeats
            .Where(seat => seat.EventId == eventId
                        && seat.OwnerUserId == userId
                        && (seat.Status == EventSeatStatus.Sold
                            || (seat.Status == EventSeatStatus.Held && seat.HeldUntil > now)))
            .CountAsync(ct);

        int maxSeats = options.Value.MaxSeatsPerUserPerEvent;
        if (activeSeatCount + requestedSeatCount > maxSeats)
        {
            throw new BusinessRuleException(
                "Order.SeatQuotaExceeded",
                $"You cannot hold or purchase more than {maxSeats} seats for this event.");
        }
    }

    private Task<int> DeferCurrentOrderForeignKeyAsync(CancellationToken ct) =>
        db.Database.ExecuteSqlRawAsync(
            "SET CONSTRAINTS booking.fk_event_seats_orders_current_order_id DEFERRED;",
            ct);

    private static Order BuildPendingOrder(
        Guid orderId,
        Guid userId,
        Guid eventId,
        string currency,
        DateTimeOffset expiresAt,
        Guid[] seatIdsInLockOrder,
        List<SeatSnapshot> seatSnapshots)
    {
        Dictionary<Guid, SeatSnapshot> snapshotById = seatSnapshots.ToDictionary(snapshot => snapshot.Id);
        decimal totalAmount = seatSnapshots.Sum(snapshot => snapshot.UnitPrice);

        Order order = new(
            orderId,
            userId,
            eventId,
            totalAmount,
            currency,
            expiresAt);

        foreach (Guid seatId in seatIdsInLockOrder)
        {
            SeatSnapshot seat = snapshotById[seatId];
            order.Items.Add(new OrderItem(
                orderId,
                seatId,
                seat.SectionName,
                $"{seat.RowLabel}{seat.SeatNumber}",
                seat.TierName,
                seat.UnitPrice));
        }

        return order;
    }
}

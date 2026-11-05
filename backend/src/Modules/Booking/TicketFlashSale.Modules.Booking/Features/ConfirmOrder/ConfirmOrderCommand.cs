using System.Data;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Modules.Booking.Data.Entities;
using TicketFlashSale.Modules.Booking.Services;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.Modules.Booking.Features.ConfirmOrder;

public sealed record ConfirmOrderCommand(Guid OrderId) : IRequest<ConfirmOrderResult>;

internal sealed class ConfirmOrderCommandHandler(
    BookingDbContext db,
    TimeProvider timeProvider,
    TicketQrSigner qrSigner)
    : IRequestHandler<ConfirmOrderCommand, ConfirmOrderResult>
{
    private const string SeatCasSavepoint = "before_seat_cas";

    public async Task<ConfirmOrderResult> Handle(ConfirmOrderCommand request, CancellationToken ct)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();

        await using IDbContextTransaction tx =
            await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
            var order = await LockOrderAsync(request.OrderId, ct);

            if (TryResolveTerminalOutcome(request.OrderId, order.Status) is { } terminal)
            {
                await tx.CommitAsync(ct);
                return terminal;
            }

            if (order.Status != OrderStatus.Pending || order.ExpiresAt <= now)
            {
                await MarkRefundRequiredAsync(request.OrderId, now, ct);
                await tx.CommitAsync(ct);
                return new ConfirmOrderResult(
                    request.OrderId, ConfirmOrderOutcome.RefundRequired, OrderStatus.RefundRequired);
            }

            List<Guid> eventSeatIds = await db.OrderItems
                .AsNoTracking()
                .Where(oi => oi.OrderId == request.OrderId)
                .Select(oi => oi.EventSeatId)
                .ToListAsync(ct);

            if (eventSeatIds.Count == 0)
            {
                throw new InvalidOperationException($"Order '{request.OrderId}' has no order items.");
            }

            await tx.CreateSavepointAsync(SeatCasSavepoint, ct);

            int affected = await db.EventSeats
                .Where(es => eventSeatIds.Contains(es.Id)
                          && es.CurrentOrderId == request.OrderId
                          && es.Status == EventSeatStatus.Held
                          && es.OwnerUserId == order.UserId
                          && es.HeldUntil > now)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(es => es.Status, EventSeatStatus.Sold)
                    .SetProperty(es => es.HeldUntil, (DateTimeOffset?)null)
                    .SetProperty(es => es.UpdatedAt, (DateTimeOffset?)now), ct);

            if (affected != eventSeatIds.Count)
            {
                await tx.RollbackToSavepointAsync(SeatCasSavepoint, CancellationToken.None);
                await MarkRefundRequiredAsync(request.OrderId, now, ct);
                await tx.CommitAsync(ct);
                return new ConfirmOrderResult(
                    request.OrderId, ConfirmOrderOutcome.RefundRequired, OrderStatus.RefundRequired);
            }

            int updated = await db.Orders
                .Where(o => o.Id == request.OrderId && o.Status == OrderStatus.Pending)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(o => o.Status, OrderStatus.Paid)
                    .SetProperty(o => o.UpdatedAt, (DateTimeOffset?)now), ct);

            if (updated != 1)
            {
                throw new InvalidOperationException($"Unable to transition order '{request.OrderId}' to Paid.");
            }

            await IssueTicketsAsync(request.OrderId, order.EventId, order.UserId, eventSeatIds, ct);
            await tx.CommitAsync(ct);

            return new ConfirmOrderResult(request.OrderId, ConfirmOrderOutcome.Confirmed, OrderStatus.Paid);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private static ConfirmOrderResult? TryResolveTerminalOutcome(Guid orderId, OrderStatus status) => status switch
    {
        OrderStatus.Paid => new ConfirmOrderResult(orderId, ConfirmOrderOutcome.AlreadyPaid, OrderStatus.Paid),
        OrderStatus.RefundRequired =>
            new ConfirmOrderResult(orderId, ConfirmOrderOutcome.RefundRequired, OrderStatus.RefundRequired),
        OrderStatus.Refunded =>
            new ConfirmOrderResult(orderId, ConfirmOrderOutcome.AlreadyRefunded, OrderStatus.Refunded),
        _ => null
    };

    private async Task<(Guid UserId, Guid EventId, OrderStatus Status, DateTimeOffset ExpiresAt)> LockOrderAsync(
        Guid orderId,
        CancellationToken ct)
    {
        Order order = await db.Orders
            .FromSqlInterpolated($"SELECT * FROM booking.orders WHERE id = {orderId} FOR UPDATE")
            .AsNoTracking()
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Order.NotFound", $"Order '{orderId}' was not found.");

        return (order.UserId, order.EventId, order.Status, order.ExpiresAt);
    }

    private async Task MarkRefundRequiredAsync(Guid orderId, DateTimeOffset now, CancellationToken ct)
    {
        int updated = await db.Orders
            .Where(o => o.Id == orderId
                     && (o.Status == OrderStatus.Pending
                         || o.Status == OrderStatus.Expired
                         || o.Status == OrderStatus.Cancelled))
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.Status, OrderStatus.RefundRequired)
                .SetProperty(o => o.UpdatedAt, (DateTimeOffset?)now), ct);

        if (updated != 1)
        {
            throw new InvalidOperationException($"Unable to transition order '{orderId}' to RefundRequired.");
        }

        await db.EventSeats
            .Where(es => es.CurrentOrderId == orderId && es.Status == EventSeatStatus.Held)
            .ExecuteUpdateAsync(s => s
                .SetProperty(es => es.Status, EventSeatStatus.Available)
                .SetProperty(es => es.OwnerUserId, (Guid?)null)
                .SetProperty(es => es.HeldUntil, (DateTimeOffset?)null)
                .SetProperty(es => es.CurrentOrderId, (Guid?)null)
                .SetProperty(es => es.UpdatedAt, (DateTimeOffset?)now), ct);
    }

    private Task<int> IssueTicketsAsync(
        Guid orderId,
        Guid eventId,
        Guid userId,
        List<Guid> eventSeatIds,
        CancellationToken ct)
    {
        foreach (Guid eventSeatId in eventSeatIds)
        {
            Guid ticketId = Guid.CreateVersion7();
            string ticketCode = TicketCodeGenerator.Generate();
            string qrPayload = qrSigner.Sign(ticketId, ticketCode, eventId, eventSeatId);

            db.Tickets.Add(new Ticket(ticketId, orderId, eventId, eventSeatId, userId, ticketCode, qrPayload));
        }

        return db.SaveChangesAsync(ct);
    }
}

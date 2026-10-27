using System.Data;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Modules.Booking.Data.Entities;
using TicketFlashSale.Modules.Booking.Services;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.Modules.Booking.Features.ConfirmOrder;

public sealed record ConfirmOrderCommand(Guid OrderId, Guid PaymentId) : IRequest<ConfirmOrderResult>;

internal sealed class ConfirmOrderCommandValidator : AbstractValidator<ConfirmOrderCommand>
{
    public ConfirmOrderCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty().WithMessage("Order ID is required.");
        RuleFor(x => x.PaymentId).NotEmpty().WithMessage("Payment ID is required.");
    }
}

internal sealed class ConfirmOrderCommandHandler(
    BookingDbContext db,
    TimeProvider timeProvider,
    TicketQrSigner qrSigner)
    : IRequestHandler<ConfirmOrderCommand, ConfirmOrderResult>
{
    public async Task<ConfirmOrderResult> Handle(ConfirmOrderCommand request, CancellationToken ct)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();

        ConfirmOrderResult? result = await TryConfirmAsync(request.OrderId, now, ct);
        return result ?? await CompensateAsync(request.OrderId, now, ct);
    }

    /// <summary>Returns null when the all-or-nothing seat CAS fell short (transaction rolled back).</summary>
    private async Task<ConfirmOrderResult?> TryConfirmAsync(Guid orderId, DateTimeOffset now, CancellationToken ct)
    {
        await using IDbContextTransaction tx =
            await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
            var order = await LockOrderAsync(orderId, ct);

            if (TryResolveTerminalOutcome(orderId, order.Status) is { } terminal)
            {
                await tx.CommitAsync(ct);
                return terminal;
            }

            if (order.Status != OrderStatus.Pending || order.ExpiresAt <= now)
            {
                await MarkRefundRequiredAsync(orderId, now, ct);
                await tx.CommitAsync(ct);
                return new ConfirmOrderResult(
                    orderId, ConfirmOrderOutcome.RefundRequired, OrderStatus.RefundRequired, 0);
            }

            List<Guid> eventSeatIds = await db.OrderItems
                .AsNoTracking()
                .Where(oi => oi.OrderId == orderId)
                .Select(oi => oi.EventSeatId)
                .ToListAsync(ct);

            int affected = await db.EventSeats
                .Where(es => es.CurrentOrderId == orderId
                          && es.Status == EventSeatStatus.Held
                          && es.OwnerUserId == order.UserId
                          && es.HeldUntil > now)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(es => es.Status, EventSeatStatus.Sold)
                    .SetProperty(es => es.HeldUntil, (DateTimeOffset?)null)
                    .SetProperty(es => es.UpdatedAt, (DateTimeOffset?)now), ct);

            if (affected != eventSeatIds.Count)
            {
                await tx.RollbackAsync(CancellationToken.None);
                return null;
            }

            await db.Orders
                .Where(o => o.Id == orderId && o.Status == OrderStatus.Pending)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(o => o.Status, OrderStatus.Paid)
                    .SetProperty(o => o.UpdatedAt, (DateTimeOffset?)now), ct);

            await IssueTicketsAsync(orderId, order.EventId, order.UserId, eventSeatIds, ct);
            await tx.CommitAsync(ct);

            return new ConfirmOrderResult(orderId, ConfirmOrderOutcome.Confirmed, OrderStatus.Paid, eventSeatIds.Count);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private async Task<ConfirmOrderResult> CompensateAsync(Guid orderId, DateTimeOffset now, CancellationToken ct)
    {
        await using IDbContextTransaction tx =
            await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
            var order = await LockOrderAsync(orderId, ct);
            if (TryResolveTerminalOutcome(orderId, order.Status) is { } terminal)
            {
                await tx.CommitAsync(ct);
                return terminal;
            }

            await MarkRefundRequiredAsync(orderId, now, ct);
            await tx.CommitAsync(ct);

            return new ConfirmOrderResult(
                orderId, ConfirmOrderOutcome.RefundRequired, OrderStatus.RefundRequired, 0);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private static ConfirmOrderResult? TryResolveTerminalOutcome(Guid orderId, OrderStatus status) => status switch
    {
        OrderStatus.Paid => new ConfirmOrderResult(orderId, ConfirmOrderOutcome.AlreadyPaid, OrderStatus.Paid, 0),
        OrderStatus.RefundRequired or OrderStatus.Refunded =>
            new ConfirmOrderResult(orderId, ConfirmOrderOutcome.RefundRequired, status, 0),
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
        await db.Orders
            .Where(o => o.Id == orderId
                     && (o.Status == OrderStatus.Pending
                         || o.Status == OrderStatus.Expired
                         || o.Status == OrderStatus.Cancelled))
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.Status, OrderStatus.RefundRequired)
                .SetProperty(o => o.UpdatedAt, (DateTimeOffset?)now), ct);

        await db.EventSeats
            .Where(es => es.CurrentOrderId == orderId && es.Status == EventSeatStatus.Held)
            .ExecuteUpdateAsync(s => s
                .SetProperty(es => es.Status, EventSeatStatus.Available)
                .SetProperty(es => es.OwnerUserId, (Guid?)null)
                .SetProperty(es => es.HeldUntil, (DateTimeOffset?)null)
                .SetProperty(es => es.CurrentOrderId, (Guid?)null)
                .SetProperty(es => es.UpdatedAt, (DateTimeOffset?)now), ct);
    }

    private async Task IssueTicketsAsync(
        Guid orderId,
        Guid eventId,
        Guid userId,
        List<Guid> eventSeatIds,
        CancellationToken ct)
    {
        const int maxAttempts = 5;
        HashSet<string> codes = [];
        List<string> taken = [];

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            while (codes.Count < eventSeatIds.Count)
            {
                codes.Add(TicketCodeGenerator.Generate());
            }

            taken = await db.Tickets
                .AsNoTracking()
                .Where(t => codes.Contains(t.TicketCode))
                .Select(t => t.TicketCode)
                .ToListAsync(ct);

            if (taken.Count == 0)
            {
                break;
            }

            codes.ExceptWith(taken);
        }

        if (taken.Count > 0)
        {
            throw new InvalidOperationException("Unable to generate unique ticket codes after maximum attempts.");
        }

        string[] codeList = [.. codes];
        for (int i = 0; i < eventSeatIds.Count; i++)
        {
            Guid eventSeatId = eventSeatIds[i];
            string ticketCode = codeList[i];
            Guid ticketId = Guid.CreateVersion7();
            string qrPayload = qrSigner.Sign(ticketId, ticketCode, eventId, eventSeatId);

            db.Tickets.Add(new Ticket(ticketId, orderId, eventId, eventSeatId, userId, ticketCode, qrPayload));
        }

        await db.SaveChangesAsync(ct);
    }
}

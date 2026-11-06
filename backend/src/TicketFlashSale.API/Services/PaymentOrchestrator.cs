using MediatR;
using Microsoft.Extensions.Options;
using TicketFlashSale.API.Contracts;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Features.ConfirmOrder;
using TicketFlashSale.Modules.Booking.Features.GetOrderById;
using TicketFlashSale.Modules.Payments.Contracts;
using TicketFlashSale.Modules.Payments.Features.ProcessMockPayment;
using TicketFlashSale.Modules.Payments.Options;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.API.Services;

public sealed class PaymentOrchestrator(
    ISender sender,
    IOptions<PaymentsOptions> paymentOptions)
{
    public async Task<PayOrderResponse> PayOrderAsync(
        Guid orderId,
        Guid currentUserId,
        PayOrderRequest request,
        CancellationToken ct)
    {
        if (request.FailureReason?.Length > 256)
        {
            throw new ValidationException(new Dictionary<string, string[]>
            {
                ["failureReason"] = ["Failure reason must not exceed 256 characters."]
            });
        }

        EnsureMockSimulationEnabled();

        OrderDetailsDto order = await sender.Send(new GetOrderByIdQuery(orderId, currentUserId), ct);

        if (order.Status == OrderStatus.Expired)
        {
            throw new ConflictException("Order.Expired", "Order has expired and can no longer be paid.");
        }

        if (order.Status != OrderStatus.Pending)
        {
            throw new ConflictException(
                "Order.NotPayable",
                $"Order in status '{order.Status}' is not payable.");
        }

        PaymentRecordDto payment = await sender.Send(
            new ProcessMockPaymentCommand(
                order.OrderId,
                currentUserId,
                order.TotalAmount,
                order.Currency,
                request.Outcome,
                request.FailureReason),
            ct);

        if (payment.Status == PaymentStatus.Failed)
        {
            return new PayOrderResponse(
                payment.PaymentId,
                payment.Status,
                order.Status,
                payment.FailureReason);
        }

        ConfirmOrderResult confirm = await sender.Send(new ConfirmOrderCommand(order.OrderId), ct);

        return new PayOrderResponse(
            payment.PaymentId,
            payment.Status,
            confirm.OrderStatus,
            payment.FailureReason);
    }

    private void EnsureMockSimulationEnabled()
    {
        PaymentsOptions options = paymentOptions.Value;
        if (!options.EnableMockSimulation || options.Provider != PaymentsOptions.MockPayProvider)
        {
            throw new ForbiddenException(
                "Payment.SimulationDisabled",
                "Payment simulation is disabled for the current payment provider configuration.");
        }
    }
}

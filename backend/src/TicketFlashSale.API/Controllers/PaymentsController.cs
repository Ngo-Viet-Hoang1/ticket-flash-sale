using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TicketFlashSale.API.Services;
using TicketFlashSale.Modules.Payments.Contracts;
using TicketFlashSale.Shared.Contracts;

namespace TicketFlashSale.API.Controllers;

[ApiController]
[Route("api/v1/payments")]
public sealed class PaymentsController(
    PaymentOrchestrator orchestrator,
    IExecutionContextAccessor executionContext) : ControllerBase
{
    private const string AdminRole = "ADMIN";
    private const string WebhookSignatureHeader = "X-Webhook-Signature";

    [HttpPost("checkout")]
    [Authorize]
    [ProducesResponseType<PaymentSessionDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> StartCheckout(
        [FromBody] PaymentCheckoutRequest request,
        CancellationToken ct)
    {
        PaymentSessionDto dto = await orchestrator.StartCheckoutAsync(
            request.OrderId,
            executionContext.UserId,
            ct);

        return Ok(dto);
    }

    [HttpPost("{paymentId:guid}/simulate")]
    [Authorize]
    [ProducesResponseType<PaymentWebhookResultDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SimulatePayment(
        [FromRoute] Guid paymentId,
        [FromBody] SimulatePaymentRequest request,
        CancellationToken ct)
    {
        PaymentWebhookResultDto dto = await orchestrator.SimulatePaymentAsync(
            paymentId,
            executionContext.UserId,
            User.IsInRole(AdminRole),
            request,
            ct);

        return Ok(dto);
    }

    [HttpPost("orders/{orderId:guid}/simulate-late")]
    [Authorize]
    [ProducesResponseType<PaymentWebhookResultDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SimulateLatePayment(
        [FromRoute] Guid orderId,
        CancellationToken ct)
    {
        PaymentWebhookResultDto dto = await orchestrator.SimulateLatePaymentAsync(
            orderId,
            executionContext.UserId,
            User.IsInRole(AdminRole),
            ct);

        return Ok(dto);
    }

    [HttpPost("webhook")]
    [AllowAnonymous]
    [RequestSizeLimit(65_536)]
    [ProducesResponseType<PaymentWebhookResultDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> HandleWebhook(CancellationToken ct)
    {
        Request.EnableBuffering();
        using MemoryStream buffer = new();
        await Request.Body.CopyToAsync(buffer, ct);
        Request.Body.Position = 0;

        string? signature = Request.Headers[WebhookSignatureHeader].FirstOrDefault();
        PaymentWebhookResultDto dto = await orchestrator.ProcessSignedWebhookAsync(
            buffer.ToArray(),
            signature,
            ct);

        return Ok(dto);
    }

    [HttpPost("orders/{orderId:guid}/refund")]
    [Authorize]
    [ProducesResponseType<RefundDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> RefundOrder(
        [FromRoute] Guid orderId,
        [FromBody] RefundOrderRequest? request,
        CancellationToken ct)
    {
        RefundDto dto = await orchestrator.RefundOrderAsync(
            orderId,
            executionContext.UserId,
            User.IsInRole(AdminRole),
            request?.Reason,
            ct);

        return Ok(dto);
    }
}

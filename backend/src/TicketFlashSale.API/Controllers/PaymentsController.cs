using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TicketFlashSale.API.Contracts;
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
    [HttpPost("mock/orders/{orderId:guid}/pay")]
    [Authorize]
    [ProducesResponseType<PayOrderResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> PayOrderMock(
        [FromRoute] Guid orderId,
        [FromBody] PayOrderRequest? request,
        CancellationToken ct)
    {
        PayOrderResponse dto = await orchestrator.PayOrderAsync(
            orderId,
            executionContext.UserId,
            request ?? new PayOrderRequest(),
            ct);

        return Ok(dto);
    }
}

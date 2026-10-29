using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TicketFlashSale.API.Contracts;
using TicketFlashSale.API.Services;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Features.CancelOrder;
using TicketFlashSale.Modules.Booking.Features.CreateOrder;
using TicketFlashSale.Shared.Contracts;
using TicketFlashSale.Shared.Pagination;

namespace TicketFlashSale.API.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/orders")]
public sealed class OrdersController(
    ISender sender,
    OrderCompositionService orderComposition,
    IExecutionContextAccessor executionContext) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<OrderDetailsDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateOrder(
        [FromBody] CreateOrderRequest request,
        CancellationToken ct)
    {
        OrderDetailsDto dto = await sender.Send(
            new CreateOrderCommand(executionContext.UserId, request.EventId, request.EventSeatIds),
            ct);

        return CreatedAtAction(nameof(GetOrder), new { id = dto.OrderId }, dto);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<OrderDetailsResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOrder([FromRoute] Guid id, CancellationToken ct)
    {
        OrderDetailsResponse dto = await orderComposition.GetOrderByIdAsync(
            id,
            executionContext.UserId,
            ct);

        return Ok(dto);
    }

    [HttpGet]
    [ProducesResponseType<SliceResult<OrderSummaryResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyOrders(
        [FromQuery] OrderStatus? status,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        SliceResult<OrderSummaryResponse> result = await orderComposition.GetMyOrdersAsync(
            executionContext.UserId,
            status,
            pageNumber,
            pageSize,
            ct);

        return Ok(result);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> CancelOrder([FromRoute] Guid id, CancellationToken ct)
    {
        await sender.Send(new CancelOrderCommand(id, executionContext.UserId), ct);
        return NoContent();
    }
}

using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Features.CancelOrder;
using TicketFlashSale.Modules.Booking.Features.CreateOrder;
using TicketFlashSale.Modules.Booking.Features.GetMyOrders;
using TicketFlashSale.Modules.Booking.Features.GetOrderById;
using TicketFlashSale.Shared.Contracts;
using TicketFlashSale.Shared.Pagination;

namespace TicketFlashSale.API.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/orders")]
public sealed class OrdersController(
    ISender sender,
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
    [ProducesResponseType<OrderDetailsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOrder([FromRoute] Guid id, CancellationToken ct)
    {
        OrderDetailsDto dto = await sender.Send(
            new GetOrderByIdQuery(id, executionContext.UserId),
            ct);

        return Ok(dto);
    }

    [HttpGet]
    [ProducesResponseType<SliceResult<OrderSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyOrders(
        [FromQuery] OrderStatus? status,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        SliceResult<OrderSummaryDto> result = await sender.Send(
            new GetMyOrdersQuery(executionContext.UserId, status, pageNumber, pageSize),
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

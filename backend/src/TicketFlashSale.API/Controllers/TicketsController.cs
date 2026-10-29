using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TicketFlashSale.API.Contracts;
using TicketFlashSale.API.Services;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Shared.Contracts;
using TicketFlashSale.Shared.Pagination;

namespace TicketFlashSale.API.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/tickets")]
public sealed class TicketsController(
    TicketCompositionService ticketComposition,
    IExecutionContextAccessor executionContext) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<SliceResult<TicketSummaryResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyTickets(
        [FromQuery] Guid? eventId,
        [FromQuery] Guid? orderId,
        [FromQuery] TicketStatus? status,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        SliceResult<TicketSummaryResponse> result = await ticketComposition.GetMyTicketsAsync(
            executionContext.UserId,
            eventId,
            orderId,
            status,
            pageNumber,
            pageSize,
            ct);

        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<TicketDetailsResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTicket([FromRoute] Guid id, CancellationToken ct)
    {
        TicketDetailsResponse dto = await ticketComposition.GetTicketByIdAsync(
            id,
            executionContext.UserId,
            ct);

        return Ok(dto);
    }
}

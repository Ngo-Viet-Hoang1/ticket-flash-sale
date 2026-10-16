using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Modules.Events.Features.GetEventDetails;
using TicketFlashSale.Modules.Events.Features.GetEvents;
using TicketFlashSale.Modules.Events.Features.GetSectionSeats;
using TicketFlashSale.Shared.Pagination;

namespace TicketFlashSale.API.Controllers;

[ApiController]
[Route("api/v1/events")]
public sealed class EventsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<PagedResult<EventSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEvents([FromQuery] GetEventsQuery query, CancellationToken ct)
        => Ok(await sender.Send(query, ct));
}

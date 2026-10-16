using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TicketFlashSale.API.Extensions;
using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Modules.Events.Features.GetEventDetails;
using TicketFlashSale.Modules.Events.Features.GetEvents;
using TicketFlashSale.Modules.Events.Features.GetSectionSeats;
using TicketFlashSale.Shared.Pagination;

namespace TicketFlashSale.API.Controllers;

[ApiController]
[Route("api/v1/events")]
[EnableRateLimiting(RateLimitingExtensions.PublicReadPolicyName)]
public sealed class EventsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<SliceResult<EventSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEvents([FromQuery] GetEventsQuery query, CancellationToken ct)
        => Ok(await sender.Send(query, ct));

    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType<EventDetailsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEventDetails([FromRoute] Guid id, CancellationToken ct)
        => Ok(await sender.Send(new GetEventDetailsQuery(id), ct));

    [HttpGet("{id:guid}/sections/{sectionId:guid}/seats")]
    [AllowAnonymous]
    [ProducesResponseType<SectionSeatMapDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSectionSeats(
        [FromRoute] Guid id,
        [FromRoute] Guid sectionId,
        CancellationToken ct)
        => Ok(await sender.Send(new GetSectionSeatsQuery(id, sectionId), ct));
}

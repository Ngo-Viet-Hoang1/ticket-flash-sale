using MediatR;
using NSubstitute;
using TicketFlashSale.API.Contracts;
using TicketFlashSale.API.Services;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Features.GetMyTickets;
using TicketFlashSale.Modules.Booking.Features.GetOrderById;
using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Modules.Events.Features.GetEventsBriefByIds;
using TicketFlashSale.Shared.Pagination;

namespace TicketFlashSale.UnitTests.API;

public class OrderAndTicketCompositionTests
{
    [Fact]
    public async Task OrderCompositionService_ShouldEnrichWithEventBrief_AndFallbackToNull()
    {
        ISender sender = Substitute.For<ISender>();
        Guid userId = Guid.CreateVersion7();
        Guid eventId = Guid.CreateVersion7();
        Guid orderId = Guid.CreateVersion7();
        DateTimeOffset now = DateTimeOffset.UtcNow;

        sender.Send(Arg.Any<GetOrderByIdQuery>(), Arg.Any<CancellationToken>())
            .Returns(new OrderDetailsDto(
                orderId, eventId, OrderStatus.Pending, 100m, "USD", now.AddMinutes(5), now, now, []));

        sender.Send(Arg.Any<GetEventsBriefByIdsQuery>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, EventBriefDto>
            {
                [eventId] = new(eventId, "Concert", now.AddDays(10), "Arena", "123 Main St")
            });

        OrderCompositionService service = new(sender);
        OrderDetailsResponse composed = await service.GetOrderByIdAsync(orderId, userId, CancellationToken.None);

        composed.EventTitle.Should().Be("Concert");
        composed.VenueName.Should().Be("Arena");

        // Fallback when event not found
        sender.Send(Arg.Any<GetEventsBriefByIdsQuery>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, EventBriefDto>());

        OrderDetailsResponse fallback = await service.GetOrderByIdAsync(orderId, userId, CancellationToken.None);
        fallback.EventTitle.Should().BeNull();
        fallback.VenueName.Should().BeNull();
    }

    [Fact]
    public async Task TicketCompositionService_ShouldEnrichTicketsListAndDetails()
    {
        ISender sender = Substitute.For<ISender>();
        Guid userId = Guid.CreateVersion7();
        Guid eventId = Guid.CreateVersion7();
        Guid orderId = Guid.CreateVersion7();
        Guid ticketId = Guid.CreateVersion7();
        DateTimeOffset now = DateTimeOffset.UtcNow;

        sender.Send(Arg.Any<GetMyTicketsQuery>(), Arg.Any<CancellationToken>())
            .Returns(new SliceResult<TicketSummaryDto>(
                [new TicketSummaryDto(ticketId, orderId, eventId, "TFS-1234-5678", TicketStatus.Issued, "VIP", "A1", "VIP", 150m, "USD", now)],
                1, 20, false));

        sender.Send(Arg.Any<GetEventsBriefByIdsQuery>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, EventBriefDto>
            {
                [eventId] = new(eventId, "Festival", now.AddDays(5), "Stadium", "456 Park Ave")
            });

        TicketCompositionService service = new(sender);
        SliceResult<TicketSummaryResponse> list = await service.GetMyTicketsAsync(
            userId, null, null, null, 1, 20, CancellationToken.None);

        list.Items.Should().ContainSingle();
        list.Items[0].EventTitle.Should().Be("Festival");
        list.Items[0].VenueName.Should().Be("Stadium");
    }
}

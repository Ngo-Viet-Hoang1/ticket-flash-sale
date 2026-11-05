using MediatR;
using NSubstitute;
using TicketFlashSale.API.Contracts;
using TicketFlashSale.API.Services;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Features.GetMyTickets;
using TicketFlashSale.Modules.Booking.Features.GetOrderById;
using TicketFlashSale.Modules.Booking.Features.GetTicketById;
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

        composed.Event.Should().NotBeNull();
        composed.Event!.Title.Should().Be("Concert");
        composed.Event.VenueName.Should().Be("Arena");

        // Fallback when event not found
        sender.Send(Arg.Any<GetEventsBriefByIdsQuery>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, EventBriefDto>());

        OrderDetailsResponse fallback = await service.GetOrderByIdAsync(orderId, userId, CancellationToken.None);
        fallback.Event.Should().BeNull();
    }

    [Fact]
    public async Task TicketCompositionService_ShouldEnrichTicketsListAndDetails()
    {
        ISender sender = Substitute.For<ISender>();
        Guid userId = Guid.CreateVersion7();
        Guid eventId = Guid.CreateVersion7();
        Guid ticketId = Guid.CreateVersion7();
        DateTimeOffset now = DateTimeOffset.UtcNow;

        sender.Send(Arg.Any<GetMyTicketsQuery>(), Arg.Any<CancellationToken>())
            .Returns(new SliceResult<TicketSummaryDto>(
                [new TicketSummaryDto(ticketId, eventId, "TFS-1234-5678", TicketStatus.Issued, "VIP", "A", 1, "VIP", 150m, "USD")],
                1, 20, false));

        sender.Send(Arg.Any<GetTicketByIdQuery>(), Arg.Any<CancellationToken>())
            .Returns(new TicketDetailsDto(
                ticketId, eventId, "TFS-1234-5678", TicketStatus.Issued, "VIP", "A", 1, "VIP", 150m, "USD", "v1.qr.sig"));

        sender.Send(Arg.Any<GetEventsBriefByIdsQuery>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, EventBriefDto>
            {
                [eventId] = new(eventId, "Festival", now.AddDays(5), "Stadium", "456 Park Ave")
            });

        TicketCompositionService service = new(sender);
        SliceResult<TicketSummaryResponse> list = await service.GetMyTicketsAsync(
            userId, null, null, 1, 20, CancellationToken.None);

        list.Items.Should().ContainSingle();
        list.Items[0].Event.Should().NotBeNull();
        list.Items[0].Event!.Title.Should().Be("Festival");
        list.Items[0].Event!.VenueName.Should().Be("Stadium");
        list.Items[0].RowLabel.Should().Be("A");
        list.Items[0].SeatNumber.Should().Be(1);

        TicketDetailsResponse details = await service.GetTicketByIdAsync(ticketId, userId, CancellationToken.None);
        details.Event.Should().NotBeNull();
        details.Event!.Title.Should().Be("Festival");
        details.Event.VenueAddress.Should().Be("456 Park Ave");
        details.RowLabel.Should().Be("A");
        details.SeatNumber.Should().Be(1);
        details.QrPayload.Should().Be("v1.qr.sig");
    }
}

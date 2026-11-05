using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Events.Contracts;

namespace TicketFlashSale.API.Contracts;

public sealed record TicketSummaryResponse(
    Guid TicketId,
    Guid EventId,
    string TicketCode,
    TicketStatus Status,
    string SectionName,
    string RowLabel,
    int SeatNumber,
    string TierName,
    decimal UnitPrice,
    string Currency,
    EventBriefDto? Event);

public sealed record TicketDetailsResponse(
    Guid TicketId,
    Guid EventId,
    string TicketCode,
    TicketStatus Status,
    string SectionName,
    string RowLabel,
    int SeatNumber,
    string TierName,
    decimal UnitPrice,
    string Currency,
    string QrPayload,
    EventBriefDto? Event);

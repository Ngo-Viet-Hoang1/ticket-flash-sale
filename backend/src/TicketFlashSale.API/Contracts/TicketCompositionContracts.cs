using TicketFlashSale.Modules.Booking.Contracts;

namespace TicketFlashSale.API.Contracts;

public sealed record TicketSummaryResponse(
    Guid TicketId,
    Guid OrderId,
    Guid EventId,
    string? EventTitle,
    DateTimeOffset? EventDate,
    string? VenueName,
    string TicketCode,
    TicketStatus Status,
    string SectionName,
    string SeatLabel,
    string TierName,
    decimal UnitPrice,
    string Currency,
    DateTimeOffset CreatedAt);

public sealed record TicketDetailsResponse(
    Guid TicketId,
    Guid OrderId,
    Guid EventId,
    string? EventTitle,
    DateTimeOffset? EventDate,
    string? VenueName,
    string TicketCode,
    TicketStatus Status,
    string SectionName,
    string SeatLabel,
    string TierName,
    decimal UnitPrice,
    string Currency,
    DateTimeOffset CreatedAt,
    string? VenueAddress,
    string RowLabel,
    int SeatNumber,
    string QrPayload,
    DateTimeOffset? CheckedInAt);

namespace TicketFlashSale.Modules.Events.Data.Entities;

internal enum EventStatus
{
    Draft = 0,
    Published = 1,
    OnSale = 2,
    SoldOut = 3,
    Ended = 4,
    Cancelled = 5
}

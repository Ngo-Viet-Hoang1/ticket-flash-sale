namespace TicketFlashSale.Modules.Events.Contracts;

public enum EventStatus
{
    Draft = 0,
    Published = 1,
    OnSale = 2,
    SoldOut = 3,
    Ended = 4,
    Cancelled = 5
}

public enum EventCategory
{
    Concert = 1,
    Sports = 2,
    Symphony = 3,
    Esports = 4,
    Festival = 5
}

public enum EventSeatStatus
{
    Available = 0,
    Held = 1,
    Sold = 2
}

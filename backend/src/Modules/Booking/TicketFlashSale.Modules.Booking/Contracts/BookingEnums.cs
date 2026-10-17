namespace TicketFlashSale.Modules.Booking.Contracts;

public enum EventSeatStatus
{
    Available = 0,
    Held = 1,
    Sold = 2
}

public enum SaleWindowStatus
{
    Published = 1,
    OnSale = 2,
    SoldOut = 3,
    Ended = 4,
    Cancelled = 5
}

public enum OrderStatus
{
    Pending = 0,
    Paid = 1,
    Cancelled = 2,
    Expired = 3,
    RefundRequired = 4,
    Refunded = 5
}

public enum TicketStatus
{
    Issued = 0,
    Used = 1,
    Voided = 2
}

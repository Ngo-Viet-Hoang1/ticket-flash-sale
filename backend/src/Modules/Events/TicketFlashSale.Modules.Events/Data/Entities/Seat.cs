using TicketFlashSale.Shared.Primitives;

namespace TicketFlashSale.Modules.Events.Data.Entities;

internal sealed class Seat : Entity<Guid>
{
    public Guid SectionId { get; set; }
    public string RowLabel { get; set; } = string.Empty;
    public int SeatNumber { get; set; }

    public Section Section { get; set; } = null!;
    public ICollection<EventSeat> EventSeats { get; set; } = [];

    public Seat()
    {
    }

    public Seat(Guid sectionId, string rowLabel, int seatNumber)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rowLabel);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(seatNumber);

        SectionId = sectionId;
        RowLabel = rowLabel;
        SeatNumber = seatNumber;
    }

    public string GetFullLabel() => $"{RowLabel}-{SeatNumber}";
}

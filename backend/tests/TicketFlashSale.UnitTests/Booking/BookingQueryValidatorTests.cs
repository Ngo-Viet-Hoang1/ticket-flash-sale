using FluentValidation.TestHelper;
using TicketFlashSale.Modules.Booking.Features.GetEventSectionAvailability;
using TicketFlashSale.Modules.Booking.Features.GetSectionSeatMap;

namespace TicketFlashSale.UnitTests.Booking;

public class BookingQueryValidatorTests
{
    private readonly GetEventSectionAvailabilityQueryValidator _availabilityValidator = new();
    private readonly GetSectionSeatMapQueryValidator _seatMapValidator = new();

    [Fact]
    public void AvailabilityValidator_ShouldRejectEmptyEventId()
    {
        var result = _availabilityValidator.TestValidate(new GetEventSectionAvailabilityQuery(Guid.Empty));
        result.ShouldHaveValidationErrorFor(x => x.EventId);
    }

    [Fact]
    public void SeatMapValidator_ShouldRejectEmptyIds()
    {
        var result = _seatMapValidator.TestValidate(new GetSectionSeatMapQuery(Guid.Empty, Guid.Empty));
        result.ShouldHaveValidationErrorFor(x => x.EventId);
        result.ShouldHaveValidationErrorFor(x => x.SectionId);
    }
}

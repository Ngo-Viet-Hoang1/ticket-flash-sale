using FluentValidation.TestHelper;
using TicketFlashSale.Modules.Booking.Features.CreateOrder;

namespace TicketFlashSale.UnitTests.Booking;

public class CreateOrderCommandValidatorTests
{
    private readonly CreateOrderCommandValidator _validator = new();

    [Fact]
    public void Validate_ValidCommandWithOneToFourDistinctSeats_ShouldPass()
    {
        CreateOrderCommand command = new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()]);

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_EmptyUserIdOrEventId_ShouldFail()
    {
        CreateOrderCommand command = new(Guid.Empty, Guid.Empty, [Guid.NewGuid()]);

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.UserId);
        result.ShouldHaveValidationErrorFor(x => x.EventId);
    }

    [Fact]
    public void Validate_EmptySeatList_ShouldFail()
    {
        CreateOrderCommand command = new(Guid.NewGuid(), Guid.NewGuid(), []);

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.EventSeatIds);
    }

    [Fact]
    public void Validate_MoreThanFourSeats_ShouldFail()
    {
        CreateOrderCommand command = new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()]);

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.EventSeatIds);
    }

    [Fact]
    public void Validate_SeatListContainingEmptyGuid_ShouldFail()
    {
        CreateOrderCommand command = new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            [Guid.NewGuid(), Guid.Empty]);

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.EventSeatIds);
    }

    [Fact]
    public void Validate_DuplicateSeatIds_ShouldFail()
    {
        Guid duplicateSeatId = Guid.NewGuid();
        CreateOrderCommand command = new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            [duplicateSeatId, Guid.NewGuid(), duplicateSeatId]);

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.EventSeatIds);
    }
}

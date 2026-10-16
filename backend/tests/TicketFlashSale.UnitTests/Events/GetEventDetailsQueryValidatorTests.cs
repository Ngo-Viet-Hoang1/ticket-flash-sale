using FluentValidation.TestHelper;
using TicketFlashSale.Modules.Events.Features.GetEventDetails;

namespace TicketFlashSale.UnitTests.Events;

public class GetEventDetailsQueryValidatorTests
{
    private readonly GetEventDetailsQueryValidator _validator = new();

    [Fact]
    public void Validate_WhenValidIdProvided_ShouldPassValidation()
    {
        var query = new GetEventDetailsQuery(Guid.NewGuid());

        var result = _validator.TestValidate(query);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_WhenEmptyIdProvided_ShouldHaveValidationError()
    {
        var query = new GetEventDetailsQuery(Guid.Empty);

        var result = _validator.TestValidate(query);

        result.ShouldHaveValidationErrorFor(x => x.Id)
            .WithErrorMessage("Event ID is required.");
    }
}

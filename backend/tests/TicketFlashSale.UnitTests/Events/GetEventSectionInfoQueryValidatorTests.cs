using FluentValidation.TestHelper;
using TicketFlashSale.Modules.Events.Features.GetEventSectionInfo;

namespace TicketFlashSale.UnitTests.Events;

public class GetEventSectionInfoQueryValidatorTests
{
    private readonly GetEventSectionInfoQueryValidator _validator = new();

    [Fact]
    public void Validate_WhenValidIdsProvided_ShouldPassValidation()
    {
        var query = new GetEventSectionInfoQuery(Guid.NewGuid(), Guid.NewGuid());

        var result = _validator.TestValidate(query);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_WhenEventIdIsEmpty_ShouldHaveValidationError()
    {
        var query = new GetEventSectionInfoQuery(Guid.Empty, Guid.NewGuid());

        var result = _validator.TestValidate(query);

        result.ShouldHaveValidationErrorFor(x => x.EventId)
            .WithErrorMessage("Event ID is required.");
    }

    [Fact]
    public void Validate_WhenSectionIdIsEmpty_ShouldHaveValidationError()
    {
        var query = new GetEventSectionInfoQuery(Guid.NewGuid(), Guid.Empty);

        var result = _validator.TestValidate(query);

        result.ShouldHaveValidationErrorFor(x => x.SectionId)
            .WithErrorMessage("Section ID is required.");
    }
}

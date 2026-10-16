using FluentValidation.TestHelper;
using TicketFlashSale.Modules.Events.Features.GetEvents;

namespace TicketFlashSale.UnitTests.Events;

public class GetEventsQueryValidatorTests
{
    private readonly GetEventsQueryValidator _validator = new();

    [Fact]
    public void Validate_WhenDefaultValuesProvided_ShouldPassValidation()
    {
        var query = new GetEventsQuery();

        var result = _validator.TestValidate(query);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_WhenValidFiltersProvided_ShouldPassValidation()
    {
        var query = new GetEventsQuery(
            Search: "Supernova",
            Status: "OnSale",
            Category: "Concert",
            SortBy: "date_asc",
            PageNumber: 2,
            PageSize: 50);

        var result = _validator.TestValidate(query);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-10)]
    public void Validate_WhenPageNumberIsLessThanOne_ShouldHaveValidationError(int pageNumber)
    {
        var query = new GetEventsQuery(PageNumber: pageNumber);

        var result = _validator.TestValidate(query);

        result.ShouldHaveValidationErrorFor(x => x.PageNumber)
            .WithErrorMessage("Page number must be at least 1.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(101)]
    [InlineData(500)]
    public void Validate_WhenPageSizeOutOfRange_ShouldHaveValidationError(int pageSize)
    {
        var query = new GetEventsQuery(PageSize: pageSize);

        var result = _validator.TestValidate(query);

        result.ShouldHaveValidationErrorFor(x => x.PageSize)
            .WithErrorMessage("Page size must be between 1 and 100.");
    }

    [Fact]
    public void Validate_WhenSearchExceeds100Characters_ShouldHaveValidationError()
    {
        var longSearch = new string('a', 101);
        var query = new GetEventsQuery(Search: longSearch);

        var result = _validator.TestValidate(query);

        result.ShouldHaveValidationErrorFor(x => x.Search)
            .WithErrorMessage("Search query must not exceed 100 characters.");
    }

    [Fact]
    public void Validate_WhenStatusIsDraft_ShouldHaveValidationError()
    {
        var query = new GetEventsQuery(Status: "Draft");

        var result = _validator.TestValidate(query);

        result.ShouldHaveValidationErrorFor(x => x.Status)
            .WithErrorMessage("Status must be one of: Published, OnSale, SoldOut, Ended, Cancelled.");
    }

    [Theory]
    [InlineData("draft")]
    [InlineData("DRAFT")]
    [InlineData("InvalidStatus")]
    [InlineData("Pending")]
    public void Validate_WhenStatusIsInvalidOrDraft_ShouldHaveValidationError(string status)
    {
        var query = new GetEventsQuery(Status: status);

        var result = _validator.TestValidate(query);

        result.ShouldHaveValidationErrorFor(x => x.Status)
            .WithErrorMessage("Status must be one of: Published, OnSale, SoldOut, Ended, Cancelled.");
    }

    [Theory]
    [InlineData("Published")]
    [InlineData("published")]
    [InlineData("OnSale")]
    [InlineData("onsale")]
    [InlineData("ONSALE")]
    [InlineData("SoldOut")]
    [InlineData("Ended")]
    [InlineData("Cancelled")]
    public void Validate_WhenStatusIsValidPublicStatus_ShouldPassValidation(string status)
    {
        var query = new GetEventsQuery(Status: status);

        var result = _validator.TestValidate(query);

        result.ShouldNotHaveValidationErrorFor(x => x.Status);
    }

    [Fact]
    public void Validate_WhenToDateIsEarlierThanFromDate_ShouldHaveValidationError()
    {
        var from = DateTimeOffset.UtcNow;
        var to = from.AddDays(-1);
        var query = new GetEventsQuery(FromDate: from, ToDate: to);

        var result = _validator.TestValidate(query);

        result.ShouldHaveValidationErrorFor(x => x.ToDate)
            .WithErrorMessage("ToDate must be greater than or equal to FromDate.");
    }

    [Fact]
    public void Validate_WhenToDateIsLaterOrEqualToFromDate_ShouldPassValidation()
    {
        var from = DateTimeOffset.UtcNow;
        var to = from.AddDays(7);
        var query = new GetEventsQuery(FromDate: from, ToDate: to);

        var result = _validator.TestValidate(query);

        result.ShouldNotHaveValidationErrorFor(x => x.ToDate);
    }

    [Theory]
    [InlineData("Concert")]
    [InlineData("sports")]
    [InlineData("Festival")]
    [InlineData("Symphony")]
    [InlineData("Esports")]
    public void Validate_WhenCategoryIsValid_ShouldPassValidation(string category)
    {
        var query = new GetEventsQuery(Category: category);

        var result = _validator.TestValidate(query);

        result.ShouldNotHaveValidationErrorFor(x => x.Category);
    }

    [Theory]
    [InlineData("Concerts")]
    [InlineData("InvalidCategory")]
    public void Validate_WhenCategoryIsInvalid_ShouldHaveValidationError(string category)
    {
        var query = new GetEventsQuery(Category: category);

        var result = _validator.TestValidate(query);

        result.ShouldHaveValidationErrorFor(x => x.Category)
            .WithErrorMessage("Category must be one of: Concert, Sports, Symphony, Esports, Festival.");
    }

    [Theory]
    [InlineData("featured")]
    [InlineData("date_asc")]
    [InlineData("date_desc")]
    [InlineData("DATE_ASC")]
    public void Validate_WhenSortByIsValid_ShouldPassValidation(string sortBy)
    {
        var query = new GetEventsQuery(SortBy: sortBy);

        var result = _validator.TestValidate(query);

        result.ShouldNotHaveValidationErrorFor(x => x.SortBy);
    }

    [Theory]
    [InlineData("price_asc")]
    [InlineData("name_asc")]
    [InlineData("invalid")]
    public void Validate_WhenSortByIsInvalid_ShouldHaveValidationError(string sortBy)
    {
        var query = new GetEventsQuery(SortBy: sortBy);

        var result = _validator.TestValidate(query);

        result.ShouldHaveValidationErrorFor(x => x.SortBy)
            .WithErrorMessage("SortBy must be one of: featured, date_asc, date_desc.");
    }
}

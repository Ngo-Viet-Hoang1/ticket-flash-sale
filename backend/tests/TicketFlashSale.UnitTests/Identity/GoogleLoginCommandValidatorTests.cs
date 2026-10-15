using TicketFlashSale.Modules.Identity.Features.GoogleLogin;

namespace TicketFlashSale.UnitTests.Identity;

public class GoogleLoginCommandValidatorTests
{
    private readonly GoogleLoginCommandValidator _validator = new();

    [Fact]
    public void Validate_ValidToken_ShouldPass()
    {
        var result = _validator.Validate(new GoogleLoginCommand("valid-sample-jwt-token"));

        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Validate_EmptyOrNullToken_ShouldFail(string? idToken)
    {
        var result = _validator.Validate(new GoogleLoginCommand(idToken!));

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GoogleLoginCommand.IdToken));
    }
}

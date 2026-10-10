using TicketFlashSale.Modules.Identity.Features.Login;

namespace TicketFlashSale.UnitTests.Identity;

public class LoginCommandValidatorTests
{
    private readonly LoginCommandValidator _validator = new();

    [Fact]
    public void Validate_ValidCredentials_ShouldPass()
    {
        var result = _validator.Validate(new LoginCommand("fan.starsea@tfs.vn", "Pass@12345"));

        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("", "Pass@12345", nameof(LoginCommand.Email))]
    [InlineData("not-an-email", "Pass@12345", nameof(LoginCommand.Email))]
    [InlineData("fan.starsea@tfs.vn", "", nameof(LoginCommand.Password))]
    public void Validate_InvalidLoginFields_ShouldFail(string email, string password, string expectedProperty)
    {
        var result = _validator.Validate(new LoginCommand(email, password));

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == expectedProperty);
    }

    [Fact]
    public void Validate_PasswordOver128Chars_ShouldFail()
    {
        var result = _validator.Validate(new LoginCommand("fan@tfs.vn", new string('x', 129)));

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(LoginCommand.Password));
    }
}

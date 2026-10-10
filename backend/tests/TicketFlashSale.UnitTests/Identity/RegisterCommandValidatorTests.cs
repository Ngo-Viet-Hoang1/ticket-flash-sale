using TicketFlashSale.Modules.Identity.Features.Register;

namespace TicketFlashSale.UnitTests.Identity;

public class RegisterCommandValidatorTests
{
    private readonly RegisterCommandValidator _validator = new();

    [Fact]
    public void Validate_ValidCommand_ShouldPass()
    {
        var command = new RegisterCommand("fan.starsea@tfs.vn", "Pass@12345", "Alex Mercer");

        var result = _validator.Validate(command);

        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("invalid-email")]
    [InlineData("missing-domain@")]
    public void Validate_InvalidEmail_ShouldFail(string email)
    {
        var command = new RegisterCommand(email, "Pass@12345", "Nguyen Van An");

        var result = _validator.Validate(command);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(RegisterCommand.Email));
    }

    [Fact]
    public void Validate_EmailExceeding256Chars_ShouldFail()
    {
        var longLocal = new string('a', 250);
        var command = new RegisterCommand($"{longLocal}@tfs.vn", "Pass@12345", "Nguyen Van An");

        var result = _validator.Validate(command);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(RegisterCommand.Email));
    }

    [Theory]
    [InlineData("Short1!")]
    [InlineData("lowercase1!")]
    [InlineData("UPPERCASE1!")]
    [InlineData("NoNumberHere!")]
    [InlineData("NoSpecial123")]
    public void Validate_WeakPassword_ShouldFail(string password)
    {
        var command = new RegisterCommand("user@tfs.vn", password, "Nguyen Van An");

        var result = _validator.Validate(command);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(RegisterCommand.Password));
    }

    [Fact]
    public void Validate_PasswordExceeding128Chars_ShouldFail()
    {
        var oversized = "Aa1!" + new string('x', 125);
        var command = new RegisterCommand("user@tfs.vn", oversized, "Nguyen Van An");

        var result = _validator.Validate(command);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(RegisterCommand.Password));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("A")]
    public void Validate_ShortOrEmptyFullName_ShouldFail(string fullName)
    {
        var command = new RegisterCommand("user@tfs.vn", "Pass@12345", fullName);

        var result = _validator.Validate(command);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(RegisterCommand.FullName));
    }

    [Fact]
    public void Validate_FullNameExceeding150Chars_ShouldFail()
    {
        var command = new RegisterCommand("user@tfs.vn", "Pass@12345", new string('A', 151));

        var result = _validator.Validate(command);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(RegisterCommand.FullName));
    }
}

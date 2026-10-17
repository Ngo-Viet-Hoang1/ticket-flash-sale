using Microsoft.Extensions.Logging.Abstractions;
using TicketFlashSale.Modules.Identity.Options;
using TicketFlashSale.Modules.Identity.Services;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.UnitTests.Identity;

public class GoogleTokenValidatorTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ValidateAsync_WhenClientIdMissing_ShouldThrowServiceUnavailableException(string clientId)
    {
        GoogleTokenValidator validator = new(
            Microsoft.Extensions.Options.Options.Create(new GoogleAuthOptions { ClientId = clientId }),
            NullLogger<GoogleTokenValidator>.Instance);

        var act = () => validator.ValidateAsync("any-token", CancellationToken.None);

        var ex = await act.Should().ThrowAsync<ServiceUnavailableException>();
        ex.Which.Code.Should().Be("Auth.GoogleNotConfigured");
    }
}

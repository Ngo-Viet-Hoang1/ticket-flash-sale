using Microsoft.IdentityModel.JsonWebTokens;
using TicketFlashSale.Modules.Identity.Data.Entities;
using TicketFlashSale.Modules.Identity.Options;
using TicketFlashSale.Modules.Identity.Services;

namespace TicketFlashSale.UnitTests.Identity;

public class JwtTokenServiceTests
{
    private static JwtOptions CreateOptions() => new()
    {
        SecretKey = "unit-test-super-secret-signing-key-at-least-32-bytes!",
        Issuer = "TicketFlashSale.UnitTests",
        Audience = "TicketFlashSale.UnitTests.Client",
        AccessTokenExpirationMinutes = 15,
        RefreshTokenExpirationDays = 7
    };

    [Fact]
    public void GenerateAccessToken_ShouldContainExpectedClaimsAndExpiry()
    {
        var now = new DateTimeOffset(2026, 11, 12, 12, 0, 0, TimeSpan.Zero);
        var timeProvider = new FakeTimeProvider(now);
        var service = new JwtTokenService(
            Microsoft.Extensions.Options.Options.Create(CreateOptions()),
            timeProvider);

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            Email = "fan@tfs.vn",
            UserName = "fan@tfs.vn",
            FullName = "Nguyen Van Fan",
            CreatedAt = now
        };

        var (token, expiresInSeconds) = service.GenerateAccessToken(user, "USER");

        expiresInSeconds.Should().Be(900);

        var handler = new JsonWebTokenHandler();
        var jwt = handler.ReadJsonWebToken(token);

        jwt.Issuer.Should().Be("TicketFlashSale.UnitTests");
        jwt.Audiences.Should().ContainSingle("TicketFlashSale.UnitTests.Client");
        jwt.ValidTo.Should().Be(now.AddMinutes(15).UtcDateTime);
        jwt.Subject.Should().Be(user.Id.ToString());
        jwt.GetClaim(JwtRegisteredClaimNames.Email).Value.Should().Be("fan@tfs.vn");
        jwt.GetClaim(JwtRegisteredClaimNames.Name).Value.Should().Be("Nguyen Van Fan");
        jwt.GetClaim("role").Value.Should().Be("USER");
        jwt.Id.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void GenerateAccessToken_TwoCalls_ShouldGenerateUniqueJti()
    {
        var service = new JwtTokenService(
            Microsoft.Extensions.Options.Options.Create(CreateOptions()),
            new FakeTimeProvider());

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            Email = "admin@tfs.vn",
            FullName = "Admin"
        };

        var (token1, _) = service.GenerateAccessToken(user, "ADMIN");
        var (token2, _) = service.GenerateAccessToken(user, "ADMIN");

        var handler = new JsonWebTokenHandler();
        handler.ReadJsonWebToken(token1).Id.Should().NotBe(handler.ReadJsonWebToken(token2).Id);
    }

    [Fact]
    public void HashRefreshToken_ShouldProduceDeterministic64CharLowercaseSha256Hex()
    {
        var service = new JwtTokenService(
            Microsoft.Extensions.Options.Options.Create(CreateOptions()),
            new FakeTimeProvider());

        var raw1 = service.GenerateRefreshTokenRaw();
        var raw2 = service.GenerateRefreshTokenRaw();

        raw1.Should().NotBe(raw2);
        var hash1 = service.HashRefreshToken(raw1);
        var hash2 = service.HashRefreshToken(raw1);

        hash1.Should().Be(hash2);
        hash1.Should().MatchRegex("^[0-9a-f]{64}$");
    }

    [Fact]
    public void GetRefreshTokenExpiresAt_ShouldUseConfiguredDays()
    {
        var now = new DateTimeOffset(2026, 11, 12, 12, 0, 0, TimeSpan.Zero);
        var service = new JwtTokenService(
            Microsoft.Extensions.Options.Options.Create(CreateOptions()),
            new FakeTimeProvider(now));

        service.GetRefreshTokenExpiresAt().Should().Be(now.AddDays(7));
    }
}

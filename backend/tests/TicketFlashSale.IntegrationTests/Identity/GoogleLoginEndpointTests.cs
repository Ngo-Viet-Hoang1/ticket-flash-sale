using System.Net;
using System.Net.Http.Json;
using TicketFlashSale.Modules.Identity.Contracts;

namespace TicketFlashSale.IntegrationTests.Identity;

public sealed class GoogleLoginEndpointTests(IdentityWebAppFactory factory)
    : IClassFixture<IdentityWebAppFactory>
{
    [Fact]
    public async Task GoogleLogin_NewUser_ShouldCreateUser_AssignRole_AndSetCookie()
    {
        using var client = factory.CreateHttpsClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/google", new
        {
            idToken = TestGoogleTokenValidator.ValidTokenNewUser
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var authResponse = await response.Content.ReadFromJsonAsync<AuthResponseDto>(AuthTestHelper.JsonOptions);

        authResponse.Should().NotBeNull();
        authResponse!.AccessToken.Should().NotBeNullOrWhiteSpace();
        authResponse.ExpiresIn.Should().Be(900);
        authResponse.User.Email.Should().Be("google.newuser@tfs.vn");
        authResponse.User.FullName.Should().Be("Google New User");
        authResponse.User.Role.Should().Be("USER");

        var (cookieValue, rawHeader) = AuthTestHelper.ExtractRefreshCookie(response);
        cookieValue.Should().NotBeNullOrWhiteSpace();
        rawHeader.Should().Contain("httponly", Exactly.Once());
        rawHeader.Should().Contain("samesite=lax");

        // Verify token can access protected endpoint /api/v1/auth/me
        var meResponse = await AuthTestHelper.GetWithBearerAsync(client, "/api/v1/auth/me", authResponse.AccessToken);
        meResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var meDto = await meResponse.Content.ReadFromJsonAsync<AuthUserDto>(AuthTestHelper.JsonOptions);
        meDto.Should().NotBeNull();
        meDto!.Id.Should().Be(authResponse.User.Id);

        // Subsequent login with same Google token (already linked) succeeds
        var secondResponse = await client.PostAsJsonAsync("/api/v1/auth/google", new
        {
            idToken = TestGoogleTokenValidator.ValidTokenNewUser
        });
        secondResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var secondAuth = await secondResponse.Content.ReadFromJsonAsync<AuthResponseDto>(AuthTestHelper.JsonOptions);
        secondAuth!.User.Id.Should().Be(authResponse.User.Id);
    }

    [Fact]
    public async Task GoogleLogin_ExistingUser_ShouldLinkGoogleAccount_AndPreserveRole()
    {
        using var client = factory.CreateHttpsClient();

        // Seed existing user registered via email/password with ORGANIZER role
        var existingEmail = "existing.user@tfs.vn";
        await factory.SeedUserAsync(existingEmail, "Pass@12345", "Existing Organizer", "ORGANIZER");

        var response = await client.PostAsJsonAsync("/api/v1/auth/google", new
        {
            idToken = TestGoogleTokenValidator.ValidTokenExistingUser
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var authResponse = await response.Content.ReadFromJsonAsync<AuthResponseDto>(AuthTestHelper.JsonOptions);

        authResponse.Should().NotBeNull();
        authResponse!.User.Email.Should().Be(existingEmail);
        authResponse.User.Role.Should().Be("ORGANIZER");
    }

    [Fact]
    public async Task GoogleLogin_UnverifiedEmail_ShouldReturn401Unauthorized()
    {
        using var client = factory.CreateHttpsClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/google", new
        {
            idToken = TestGoogleTokenValidator.UnverifiedEmailToken
        });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await AuthTestHelper.ReadProblemCodeAsync(response)).Should().Be("Auth.GoogleUnverifiedEmail");
    }

    [Fact]
    public async Task GoogleLogin_SuspendedUser_ShouldReturn403Forbidden()
    {
        using var client = factory.CreateHttpsClient();

        // Seed user as suspended
        var suspendedEmail = "suspended.google@tfs.vn";
        await factory.SeedUserAsync(suspendedEmail, "Pass@12345", "Suspended User", "USER", isSuspended: true);

        var response = await client.PostAsJsonAsync("/api/v1/auth/google", new
        {
            idToken = TestGoogleTokenValidator.SuspendedUserToken
        });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await AuthTestHelper.ReadProblemCodeAsync(response)).Should().Be("Auth.AccountSuspended");
    }

    [Fact]
    public async Task GoogleLogin_InvalidToken_ShouldReturn401Unauthorized()
    {
        using var client = factory.CreateHttpsClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/google", new
        {
            idToken = TestGoogleTokenValidator.InvalidToken
        });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await AuthTestHelper.ReadProblemCodeAsync(response)).Should().Be("Auth.InvalidCredentials");
    }

    [Fact]
    public async Task GoogleLogin_EmptyToken_ShouldReturn400BadRequest()
    {
        using var client = factory.CreateHttpsClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/google", new
        {
            idToken = ""
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}

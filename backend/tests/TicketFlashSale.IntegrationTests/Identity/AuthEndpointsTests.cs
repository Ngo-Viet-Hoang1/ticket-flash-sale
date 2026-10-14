using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using TicketFlashSale.Modules.Identity.Contracts;

namespace TicketFlashSale.IntegrationTests.Identity;

public sealed class AuthEndpointsTests(IdentityWebAppFactory factory)
    : IClassFixture<IdentityWebAppFactory>
{
    private const string ValidPassword = "Pass@12345";

    [Fact]
    public async Task Register_ValidRequest_ShouldReturn201WithUserRole()
    {
        using var client = factory.CreateHttpsClient();
        var email = $"user.{Guid.NewGuid():N}@tfs.vn";

        var response = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email,
            password = ValidPassword,
            fullName = "  Nguyen Van Fan  "
        });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var dto = await response.Content.ReadFromJsonAsync<AuthUserDto>(AuthTestHelper.JsonOptions);
        dto.Should().NotBeNull();
        dto!.Email.Should().Be(email);
        dto.FullName.Should().Be("Nguyen Van Fan");
        dto.Role.Should().Be("USER");
    }

    [Fact]
    public async Task Register_DuplicateEmail_ShouldReturn409ConflictProblemDetails()
    {
        using var client = factory.CreateHttpsClient();
        var email = $"dup.{Guid.NewGuid():N}@tfs.vn";

        var first = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email,
            password = ValidPassword,
            fullName = "First User"
        });
        first.StatusCode.Should().Be(HttpStatusCode.Created);

        var second = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = email.ToUpperInvariant(),
            password = ValidPassword,
            fullName = "Second User"
        });

        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await AuthTestHelper.ReadProblemCodeAsync(second)).Should().Be("User.DuplicateEmail");
    }

    [Fact]
    public async Task Register_WeakPassword_ShouldReturn400ValidationProblemDetails()
    {
        using var client = factory.CreateHttpsClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = $"weak.{Guid.NewGuid():N}@tfs.vn",
            password = "weak",
            fullName = "Weak Password User"
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(AuthTestHelper.JsonOptions);
        problem.Should().NotBeNull();
        problem!.Errors.Keys.Should().Contain(k => k.Equals("Password", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Login_PublicUser_ShouldIssueJwtAndHttpOnlyCookie_AndMeEndpointRequiresBearer()
    {
        using var client = factory.CreateHttpsClient();
        var email = $"me.{Guid.NewGuid():N}@tfs.vn";
        await factory.SeedUserAsync(email, ValidPassword, "Authenticated Fan", "USER");

        var unauthMe = await client.GetAsync("/api/v1/auth/me");
        unauthMe.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var loginResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email,
            password = ValidPassword
        });

        loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth = await loginResponse.Content.ReadFromJsonAsync<AuthResponseDto>(AuthTestHelper.JsonOptions);
        auth.Should().NotBeNull();
        auth!.AccessToken.Should().NotBeNullOrWhiteSpace();
        auth.ExpiresIn.Should().Be(900);
        auth.User.Role.Should().Be("USER");

        var (refreshToken, rawCookieHeader) = AuthTestHelper.ExtractRefreshCookie(loginResponse);
        refreshToken.Should().NotBeNullOrWhiteSpace();
        rawCookieHeader.ToLowerInvariant().Should().Contain("httponly");
        rawCookieHeader.ToLowerInvariant().Should().Contain("secure");
        rawCookieHeader.ToLowerInvariant().Should().Contain("samesite=lax");
        rawCookieHeader.Should().Contain("path=/api/v1/auth");

        var meResponse = await AuthTestHelper.GetWithBearerAsync(client, "/api/v1/auth/me", auth.AccessToken);
        var meBody = await meResponse.Content.ReadAsStringAsync();
        var wwwAuth = string.Join(", ", meResponse.Headers.WwwAuthenticate.Select(v => v.ToString()));
        meResponse.StatusCode.Should().Be(HttpStatusCode.OK, $"WWW-Authenticate=[{wwwAuth}], Body=[{meBody}]");
        var me = await meResponse.Content.ReadFromJsonAsync<AuthUserDto>(AuthTestHelper.JsonOptions);
        me.Should().NotBeNull();
        me!.Email.Should().Be(email);
        me.Role.Should().Be("USER");
    }

    [Fact]
    public async Task Login_CrossPortalSeparation_ShouldRejectAdminOnPublicAndNonAdminOnAdminPortal()
    {
        using var client = factory.CreateHttpsClient();
        var adminEmail = $"admin.{Guid.NewGuid():N}@tfs.vn";
        var organizerEmail = $"org.{Guid.NewGuid():N}@tfs.vn";
        var userEmail = $"user.{Guid.NewGuid():N}@tfs.vn";

        await factory.SeedUserAsync(adminEmail, ValidPassword, "System Admin", "ADMIN");
        await factory.SeedUserAsync(organizerEmail, ValidPassword, "Event Organizer", "ORGANIZER");
        await factory.SeedUserAsync(userEmail, ValidPassword, "Regular Fan", "USER");

        // Admin cannot log in on public /login -> uniform 401
        var adminOnPublic = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = adminEmail,
            password = ValidPassword
        });
        adminOnPublic.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await AuthTestHelper.ReadProblemCodeAsync(adminOnPublic)).Should().Be("Auth.InvalidCredentials");

        // Regular USER & ORGANIZER cannot log in on /admin/login -> uniform 401
        var userOnAdmin = await client.PostAsJsonAsync("/api/v1/auth/admin/login", new
        {
            email = userEmail,
            password = ValidPassword
        });
        userOnAdmin.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var orgOnAdmin = await client.PostAsJsonAsync("/api/v1/auth/admin/login", new
        {
            email = organizerEmail,
            password = ValidPassword
        });
        orgOnAdmin.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Correct portals succeed
        var adminOnAdmin = await client.PostAsJsonAsync("/api/v1/auth/admin/login", new
        {
            email = adminEmail,
            password = ValidPassword
        });
        adminOnAdmin.StatusCode.Should().Be(HttpStatusCode.OK);
        var adminAuth = await adminOnAdmin.Content.ReadFromJsonAsync<AuthResponseDto>(AuthTestHelper.JsonOptions);
        adminAuth!.User.Role.Should().Be("ADMIN");

        var orgOnPublic = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = organizerEmail,
            password = ValidPassword
        });
        orgOnPublic.StatusCode.Should().Be(HttpStatusCode.OK);
        var orgAuth = await orgOnPublic.Content.ReadFromJsonAsync<AuthResponseDto>(AuthTestHelper.JsonOptions);
        orgAuth!.User.Role.Should().Be("ORGANIZER");
    }

    [Fact]
    public async Task Login_FiveFailedAttempts_ShouldLockOutAccountAndReturn403EvenWithValidPassword()
    {
        using var client = factory.CreateHttpsClient();
        var email = $"lockout.{Guid.NewGuid():N}@tfs.vn";
        await factory.SeedUserAsync(email, ValidPassword, "Lockout Fan", "USER");

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            var badAttempt = await client.PostAsJsonAsync("/api/v1/auth/login", new
            {
                email,
                password = "WrongPassword@99"
            });
            badAttempt.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        var fifthAttempt = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email,
            password = "WrongPassword@99"
        });
        fifthAttempt.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await AuthTestHelper.ReadProblemCodeAsync(fifthAttempt)).Should().Be("Auth.AccountLocked");

        var lockedValidAttempt = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email,
            password = ValidPassword
        });
        lockedValidAttempt.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await AuthTestHelper.ReadProblemCodeAsync(lockedValidAttempt)).Should().Be("Auth.AccountLocked");
    }

    [Fact]
    public async Task Login_SuspendedUser_ShouldReturn403AccountSuspended()
    {
        using var client = factory.CreateHttpsClient();
        var email = $"suspended.{Guid.NewGuid():N}@tfs.vn";
        await factory.SeedUserAsync(email, ValidPassword, "Suspended User", "USER", isSuspended: true);

        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email,
            password = ValidPassword
        });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await AuthTestHelper.ReadProblemCodeAsync(response)).Should().Be("Auth.AccountSuspended");
    }

    [Fact]
    public async Task Refresh_ReusedRevokedToken_ShouldRevokeEntireFamilyAndRejectDescendants()
    {
        using HttpClient client = factory.CreateHttpsClient();
        string email = $"rotate.{Guid.CreateVersion7():N}@tfs.vn";
        await factory.SeedUserAsync(email, ValidPassword, "Rotation User", "USER");

        HttpResponseMessage loginResp = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email,
            password = ValidPassword
        });
        loginResp.StatusCode.Should().Be(HttpStatusCode.OK);
        (string tokenR1, _) = AuthTestHelper.ExtractRefreshCookie(loginResp);

        // Rotate R1 -> R2
        using HttpRequestMessage refresh1Req = AuthTestHelper.CreateCookiePostRequest("/api/v1/auth/refresh", tokenR1);
        HttpResponseMessage refresh1Resp = await client.SendAsync(refresh1Req);
        refresh1Resp.StatusCode.Should().Be(HttpStatusCode.OK);
        (string tokenR2, _) = AuthTestHelper.ExtractRefreshCookie(refresh1Resp);
        tokenR2.Should().NotBe(tokenR1);

        // Rotate R2 -> R3
        using HttpRequestMessage refresh2Req = AuthTestHelper.CreateCookiePostRequest("/api/v1/auth/refresh", tokenR2);
        HttpResponseMessage refresh2Resp = await client.SendAsync(refresh2Req);
        refresh2Resp.StatusCode.Should().Be(HttpStatusCode.OK);
        (string tokenR3, _) = AuthTestHelper.ExtractRefreshCookie(refresh2Resp);

        // Replay of revoked R1 immediately detects reuse and revokes the entire session family
        using HttpRequestMessage theftReplayReq = AuthTestHelper.CreateCookiePostRequest("/api/v1/auth/refresh", tokenR1);
        HttpResponseMessage theftReplayResp = await client.SendAsync(theftReplayReq);
        theftReplayResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await AuthTestHelper.ReadProblemCodeAsync(theftReplayResp)).Should().Be("Auth.RefreshTokenReused");

        // R3 in the compromised family is also immediately dead
        using HttpRequestMessage victimR3Req = AuthTestHelper.CreateCookiePostRequest("/api/v1/auth/refresh", tokenR3);
        HttpResponseMessage victimR3Resp = await client.SendAsync(victimR3Req);
        victimR3Resp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_ConcurrentDuplicates_ShouldNeverReturn500AndAtMostOneSucceeds()
    {
        using HttpClient client = factory.CreateHttpsClient();
        string email = $"race.{Guid.CreateVersion7():N}@tfs.vn";
        await factory.SeedUserAsync(email, ValidPassword, "Race User", "USER");

        HttpResponseMessage loginResp = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email,
            password = ValidPassword
        });
        (string tokenR1, _) = AuthTestHelper.ExtractRefreshCookie(loginResp);

        Task<HttpResponseMessage>[] tasks = Enumerable.Range(0, 5)
            .Select(_ =>
            {
                HttpRequestMessage req = AuthTestHelper.CreateCookiePostRequest("/api/v1/auth/refresh", tokenR1);
                return client.SendAsync(req);
            })
            .ToArray();

        HttpResponseMessage[] responses = await Task.WhenAll(tasks);

        int okCount = responses.Count(r => r.StatusCode == HttpStatusCode.OK);
        int unauthorizedCount = responses.Count(r => r.StatusCode == HttpStatusCode.Unauthorized);

        okCount.Should().BeLessThanOrEqualTo(1);
        (okCount + unauthorizedCount).Should().Be(responses.Length);
    }

    [Fact]
    public async Task Refresh_MissingMalformedOrExpiredCookie_ShouldReturn401()
    {
        using HttpClient client = factory.CreateHttpsClient();

        // Missing cookie
        using HttpRequestMessage missingReq = new(HttpMethod.Post, "/api/v1/auth/refresh");
        missingReq.Headers.Add("Origin", "http://localhost:3000");
        HttpResponseMessage missingResp = await client.SendAsync(missingReq);
        missingResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Garbage cookie
        using HttpRequestMessage malformedReq = AuthTestHelper.CreateCookiePostRequest(
            "/api/v1/auth/refresh",
            "not-a-valid-refresh-token");
        HttpResponseMessage malformedResp = await client.SendAsync(malformedReq);
        malformedResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Expired token after 8 days
        string email = $"expired.{Guid.CreateVersion7():N}@tfs.vn";
        await factory.SeedUserAsync(email, ValidPassword, "Expired User", "USER");
        HttpResponseMessage loginResp = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email,
            password = ValidPassword
        });
        (string refreshToken, _) = AuthTestHelper.ExtractRefreshCookie(loginResp);

        factory.Clock.Advance(TimeSpan.FromDays(8));

        using HttpRequestMessage expiredReq = AuthTestHelper.CreateCookiePostRequest("/api/v1/auth/refresh", refreshToken);
        HttpResponseMessage expiredResp = await client.SendAsync(expiredReq);
        expiredResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetMe_TamperedOrExpiredJwt_ShouldReturn401()
    {
        using HttpClient client = factory.CreateHttpsClient();
        string email = $"jwt.{Guid.CreateVersion7():N}@tfs.vn";
        await factory.SeedUserAsync(email, ValidPassword, "JWT Fan", "USER");

        HttpResponseMessage loginResp = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email,
            password = ValidPassword
        });
        AuthResponseDto auth = (await loginResp.Content.ReadFromJsonAsync<AuthResponseDto>(AuthTestHelper.JsonOptions))!;

        // Tamper final signature character
        string tamperedJwt = auth.AccessToken[..^1] + (auth.AccessToken[^1] == 'A' ? 'B' : 'A');
        HttpResponseMessage tamperedResp = await AuthTestHelper.GetWithBearerAsync(client, "/api/v1/auth/me", tamperedJwt);
        tamperedResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Advance beyond 15-minute access token lifetime
        factory.Clock.Advance(TimeSpan.FromMinutes(16));
        HttpResponseMessage expiredResp = await AuthTestHelper.GetWithBearerAsync(client, "/api/v1/auth/me", auth.AccessToken);
        expiredResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetMe_And_Refresh_UserSuspendedMidSession_ShouldReturn403AndRevokeFamily()
    {
        using HttpClient client = factory.CreateHttpsClient();
        string email = $"midsuspend.{Guid.CreateVersion7():N}@tfs.vn";
        await factory.SeedUserAsync(email, ValidPassword, "Mid Suspend Fan", "USER");

        HttpResponseMessage loginResp = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email,
            password = ValidPassword
        });
        AuthResponseDto auth = (await loginResp.Content.ReadFromJsonAsync<AuthResponseDto>(AuthTestHelper.JsonOptions))!;
        (string refreshToken, _) = AuthTestHelper.ExtractRefreshCookie(loginResp);

        await factory.SuspendUserAsync(email);

        HttpResponseMessage meResp = await AuthTestHelper.GetWithBearerAsync(client, "/api/v1/auth/me", auth.AccessToken);
        meResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await AuthTestHelper.ReadProblemCodeAsync(meResp)).Should().Be("Auth.AccountSuspended");

        using HttpRequestMessage refreshReq = AuthTestHelper.CreateCookiePostRequest("/api/v1/auth/refresh", refreshToken);
        HttpResponseMessage refreshResp = await client.SendAsync(refreshReq);
        refreshResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await AuthTestHelper.ReadProblemCodeAsync(refreshResp)).Should().Be("Auth.AccountSuspended");
    }

    [Fact]
    public async Task Login_AfterLockoutExpires_ShouldSucceed()
    {
        using HttpClient client = factory.CreateHttpsClient();
        string email = $"unlock.{Guid.CreateVersion7():N}@tfs.vn";
        await factory.SeedUserAsync(email, ValidPassword, "Unlock User", "USER");

        for (int attempt = 1; attempt <= 5; attempt++)
        {
            await client.PostAsJsonAsync("/api/v1/auth/login", new
            {
                email,
                password = "WrongPassword@99"
            });
        }

        // Simulate lockout window expiration via Identity store
        await factory.ExpireLockoutAsync(email);

        HttpResponseMessage recoveredResp = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email,
            password = ValidPassword
        });
        recoveredResp.StatusCode.Should().Be(HttpStatusCode.OK);
        (await factory.GetAccessFailedCountAsync(email)).Should().Be(0);
    }

    [Fact]
    public async Task Register_MixedCaseWhitespaceAndExtraRole_ShouldNormalizeAndReturnCamelCaseErrorsWhenInvalid()
    {
        using HttpClient client = factory.CreateHttpsClient();
        string email = $"CleanUser.{Guid.CreateVersion7():N}@TFS.VN";

        HttpResponseMessage validResp = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = $"  {email}  ",
            password = ValidPassword,
            fullName = "  Le Thi B  ",
            role = "ADMIN"
        });
        validResp.StatusCode.Should().Be(HttpStatusCode.Created);
        AuthUserDto created = (await validResp.Content.ReadFromJsonAsync<AuthUserDto>(AuthTestHelper.JsonOptions))!;
        created.Email.Should().Be(email.ToLowerInvariant());
        created.FullName.Should().Be("Le Thi B");
        created.Role.Should().Be("USER");
        created.Id.Version.Should().Be(7);

        HttpResponseMessage invalidResp = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = "bad",
            password = "123",
            fullName = "A"
        });
        invalidResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        ValidationProblemDetails problem = (await invalidResp.Content.ReadFromJsonAsync<ValidationProblemDetails>(AuthTestHelper.JsonOptions))!;
        problem.Errors.Keys.Should().Contain(["email", "password", "fullName"]);
    }

    [Fact]
    public async Task Refresh_UntrustedOrigin_ShouldReturn403CsrfRejected()
    {
        using var client = factory.CreateHttpsClient();
        using var request = AuthTestHelper.CreateCookiePostRequest(
            "/api/v1/auth/refresh",
            "dummy-token",
            origin: "https://evil.attacker.example");

        var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await AuthTestHelper.ReadProblemCodeAsync(response)).Should().Be("Auth.CsrfOriginRejected");
    }

    [Fact]
    public async Task Logout_ValidCookie_ShouldReturn204ClearCookieAndRevokeToken()
    {
        using var client = factory.CreateHttpsClient();
        var email = $"logout.{Guid.NewGuid():N}@tfs.vn";
        await factory.SeedUserAsync(email, ValidPassword, "Logout Fan", "USER");

        var loginResp = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email,
            password = ValidPassword
        });
        var (refreshToken, _) = AuthTestHelper.ExtractRefreshCookie(loginResp);

        using var logoutReq = AuthTestHelper.CreateCookiePostRequest("/api/v1/auth/logout", refreshToken);
        var logoutResp = await client.SendAsync(logoutReq);
        logoutResp.StatusCode.Should().Be(HttpStatusCode.NoContent);

        logoutResp.Headers.TryGetValues("Set-Cookie", out var clearCookies).Should().BeTrue();
        clearCookies!.Should().Contain(c => c.StartsWith("tfs_refresh_token=;", StringComparison.Ordinal));

        using var postLogoutRefreshReq = AuthTestHelper.CreateCookiePostRequest("/api/v1/auth/refresh", refreshToken);
        var postLogoutRefreshResp = await client.SendAsync(postLogoutRefreshReq);
        postLogoutRefreshResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}

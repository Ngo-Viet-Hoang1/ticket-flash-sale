using System.Globalization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.PostgreSql;
using TicketFlashSale.Modules.Identity;
using TicketFlashSale.Modules.Identity.Data.Entities;
using TicketFlashSale.Modules.Identity.Features.Common;
using TicketFlashSale.Modules.Identity.Services;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.IntegrationTests.Identity;

public class IdentityWebAppFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly MutableTimeProvider _timeProvider = new();

    protected virtual int AuthPermitLimit => 200;

    internal MutableTimeProvider Clock => _timeProvider;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("IntegrationTesting");
        builder.UseSetting("ConnectionStrings:Database", _postgres.GetConnectionString());
        builder.UseSetting("Jwt:SecretKey", "integration-test-super-secret-signing-key-at-least-32-bytes!");
        builder.UseSetting("Jwt:Issuer", "TicketFlashSale.IntegrationTests");
        builder.UseSetting("Jwt:Audience", "TicketFlashSale.IntegrationTests.Client");
        builder.UseSetting("Jwt:AccessTokenExpirationMinutes", "15");
        builder.UseSetting("Jwt:RefreshTokenExpirationDays", "7");
        builder.UseSetting("Cors:AllowedOrigins:0", "http://localhost:3000");
        builder.UseSetting("RateLimiting:AuthPermitLimit", AuthPermitLimit.ToString(CultureInfo.InvariantCulture));
        builder.UseSetting("RateLimiting:AuthWindowSeconds", "60");
        builder.UseSetting("RateLimiting:AuthSegmentsPerWindow", "4");
        builder.UseSetting("Booking:TicketSigningKey", "integration-test-ticket-qr-signing-key-at-least-32-bytes!");
        builder.UseSetting("Booking:ExpirationScanner:Enabled", "false");
        builder.UseSetting("Payments:Provider", "MockPay");
        builder.UseSetting("Payments:WebhookSecret", "integration-test-payments-webhook-secret-at-least-32-bytes!");
        builder.UseSetting("Payments:EnableMockSimulation", "false");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(_timeProvider);

            services.RemoveAll<IGoogleTokenValidator>();
            services.AddSingleton<IGoogleTokenValidator, TestGoogleTokenValidator>();
        });
    }

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await Services.MigrateIdentitySchemaAsync();
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    public HttpClient CreateHttpsClient() =>
        CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false
        });

    public async Task<Guid> SeedUserAsync(
        string email,
        string password,
        string fullName,
        string role,
        bool isSuspended = false)
    {
        await using AsyncServiceScope scope = Services.CreateAsyncScope();
        UserManager<ApplicationUser> userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        string normalizedEmail = email.Trim().ToLowerInvariant();
        ApplicationUser? existing = await userManager.FindByEmailAsync(normalizedEmail);
        if (existing is not null)
        {
            return existing.Id;
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        ApplicationUser user = new()
        {
            Id = Guid.CreateVersion7(now),
            UserName = normalizedEmail,
            Email = normalizedEmail,
            EmailConfirmed = true,
            FullName = fullName,
            IsSuspended = isSuspended,
            LockoutEnabled = true,
            CreatedAt = now
        };

        IdentityResult createResult = await userManager.CreateAsync(user, password);
        createResult.Succeeded.Should().BeTrue(
            string.Join(", ", createResult.Errors.Select(e => e.Description)));

        IdentityResult roleResult = await userManager.AddToRoleAsync(user, role);
        roleResult.Succeeded.Should().BeTrue(
            string.Join(", ", roleResult.Errors.Select(e => e.Description)));

        return user.Id;
    }

    public async Task SuspendUserAsync(string email)
    {
        await using AsyncServiceScope scope = Services.CreateAsyncScope();
        UserManager<ApplicationUser> userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        ApplicationUser? user = await userManager.FindByEmailAsync(email.Trim().ToLowerInvariant());
        user.Should().NotBeNull();
        user!.IsSuspended = true;
        IdentityResult updateResult = await userManager.UpdateAsync(user);
        updateResult.Succeeded.Should().BeTrue();
    }

    public async Task ExpireLockoutAsync(string email)
    {
        await using AsyncServiceScope scope = Services.CreateAsyncScope();
        UserManager<ApplicationUser> userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        ApplicationUser? user = await userManager.FindByEmailAsync(email.Trim().ToLowerInvariant());
        user.Should().NotBeNull();
        IdentityResult result = await userManager.SetLockoutEndDateAsync(user!, DateTimeOffset.UtcNow.AddSeconds(-1));
        result.Succeeded.Should().BeTrue();
    }

    public async Task<int> GetAccessFailedCountAsync(string email)
    {
        await using AsyncServiceScope scope = Services.CreateAsyncScope();
        UserManager<ApplicationUser> userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        ApplicationUser? user = await userManager.FindByEmailAsync(email.Trim().ToLowerInvariant());
        user.Should().NotBeNull();
        return user!.AccessFailedCount;
    }
}

public sealed class AuthRateLimitWebAppFactory : IdentityWebAppFactory
{
    protected override int AuthPermitLimit => 3;
}

internal sealed class TestGoogleTokenValidator : IGoogleTokenValidator
{
    public const string ValidTokenNewUser = "test-token-new-user";
    public const string ValidTokenExistingUser = "test-token-existing-user";
    public const string UnverifiedEmailToken = "test-token-unverified-email";
    public const string SuspendedUserToken = "test-token-suspended-user";
    public const string InvalidToken = "test-token-invalid";

    public Task<GoogleUserPayload> ValidateAsync(string idToken, CancellationToken ct = default)
    {
        return idToken switch
        {
            ValidTokenNewUser => Task.FromResult(new GoogleUserPayload(
                Subject: "google-sub-new-user-001",
                Email: "google.newuser@tfs.vn",
                EmailVerified: true,
                Name: "Google New User")),

            ValidTokenExistingUser => Task.FromResult(new GoogleUserPayload(
                Subject: "google-sub-existing-user-002",
                Email: "existing.user@tfs.vn",
                EmailVerified: true,
                Name: "Google Existing User")),

            UnverifiedEmailToken => Task.FromResult(new GoogleUserPayload(
                Subject: "google-sub-unverified-003",
                Email: "unverified@tfs.vn",
                EmailVerified: false,
                Name: "Google Unverified User")),

            SuspendedUserToken => Task.FromResult(new GoogleUserPayload(
                Subject: "google-sub-suspended-004",
                Email: "suspended.google@tfs.vn",
                EmailVerified: true,
                Name: "Google Suspended User")),

            _ => throw new UnauthorizedException(
                IdentityErrorCodes.InvalidCredentials,
                "Google ID token is invalid, expired, or was not issued for this application.")
        };
    }
}

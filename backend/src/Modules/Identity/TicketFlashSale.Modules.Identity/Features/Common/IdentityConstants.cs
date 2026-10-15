using FluentValidation;

namespace TicketFlashSale.Modules.Identity.Features.Common;

internal static class IdentityRoles
{
    public const string User = "USER";
    public const string Organizer = "ORGANIZER";
    public const string Admin = "ADMIN";

    public static readonly string[] All = [User, Organizer, Admin];
    public static readonly string[] PublicPortalRoles = [User, Organizer];
    public static readonly string[] AdminPortalRoles = [Admin];
}

internal static class IdentityProviders
{
    public const string Google = "Google";
}

internal static class IdentityErrorCodes
{
    public const string DuplicateEmail = "User.DuplicateEmail";
    public const string InvalidCredentials = "Auth.InvalidCredentials";
    public const string AccountLocked = "Auth.AccountLocked";
    public const string AccountSuspended = "Auth.AccountSuspended";
    public const string InvalidRefreshToken = "Auth.InvalidRefreshToken";
    public const string RefreshTokenReused = "Auth.RefreshTokenReused";
    public const string UserNotFound = "User.NotFound";
    public const string RegistrationFailed = "User.RegistrationFailed";
    public const string GoogleUnverifiedEmail = "Auth.GoogleUnverifiedEmail";
}

internal static class IdentityValidationRules
{
    public static IRuleBuilderOptions<T, string> ValidEmail<T>(this IRuleBuilder<T, string> ruleBuilder) =>
        ruleBuilder
            .NotEmpty().WithMessage("Email is required.")
            .MaximumLength(254).WithMessage("Email must not exceed 254 characters.")
            .EmailAddress().WithMessage("Invalid email format.");

    public static IRuleBuilderOptions<T, string> StrongPassword<T>(this IRuleBuilder<T, string> ruleBuilder) =>
        ruleBuilder
            .NotEmpty().WithMessage("Password is required.")
            .MinimumLength(8).WithMessage("Password must be at least 8 characters long.")
            .MaximumLength(128).WithMessage("Password must not exceed 128 characters.")
            .Matches("[A-Z]").WithMessage("Password must contain at least one uppercase letter.")
            .Matches("[a-z]").WithMessage("Password must contain at least one lowercase letter.")
            .Matches("[0-9]").WithMessage("Password must contain at least one digit.")
            .Matches("[^a-zA-Z0-9\\s]").WithMessage("Password must contain at least one special character.");
}

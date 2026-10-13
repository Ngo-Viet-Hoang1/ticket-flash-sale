using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Identity;
using TicketFlashSale.Modules.Identity.Contracts;
using TicketFlashSale.Modules.Identity.Data.Entities;
using TicketFlashSale.Modules.Identity.Features.Common;
using TicketFlashSale.Shared.Exceptions;
using ValidationException = TicketFlashSale.Shared.Exceptions.ValidationException;

namespace TicketFlashSale.Modules.Identity.Features.Register;

public sealed record RegisterCommand(
    string Email,
    string Password,
    string FullName) : IRequest<AuthUserDto>;

internal sealed class RegisterCommandValidator : AbstractValidator<RegisterCommand>
{
    public RegisterCommandValidator()
    {
        RuleFor(x => x.Email).ValidEmail();
        RuleFor(x => x.Password).StrongPassword();
        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("Full name is required.")
            .Must(name => name.Trim().Length >= 2).WithMessage("Full name must be at least 2 characters.")
            .Must(name => name.Trim().Length <= 150).WithMessage("Full name must not exceed 150 characters.");
    }
}

internal sealed class RegisterCommandHandler(
    UserManager<ApplicationUser> userManager,
    TimeProvider timeProvider) : IRequestHandler<RegisterCommand, AuthUserDto>
{
    public async Task<AuthUserDto> Handle(RegisterCommand request, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        string normalizedEmail = request.Email.Trim().ToLowerInvariant();
        string trimmedFullName = request.FullName.Trim();

        ApplicationUser? existingUser = await userManager.FindByEmailAsync(normalizedEmail);
        if (existingUser is not null)
        {
            throw new ConflictException(
                IdentityErrorCodes.DuplicateEmail,
                $"Email '{normalizedEmail}' is already registered.");
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        ApplicationUser user = new()
        {
            Id = Guid.CreateVersion7(now),
            UserName = normalizedEmail,
            Email = normalizedEmail,
            FullName = trimmedFullName,
            LockoutEnabled = true,
            CreatedAt = now
        };

        IdentityResult createResult = await userManager.CreateAsync(user, request.Password);
        if (!createResult.Succeeded)
        {
            if (createResult.Errors.Any(e =>
                e.Code.Equals("DuplicateEmail", StringComparison.OrdinalIgnoreCase) ||
                e.Code.Equals("DuplicateUserName", StringComparison.OrdinalIgnoreCase)))
            {
                throw new ConflictException(
                    IdentityErrorCodes.DuplicateEmail,
                    $"Email '{normalizedEmail}' is already registered.");
            }

            Dictionary<string, string[]> errorDictionary = new()
            {
                ["password"] = [.. createResult.Errors.Select(e => e.Description)]
            };
            throw new ValidationException(errorDictionary);
        }

        IdentityResult roleResult = await userManager.AddToRoleAsync(user, IdentityRoles.User);
        if (!roleResult.Succeeded)
        {
            throw new InvalidOperationException(
                $"Failed to assign default role '{IdentityRoles.User}': {string.Join(", ", roleResult.Errors.Select(e => e.Description))}");
        }

        return IdentityMapper.ToAuthUserDto(user, IdentityRoles.User);
    }
}

using FluentValidation;
using MediatR;
using ValidationException = TicketFlashSale.Shared.Exceptions.ValidationException;

namespace TicketFlashSale.Shared.Behaviors;

public class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (!validators.Any())
            return await next();

        ValidationContext<TRequest> context = new(request);
        FluentValidation.Results.ValidationResult[] validationResults =
            await Task.WhenAll(validators.Select(v => v.ValidateAsync(context, cancellationToken)));

        Dictionary<string, string[]> failures = validationResults
            .SelectMany(r => r.Errors)
            .Where(f => f is not null)
            .GroupBy(f => ToCamelCasePath(f.PropertyName), f => f.ErrorMessage)
            .ToDictionary(g => g.Key, g => g.ToArray());

        if (failures.Count > 0)
            throw new ValidationException(failures);

        return await next();
    }

    private static string ToCamelCasePath(string propertyName)
    {
        if (string.IsNullOrEmpty(propertyName))
            return propertyName;

        string[] segments = propertyName.Split('.');
        for (int i = 0; i < segments.Length; i++)
        {
            string segment = segments[i];
            if (segment.Length == 0)
                continue;

            segments[i] = char.IsUpper(segment[0])
                ? $"{char.ToLowerInvariant(segment[0])}{segment[1..]}"
                : segment;
        }

        return string.Join('.', segments);
    }
}


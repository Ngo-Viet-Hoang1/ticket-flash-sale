using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Modules.Events.Data;
using TicketFlashSale.Modules.Events.Data.Entities;
using TicketFlashSale.Shared.Pagination;

namespace TicketFlashSale.Modules.Events.Features.GetEvents;

public sealed record GetEventsQuery(
    string? Search = null,
    string? Status = null,
    string? Category = null,
    DateTimeOffset? FromDate = null,
    DateTimeOffset? ToDate = null,
    bool IncludePast = false,
    string? SortBy = null,
    int PageNumber = 1,
    int PageSize = 20) : IRequest<SliceResult<EventSummaryDto>>;

internal sealed class GetEventsQueryValidator : AbstractValidator<GetEventsQuery>
{
    private static readonly HashSet<string> _validPublicStatuses =
        Enum.GetNames<EventStatus>()
            .Where(s => !s.Equals(nameof(EventStatus.Draft), StringComparison.OrdinalIgnoreCase))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> _validCategories =
        Enum.GetNames<EventCategory>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> _validSortOptions =
        new(["featured", "date_asc", "date_desc"], StringComparer.OrdinalIgnoreCase);

    public GetEventsQueryValidator()
    {
        RuleFor(x => x.PageNumber)
            .GreaterThanOrEqualTo(1)
            .WithMessage("Page number must be at least 1.");

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 100)
            .WithMessage("Page size must be between 1 and 100.");

        RuleFor(x => x.Search)
            .MaximumLength(100)
            .WithMessage("Search query must not exceed 100 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.Search));

        RuleFor(x => x.Status)
            .Must(s => _validPublicStatuses.Contains(s!.Trim()))
            .When(x => !string.IsNullOrWhiteSpace(x.Status))
            .WithMessage("Status must be one of: Published, OnSale, SoldOut, Ended, Cancelled.");

        RuleFor(x => x.Category)
            .Must(c => _validCategories.Contains(c!.Trim()))
            .When(x => !string.IsNullOrWhiteSpace(x.Category))
            .WithMessage("Category must be one of: Concert, Sports, Symphony, Esports, Festival.");

        RuleFor(x => x.SortBy)
            .Must(s => _validSortOptions.Contains(s!.Trim()))
            .When(x => !string.IsNullOrWhiteSpace(x.SortBy))
            .WithMessage("SortBy must be one of: featured, date_asc, date_desc.");

        RuleFor(x => x.ToDate)
            .GreaterThanOrEqualTo(x => x.FromDate!.Value)
            .When(x => x.FromDate.HasValue && x.ToDate.HasValue)
            .WithMessage("ToDate must be greater than or equal to FromDate.");
    }
}

internal sealed class GetEventsQueryHandler(
    EventsDbContext db,
    TimeProvider timeProvider)
    : IRequestHandler<GetEventsQuery, SliceResult<EventSummaryDto>>
{
    public async Task<SliceResult<EventSummaryDto>> Handle(
        GetEventsQuery request,
        CancellationToken ct)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();

        IQueryable<Event> query = db.Events
            .AsNoTracking()
            .Where(e => e.Status != EventStatus.Draft);

        EventStatus? statusFilter = Enum.TryParse<EventStatus>(request.Status?.Trim(), ignoreCase: true, out var parsedStatus)
            ? parsedStatus
            : null;

        if (!request.IncludePast && statusFilter != EventStatus.Ended)
        {
            query = query.Where(e => e.EventDate >= now && e.Status != EventStatus.Ended);
        }

        if (request.FromDate.HasValue)
        {
            query = query.Where(e => e.EventDate >= request.FromDate.Value);
        }

        if (request.ToDate.HasValue)
        {
            query = query.Where(e => e.EventDate <= request.ToDate.Value);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            string pattern = $"%{request.Search.Trim()}%";
            query = query.Where(e => EF.Functions.ILike(e.Title, pattern));
        }

        if (statusFilter.HasValue && statusFilter.Value != EventStatus.Draft)
        {
            query = query.Where(e => e.Status == statusFilter.Value);
        }

        if (Enum.TryParse<EventCategory>(request.Category?.Trim(), ignoreCase: true, out var categoryFilter))
        {
            query = query.Where(e => e.Category == categoryFilter);
        }

        query = request.SortBy?.Trim().ToLowerInvariant() switch
        {
            "date_asc" => query.OrderBy(e => e.EventDate),
            "date_desc" => query.OrderByDescending(e => e.EventDate),
            _ => query
                .OrderBy(e =>
                    e.Status == EventStatus.OnSale ? 1 :
                    e.Status == EventStatus.Published ? 2 :
                    e.Status == EventStatus.SoldOut ? 3 : 4)
                .ThenBy(e => e.EventDate),
        };

        return await query
            .Select(e => new
            {
                e.Id,
                e.Title,
                e.BannerUrl,
                VenueName = e.Venue.Name,
                VenueCity = e.Venue.City,
                e.Status,
                e.Category,
                e.EventDate,
                e.SaleStartAt,
                MinTier = e.TicketTiers
                    .OrderBy(t => t.Price)
                    .Select(t => new { t.Price, t.Currency })
                    .FirstOrDefault()
            })
            .Select(x => new EventSummaryDto(
                x.Id,
                x.Title,
                x.BannerUrl,
                new VenueSummaryDto(x.VenueName, x.VenueCity),
                x.Status,
                x.Category,
                x.EventDate,
                x.SaleStartAt,
                x.MinTier != null ? (decimal?)x.MinTier.Price : null,
                x.MinTier != null ? x.MinTier.Currency : "USD"))
            .ToSliceResultAsync(request.PageNumber, request.PageSize, ct);
    }
}

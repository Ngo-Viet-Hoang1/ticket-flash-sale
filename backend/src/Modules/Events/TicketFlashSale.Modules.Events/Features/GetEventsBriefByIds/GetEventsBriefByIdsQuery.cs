using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Modules.Events.Data;

namespace TicketFlashSale.Modules.Events.Features.GetEventsBriefByIds;

public sealed record GetEventsBriefByIdsQuery(IReadOnlyCollection<Guid> EventIds)
    : IRequest<IReadOnlyDictionary<Guid, EventBriefDto>>;

internal sealed class GetEventsBriefByIdsQueryValidator : AbstractValidator<GetEventsBriefByIdsQuery>
{
    public GetEventsBriefByIdsQueryValidator()
    {
        RuleFor(x => x.EventIds).NotNull().WithMessage("Event IDs are required.");
    }
}

internal sealed class GetEventsBriefByIdsQueryHandler(EventsDbContext db)
    : IRequestHandler<GetEventsBriefByIdsQuery, IReadOnlyDictionary<Guid, EventBriefDto>>
{
    public async Task<IReadOnlyDictionary<Guid, EventBriefDto>> Handle(
        GetEventsBriefByIdsQuery request,
        CancellationToken ct)
    {
        Guid[] ids = [.. request.EventIds.Distinct()];
        if (ids.Length == 0)
        {
            return new Dictionary<Guid, EventBriefDto>();
        }

        List<EventBriefDto> briefs = await db.Events
            .AsNoTracking()
            .Where(e => ids.Contains(e.Id))
            .Select(e => new EventBriefDto(e.Id, e.Title, e.EventDate, e.Venue.Name, e.Venue.Address))
            .ToListAsync(ct);

        return briefs.ToDictionary(b => b.Id);
    }
}

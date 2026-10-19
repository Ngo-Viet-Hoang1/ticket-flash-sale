using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Modules.Events.Data;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.Modules.Events.Features.GetEventSectionInfo;

public sealed record GetEventSectionInfoQuery(Guid EventId, Guid SectionId) : IRequest<EventSectionInfoDto>;

internal sealed class GetEventSectionInfoQueryValidator : AbstractValidator<GetEventSectionInfoQuery>
{
    public GetEventSectionInfoQueryValidator()
    {
        RuleFor(x => x.EventId)
            .NotEmpty()
            .WithMessage("Event ID is required.");

        RuleFor(x => x.SectionId)
            .NotEmpty()
            .WithMessage("Section ID is required.");
    }
}

internal sealed class GetEventSectionInfoQueryHandler(EventsDbContext db)
    : IRequestHandler<GetEventSectionInfoQuery, EventSectionInfoDto>
{
    public async Task<EventSectionInfoDto> Handle(GetEventSectionInfoQuery request, CancellationToken ct)
    {
        EventSectionInfoDto? sectionInfo = await (
            from e in db.Events.AsNoTracking()
            join s in db.Sections.AsNoTracking() on e.VenueId equals s.VenueId
            where e.Id == request.EventId && e.Status != EventStatus.Draft && s.Id == request.SectionId
            select new EventSectionInfoDto(s.Id, s.Name))
            .FirstOrDefaultAsync(ct);

        if (sectionInfo is null)
        {
            throw new NotFoundException(
                "Section.NotFound",
                $"Section '{request.SectionId}' was not found for event '{request.EventId}'.");
        }

        return sectionInfo;
    }
}

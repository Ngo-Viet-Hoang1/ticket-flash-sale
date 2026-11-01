using Microsoft.EntityFrameworkCore;
using TicketFlashSale.Modules.Booking;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Events;
using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Modules.Identity;
using TicketFlashSale.Modules.Payments;

namespace TicketFlashSale.API.Extensions;

public static class DevelopmentSetupExtensions
{
    public static async Task UseDevelopmentModuleSetupAsync(
        this WebApplication app,
        CancellationToken ct = default)
    {
        if (!app.Environment.IsDevelopment() || EF.IsDesignTime)
        {
            return;
        }

        await app.Services.MigrateIdentitySchemaAsync(ct);
        await app.Services.MigrateEventsSchemaAsync(ct);
        await app.Services.MigrateBookingSchemaAsync(ct);
        await app.Services.MigratePaymentsSchemaAsync(ct);

        await app.Services.SeedIdentityAsync(ct);
        await app.Services.SeedEventsAsync(ct);

        EventSeedBlueprintDto? blueprint = await app.Services.GetFlagshipSeedBlueprintAsync(ct);
        if (blueprint is not null)
        {
            await app.Services.SeedBookingInventoryAsync(ToBookingSeedInput(blueprint), ct);
        }

        app.MapPost("/api/test/events/reset-flagship-inventory", async (IServiceProvider services, CancellationToken token) =>
        {
            await services.ResetBookingInventoryAsync(EventsModule.FlagshipEventId, token);

            return Results.Ok(new { message = "Flagship event inventory reset to Available successfully." });
        })
        .WithName("ResetFlagshipInventory")
        .WithTags("Testing");

        app.MapPost("/api/test/events/reseed", async (IServiceProvider services, CancellationToken token) =>
        {
            await services.ReSeedEventsAsync(token);
            EventSeedBlueprintDto? refreshedBlueprint = await services.GetFlagshipSeedBlueprintAsync(token);
            if (refreshedBlueprint is not null)
            {
                await services.ReSeedBookingInventoryAsync(ToBookingSeedInput(refreshedBlueprint), token);
            }

            return Results.Ok(new { message = "Events and Booking databases re-seeded successfully." });
        })
        .WithName("ReSeedEventsDatabase")
        .WithTags("Testing");
    }

    public static BookingEventSeedInputDto ToBookingSeedInput(EventSeedBlueprintDto blueprint) =>
        new(
            blueprint.EventId,
            MapEventStatus(blueprint.Status),
            blueprint.Currency,
            blueprint.SaleStartAt,
            blueprint.SaleEndAt,
            blueprint.EventDate,
            [.. blueprint.Seats.Select(s => new BookingSeatBlueprintDto(
                s.SeatId,
                s.SectionId,
                s.SectionName,
                s.RowLabel,
                s.SeatNumber,
                s.TicketTierId,
                s.TierName,
                s.UnitPrice))]);

    private static SaleWindowStatus MapEventStatus(EventStatus status) => status switch
    {
        EventStatus.Draft => throw new InvalidOperationException("Draft events cannot be seeded into Booking inventory."),
        EventStatus.Published => SaleWindowStatus.Published,
        EventStatus.OnSale => SaleWindowStatus.OnSale,
        EventStatus.SoldOut => SaleWindowStatus.SoldOut,
        EventStatus.Ended => SaleWindowStatus.Ended,
        EventStatus.Cancelled => SaleWindowStatus.Cancelled,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown event status.")
    };
}

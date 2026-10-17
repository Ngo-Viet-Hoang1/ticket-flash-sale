using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TicketFlashSale.Modules.Booking.Data.Entities;
using TicketFlashSale.Shared.Persistence.ValueGenerators;

namespace TicketFlashSale.Modules.Booking.Data.Configurations;

internal sealed class EventSeatConfiguration : IEntityTypeConfiguration<EventSeat>
{
    public void Configure(EntityTypeBuilder<EventSeat> builder)
    {
        builder.ToTable("event_seats", table =>
        {
            table.HasCheckConstraint(
                "ck_event_seats_unit_price_non_negative",
                "unit_price >= 0");

            table.HasCheckConstraint(
                "ck_event_seats_state_invariant",
                "(status = 'Available' AND owner_user_id IS NULL AND held_until IS NULL AND current_order_id IS NULL) OR " +
                "(status = 'Held' AND owner_user_id IS NOT NULL AND held_until IS NOT NULL AND current_order_id IS NOT NULL) OR " +
                "(status = 'Sold' AND owner_user_id IS NOT NULL AND held_until IS NULL AND current_order_id IS NOT NULL)");
        });

        builder.HasKey(es => es.Id);
        builder.Property(es => es.Id)
            .HasValueGenerator<GuidV7ValueGenerator>();

        builder.Property(es => es.EventId).IsRequired();
        builder.Property(es => es.SectionId).IsRequired();
        builder.Property(es => es.SeatId).IsRequired();
        builder.Property(es => es.TicketTierId).IsRequired();

        builder.Property(es => es.SectionName)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(es => es.RowLabel)
            .HasMaxLength(10)
            .IsRequired();

        builder.Property(es => es.SeatNumber).IsRequired();

        builder.Property(es => es.TierName)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(es => es.UnitPrice)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(es => es.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(es => es.OwnerUserId);
        builder.Property(es => es.HeldUntil);
        builder.Property(es => es.CurrentOrderId);

        builder.Property(es => es.CreatedAt).IsRequired();
        builder.Property(es => es.UpdatedAt);

        builder.HasOne<Order>()
            .WithMany()
            .HasForeignKey(es => es.CurrentOrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(es => new { es.EventId, es.SeatId })
            .IsUnique();

        builder.HasIndex(es => new { es.EventId, es.SectionId, es.Status });

        builder.HasIndex(es => es.HeldUntil)
            .HasFilter("status = 'Held'")
            .HasDatabaseName("ix_event_seats_held_until_active");

        builder.HasIndex(es => new { es.EventId, es.OwnerUserId })
            .HasFilter("status <> 'Available'")
            .HasDatabaseName("ix_event_seats_event_owner_active");
    }
}

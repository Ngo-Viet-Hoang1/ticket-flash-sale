using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TicketFlashSale.Modules.Booking.Data.Entities;
using TicketFlashSale.Shared.Persistence.ValueGenerators;

namespace TicketFlashSale.Modules.Booking.Data.Configurations;

internal sealed class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("order_items", table =>
        {
            table.HasCheckConstraint(
                "ck_order_items_unit_price_non_negative",
                "unit_price >= 0");
        });

        builder.HasKey(oi => oi.Id);
        builder.Property(oi => oi.Id)
            .HasValueGenerator<GuidV7ValueGenerator>();

        builder.Property(oi => oi.OrderId).IsRequired();
        builder.Property(oi => oi.EventSeatId).IsRequired();

        builder.Property(oi => oi.SectionName)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(oi => oi.SeatLabel)
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(oi => oi.TierName)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(oi => oi.UnitPrice)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(oi => oi.CreatedAt).IsRequired();
        builder.Property(oi => oi.UpdatedAt);

        builder.HasOne(oi => oi.EventSeat)
            .WithMany()
            .HasForeignKey(oi => oi.EventSeatId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(oi => new { oi.OrderId, oi.EventSeatId })
            .IsUnique();
    }
}

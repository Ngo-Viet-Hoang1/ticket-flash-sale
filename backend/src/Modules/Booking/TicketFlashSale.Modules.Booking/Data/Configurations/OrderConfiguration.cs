using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TicketFlashSale.Modules.Booking.Data.Entities;
using TicketFlashSale.Shared.Persistence.ValueGenerators;

namespace TicketFlashSale.Modules.Booking.Data.Configurations;

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders", table =>
        {
            table.HasCheckConstraint(
                "ck_orders_total_amount_non_negative",
                "total_amount >= 0");
        });

        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id)
            .HasValueGenerator<GuidV7ValueGenerator>();

        builder.Property(o => o.UserId).IsRequired();
        builder.Property(o => o.EventId).IsRequired();

        builder.Property(o => o.TotalAmount)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(o => o.Currency)
            .HasMaxLength(3)
            .IsRequired();

        builder.Property(o => o.Status)
            .HasConversion<string>()
            .HasMaxLength(25)
            .IsRequired();

        builder.Property(o => o.ExpiresAt).IsRequired();
        builder.Property(o => o.CreatedAt).IsRequired();
        builder.Property(o => o.UpdatedAt);

        builder.HasIndex(o => new { o.UserId, o.CreatedAt });

        builder.HasIndex(o => o.ExpiresAt)
            .HasFilter("status = 'Pending'")
            .HasDatabaseName("ix_orders_pending_expires_at");

        builder.HasIndex(o => new { o.EventId, o.Status });

        builder.HasMany(o => o.Items)
            .WithOne(oi => oi.Order)
            .HasForeignKey(oi => oi.OrderId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

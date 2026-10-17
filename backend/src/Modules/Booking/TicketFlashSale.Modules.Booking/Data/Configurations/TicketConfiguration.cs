using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TicketFlashSale.Modules.Booking.Data.Entities;
using TicketFlashSale.Shared.Persistence.ValueGenerators;

namespace TicketFlashSale.Modules.Booking.Data.Configurations;

internal sealed class TicketConfiguration : IEntityTypeConfiguration<Ticket>
{
    public void Configure(EntityTypeBuilder<Ticket> builder)
    {
        builder.ToTable("tickets");

        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id)
            .HasValueGenerator<GuidV7ValueGenerator>();

        builder.Property(t => t.OrderId).IsRequired();
        builder.Property(t => t.EventId).IsRequired();
        builder.Property(t => t.EventSeatId).IsRequired();
        builder.Property(t => t.UserId).IsRequired();

        builder.Property(t => t.TicketCode)
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(t => t.QrPayload)
            .HasMaxLength(512)
            .IsRequired();

        builder.Property(t => t.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(t => t.CheckedInAt);
        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.UpdatedAt);

        builder.HasOne(t => t.Order)
            .WithMany()
            .HasForeignKey(t => t.OrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.EventSeat)
            .WithMany()
            .HasForeignKey(t => t.EventSeatId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(t => t.TicketCode)
            .IsUnique();

        builder.HasIndex(t => t.EventSeatId)
            .IsUnique()
            .HasFilter("status <> 'Voided'")
            .HasDatabaseName("ux_tickets_active_event_seat");

        builder.HasIndex(t => new { t.UserId, t.EventId });
    }
}

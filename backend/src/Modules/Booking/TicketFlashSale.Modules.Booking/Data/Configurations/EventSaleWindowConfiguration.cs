using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TicketFlashSale.Modules.Booking.Data.Entities;

namespace TicketFlashSale.Modules.Booking.Data.Configurations;

internal sealed class EventSaleWindowConfiguration : IEntityTypeConfiguration<EventSaleWindow>
{
    public void Configure(EntityTypeBuilder<EventSaleWindow> builder)
    {
        builder.ToTable("event_sale_windows", table =>
        {
            table.HasCheckConstraint(
                "ck_event_sale_windows_dates",
                "sale_start_at < sale_end_at AND sale_end_at <= event_date");
        });

        builder.HasKey(w => w.EventId);
        builder.Property(w => w.EventId)
            .ValueGeneratedNever();

        builder.Property(w => w.Status)
            .HasConversion<string>()
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(w => w.SaleStartAt).IsRequired();
        builder.Property(w => w.SaleEndAt).IsRequired();
        builder.Property(w => w.EventDate).IsRequired();
        builder.Property(w => w.Currency)
            .HasMaxLength(3)
            .IsRequired();
        builder.Property(w => w.CreatedAt).IsRequired();
        builder.Property(w => w.UpdatedAt);
    }
}

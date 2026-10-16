using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TicketFlashSale.Modules.Events.Data.Entities;
using TicketFlashSale.Shared.Persistence.ValueGenerators;

namespace TicketFlashSale.Modules.Events.Data.Configurations;

internal sealed class EventSeatConfiguration : IEntityTypeConfiguration<EventSeat>
{
    public void Configure(EntityTypeBuilder<EventSeat> builder)
    {
        builder.ToTable("event_seats");

        builder.HasKey(es => es.Id);
        builder.Property(es => es.Id)
            .HasValueGenerator<GuidV7ValueGenerator>();

        builder.Property(es => es.EventId)
            .IsRequired();

        builder.Property(es => es.SectionId)
            .IsRequired();

        builder.Property(es => es.SeatId)
            .IsRequired();

        builder.Property(es => es.TicketTierId)
            .IsRequired();

        builder.Property(es => es.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(es => es.HeldBy);

        builder.Property(es => es.HoldUntil);

        builder.Property(es => es.Version)
            .IsConcurrencyToken()
            .IsRequired()
            .HasDefaultValue(0u);

        builder.Property(es => es.CreatedAt)
            .IsRequired();

        builder.Property(es => es.UpdatedAt);

        builder.HasIndex(es => new { es.EventId, es.SeatId })
            .IsUnique();

        builder.HasIndex(es => new { es.EventId, es.SectionId, es.Status });

        builder.HasIndex(es => new { es.Status, es.HoldUntil });
    }
}

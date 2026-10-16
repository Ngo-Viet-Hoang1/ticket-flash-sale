using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TicketFlashSale.Modules.Events.Data.Entities;
using TicketFlashSale.Shared.Persistence.ValueGenerators;

namespace TicketFlashSale.Modules.Events.Data.Configurations;

internal sealed class TicketTierConfiguration : IEntityTypeConfiguration<TicketTier>
{
    public void Configure(EntityTypeBuilder<TicketTier> builder)
    {
        builder.ToTable("ticket_tiers");

        builder.HasKey(tt => tt.Id);
        builder.Property(tt => tt.Id)
            .HasValueGenerator<GuidV7ValueGenerator>();

        builder.Property(tt => tt.EventId)
            .IsRequired();

        builder.Property(tt => tt.Name)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(tt => tt.ColorCode)
            .HasMaxLength(10);

        builder.Property(tt => tt.Price)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(tt => tt.Currency)
            .HasMaxLength(3)
            .IsRequired();

        builder.Property(tt => tt.CreatedAt)
            .IsRequired();

        builder.Property(tt => tt.UpdatedAt);

        builder.HasIndex(tt => new { tt.EventId, tt.Name })
            .IsUnique();

        builder.HasMany(tt => tt.EventSeats)
            .WithOne(es => es.TicketTier)
            .HasForeignKey(es => es.TicketTierId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

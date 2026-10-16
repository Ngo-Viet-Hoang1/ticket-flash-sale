using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TicketFlashSale.Modules.Events.Data.Entities;
using TicketFlashSale.Shared.Persistence.ValueGenerators;

namespace TicketFlashSale.Modules.Events.Data.Configurations;

internal sealed class SectionConfiguration : IEntityTypeConfiguration<Section>
{
    public void Configure(EntityTypeBuilder<Section> builder)
    {
        builder.ToTable("sections");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id)
            .HasValueGenerator<GuidV7ValueGenerator>();

        builder.Property(s => s.VenueId)
            .IsRequired();

        builder.Property(s => s.Name)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(s => s.Description)
            .HasMaxLength(500);

        builder.Property(s => s.DisplayOrder)
            .IsRequired();

        builder.Property(s => s.Capacity)
            .IsRequired();

        builder.Property(s => s.CreatedAt)
            .IsRequired();

        builder.Property(s => s.UpdatedAt);

        builder.HasIndex(s => new { s.VenueId, s.Name })
            .IsUnique();

        builder.HasMany(s => s.Seats)
            .WithOne(st => st.Section)
            .HasForeignKey(st => st.SectionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(s => s.EventSeats)
            .WithOne(es => es.Section)
            .HasForeignKey(es => es.SectionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

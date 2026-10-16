using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TicketFlashSale.Modules.Events.Data.Entities;
using TicketFlashSale.Shared.Persistence.ValueGenerators;

namespace TicketFlashSale.Modules.Events.Data.Configurations;

internal sealed class SeatConfiguration : IEntityTypeConfiguration<Seat>
{
    public void Configure(EntityTypeBuilder<Seat> builder)
    {
        builder.ToTable("seats");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id)
            .HasValueGenerator<GuidV7ValueGenerator>();

        builder.Property(s => s.SectionId)
            .IsRequired();

        builder.Property(s => s.RowLabel)
            .HasMaxLength(10)
            .IsRequired();

        builder.Property(s => s.SeatNumber)
            .IsRequired();

        builder.Property(s => s.CreatedAt)
            .IsRequired();

        builder.Property(s => s.UpdatedAt);

        builder.HasIndex(s => new { s.SectionId, s.RowLabel, s.SeatNumber })
            .IsUnique();

        builder.HasMany(s => s.EventSeats)
            .WithOne(es => es.Seat)
            .HasForeignKey(es => es.SeatId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

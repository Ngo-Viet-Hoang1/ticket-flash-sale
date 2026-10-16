using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Modules.Events.Data.Entities;
using TicketFlashSale.Shared.Persistence.ValueGenerators;

namespace TicketFlashSale.Modules.Events.Data.Configurations;

internal sealed class EventConfiguration : IEntityTypeConfiguration<Event>
{
    public void Configure(EntityTypeBuilder<Event> builder)
    {
        builder.ToTable("events");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id)
            .HasValueGenerator<GuidV7ValueGenerator>();

        builder.Property(e => e.VenueId)
            .IsRequired();

        builder.Property(e => e.OrganizerId)
            .IsRequired();

        builder.Property(e => e.Title)
            .HasMaxLength(250)
            .IsRequired();

        builder.Property(e => e.Description)
            .HasMaxLength(4000)
            .IsRequired();

        builder.Property(e => e.BannerUrl)
            .HasMaxLength(1000);

        builder.Property(e => e.Status)
            .HasConversion<string>()
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(e => e.Category)
            .HasConversion<string>()
            .HasMaxLength(50)
            .HasDefaultValue(EventCategory.Concert)
            .HasSentinel((EventCategory)0)
            .IsRequired();

        builder.Property(e => e.EventDate)
            .IsRequired();

        builder.Property(e => e.SaleStartAt)
            .IsRequired();

        builder.Property(e => e.SaleEndAt)
            .IsRequired();

        builder.Property(e => e.CreatedAt)
            .IsRequired();

        builder.Property(e => e.UpdatedAt);

        builder.HasIndex(e => new { e.Status, e.SaleStartAt, e.SaleEndAt });
        builder.HasIndex(e => new { e.Category, e.Status, e.EventDate });
        builder.HasIndex(e => e.OrganizerId);

        builder.HasMany(e => e.TicketTiers)
            .WithOne(tt => tt.Event)
            .HasForeignKey(tt => tt.EventId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(e => e.EventSeats)
            .WithOne(es => es.Event)
            .HasForeignKey(es => es.EventId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

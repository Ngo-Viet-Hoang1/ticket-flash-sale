using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TicketFlashSale.Modules.Payments.Data.Entities;
using TicketFlashSale.Shared.Persistence.ValueGenerators;

namespace TicketFlashSale.Modules.Payments.Data.Configurations;

internal sealed class WebhookEventConfiguration : IEntityTypeConfiguration<WebhookEvent>
{
    public void Configure(EntityTypeBuilder<WebhookEvent> builder)
    {
        builder.ToTable("webhook_events");

        builder.HasKey(w => w.Id);
        builder.Property(w => w.Id).HasValueGenerator<GuidV7ValueGenerator>();

        builder.Property(w => w.Provider).HasMaxLength(32).IsRequired();
        builder.Property(w => w.ProviderEventId).HasMaxLength(128).IsRequired();
        builder.Property(w => w.EventType).HasMaxLength(64).IsRequired();
        builder.Property(w => w.PaymentTransactionId);
        builder.Property(w => w.OrderId).IsRequired();
        builder.Property(w => w.ProcessingStatus).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(w => w.Outcome).HasConversion<string>().HasMaxLength(32);
        builder.Property(w => w.ProcessedAt);
        builder.Property(w => w.CreatedAt).IsRequired();
        builder.Property(w => w.UpdatedAt);

        builder.HasOne<PaymentTransaction>()
            .WithMany()
            .HasForeignKey(w => w.PaymentTransactionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(w => new { w.Provider, w.ProviderEventId })
            .IsUnique()
            .HasDatabaseName("ux_webhook_events_provider_event_id");
    }
}

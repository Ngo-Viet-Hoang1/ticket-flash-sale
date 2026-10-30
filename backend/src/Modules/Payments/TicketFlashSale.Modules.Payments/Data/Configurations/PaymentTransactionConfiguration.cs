using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TicketFlashSale.Modules.Payments.Data.Entities;
using TicketFlashSale.Shared.Persistence.ValueGenerators;

namespace TicketFlashSale.Modules.Payments.Data.Configurations;

internal sealed class PaymentTransactionConfiguration : IEntityTypeConfiguration<PaymentTransaction>
{
    public void Configure(EntityTypeBuilder<PaymentTransaction> builder)
    {
        builder.ToTable("payment_transactions", table =>
        {
            table.HasCheckConstraint("ck_payment_transactions_amount_non_negative", "amount >= 0");
        });

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasValueGenerator<GuidV7ValueGenerator>();

        builder.Property(p => p.OrderId).IsRequired();
        builder.Property(p => p.UserId).IsRequired();
        builder.Property(p => p.Provider).HasMaxLength(32).IsRequired();
        builder.Property(p => p.Amount).HasPrecision(18, 2).IsRequired();
        builder.Property(p => p.Currency).HasMaxLength(3).IsRequired();
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(p => p.ProviderTransactionId).HasMaxLength(128);
        builder.Property(p => p.FailureReason).HasMaxLength(256);
        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.UpdatedAt);

        builder.HasIndex(p => p.OrderId, "ux_payment_transactions_order_succeeded")
            .IsUnique()
            .HasFilter("status IN ('Succeeded', 'Refunded')")
            .HasDatabaseName("ux_payment_transactions_order_succeeded");

        builder.HasIndex(p => p.OrderId, "ux_payment_transactions_order_pending")
            .IsUnique()
            .HasFilter("status = 'Pending'")
            .HasDatabaseName("ux_payment_transactions_order_pending");
    }
}

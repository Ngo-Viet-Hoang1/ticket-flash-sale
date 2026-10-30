using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TicketFlashSale.Modules.Payments.Data.Entities;
using TicketFlashSale.Shared.Persistence.ValueGenerators;

namespace TicketFlashSale.Modules.Payments.Data.Configurations;

internal sealed class RefundConfiguration : IEntityTypeConfiguration<Refund>
{
    public void Configure(EntityTypeBuilder<Refund> builder)
    {
        builder.ToTable("refunds", table =>
        {
            table.HasCheckConstraint("ck_refunds_amount_non_negative", "amount >= 0");
        });

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).HasValueGenerator<GuidV7ValueGenerator>();

        builder.Property(r => r.PaymentTransactionId).IsRequired();
        builder.Property(r => r.OrderId).IsRequired();
        builder.Property(r => r.Amount).HasPrecision(18, 2).IsRequired();
        builder.Property(r => r.Currency).HasMaxLength(3).IsRequired();
        builder.Property(r => r.Reason).HasMaxLength(256).IsRequired();
        builder.Property(r => r.Status).HasMaxLength(20).IsRequired();
        builder.Property(r => r.ProviderRefundId).HasMaxLength(128).IsRequired();
        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.UpdatedAt);

        builder.HasOne<PaymentTransaction>()
            .WithMany()
            .HasForeignKey(r => r.PaymentTransactionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => r.OrderId)
            .IsUnique()
            .HasDatabaseName("ux_refunds_order_id");
    }
}

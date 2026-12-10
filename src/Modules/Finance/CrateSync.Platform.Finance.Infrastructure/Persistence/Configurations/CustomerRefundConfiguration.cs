using CrateSync.Platform.Finance.Domain.Common;
using CrateSync.Platform.Finance.Domain.Receivables;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CrateSync.Platform.Finance.Infrastructure.Persistence.Configurations;

internal sealed class CustomerRefundConfiguration : IEntityTypeConfiguration<CustomerRefund>
{
    public void Configure(EntityTypeBuilder<CustomerRefund> builder)
    {
        builder.ToTable("CustomerRefunds", "finance");
        builder.HasKey(refund => refund.Id);
        builder.Property(refund => refund.Id).ValueGeneratedNever();
        builder.Property<CustomerInvoiceId>("CustomerInvoiceId")
            .HasConversion(id => id.Value, value => CustomerInvoiceId.From(value)).IsRequired();
        builder.Property(refund => refund.Amount).HasPrecision(18, 2);
        builder.Property(refund => refund.Currency).HasMaxLength(3).IsRequired();
        builder.Property(refund => refund.Reference).HasMaxLength(100).IsRequired();
        builder.Property(refund => refund.Method).HasMaxLength(20).IsRequired();
        builder.Property(refund => refund.Notes).HasMaxLength(500);
        builder.HasIndex("CustomerInvoiceId", "Reference").IsUnique();
        builder.HasIndex(refund => refund.RefundedAtUtc);
    }
}

using CrateSync.Platform.Finance.Domain.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CrateSync.Platform.Finance.Infrastructure.Persistence.Configurations;

internal sealed class FinanceSettingsConfiguration : IEntityTypeConfiguration<FinanceSettings>
{
    public void Configure(EntityTypeBuilder<FinanceSettings> builder)
    {
        builder.ToTable("TenantFinanceSettings", "finance");
        builder.HasKey(x => x.TenantId);
        builder.Property(x => x.TenantId).ValueGeneratedNever();
        builder.Property(x => x.InvoicePrefix).HasMaxLength(20).IsRequired();
        builder.Property(x => x.CreditNotePrefix).HasMaxLength(20).IsRequired();
        builder.Property(x => x.NumberFormat).HasMaxLength(10).IsRequired();
        builder.Property(x => x.DefaultTaxRate).HasPrecision(5, 2);
        builder.Property(x => x.BankDetails).HasMaxLength(1000);
        builder.Property(x => x.PaymentInstructions).HasMaxLength(1000);
        builder.Property(x => x.InvoiceFooter).HasMaxLength(1000);
    }
}

internal sealed class DocumentSequenceConfiguration : IEntityTypeConfiguration<DocumentSequence>
{
    public void Configure(EntityTypeBuilder<DocumentSequence> builder)
    {
        builder.ToTable("DocumentSequences", "finance");
        builder.HasKey(x => new { x.TenantId, x.DocumentType });
        builder.Property(x => x.DocumentType).HasMaxLength(30).IsRequired();
    }
}

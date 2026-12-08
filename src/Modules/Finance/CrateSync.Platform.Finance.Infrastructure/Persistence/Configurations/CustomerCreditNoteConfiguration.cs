using CrateSync.Platform.Finance.Domain.Common;
using CrateSync.Platform.Finance.Domain.Receivables;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CrateSync.Platform.Finance.Infrastructure.Persistence.Configurations;

internal sealed class CustomerCreditNoteConfiguration
    : IEntityTypeConfiguration<CustomerCreditNote>
{
    public void Configure(
        EntityTypeBuilder<CustomerCreditNote> builder)
    {
        builder.ToTable("CustomerCreditNotes", "finance");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .ValueGeneratedNever();

        builder.Property<CustomerInvoiceId>("CustomerInvoiceId")
            .HasConversion(
                id => id.Value,
                value => CustomerInvoiceId.From(value))
            .IsRequired();

        builder.Property(x => x.Amount)
            .HasPrecision(18, 2);

        builder.Property(x => x.Reason)
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(x => x.Reference)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.DocumentNumber)
            .HasMaxLength(80);

        builder.HasIndex("CustomerInvoiceId", "Reference")
            .IsUnique();

        builder.HasIndex(x => x.SalesOrderLineId);
    }
}

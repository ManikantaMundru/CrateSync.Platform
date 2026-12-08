using CrateSync.Platform.Invoicing.Domain.Invoices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CrateSync.Platform.Invoicing.Infrastructure.Persistence.Configurations;

internal sealed class InvoiceLineConfiguration : IEntityTypeConfiguration<InvoiceLine>
{
    public void Configure(EntityTypeBuilder<InvoiceLine> builder)
    {
        builder.ToTable("CustomerInvoiceLines", "invoicing");
        builder.HasKey(line => line.Id);
        builder.Property(line => line.Id).ValueGeneratedNever();
        builder.Property<InvoiceId>("CustomerInvoiceId")
            .HasConversion(id => id.Value, value => InvoiceId.From(value))
            .IsRequired();

        builder.Property(line => line.PackSize).HasPrecision(18, 3);
        builder.Property(line => line.UnitPrice).HasPrecision(18, 2);
        builder.Ignore(line => line.LineTotal);
        builder.HasIndex("CustomerInvoiceId");
    }
}

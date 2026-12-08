using CrateSync.Platform.Invoicing.Domain.Invoices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CrateSync.Platform.Invoicing.Infrastructure.Persistence.Configurations;

internal sealed class CustomerInvoiceConfiguration : IEntityTypeConfiguration<CustomerInvoice>
{
    public void Configure(EntityTypeBuilder<CustomerInvoice> builder)
    {
        builder.ToTable("CustomerInvoices", "invoicing");
        builder.HasKey(invoice => invoice.Id);
        builder.Property(invoice => invoice.Id)
            .HasConversion(id => id.Value, value => InvoiceId.From(value))
            .ValueGeneratedNever();

        builder.Property(invoice => invoice.InvoiceNumber).HasMaxLength(80).IsRequired();
        builder.Property(invoice => invoice.Currency).HasMaxLength(3).IsRequired();
        builder.Property(invoice => invoice.Status).HasConversion<int>();
        builder.Property(invoice => invoice.DocumentSnapshotJson).HasColumnType("nvarchar(max)");
        builder.Ignore(invoice => invoice.TotalAmount);
        builder.Ignore(invoice => invoice.DomainEvents);

        builder.HasIndex(invoice => new { invoice.TenantId, invoice.InvoiceNumber }).IsUnique();
        builder.HasIndex(invoice => new { invoice.TenantId, invoice.SalesOrderId }).IsUnique();
        builder.HasIndex(invoice => new { invoice.TenantId, invoice.CustomerId });

        builder.HasMany(invoice => invoice.Lines)
            .WithOne()
            .HasForeignKey("CustomerInvoiceId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(invoice => invoice.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

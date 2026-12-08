using CrateSync.Platform.Invoicing.Domain.Numbering;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CrateSync.Platform.Invoicing.Infrastructure.Persistence.Configurations;

internal sealed class InvoiceSequenceConfiguration : IEntityTypeConfiguration<InvoiceSequence>
{
    public void Configure(EntityTypeBuilder<InvoiceSequence> builder)
    {
        builder.ToTable("InvoiceSequences", "invoicing");
        builder.HasKey(sequence => sequence.TenantId);
        builder.Property(sequence => sequence.TenantId).ValueGeneratedNever();
    }
}

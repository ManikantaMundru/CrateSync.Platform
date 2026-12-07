using CrateSync.Platform.Finance.Domain.Receivables;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CrateSync.Platform.Finance.Infrastructure.Persistence.Configurations;

internal sealed class CustomerCreditPolicyConfiguration : IEntityTypeConfiguration<CustomerCreditPolicy>
{
    public void Configure(EntityTypeBuilder<CustomerCreditPolicy> builder)
    {
        builder.ToTable("CustomerCreditPolicies", "finance");
        builder.HasKey(x => new { x.TenantId, x.CustomerId, x.Currency });
        builder.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        builder.Property(x => x.CreditLimit).HasPrecision(18,2);
        builder.Property<byte[]>("RowVersion").IsRequired().IsRowVersion();
    }
}

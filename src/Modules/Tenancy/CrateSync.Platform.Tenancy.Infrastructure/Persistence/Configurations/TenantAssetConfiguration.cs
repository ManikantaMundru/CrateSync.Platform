using CrateSync.Platform.Tenancy.Domain.Branding;
using CrateSync.Platform.Tenancy.Domain.Tenants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CrateSync.Platform.Tenancy.Infrastructure.Persistence.Configurations;

internal sealed class TenantAssetConfiguration : IEntityTypeConfiguration<TenantAsset>
{
    public void Configure(EntityTypeBuilder<TenantAsset> builder)
    {
        builder.ToTable("TenantAssets", "tenancy");
        builder.HasKey(x => new { x.TenantId, x.AssetType });

        builder.Property(x => x.TenantId)
            .HasConversion(id => id.Value, value => TenantId.From(value))
            .ValueGeneratedNever();
        builder.Property(x => x.AssetType).HasMaxLength(40).IsRequired();
        builder.Property(x => x.FileName).HasMaxLength(255).IsRequired();
        builder.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Content).HasColumnType("varbinary(max)").IsRequired();
        builder.Property(x => x.ContentHash).HasMaxLength(64).IsRequired();

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

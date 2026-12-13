using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CrateSync.Platform.Tenancy.Infrastructure.Persistence.Activity;

internal sealed class ActivityEntryConfiguration : IEntityTypeConfiguration<ActivityEntry>
{
    public void Configure(EntityTypeBuilder<ActivityEntry> builder)
    {
        builder.ToTable("ActivityEntries", "tenancy");
        builder.HasKey(entry => entry.Id);
        builder.Property(entry => entry.Id).ValueGeneratedNever();
        builder.Property(entry => entry.Operation).HasMaxLength(200).IsRequired();
        builder.Property(entry => entry.Method).HasMaxLength(10).IsRequired();
        builder.Property(entry => entry.CorrelationId).HasMaxLength(128).IsRequired();
        builder.HasIndex(entry => new { entry.TenantId, entry.OccurredAtUtc, entry.Id });
    }
}

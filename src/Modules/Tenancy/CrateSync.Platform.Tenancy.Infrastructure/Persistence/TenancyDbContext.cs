using CrateSync.Platform.Tenancy.Infrastructure.Persistence.Activity;
using CrateSync.Platform.Tenancy.Domain.Tenants;
using CrateSync.Platform.Tenancy.Domain.Branding;
using Microsoft.EntityFrameworkCore;

namespace CrateSync.Platform.Tenancy.Infrastructure.Persistence;

public sealed class TenancyDbContext(
    DbContextOptions<TenancyDbContext> options)
    : DbContext(options)
{
    public DbSet<ActivityEntry> ActivityEntries => Set<ActivityEntry>();

    public DbSet<Tenant> Tenants => Set<Tenant>();

    public DbSet<TenantAsset> TenantAssets => Set<TenantAsset>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("tenancy");
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(TenancyDbContext).Assembly);

        base.OnModelCreating(modelBuilder);
    }
}

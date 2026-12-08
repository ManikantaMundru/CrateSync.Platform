namespace CrateSync.Platform.Tenancy.Contracts;

public interface ITenantSettingsProvider
{
    Task<TenantSettingsSnapshot?> GetAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default);
}

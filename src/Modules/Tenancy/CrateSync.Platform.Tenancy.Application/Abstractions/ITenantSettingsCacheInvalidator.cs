namespace CrateSync.Platform.Tenancy.Application.Abstractions;

public interface ITenantSettingsCacheInvalidator
{
    void Invalidate(Guid tenantId);
}

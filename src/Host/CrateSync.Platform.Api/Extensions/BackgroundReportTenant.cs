namespace CrateSync.Platform.Api.Tenancy;

internal sealed class BackgroundReportTenant
{
    public Guid? TenantId { get; private set; }

    public void Initialize(Guid tenantId)
    {
        if (tenantId == Guid.Empty || TenantId.HasValue)
            throw new InvalidOperationException("Invalid background report tenant initialization.");

        TenantId = tenantId;
    }
}

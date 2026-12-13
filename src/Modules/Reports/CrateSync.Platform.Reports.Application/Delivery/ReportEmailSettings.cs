namespace CrateSync.Platform.Reports.Application.Delivery;

public interface IReportEmailSettings
{
    Task<bool> IsEnabledAsync(Guid tenantId, CancellationToken cancellationToken);
    Task SetEnabledAsync(Guid tenantId, bool enabled, CancellationToken cancellationToken);
}

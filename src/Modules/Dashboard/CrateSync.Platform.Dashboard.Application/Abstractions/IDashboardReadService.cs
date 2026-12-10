using CrateSync.Platform.Dashboard.Contracts;

namespace CrateSync.Platform.Dashboard.Application.Abstractions;

public interface IDashboardReadService
{
    Task<IReadOnlyList<DashboardWarehouse>> GetWarehousesAsync(DashboardScope scope, CancellationToken cancellationToken);

    Task<DashboardOverview> GetOverviewAsync(DashboardScope scope, bool includeCollections,
        DateOnly from, DateOnly to, DateTimeOffset fromUtc, DateTimeOffset toUtc,
        DateTimeOffset asOfUtc, CancellationToken cancellationToken);
}

using CrateSync.Platform.Dashboard.Contracts;

namespace CrateSync.Platform.Dashboard.Application.Abstractions;

public interface IFinanceDashboardDetailsReader
{
    Task<FinanceDashboardDetails> GetAsync(Guid tenantId, Guid? warehouseId, DateTimeOffset asOfUtc,
        Guid[] supplierIds, Guid[] shipmentIds, CancellationToken cancellationToken);
}

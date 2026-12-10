using CrateSync.Platform.BuildingBlocks.Application.Queries;
using CrateSync.Platform.Dashboard.Contracts;

namespace CrateSync.Platform.Dashboard.Application.Warehouses.GetWarehouseOperations;

public sealed record GetWarehouseOperationsQuery(DashboardScope Scope,
    DateTimeOffset FromUtc, DateTimeOffset ToUtc, DateTimeOffset AsOfUtc)
    : IQuery<DashboardWarehouseOperations>;

public interface IWarehouseDashboardReadService
{
    Task<DashboardWarehouseOperations> GetAsync(GetWarehouseOperationsQuery query, CancellationToken cancellationToken);
}

internal sealed class GetWarehouseOperationsQueryHandler(IWarehouseDashboardReadService service)
    : IQueryHandler<GetWarehouseOperationsQuery, DashboardWarehouseOperations>
{
    public Task<DashboardWarehouseOperations> Handle(GetWarehouseOperationsQuery request, CancellationToken cancellationToken) =>
        service.GetAsync(request, cancellationToken);
}

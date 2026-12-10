using CrateSync.Platform.BuildingBlocks.Application.Queries;
using CrateSync.Platform.Dashboard.Contracts;

namespace CrateSync.Platform.Dashboard.Application.Operations.GetOperations;

public sealed record GetDashboardOperationsQuery(DashboardScope Scope, DateOnly From, DateOnly To,
    TimeZoneInfo Zone, DateTimeOffset AsOfUtc, bool IncludeTenantLogistics) : IQuery<DashboardOperations>;

public interface IDashboardOperationsReadService
{
    Task<DashboardOperations> GetAsync(GetDashboardOperationsQuery query, CancellationToken cancellationToken);
}

internal sealed class GetDashboardOperationsQueryHandler(IDashboardOperationsReadService service)
    : IQueryHandler<GetDashboardOperationsQuery, DashboardOperations>
{
    public Task<DashboardOperations> Handle(GetDashboardOperationsQuery request, CancellationToken cancellationToken) =>
        service.GetAsync(request, cancellationToken);
}

using CrateSync.Platform.BuildingBlocks.Application.Queries;
using CrateSync.Platform.Dashboard.Contracts;

namespace CrateSync.Platform.Dashboard.Application.Alerts.GetOperationalAlerts;

public sealed record GetOperationalAlertsQuery(
    DashboardScope Scope,
    bool IncludeCollections,
    DateTimeOffset AsOfUtc) : IQuery<OperationalAlerts>;

public interface IOperationalAlertsReader
{
    Task<OperationalAlerts> GetAsync(
        GetOperationalAlertsQuery query,
        CancellationToken cancellationToken);
}

internal sealed class GetOperationalAlertsQueryHandler(
    IOperationalAlertsReader reader)
    : IQueryHandler<GetOperationalAlertsQuery, OperationalAlerts>
{
    public Task<OperationalAlerts> Handle(
        GetOperationalAlertsQuery request,
        CancellationToken cancellationToken) =>
        reader.GetAsync(request, cancellationToken);
}

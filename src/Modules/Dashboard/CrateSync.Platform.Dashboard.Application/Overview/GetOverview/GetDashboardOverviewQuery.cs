using CrateSync.Platform.BuildingBlocks.Application.Queries;
using CrateSync.Platform.Dashboard.Application.Abstractions;
using CrateSync.Platform.Dashboard.Contracts;

namespace CrateSync.Platform.Dashboard.Application.Overview.GetOverview;

public sealed record GetDashboardOverviewQuery(DashboardScope Scope, bool IncludeCollections,
    DateOnly From, DateOnly To, DateTimeOffset FromUtc, DateTimeOffset ToUtc,
    DateTimeOffset AsOfUtc) : IQuery<DashboardOverview>;

internal sealed class GetDashboardOverviewQueryHandler(IDashboardReadService readService)
    : IQueryHandler<GetDashboardOverviewQuery, DashboardOverview>
{
    public Task<DashboardOverview> Handle(GetDashboardOverviewQuery request, CancellationToken cancellationToken) =>
        readService.GetOverviewAsync(request.Scope, request.IncludeCollections, request.From, request.To,
            request.FromUtc, request.ToUtc, request.AsOfUtc, cancellationToken);
}

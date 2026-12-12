using CrateSync.Platform.Dashboard.Application.Alerts.GetOperationalAlerts;
using CrateSync.Platform.Dashboard.Application.Abstractions;
using CrateSync.Platform.Dashboard.Application.Operations.GetOperations;
using CrateSync.Platform.Dashboard.Infrastructure.Read;
using CrateSync.Platform.Dashboard.Application.Warehouses.GetWarehouseOperations;
using Microsoft.Extensions.DependencyInjection;

namespace CrateSync.Platform.Dashboard.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddDashboardInfrastructure(this IServiceCollection services)
    {
        services.AddScoped<IDashboardReadService, DashboardReadService>();
        services.AddScoped<IOperationalAlertsReader, OperationalAlertsReader>();
        services.AddScoped<IDashboardOperationsReadService, DashboardOperationsReadService>();
        services.AddScoped<IWarehouseDashboardReadService, WarehouseDashboardReadService>();
        services.AddScoped<IFinanceDashboardDetailsReader, FinanceDashboardDetailsReader>();
        return services;
    }
}

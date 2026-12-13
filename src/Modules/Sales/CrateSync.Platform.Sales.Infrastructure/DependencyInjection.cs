using CrateSync.Platform.Sales.Application.Outbox.RetryOutboxMessage;
using CrateSync.Platform.Sales.Application.Outbox.GetOutboxStatus;
using CrateSync.Platform.BuildingBlocks.Application.Events;
using CrateSync.Platform.Sales.Infrastructure.Outbox;
using CrateSync.Platform.Sales.Application.Orders.ConfirmOrder;
using CrateSync.Platform.Sales.Application.Abstractions;
using CrateSync.Platform.Sales.Infrastructure.Persistence;
using CrateSync.Platform.Sales.Infrastructure.Read;
using CrateSync.Platform.Sales.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CrateSync.Platform.Sales.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddSalesInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString =
            configuration.GetConnectionString("CrateSync")
            ?? throw new InvalidOperationException(
                "Connection string 'Database' was not found.");

        services.AddDbContext<SalesDbContext>(options =>
        {
            options.UseSqlServer(
                connectionString,
                sql =>
                {
                    sql.MigrationsHistoryTable(
                        "__EFMigrationsHistory",
                        "sales");
                });
        });

        services.AddScoped<ISalesOrderRepository, SalesOrderRepository>();

        services.AddScoped<ISalesUnitOfWork, SalesUnitOfWork>();

        services.AddScoped<ISalesOrderReadService, SalesOrderReadService>();

        services.AddScoped<ISalesConfirmationService, SalesConfirmationService>();
        services.AddScoped<IOutboxDispatcher, SalesOutboxDispatcher>();
        services.AddScoped<IOutboxRetention, SalesOutboxRetention>();
        services.AddScoped<IOutboxStatusReader, OutboxStatusReader>();
        services.AddScoped<IOutboxRetryScheduler, OutboxRetryScheduler>();
        return services;
    }
}

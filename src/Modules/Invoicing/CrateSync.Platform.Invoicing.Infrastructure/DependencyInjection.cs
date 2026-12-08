using CrateSync.Platform.Invoicing.Application.Abstractions;
using CrateSync.Platform.Invoicing.Contracts;
using CrateSync.Platform.Invoicing.Infrastructure.Persistence;
using CrateSync.Platform.Invoicing.Infrastructure.Read;
using CrateSync.Platform.Invoicing.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CrateSync.Platform.Invoicing.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInvoicingInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("CrateSync")
            ?? throw new InvalidOperationException("Connection string 'CrateSync' was not found.");

        services.AddDbContext<InvoicingDbContext>(options => options.UseSqlServer(
            connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "invoicing")));
        services.AddScoped<ICustomerInvoiceRepository, CustomerInvoiceRepository>();
        services.AddScoped<IInvoicingUnitOfWork, InvoicingUnitOfWork>();
        services.AddScoped<ICustomerInvoiceProvider, CustomerInvoiceProvider>();
        services.AddScoped<IInvoiceIssuanceService, InvoiceIssuanceService>();
        return services;
    }
}

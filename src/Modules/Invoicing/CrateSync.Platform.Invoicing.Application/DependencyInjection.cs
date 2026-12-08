using Microsoft.Extensions.DependencyInjection;

namespace CrateSync.Platform.Invoicing.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddInvoicingApplication(this IServiceCollection services)
    {
        services.AddMediatR(configuration =>
            configuration.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));
        return services;
    }
}

using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace CrateSync.Platform.Api.IntegrationTests.Infrastructure;

public sealed class ModuleValidatorRegistrationTests
{
    [Theory]
    [InlineData("Catalog")]
    [InlineData("Finance")]
    [InlineData("InboundLogistics")]
    [InlineData("Inventory")]
    [InlineData("Sales")]
    [InlineData("Tenancy")]
    [InlineData("TradingPartners")]
    [InlineData("Warehousing")]
    public void Every_concrete_validator_is_registered(string module)
    {
        var assembly = System.Reflection.Assembly.Load($"CrateSync.Platform.{module}.Application");
        var registration = assembly.GetType($"CrateSync.Platform.{module}.Application.DependencyInjection", throwOnError: true)!;
        var method = registration.GetMethod($"Add{module}Application", [typeof(IServiceCollection)]);
        method.ShouldNotBeNull();

        var services = new ServiceCollection();
        method!.Invoke(null, [services]);

        var validators = assembly.GetTypes()
            .Where(type => !type.IsAbstract && !type.IsInterface && !type.ContainsGenericParameters)
            .SelectMany(type => type.GetInterfaces()
                .Where(contract => contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IValidator<>))
                .Select(contract => (Contract: contract, Implementation: type)))
            .ToArray();

        validators.ShouldNotBeEmpty();
        foreach (var entry in validators)
        {
            services.Any(descriptor => descriptor.ServiceType == entry.Contract &&
                descriptor.ImplementationType == entry.Implementation).ShouldBeTrue(
                    $"Missing registration: {entry.Implementation.FullName}");
        }
    }
}

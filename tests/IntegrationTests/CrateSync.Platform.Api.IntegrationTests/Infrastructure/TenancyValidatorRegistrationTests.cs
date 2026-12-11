using CrateSync.Platform.Tenancy.Application;
using CrateSync.Platform.Tenancy.Application.Tenants.UpdateCompanySettings;
using CrateSync.Platform.Tenancy.Application.Tenants.UpdateRegionalSettings;
using CrateSync.Platform.Tenancy.Application.Tenants.UpdateTerminology;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace CrateSync.Platform.Api.IntegrationTests.Infrastructure;

public sealed class TenancyValidatorRegistrationTests
{
    [Fact]
    public void Registers_all_validators_required_by_the_settings_patch_handler()
    {
        var services = new ServiceCollection();
        services.AddTenancyApplication();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        scope.ServiceProvider.GetRequiredService<IValidator<UpdateCompanySettingsCommand>>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<IValidator<UpdateRegionalSettingsCommand>>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<IValidator<UpdateTerminologyCommand>>().ShouldNotBeNull();
    }

    [Fact]
    public void Registers_every_concrete_tenancy_validator_including_internal_types()
    {
        var services = new ServiceCollection();
        services.AddTenancyApplication();
        var assembly = typeof(UpdateCompanySettingsCommand).Assembly;

        var contracts = assembly.GetTypes()
            .Where(type => !type.IsAbstract && !type.IsInterface && !type.ContainsGenericParameters)
            .SelectMany(type => type.GetInterfaces()
                .Where(contract => contract.IsGenericType &&
                    contract.GetGenericTypeDefinition() == typeof(IValidator<>))
                .Select(contract => (Contract: contract, Implementation: type)))
            .ToArray();

        contracts.ShouldNotBeEmpty();
        foreach (var entry in contracts)
        {
            services.Any(descriptor => descriptor.ServiceType == entry.Contract &&
                descriptor.ImplementationType == entry.Implementation).ShouldBeTrue(
                    $"Missing validator registration: {entry.Implementation.FullName}");
        }
    }
}

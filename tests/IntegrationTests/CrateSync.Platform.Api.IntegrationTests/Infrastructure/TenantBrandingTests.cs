using System.Data.Common;
using CrateSync.Platform.BuildingBlocks.Application.Persistence;
using CrateSync.Platform.Tenancy.Application.Abstractions;
using CrateSync.Platform.Tenancy.Domain.Branding;
using CrateSync.Platform.Tenancy.Infrastructure;
using CrateSync.Platform.Tenancy.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace CrateSync.Platform.Api.IntegrationTests.Infrastructure;

public sealed class TenantBrandingTests
{
    [Fact]
    public void Model_Should_Map_Assets_With_Tenant_Scoped_Composite_Key()
    {
        var options = new DbContextOptionsBuilder<TenancyDbContext>()
            .UseSqlServer("Server=localhost;Database=CrateSyncModelTests;Integrated Security=True;TrustServerCertificate=True")
            .Options;

        using var context = new TenancyDbContext(options);
        var entity = context.Model.FindEntityType(typeof(TenantAsset));
        entity.ShouldNotBeNull();

        entity.GetTableName().ShouldBe("TenantAssets");
        entity.GetSchema().ShouldBe("tenancy");
        entity.FindPrimaryKey()!.Properties.Select(property => property.Name)
            .ToArray().ShouldBe(new[] { nameof(TenantAsset.TenantId), nameof(TenantAsset.AssetType) });
        entity.FindProperty(nameof(TenantAsset.Content))!.GetColumnType().ShouldBe("varbinary(max)");
    }

    [Fact]
    public async Task Upload_Should_Reject_Invalid_And_Oversized_Files_Before_Database_Access()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:CrateSync"] =
                    "Server=localhost;Database=CrateSyncModelTests;Integrated Security=True;TrustServerCertificate=True"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ISqlConnectionFactory, UnavailableConnectionFactory>();
        services.AddTenancyInfrastructure(configuration);

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITenantLogoService>();
        var cancellationToken = TestContext.Current.CancellationToken;

        using var invalid = new MemoryStream("not an image"u8.ToArray());
        var invalidError = await service.UploadAsync(Guid.NewGuid(), invalid, cancellationToken);
        invalidError.ShouldNotBeNullOrWhiteSpace();

        using var oversized = new MemoryStream(new byte[TenantAsset.MaximumBytes + 1]);
        var oversizedError = await service.UploadAsync(Guid.NewGuid(), oversized, cancellationToken);
        oversizedError.ShouldNotBeNullOrWhiteSpace();
    }

    private sealed class UnavailableConnectionFactory : ISqlConnectionFactory
    {
        public Task<DbConnection> OpenConnectionAsync(
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Invalid uploads must not access the database.");
    }
}

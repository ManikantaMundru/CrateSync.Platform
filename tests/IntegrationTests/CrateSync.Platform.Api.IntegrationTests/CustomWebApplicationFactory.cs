using CrateSync.Platform.Reports.Infrastructure.Persistence;
using CrateSync.Platform.Catalog.Infrastructure.Persistence;
using CrateSync.Platform.Warehousing.Infrastructure.Persistence;
using CrateSync.Platform.TradingPartners.Infrastructure.Persistence;
using CrateSync.Platform.Tenancy.Infrastructure.Persistence;
using CrateSync.Platform.Finance.Infrastructure.Persistence;
using CrateSync.Platform.Invoicing.Infrastructure.Persistence;
using CrateSync.Platform.Identity.Infrastructure.Persistence;
using CrateSync.Platform.Api.Authorization;
using CrateSync.Platform.Api.IntegrationTests.Infrastructure;
using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.InboundLogistics.Infrastructure.Persistence;
using CrateSync.Platform.Inventory.Infrastructure.Persistence;
using CrateSync.Platform.Sales.Infrastructure.Persistence;
using CrateSync.Platform.Tenancy.Application.Abstractions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using CrateSync.Platform.BuildingBlocks.Application.Persistence;

namespace CrateSync.Platform.Api.IntegrationTests;

public sealed class CustomWebApplicationFactory
    : WebApplicationFactory<Program>
{
    private readonly SemaphoreSlim _initializationLock =
        new(1, 1);

    private bool _initialized;

    public CustomWebApplicationFactory()
    {
        TenantId = Guid.NewGuid();

        var baseConnectionString =
            Environment.GetEnvironmentVariable(
                "CRATESYNC_TEST_CONNECTION_STRING")
            ?? @"Server=(localdb)\MSSQLLocalDB;Integrated Security=true;TrustServerCertificate=true;";

        var builder =
            new SqlConnectionStringBuilder(baseConnectionString)
            {
                InitialCatalog =
                    $"CrateSyncTests_{Guid.NewGuid():N}"
            };

        ConnectionString = builder.ConnectionString;
    }

    public Guid TenantId { get; }

    public string ConnectionString { get; }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        // Minimal hosting reads connection strings before ConfigureWebHost's
        // application configuration callbacks run. DeferredHostBuilder forwards
        // host configuration as entry-point arguments, making these values available early.
        builder.ConfigureHostConfiguration(configuration =>
            configuration.AddInMemoryCollection(TestConfiguration()));

        return base.CreateHost(builder);
    }

    private Dictionary<string, string?> TestConfiguration() => new()
    {
        ["Outbox:Enabled"] = "false",
        ["Reports:Scheduling:Enabled"] = "false",
        ["Reports:Email:Enabled"] = "false",
        ["ConnectionStrings:Database"] = ConnectionString,
        ["ConnectionStrings:CrateSync"] = ConnectionString
    };

    protected override void ConfigureWebHost(
        IWebHostBuilder builder)
    {
        builder.UseEnvironment("IntegrationTests");

        builder.ConfigureAppConfiguration(
            (_, configurationBuilder) =>
            {
                configurationBuilder.AddInMemoryCollection(TestConfiguration());
            });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<ITenantContext>();
            services.RemoveAll<ITenantReadService>();
            services.RemoveAll<ICurrentTenantAccessService>();

            services
                .AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme =
                        TestAuthHandler.SchemeName;
                    options.DefaultChallengeScheme =
                        TestAuthHandler.SchemeName;
                })
                .AddScheme<
                    AuthenticationSchemeOptions,
                    TestAuthHandler>(
                    TestAuthHandler.SchemeName,
                    _ => { });

            services.AddSingleton<ITenantContext>(
                new TestTenantContext(TenantId));

            services.AddSingleton<
                ITenantReadService,
                AlwaysActiveTenantReadService>();

            services.AddSingleton<
                ICurrentTenantAccessService,
                TestCurrentTenantAccessService>();
        });
    }

    public async Task ResetAsync()
    {
        await EnsureInitializedAsync();

        using var scope = Services.CreateScope();

        var sales =
            scope.ServiceProvider
                .GetRequiredService<SalesDbContext>();

        var inventory =
            scope.ServiceProvider
                .GetRequiredService<InventoryDbContext>();

        var logistics =
            scope.ServiceProvider
                .GetRequiredService<InboundLogisticsDbContext>();

        VerifyTestDatabase(sales);
        VerifyTestDatabase(inventory);
        VerifyTestDatabase(logistics);

        await sales.Database.ExecuteSqlRawAsync(
            """
            DELETE FROM sales.OutboxMessages;
            DELETE FROM sales.SalesOrderLines;
            DELETE FROM sales.SalesOrders;
            """);

        await inventory.Database.ExecuteSqlRawAsync(
            """
            DELETE FROM inventory.SellingPriceChanges;
            DELETE FROM inventory.WarehouseTransfers;
            DELETE FROM inventory.StockMovements;
            DELETE FROM inventory.StockReservations;
            DELETE FROM inventory.InventoryBalances;
            """);

        await logistics.Database.ExecuteSqlRawAsync(
            """
            DELETE FROM logistics.ShipmentReceipts;
            DELETE FROM logistics.ShipmentDeliveryAllocations;
            DELETE FROM logistics.ShipmentDeliveries;
            DELETE FROM logistics.RegulatorySamples;
            DELETE FROM logistics.InboundShipmentLines;
            DELETE FROM logistics.InboundShipments;
            DELETE FROM catalog.ProductVarieties;
            DELETE FROM catalog.Products;
            DELETE FROM warehousing.Warehouses;
            """);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && _initialized)
        {
            try
            {
                using var scope = Services.CreateScope();

                var sales =
                    scope.ServiceProvider
                        .GetRequiredService<SalesDbContext>();

                VerifyTestDatabase(sales);
                sales.Database.EnsureDeleted();
            }
            catch
            {
                // Cleanup must not hide the test result.
            }

            _initializationLock.Dispose();
        }

        base.Dispose(disposing);
    }

    private void VerifyTestDatabase(DbContext context) =>
        VerifyConnectionString(context.Database.GetDbConnection().ConnectionString);

    private void VerifyConnectionString(string connectionString)
    {
        var expected = new SqlConnectionStringBuilder(ConnectionString);
        var actual = new SqlConnectionStringBuilder(connectionString);
        if (!expected.InitialCatalog.StartsWith("CrateSyncTests_", StringComparison.Ordinal) ||
            !string.Equals(expected.InitialCatalog, actual.InitialCatalog, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(expected.DataSource, actual.DataSource, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Integration tests must use their dedicated generated test database.");
        }
    }

    private async Task EnsureInitializedAsync()
    {
        if (_initialized)
            return;

        await _initializationLock.WaitAsync();

        try
        {
            if (_initialized)
                return;

            using var scope = Services.CreateScope();

            var logistics = scope.ServiceProvider.GetRequiredService<InboundLogisticsDbContext>();
            var inventory = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
            var sales = scope.ServiceProvider.GetRequiredService<SalesDbContext>();

            // Fail closed before migrations, resets or deletion if configuration
            // unexpectedly resolves to any database other than this factory's.
            VerifyTestDatabase(logistics);
            VerifyTestDatabase(inventory);
            VerifyTestDatabase(sales);

            // Initialize every API-owned schema, including reference data and
            // Finance credit policies used by Sales confirmation.
            DbContext[] prerequisites =
            [
                scope.ServiceProvider.GetRequiredService<TenancyDbContext>(),
                scope.ServiceProvider.GetRequiredService<CrateSyncIdentityDbContext>(),
                scope.ServiceProvider.GetRequiredService<CatalogDbContext>(),
                scope.ServiceProvider.GetRequiredService<TradingPartnersDbContext>(),
                scope.ServiceProvider.GetRequiredService<WarehousingDbContext>()
            ];
            foreach (var context in prerequisites)
            {
                VerifyTestDatabase(context);
                await context.Database.MigrateAsync();
            }

            await logistics.Database.MigrateAsync();
            // Inventory origin must exist before Sales origin backfill; Sales batch
            // snapshots must exist before Inventory legacy reconciliation.
            // Migrate only forward, including when initialization is retried.
            const string inventoryPrerequisite = "20261125220000_AddStockAgeing";
            var appliedInventory = await inventory.Database.GetAppliedMigrationsAsync();
            if (!appliedInventory.Contains(inventoryPrerequisite))
            {
                await inventory.GetService<IMigrator>().MigrateAsync(inventoryPrerequisite);
            }

            await sales.Database.MigrateAsync();
            await inventory.Database.MigrateAsync();

            var finance = scope.ServiceProvider.GetRequiredService<FinanceDbContext>();
            var invoicing = scope.ServiceProvider.GetRequiredService<InvoicingDbContext>();
            VerifyTestDatabase(finance);
            VerifyTestDatabase(invoicing);
            await finance.Database.MigrateAsync();
            await invoicing.Database.MigrateAsync();
            var reports = scope.ServiceProvider.GetRequiredService<ReportsDbContext>();
            VerifyTestDatabase(reports);
            await reports.Database.MigrateAsync();

            await using (var connection = await scope.ServiceProvider
                .GetRequiredService<ISqlConnectionFactory>()
                .OpenConnectionAsync())
            {
                VerifyConnectionString(connection.ConnectionString);
            }

            _initialized = true;
        }
        finally
        {
            _initializationLock.Release();
        }
    }
}

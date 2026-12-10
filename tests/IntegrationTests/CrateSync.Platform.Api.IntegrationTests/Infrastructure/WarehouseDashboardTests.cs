using CrateSync.Platform.Dashboard.Contracts;
using Shouldly;
using Xunit;

namespace CrateSync.Platform.Api.IntegrationTests.Infrastructure;

public sealed class WarehouseDashboardTests
{
    [Fact]
    public void Warehouse_projection_scope_cannot_expand()
    {
        var tenant = Guid.NewGuid();
        var administered = Guid.NewGuid();
        var scope = new DashboardScope(tenant, false, [administered]);

        scope.Includes(administered).ShouldBeTrue();
        scope.Includes(Guid.NewGuid()).ShouldBeFalse();
        Should.Throw<UnauthorizedAccessException>(() => scope.Restrict(Guid.NewGuid()));
    }

    [Fact]
    public void Empty_scope_never_implies_all_warehouses()
    {
        var scope = new DashboardScope(Guid.NewGuid(), false, []);
        scope.IsEmpty.ShouldBeTrue();
        scope.TenantWide.ShouldBeFalse();
    }

    [Fact]
    public void Receipt_method_currency_is_kept_separate()
    {
        var receipts = new[]
        {
            new WarehousePaymentMethod("INR", "Cash", 1000m, 2),
            new WarehousePaymentMethod("ZAR", "Cash", 500m, 1)
        };

        receipts.Where(row => row.Currency == "INR").Sum(row => row.Amount).ShouldBe(1000m);
        receipts.Where(row => row.Currency == "ZAR").Sum(row => row.Amount).ShouldBe(500m);
    }

    [Fact]
    public void Unknown_stock_receipt_date_is_preserved()
    {
        var batch = new WarehouseAgeingBatch(Guid.NewGuid(), Guid.NewGuid(), "Warehouse",
            "Apple", "Gala", "ZA", null, 20, null);

        batch.OriginalReceivedAtUtc.ShouldBeNull();
        batch.Available.ShouldBe(20L);
    }
}

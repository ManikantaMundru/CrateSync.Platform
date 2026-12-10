using CrateSync.Platform.Dashboard.Contracts;
using Shouldly;
using Xunit;

namespace CrateSync.Platform.Api.IntegrationTests.Infrastructure;

public sealed class DashboardFoundationTests
{
    [Fact]
    public void Warehouse_scope_cannot_expand_to_an_unassigned_warehouse()
    {
        var tenantId = Guid.NewGuid();
        var warehouseId = Guid.NewGuid();
        var scope = new DashboardScope(tenantId, false, [warehouseId]);

        scope.Includes(warehouseId).ShouldBeTrue();
        scope.IsEmpty.ShouldBeFalse();
        Should.Throw<UnauthorizedAccessException>(() => scope.Restrict(Guid.NewGuid()));
        scope.Restrict(warehouseId).TenantId.ShouldBe(tenantId);
    }

    [Fact]
    public void Empty_assignment_is_not_tenant_wide_access()
    {
        var scope = new DashboardScope(Guid.NewGuid(), false, []);

        scope.IsEmpty.ShouldBeTrue();
        scope.Includes(Guid.NewGuid()).ShouldBeFalse();
    }

    [Fact]
    public void Tenant_wide_scope_can_be_restricted_to_one_warehouse()
    {
        var tenantId = Guid.NewGuid();
        var warehouseId = Guid.NewGuid();
        var scope = new DashboardScope(tenantId, true, []);

        var restricted = scope.Restrict(warehouseId);
        restricted.TenantWide.ShouldBeFalse();
        restricted.TenantId.ShouldBe(tenantId);
        restricted.WarehouseIds.ShouldBe(new[] { warehouseId });
    }

    [Fact]
    public void Net_collections_exclude_completed_refunds()
    {
        var currency = new DashboardCurrencySummary("INR", 1000m, 900m, 150m, 100m, 50m, 0m);

        currency.NetCollections.ShouldBe(750m);
        currency.GrossCollections.ShouldBe(900m);
    }
}

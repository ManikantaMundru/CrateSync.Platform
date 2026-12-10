using CrateSync.Platform.Dashboard.Contracts;
using CrateSync.Platform.Identity.Domain.Authorization;
using Shouldly;
using Xunit;

namespace CrateSync.Platform.Api.IntegrationTests.Infrastructure;

public sealed class DashboardOperationsTests
{
    [Theory]
    [InlineData(TenantRole.TenantOwner, true)]
    [InlineData(TenantRole.TenantAdmin, true)]
    [InlineData(TenantRole.Finance, false)]
    [InlineData(TenantRole.Viewer, false)]
    public void Operational_analytics_require_operations_and_invoice_permissions(TenantRole role, bool expected)
    {
        var roles = new[] { role };
        var allowed = TenantPermissions.Grants(roles, TenantPermission.ManageOperations)
            && TenantPermissions.Grants(roles, TenantPermission.ViewCustomerInvoices);

        allowed.ShouldBe(expected);
    }

    [Fact]
    public void Warehouse_filter_removes_tenant_wide_logistics_scope()
    {
        var scope = new DashboardScope(Guid.NewGuid(), true, []);
        var restricted = scope.Restrict(Guid.NewGuid());

        restricted.TenantWide.ShouldBeFalse();
        restricted.WarehouseIds.Length.ShouldBe(1);
    }

    [Fact]
    public void Net_collection_trend_can_be_negative_on_refund_only_day()
    {
        var point = new DashboardTrendPoint(new DateOnly(2026, 12, 10), "INR", 0m, -500m);

        point.GrossSales.ShouldBe(0m);
        point.NetCollections.ShouldBe(-500m);
    }
}

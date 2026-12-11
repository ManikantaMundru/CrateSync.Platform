using CrateSync.Platform.Api.Orchestration;
using CrateSync.Platform.Finance.Application.Profitability;
using CrateSync.Platform.Identity.Domain.Authorization;
using Shouldly;
using Xunit;

namespace CrateSync.Platform.Api.IntegrationTests.Infrastructure;

public sealed class FinanceDashboardTests
{
    [Theory]
    [InlineData(TenantRole.TenantOwner, true)]
    [InlineData(TenantRole.Finance, true)]
    [InlineData(TenantRole.TenantAdmin, false)]
    [InlineData(TenantRole.Viewer, false)]
    public void Finance_dashboard_requires_cost_and_margin_permissions(TenantRole role, bool expected)
    {
        var roles = new[] { role };
        (TenantPermissions.Grants(roles, TenantPermission.ViewCosts) &&
            TenantPermissions.Grants(roles, TenantPermission.ViewMargins)).ShouldBe(expected);
    }

    [Fact]
    public void Missing_costs_do_not_become_zero_cost_profit()
    {
        var sale = CreateSale();
        var line = ProfitabilityCalculator.Calculate(sale, null, null, "Missing cost");
        var summary = FinanceDashboardAggregator.Summarize("INR", new[] { line });

        summary.NetRevenue.ShouldBe(1000m);
        summary.UncostedLines.ShouldBe(1);
        summary.GrossProfit.ShouldBeNull();
        summary.MarginPercent.ShouldBeNull();
    }

    [Fact]
    public void Fully_paid_costed_sales_have_collected_profit()
    {
        var sale = CreateSale();
        var line = ProfitabilityCalculator.Calculate(sale, 60m, "INR", null);
        var summary = FinanceDashboardAggregator.Summarize("INR", new[] { line });

        summary.GrossProfit.ShouldBe(400m);
        summary.MarginPercent.ShouldBe(40m);
        summary.CollectedGrossProfit.ShouldBe(400m);
        summary.PendingCollectionProfit.ShouldBe(0m);
    }

    private static ProfitabilitySale CreateSale()
    {
        var now = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        return new ProfitabilitySale(
            Guid.NewGuid(), Guid.NewGuid(), "SO-1", now,
            Guid.NewGuid(), "Customer", Guid.NewGuid(), "Warehouse",
            Guid.NewGuid(), "Apple", "Gala", Guid.NewGuid(), "Batch",
            Guid.NewGuid(), 10, 100m, "INR", Guid.NewGuid(), "INV-1",
            3, "INR", 1000m, 1000m, 1000m, now, 1000m, 0m, 0m, 0, 1000m);
    }
}

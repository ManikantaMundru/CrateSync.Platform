using CrateSync.Platform.Api.Controllers;
using CrateSync.Platform.Dashboard.Contracts;
using CrateSync.Platform.Identity.Domain.Authorization;
using Shouldly;
using Xunit;

namespace CrateSync.Platform.Api.IntegrationTests.Infrastructure;

public sealed class ExecutiveDashboardTests
{
    [Theory]
    [InlineData(TenantRole.TenantOwner, true)]
    [InlineData(TenantRole.Finance, false)]
    [InlineData(TenantRole.TenantAdmin, false)]
    [InlineData(TenantRole.Viewer, false)]
    public void Executive_view_requires_both_operational_and_financial_permissions(TenantRole role, bool expected)
    {
        var roles = new[] { role };
        (TenantPermissions.Grants(roles, TenantPermission.ManageOperations) &&
            TenantPermissions.Grants(roles, TenantPermission.ViewCosts) &&
            TenantPermissions.Grants(roles, TenantPermission.ViewMargins)).ShouldBe(expected);
    }

    [Theory]
    [InlineData(0, "0–30 days")]
    [InlineData(30, "0–30 days")]
    [InlineData(31, "31–60 days")]
    [InlineData(61, "61–90 days")]
    [InlineData(91, "Over 90 days")]
    [InlineData(-1, "Future invoice date")]
    public void Supplier_invoice_age_does_not_assume_due_date(int days, string expected)
    {
        var now = new DateTimeOffset(2026, 12, 11, 0, 0, 0, TimeSpan.Zero);
        DashboardController.InvoiceAge(now.AddDays(-days), now).ShouldBe(expected);
    }

    [Fact]
    public void Cash_categories_preserve_currency_and_refund_direction()
    {
        var receipt = new FinanceCashBreakdown("INR", "Customer receipt", "Cash", 1000m, 1);
        var refund = new FinanceCashBreakdown("INR", "Customer refund", "Cash", 200m, 1);
        var summary = new FinanceCashSummary("INR", receipt.Amount, refund.Amount);

        summary.NetMovement.ShouldBe(800m);
    }
}

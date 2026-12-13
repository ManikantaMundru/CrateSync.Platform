using CrateSync.Platform.Identity.Domain.Authorization;
using Shouldly;
using Xunit;

namespace CrateSync.Platform.Identity.Tests.Domain;

public sealed class TenantPermissionsTests
{
    [Theory]
    [InlineData(TenantRole.TenantOwner, true)]
    [InlineData(TenantRole.TenantAdmin, false)]
    [InlineData(TenantRole.Finance, false)]
    [InlineData(TenantRole.Viewer, false)]
    public void Activity_history_is_reserved_for_tenant_owners(TenantRole role, bool expected)
    {
        TenantPermissions.Grants([role], TenantPermission.ViewActivityHistory).ShouldBe(expected);
    }

    [Fact]
    public void Owner_has_all_defined_permissions()
    {
        foreach (var permission in Enum.GetValues<TenantPermission>())
            TenantPermissions.Grants([TenantRole.TenantOwner], permission).ShouldBeTrue();
    }

    [Theory]
    [InlineData(TenantRole.TenantAdmin)]
    [InlineData(TenantRole.Viewer)]
    public void Operational_roles_cannot_access_financial_permissions(TenantRole role)
    {
        foreach (var permission in Enum.GetValues<TenantPermission>())
            if (permission != TenantPermission.ManageOperations && permission != TenantPermission.ViewCustomerInvoices &&
                permission != TenantPermission.RecordCustomerPayments)
                TenantPermissions.Grants([role], permission).ShouldBeFalse();
    }

    [Theory]
    [InlineData(TenantRole.TenantOwner, true)]
    [InlineData(TenantRole.Finance, true)]
    [InlineData(TenantRole.TenantAdmin, true)]
    [InlineData(TenantRole.Viewer, false)]
    public void Customer_invoice_access_is_independent_of_cost_access(TenantRole role, bool expected)
    {
        TenantPermissions.Grants([role], TenantPermission.ViewCustomerInvoices).ShouldBe(expected);
    }

    [Theory]
    [InlineData(TenantRole.TenantOwner, true)]
    [InlineData(TenantRole.TenantAdmin, true)]
    [InlineData(TenantRole.Finance, true)]
    [InlineData(TenantRole.Viewer, false)]
    public void Payment_collection_is_independent_of_finance_administration(TenantRole role, bool expected)
    {
        TenantPermissions.Grants([role], TenantPermission.RecordCustomerPayments).ShouldBe(expected);
    }

    [Fact]
    public void Finance_cannot_manage_operations_or_roles()
    {
        TenantPermissions.Grants([TenantRole.Finance], TenantPermission.ViewCosts).ShouldBeTrue();
        TenantPermissions.Grants([TenantRole.Finance], TenantPermission.ManageCosts).ShouldBeTrue();
        TenantPermissions.Grants([TenantRole.Finance], TenantPermission.ViewMargins).ShouldBeTrue();
        TenantPermissions.Grants([TenantRole.Finance], TenantPermission.ManageOperations).ShouldBeFalse();
        TenantPermissions.Grants([TenantRole.Finance], TenantPermission.ManageFinancialRoles).ShouldBeFalse();
    }
}

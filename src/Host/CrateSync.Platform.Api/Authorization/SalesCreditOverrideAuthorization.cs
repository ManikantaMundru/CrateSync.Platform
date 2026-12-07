using System.Security.Claims;
using CrateSync.Platform.Identity.Domain.Authorization;
using CrateSync.Platform.Sales.Application.Orders.ConfirmOrder;

namespace CrateSync.Platform.Api.Authorization;

internal sealed class SalesCreditOverrideAuthorization(ICurrentTenantAccessService access, IHttpContextAccessor context) : ISalesCreditOverrideAuthorization
{
    public async Task<bool> CanOverrideAsync(Guid actor, CancellationToken ct)
    {
        var user=context.HttpContext?.User;
        return user?.Identity?.IsAuthenticated==true &&
            Guid.TryParse(user.FindFirstValue("sub") ?? user.FindFirstValue(ClaimTypes.NameIdentifier),out var actual) &&
            actor==actual && await access.HasPermissionAsync(TenantPermission.ManageFinancialRoles,ct);
    }
}

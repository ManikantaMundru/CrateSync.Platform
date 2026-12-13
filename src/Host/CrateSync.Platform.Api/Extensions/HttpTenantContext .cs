using System.Security.Claims;
using CrateSync.Platform.BuildingBlocks.Application;

namespace CrateSync.Platform.Api.Tenancy;

internal sealed class HttpTenantContext(
    IHttpContextAccessor httpContextAccessor, BackgroundReportTenant background)
    : ITenantContext
{
    private readonly IHttpContextAccessor _httpContextAccessor =
        httpContextAccessor;

    public bool HasTenant =>
        TryGetTenantId(out _);

    public Guid TenantId
    {
        get
        {
            if (TryGetTenantId(out var tenantId))
                return tenantId;

            throw new UnauthorizedAccessException(
                "Tenant identifier is missing from the authenticated user.");
        }
    }

    private bool TryGetTenantId(out Guid tenantId)
    {
        tenantId = Guid.Empty;

        if (_httpContextAccessor.HttpContext is null && background.TenantId is { } trusted)
        {
            tenantId = trusted;
            return true;
        }

        var claim = _httpContextAccessor
            .HttpContext?
            .User
            .FindFirstValue("tenant_id");

        return Guid.TryParse(claim, out tenantId);
    }
}

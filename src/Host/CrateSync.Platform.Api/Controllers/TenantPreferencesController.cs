using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.Tenancy.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CrateSync.Platform.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/tenant/preferences")]
public sealed class TenantPreferencesController(
    ITenantContext tenantContext,
    ITenantSettingsProvider provider) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        if (!tenantContext.HasTenant)
            return Forbid();

        var settings = await provider.GetAsync(tenantContext.TenantId, cancellationToken);
        return settings is null
            ? NotFound()
            : Ok(new
            {
                settings.TenantId,
                settings.BaseCurrency,
                settings.CountryCode,
                settings.Locale,
                settings.TimeZone,
                settings.DateFormat,
                settings.BrandColour,
                Terminology = settings.GetTerminology()
            });
    }
}

using System.Security.Claims;
using CrateSync.Platform.Api.Authorization;
using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.Finance.Application.Settings;
using CrateSync.Platform.Identity.Domain.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CrateSync.Platform.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/finance/settings")]
public sealed class FinanceSettingsController(
    ITenantContext tenantContext,
    ICurrentTenantAccessService accessService,
    IFinanceSettingsService settingsService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        if (!tenantContext.HasTenant ||
            !await accessService.HasPermissionAsync(TenantPermission.ManageFinance, cancellationToken))
            return Forbid();

        Response.Headers.CacheControl = "no-store";
        return Ok(await settingsService.GetAsync(tenantContext.TenantId, cancellationToken));
    }

    [HttpPut]
    [RequestSizeLimit(16 * 1024)]
    public async Task<IActionResult> Update(
        FinanceSettingsData request,
        CancellationToken cancellationToken)
    {
        if (!tenantContext.HasTenant ||
            !await accessService.HasPermissionAsync(TenantPermission.ManageFinance, cancellationToken))
            return Forbid();

        if (!Guid.TryParse(User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier), out var actor)
            || actor == Guid.Empty)
            return Forbid();

        var settings = request.Normalize();
        if (!settings.IsValid())
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid finance settings",
                Detail = "Check payment terms, document prefixes, numbering format, tax rate and text lengths."
            });

        await settingsService.SaveAsync(tenantContext.TenantId, settings, actor, cancellationToken);
        return NoContent();
    }
}

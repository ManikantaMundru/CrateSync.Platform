using CrateSync.Platform.Api.Authorization;
using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.Identity.Domain.Authorization;
using CrateSync.Platform.Reports.Application.Delivery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CrateSync.Platform.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/tenant/settings/report-email")]
public sealed class ReportEmailSettingsController(
    ITenantContext tenant, ICurrentTenantAccessService access,
    IReportEmailSettings settings, IReportEmailSender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        if (!await CanManageAsync(cancellationToken))
            return Forbid();

        Response.Headers.CacheControl = "no-store";
        var enabled = await settings.IsEnabledAsync(tenant.TenantId, cancellationToken);
        return Ok(new { enabled, platformEnabled = sender.IsEnabled, effectiveEnabled = enabled && sender.IsEnabled });
    }

    [HttpPut]
    public async Task<IActionResult> Update(UpdateRequest request, CancellationToken cancellationToken)
    {
        if (!await CanManageAsync(cancellationToken) ||
            !await access.HasPermissionAsync(TenantPermission.ManageReportEmailSettings, cancellationToken))
            return Forbid();
        if (!request.Enabled.HasValue)
            return BadRequest(new { title = "Specify whether report email is enabled." });

        await settings.SetEnabledAsync(tenant.TenantId, request.Enabled.Value, cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return Ok(new { enabled = request.Enabled.Value, platformEnabled = sender.IsEnabled,
            effectiveEnabled = request.Enabled.Value && sender.IsEnabled });
    }

    private async Task<bool> CanManageAsync(CancellationToken cancellationToken) =>
        tenant.HasTenant && await access.HasTenantAccessAsync(cancellationToken) &&
        await access.HasTenantWideReadAsync(cancellationToken) &&
        await access.HasPermissionAsync(TenantPermission.ManageReportRecipients, cancellationToken);

    public sealed record UpdateRequest(bool? Enabled);
}

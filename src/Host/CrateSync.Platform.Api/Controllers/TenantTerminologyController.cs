using CrateSync.Platform.Api.Authorization;
using CrateSync.Platform.Api.Extensions;
using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.Tenancy.Application.Tenants.UpdateTerminology;
using CrateSync.Platform.Tenancy.Contracts;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CrateSync.Platform.Api.Controllers;

[ApiController]
[Route("api/tenant/settings/terminology")]
[Authorize(Policy = AuthorizationPolicies.TenantAdmin)]
public sealed class TenantTerminologyController(
    ITenantContext tenantContext,
    ITenantSettingsProvider provider,
    ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var settings = await provider.GetAsync(tenantContext.TenantId, cancellationToken);
        return settings is null ? NotFound() : Ok(settings.GetTerminology());
    }

    [HttpPut]
    [RequestSizeLimit(16 * 1024)]
    public async Task<IActionResult> Update(
        [FromBody] Dictionary<string, string?> labels,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new UpdateTerminologyCommand(tenantContext.TenantId, labels),
            cancellationToken);

        return result.IsFailure
            ? this.ToProblem(result.Error)
            : NoContent();
    }
}

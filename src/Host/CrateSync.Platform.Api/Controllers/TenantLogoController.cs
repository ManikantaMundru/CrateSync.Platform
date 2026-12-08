using CrateSync.Platform.Api.Authorization;
using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.Tenancy.Application.Abstractions;
using CrateSync.Platform.Tenancy.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace CrateSync.Platform.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/tenant/branding/logo")]
public sealed class TenantLogoController(
    ITenantContext tenantContext,
    ITenantBrandingProvider brandingProvider,
    ITenantLogoService logoService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        if (!tenantContext.HasTenant)
            return Forbid();

        var logo = await brandingProvider.GetLogoAsync(tenantContext.TenantId, cancellationToken);
        if (logo is null)
        {
            Response.Headers.CacheControl = "no-store";
            return NotFound();
        }

        Response.Headers.CacheControl = "private, no-cache";
        Response.Headers.Vary = "Authorization";
        Response.Headers["X-Content-Type-Options"] = "nosniff";

        return File(
            logo.Content,
            logo.ContentType,
            lastModified: logo.UpdatedAtUtc,
            entityTag: new EntityTagHeaderValue($"\"{logo.ContentHash}\""));
    }

    [HttpPut]
    [Authorize(Policy = AuthorizationPolicies.TenantAdmin)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(3 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 2 * 1024 * 1024)]
    public async Task<IActionResult> Upload(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();
        var error = await logoService.UploadAsync(
            tenantContext.TenantId, stream, cancellationToken);

        return error is null
            ? NoContent()
            : BadRequest(new ProblemDetails { Title = "Invalid company logo", Detail = error });
    }

    [HttpDelete]
    [Authorize(Policy = AuthorizationPolicies.TenantAdmin)]
    public async Task<IActionResult> Remove(CancellationToken cancellationToken)
    {
        await logoService.RemoveAsync(tenantContext.TenantId, cancellationToken);
        return NoContent();
    }
}

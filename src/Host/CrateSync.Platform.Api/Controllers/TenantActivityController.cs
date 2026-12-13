using CrateSync.Platform.Api.Authorization;
using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.Identity.Domain.Authorization;
using CrateSync.Platform.Tenancy.Infrastructure.Persistence;
using CrateSync.Platform.Tenancy.Infrastructure.Persistence.Activity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CrateSync.Platform.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/tenant/activity")]
public sealed class TenantActivityController(
    ITenantContext tenantContext,
    ICurrentTenantAccessService accessService,
    TenancyDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(
        CancellationToken cancellationToken,
        int page = 1,
        int pageSize = 25)
    {
        if (!tenantContext.HasTenant ||
            !await accessService.HasPermissionAsync(TenantPermission.ViewActivityHistory, cancellationToken))
            return Forbid();

        if (page < 1 || page > 10000 || pageSize < 1 || pageSize > 100)
            return BadRequest(new { title = "Invalid page or page size." });

        var query = db.Set<ActivityEntry>().AsNoTracking()
            .Where(entry => entry.TenantId == tenantContext.TenantId);

        var rows = await query
            .OrderByDescending(entry => entry.OccurredAtUtc)
            .ThenByDescending(entry => entry.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize + 1)
            .Select(entry => new
            {
                entry.Id,
                entry.ActorId,
                entry.OccurredAtUtc,
                entry.Operation,
                entry.Method,
                entry.StatusCode,
                entry.CorrelationId
            })
            .ToListAsync(cancellationToken);

        Response.Headers.CacheControl = "no-store";
        return Ok(new { items = rows.Take(pageSize), page, pageSize, hasMore = rows.Count > pageSize });
    }
}

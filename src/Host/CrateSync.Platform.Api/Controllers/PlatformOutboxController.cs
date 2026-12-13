using CrateSync.Platform.Api.Authorization;
using CrateSync.Platform.Sales.Application.Outbox.GetOutboxStatus;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CrateSync.Platform.Api.Controllers;

[ApiController]
[Authorize(Policy = AuthorizationPolicies.SuperAdmin)]
[Route("api/platform/outbox")]
public sealed class PlatformOutboxController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(
        CancellationToken cancellationToken,
        Guid? tenantId = null,
        int page = 1,
        int pageSize = 25)
    {
        if (tenantId == Guid.Empty || page < 1 || page > 10000 ||
            pageSize < 1 || pageSize > 100)
        {
            return BadRequest(new { title = "Invalid tenant ID or pagination." });
        }

        Response.Headers.CacheControl = "no-store";

        return Ok(await sender.Send(
            new GetOutboxStatusQuery(tenantId, page, pageSize),
            cancellationToken));
    }
}

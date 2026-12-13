using CrateSync.Platform.Sales.Application.Outbox.RetryOutboxMessage;
using CrateSync.Platform.Api.Authorization;
using CrateSync.Platform.Sales.Application.Outbox.GetOutboxStatus;
using MediatR;
using System.Security.Claims;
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
    [HttpPost("{messageId:guid}/retry")]
    public async Task<IActionResult> Retry(
        Guid messageId,
        [FromBody] RetryOutboxRequest request,
        [FromServices] ILogger<PlatformOutboxController> logger,
        CancellationToken cancellationToken)
    {
        if (messageId == Guid.Empty || request.TenantId == Guid.Empty ||
            request.ExpectedAttempts < 1)
        {
            return BadRequest(new { title = "Invalid message, tenant or attempt count." });
        }

        var result = await sender.Send(
            new RetryOutboxMessageCommand(request.TenantId, messageId, request.ExpectedAttempts),
            cancellationToken);

        if (result == RetryOutboxMessageResult.Scheduled)
        {
            logger.LogInformation(
                "Outbox retry scheduled by {ActorId} for tenant {TenantId}, message {MessageId}, attempt count {Attempts}.",
                User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier),
                request.TenantId, messageId, request.ExpectedAttempts);
        }

        Response.Headers.CacheControl = "no-store";

        return result switch
        {
            RetryOutboxMessageResult.Scheduled => Accepted(new { status = "Scheduled" }),
            RetryOutboxMessageResult.NotFound => NotFound(new { title = "Outbox message not found." }),
            RetryOutboxMessageResult.Busy => Conflict(new { title = "Outbox is processing an event. Refresh and try again." }),
            RetryOutboxMessageResult.NotEligible => Conflict(new { title = "Message is no longer eligible for an expedited retry. Refresh the list." }),
            _ => throw new InvalidOperationException("Unknown outbox retry result.")
        };
    }

    public sealed record RetryOutboxRequest(Guid TenantId, int ExpectedAttempts);
}

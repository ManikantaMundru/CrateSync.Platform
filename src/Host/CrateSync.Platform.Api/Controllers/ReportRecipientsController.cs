using CrateSync.Platform.Reports.Application.Delivery;
using System.Net.Mail;
using CrateSync.Platform.Api.Authorization;
using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.Identity.Domain.Authorization;
using CrateSync.Platform.Reports.Application.Recipients;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CrateSync.Platform.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/reports/recipients")]
public sealed class ReportRecipientsController(
    ITenantContext tenant, ICurrentTenantAccessService access, IReportRecipientStore store) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        if (!await CanManageAsync(cancellationToken))
            return Forbid();

        Response.Headers.CacheControl = "no-store";
        return Ok(await store.ListAsync(tenant.TenantId, cancellationToken));
    }

    [HttpPost]
    public Task<IActionResult> Create(SaveReportRecipient request, CancellationToken cancellationToken) =>
        SaveAsync(null, request, cancellationToken);

    [HttpPut("{id:guid}")]
    public Task<IActionResult> Update(Guid id, SaveReportRecipient request, CancellationToken cancellationToken) =>
        SaveAsync(id, request, cancellationToken);

    [HttpPost("{id:guid}/test-email")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("report-email-test")]
    public async Task<IActionResult> TestEmail(Guid id,
        [FromServices] IReportEmailSender sender,
        [FromServices] IReportEmailSettings settings,
        [FromServices] ILogger<ReportRecipientsController> logger,
        CancellationToken cancellationToken)
    {
        if (!await CanManageAsync(cancellationToken))
            return Forbid();

        Response.Headers.CacheControl = "no-store";
        if (!sender.IsEnabled)
            return Conflict(new { title = "Report email delivery is disabled." });

        if (!await settings.IsEnabledAsync(tenant.TenantId, cancellationToken))
            return Conflict(new { title = "Report email is disabled in organisation settings." });

        var recipient = (await store.ListAsync(tenant.TenantId, cancellationToken))
            .SingleOrDefault(row => row.Id == id);
        if (recipient is null)
            return NotFound();
        if (!recipient.IsActive)
            return Conflict(new { title = "Recipient is inactive." });

        try
        {
            await sender.SendAsync(ReportEmailTemplate.Test(recipient.Name, recipient.Email), cancellationToken);
            return NoContent();
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Report test email failed for tenant {TenantId}, recipient {RecipientId}: {ErrorType}",
                tenant.TenantId, id, exception.GetType().Name);
            return StatusCode(StatusCodes.Status502BadGateway,
                new { title = "SMTP delivery could not be confirmed. Check email configuration before retrying." });
        }
    }

    private async Task<IActionResult> SaveAsync(Guid? id, SaveReportRecipient request, CancellationToken cancellationToken)
    {
        if (!await CanManageAsync(cancellationToken))
            return Forbid();

        var email = request.Email?.Trim();
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 150 ||
            string.IsNullOrWhiteSpace(email) || email.Length > 254 ||
            email.Any(char.IsControl) || !MailAddress.TryCreate(email, out var parsed) ||
            !string.Equals(parsed.Address, email, StringComparison.Ordinal) ||
            request.Department?.Trim().Length > 100)
            return BadRequest(new { title = "Enter a name, a valid email address and an optional department." });

        if (!await access.HasPermissionAsync(TenantPermission.ManageFinance, cancellationToken))
        {
            var existing = id.HasValue
                ? (await store.ListAsync(tenant.TenantId, cancellationToken)).SingleOrDefault(row => row.Id == id)
                : null;
            if (request.AllowsFinancialReports || existing?.AllowsFinancialReports == true)
                return Forbid();
        }

        Response.Headers.CacheControl = "no-store";
        try
        {
            var saved = await store.SaveAsync(tenant.TenantId, id, request, cancellationToken);
            if (saved is null)
                return NotFound();
            return id.HasValue ? Ok(saved) : StatusCode(StatusCodes.Status201Created, saved);
        }
        catch (DuplicateRecipientException exception)
        {
            return Conflict(new { title = exception.Message });
        }
    }

    private async Task<bool> CanManageAsync(CancellationToken cancellationToken) =>
        tenant.HasTenant && await access.HasTenantAccessAsync(cancellationToken) &&
        await access.HasTenantWideReadAsync(cancellationToken) &&
        await access.HasPermissionAsync(TenantPermission.ManageReportRecipients, cancellationToken);
}

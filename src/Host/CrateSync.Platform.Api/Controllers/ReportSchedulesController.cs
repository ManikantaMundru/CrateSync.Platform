using CrateSync.Platform.Api.Background;
using CrateSync.Platform.Api.Authorization;
using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.Identity.Domain.Authorization;
using CrateSync.Platform.Reports.Application.RunReport;
using CrateSync.Platform.Reports.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CrateSync.Platform.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/reports/schedules")]
public sealed class ReportSchedulesController(
    ITenantContext tenant, ICurrentTenantAccessService access,
    ReportsDbContext db, TimeProvider clock) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken token)
    {
        if (!await Allowed(token)) return Forbid();
        Response.Headers.CacheControl = "no-store";
        var allowedIds = await AllowedReportIds(token);
        return Ok(await db.Schedules.AsNoTracking().Where(x => x.TenantId == tenant.TenantId && allowedIds.Contains(x.ReportId))
            .OrderBy(x => x.LocalMinute).ThenBy(x => x.Id).ToArrayAsync(token));
    }

    [HttpGet("history")]
    public async Task<IActionResult> History(CancellationToken token, int page = 1)
    {
        if (!await Allowed(token)) return Forbid();
        if (page is < 1 or > 10000) return BadRequest();
        Response.Headers.CacheControl = "no-store";
        var allowedIds = await AllowedReportIds(token);
        var rows = await (from delivery in db.Deliveries.AsNoTracking()
            join schedule in db.Schedules.AsNoTracking() on delivery.ScheduleId equals schedule.Id
            where delivery.TenantId == tenant.TenantId && schedule.TenantId == tenant.TenantId && allowedIds.Contains(schedule.ReportId)
            orderby delivery.StartedAtUtc descending, delivery.ScheduleId
            select new { delivery.ScheduleId, delivery.LocalDate, delivery.Status,
                delivery.StartedAtUtc, delivery.CompletedAtUtc, schedule.ReportId, schedule.RecipientId })
            .Skip((page - 1) * 50).Take(51).ToArrayAsync(token);
        return Ok(new { items = rows.Take(50), hasMore = rows.Length > 50 });
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateRequest request, CancellationToken token)
    {
        if (!await Allowed(token)) return Forbid();
        var report = ReportCatalogue.Find(request.ReportId);
        if (report is null || request.LocalMinute is < 0 or >= 1440)
            return BadRequest(new { title = "Select a report and a valid local delivery time." });
        if (report.RequiresFinance && !await CanFinance(token)) return Forbid();
        var recipientIds = request.RecipientIds?.Distinct().ToArray() ?? [];
        if (recipientIds.Length is < 1 or > 20 ||
            await db.Recipients.CountAsync(x => x.TenantId == tenant.TenantId &&
                recipientIds.Contains(x.Id) && x.IsActive && (!report.RequiresFinance || x.AllowsFinancialReports), token) != recipientIds.Length)
            return BadRequest(new { title = "Select active recipients approved for the selected report." });

        var schedules = recipientIds.Select(recipientId => new ReportSchedule
        {
            Id = Guid.NewGuid(), TenantId = tenant.TenantId, RecipientId = recipientId,
            ReportId = report.Id, LocalMinute = request.LocalMinute, Enabled = false,
            CreatedAtUtc = clock.GetUtcNow()
        }).ToArray();
        db.Schedules.AddRange(schedules);
        await db.SaveChangesAsync(token);
        return StatusCode(201, schedules);
    }

    [HttpPut("{id:guid}/enabled")]
    public async Task<IActionResult> SetEnabled(Guid id, EnableRequest request, CancellationToken token)
    {
        if (!await Allowed(token)) return Forbid();
        if (!request.Enabled.HasValue) return BadRequest();
        var schedule = await db.Schedules.SingleOrDefaultAsync(x => x.TenantId == tenant.TenantId && x.Id == id, token);
        if (schedule is null) return NotFound();
        var report = ReportCatalogue.Find(schedule.ReportId);
        if (report is null) return NotFound();
        if (report.RequiresFinance && !await CanFinance(token)) return Forbid();
        if (request.Enabled.Value && !await db.Recipients.AnyAsync(x =>
            x.Id == schedule.RecipientId && x.TenantId == tenant.TenantId && x.IsActive &&
            (!report.RequiresFinance || x.AllowsFinancialReports), token))
            return Conflict(new { title = "Recipient is not approved for this report." });
        schedule.Enabled = request.Enabled.Value;
        await db.SaveChangesAsync(token);
        return NoContent();
    }

    [HttpPost("{id:guid}/send-now")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("report-email-test")]
    public async Task<IActionResult> SendNow(Guid id, [FromServices] DailyReportWorker worker, CancellationToken token)
    {
        if (!await Allowed(token)) return Forbid();
        var schedule = await db.Schedules.AsNoTracking().SingleOrDefaultAsync(x =>
            x.Id == id && x.TenantId == tenant.TenantId, token);
        if (schedule is null) return NotFound();
        var report = ReportCatalogue.Find(schedule.ReportId);
        if (report is null) return NotFound();
        if (report.RequiresFinance && !await CanFinance(token)) return Forbid();

        Response.Headers.CacheControl = "no-store";
        var status = await worker.RunAsync(id, token, tenant.TenantId);
        return status switch
        {
            "Accepted" => Ok(new { status }),
            "AlreadyAttempted" => Conflict(new { title = "Today's delivery was already attempted. Check history." }),
            "Skipped" => Conflict(new { title = "Delivery is unavailable. Check email switches, recipient and organisation time zone." }),
            _ => StatusCode(502, new { title = "Delivery failed or could not be confirmed. Check history before retrying." })
        };
    }

    private async Task<string[]> AllowedReportIds(CancellationToken token)
    {
        var finance = await CanFinance(token);
        return ReportCatalogue.All.Where(report => !report.RequiresFinance || finance)
            .Select(report => report.Id).ToArray();
    }

    private async Task<bool> CanFinance(CancellationToken token) =>
        await access.HasPermissionAsync(TenantPermission.ManageFinance, token) &&
        await access.HasPermissionAsync(TenantPermission.ViewCosts, token) &&
        await access.HasPermissionAsync(TenantPermission.ViewMargins, token);

    private async Task<bool> Allowed(CancellationToken token) =>
        tenant.HasTenant && await access.HasTenantAccessAsync(token) &&
        await access.HasTenantWideReadAsync(token) &&
        await access.HasPermissionAsync(TenantPermission.ManageReportRecipients, token);

    public sealed record CreateRequest(string ReportId, Guid[] RecipientIds, int LocalMinute);
    public sealed record EnableRequest(bool? Enabled);
}

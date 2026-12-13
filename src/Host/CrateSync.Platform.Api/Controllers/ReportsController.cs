using CrateSync.Platform.Api.Authorization;
using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.Identity.Domain.Authorization;
using CrateSync.Platform.Reports.Application.RunReport;
using CrateSync.Platform.Reports.Infrastructure.Read;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CrateSync.Platform.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/reports")]
public sealed class ReportsController(
    ITenantContext tenant,
    ICurrentTenantAccessService access,
    IReportReader reader,
    IReportWorkbook workbook,
    TimeProvider clock) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Catalogue(CancellationToken cancellationToken)
    {
        var permissions = await GetPermissionsAsync(cancellationToken);
        if (!permissions.Allowed)
            return Forbid();

        Response.Headers.CacheControl = "no-store";
        return Ok(ReportCatalogue.All.Where(report => !report.RequiresFinance || permissions.Finance));
    }

    [HttpGet("{id}")]
    public Task<IActionResult> Run(
        string id, DateOnly? from, DateOnly? to, Guid? warehouseId, string? search,
        CancellationToken cancellationToken) =>
        ExecuteAsync(id, from, to, warehouseId, search, false, cancellationToken);

    [HttpGet("{id}/excel")]
    public Task<IActionResult> Excel(
        string id, DateOnly? from, DateOnly? to, Guid? warehouseId, string? search,
        CancellationToken cancellationToken) =>
        ExecuteAsync(id, from, to, warehouseId, search, true, cancellationToken);

    private async Task<IActionResult> ExecuteAsync(
        string id, DateOnly? from, DateOnly? to, Guid? warehouseId,
        string? search, bool export, CancellationToken cancellationToken)
    {
        var permissions = await GetPermissionsAsync(cancellationToken);
        if (!permissions.Allowed)
            return Forbid();

        var report = ReportCatalogue.Find(id);
        if (report is null)
            return NotFound();
        if (report.RequiresFinance && !permissions.Finance)
            return Forbid();
        if ((!report.UsesWarehouse && warehouseId.HasValue) || warehouseId == Guid.Empty)
            return BadRequest(new { title = "Invalid warehouse filter." });

        search = search?.Trim();
        if (search?.Length > 100)
            return BadRequest(new { title = "Search must be at most 100 characters." });

        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        DateTimeOffset? start = null;
        DateTimeOffset? end = null;
        if (report.UsesDateRange)
        {
            var last = to ?? today;
            var first = from ?? new DateOnly(last.Year, last.Month, 1);
            if (first.Year < 2000 || last > today || last < first ||
                last.DayNumber - first.DayNumber > 365)
                return BadRequest(new { title = "Choose a UTC period of at most 366 days ending today or earlier." });
            start = new DateTimeOffset(first.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            end = new DateTimeOffset(last.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        }
        else if (from.HasValue || to.HasValue)
        {
            return BadRequest(new { title = "This report is a current snapshot and does not accept dates." });
        }

        var filter = new ReportFilter(tenant.TenantId, warehouseId, start, end, now, search);
        Response.Headers.CacheControl = "no-store";
        try
        {
            var result = await reader.RunAsync(report, filter, cancellationToken);
            if (!export)
                return Ok(result);

            return File(workbook.Create(result, filter),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"{report.Id}-{now:yyyyMMdd-HHmmss}.xlsx");
        }
        catch (ReportLimitException exception)
        {
            return BadRequest(new { title = exception.Message });
        }
    }

    private async Task<(bool Allowed, bool Finance)> GetPermissionsAsync(CancellationToken cancellationToken)
    {
        if (!tenant.HasTenant || !await access.HasTenantAccessAsync(cancellationToken) ||
            !await access.HasTenantWideReadAsync(cancellationToken))
            return (false, false);

        var operations = await access.HasPermissionAsync(TenantPermission.ManageOperations, cancellationToken);
        var finance = await access.HasPermissionAsync(TenantPermission.ManageFinance, cancellationToken)
            && await access.HasPermissionAsync(TenantPermission.ViewCosts, cancellationToken)
            && await access.HasPermissionAsync(TenantPermission.ViewMargins, cancellationToken);
        return (operations || finance, finance);
    }
}

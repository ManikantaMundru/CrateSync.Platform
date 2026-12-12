using CrateSync.Platform.Dashboard.Application.Alerts.GetOperationalAlerts;
using CrateSync.Platform.Api.Orchestration;
using CrateSync.Platform.Finance.Application.Profitability;
using CrateSync.Platform.Finance.Application.CashFlow;
using CrateSync.Platform.Finance.Application.Payables.SearchSupplierInvoices;
using CrateSync.Platform.Api.Authorization;
using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.Dashboard.Application.Abstractions;
using CrateSync.Platform.Dashboard.Application.Overview.GetOverview;
using CrateSync.Platform.Dashboard.Application.Operations.GetOperations;
using CrateSync.Platform.Dashboard.Contracts;
using CrateSync.Platform.Dashboard.Application.Warehouses.GetWarehouseOperations;
using CrateSync.Platform.Identity.Domain.Authorization;
using CrateSync.Platform.Tenancy.Contracts;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CrateSync.Platform.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/dashboard")]
public sealed class DashboardController(
    ITenantContext tenantContext,
    ICurrentTenantAccessService accessService,
    IDashboardReadService readService,
    ITenantSettingsProvider settings,
    ISender sender,
    TimeProvider clock) : ControllerBase
{
    [HttpGet("capabilities")]
    public async Task<IActionResult> Capabilities(CancellationToken cancellationToken)
    {
        var scope = await GetScopeAsync(cancellationToken);
        if (scope is null)
            return Forbid();

        var preferences = await settings.GetAsync(scope.TenantId, cancellationToken);
        var zone = ResolveZone(preferences?.TimeZone);
        var warehouses = await readService.GetWarehousesAsync(scope, cancellationToken);
        var canCollect = await CanViewCollectionsAsync(scope, cancellationToken);
        var canViewFinance = scope.TenantWide &&
            await accessService.HasPermissionAsync(TenantPermission.ViewMargins, cancellationToken) &&
            await accessService.HasPermissionAsync(TenantPermission.ViewCosts, cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return Ok(new DashboardCapabilities(scope.TenantWide, canCollect, canViewFinance,
            warehouses, zone.Id, preferences?.BaseCurrency, await CanViewOperationsAsync(scope, cancellationToken),
            await GetAdministeredWarehousesAsync(scope, warehouses, cancellationToken)));
    }

    [HttpGet("alerts")]
    public async Task<IActionResult> Alerts(
        Guid? warehouseId,
        CancellationToken cancellationToken)
    {
        var scope = await GetScopeAsync(cancellationToken);
        if (scope is null)
            return Forbid();

        if (warehouseId.HasValue)
        {
            var warehouses = await readService.GetWarehousesAsync(scope, cancellationToken);
            if (!warehouses.Any(warehouse => warehouse.Id == warehouseId.Value))
                return Forbid();

            scope = scope.Restrict(warehouseId.Value);
        }

        var includeCollections = await CanViewCollectionsAsync(scope, cancellationToken);
        Response.Headers.CacheControl = "no-store";

        return Ok(await sender.Send(
            new GetOperationalAlertsQuery(scope, includeCollections, clock.GetUtcNow()),
            cancellationToken));
    }

    [HttpGet("overview")]
    public async Task<IActionResult> Overview(DateOnly? from, DateOnly? to, Guid? warehouseId,
        CancellationToken cancellationToken)
    {
        var scope = await GetScopeAsync(cancellationToken);
        if (scope is null)
            return Forbid();

        // Non-financial warehouse members must not obtain collection data simply
        // by supplying another warehouse ID or a tenant-wide request.
        if (warehouseId.HasValue)
        {
            var warehouses = await readService.GetWarehousesAsync(scope, cancellationToken);
            if (!warehouses.Any(warehouse => warehouse.Id == warehouseId.Value))
                return Forbid();
            scope = scope.Restrict(warehouseId.Value);
        }
        var includeCollections = await CanViewCollectionsAsync(scope, cancellationToken);

        var preferences = await settings.GetAsync(scope.TenantId, cancellationToken);
        var zone = ResolveZone(preferences?.TimeZone);
        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        var end = to ?? today;
        var start = from ?? new DateOnly(end.Year, end.Month, 1);
        if (start.Year < 2000 || end > today || end < start || end.DayNumber - start.DayNumber > 365)
            return BadRequest(new { title = "Choose a valid date range of at most 366 days ending today or earlier." });

        if (!TryBoundary(start, zone, out var fromUtc) || !TryBoundary(end.AddDays(1), zone, out var toUtc))
            return BadRequest(new { title = "Date range has an invalid local time boundary." });

        Response.Headers.CacheControl = "no-store";
        return Ok(await sender.Send(new GetDashboardOverviewQuery(scope, includeCollections,
            start, end, fromUtc, toUtc, now), cancellationToken));
    }

    [HttpGet("operations")]
    public async Task<IActionResult> Operations(DateOnly? from, DateOnly? to, Guid? warehouseId,
        CancellationToken cancellationToken)
    {
        var scope = await GetScopeAsync(cancellationToken);
        if (scope is null || !await CanViewOperationsAsync(scope, cancellationToken))
            return Forbid();

        if (warehouseId.HasValue)
        {
            var warehouses = await readService.GetWarehousesAsync(scope, cancellationToken);
            if (!warehouses.Any(warehouse => warehouse.Id == warehouseId.Value))
                return Forbid();
            scope = scope.Restrict(warehouseId.Value);
        }

        var preferences = await settings.GetAsync(scope.TenantId, cancellationToken);
        var zone = ResolveZone(preferences?.TimeZone);
        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        var end = to ?? today;
        var start = from ?? new DateOnly(end.Year, end.Month, 1);
        if (start.Year < 2000 || end > today || end < start || end.DayNumber - start.DayNumber > 365)
            return BadRequest(new { title = "Choose a valid date range of at most 366 days ending today or earlier." });

        Response.Headers.CacheControl = "no-store";
        return Ok(await sender.Send(new GetDashboardOperationsQuery(scope, start, end, zone, now,
            IncludeTenantLogistics: !warehouseId.HasValue), cancellationToken));
    }

    [HttpGet("warehouse-operations")]
    public async Task<IActionResult> WarehouseOperations(DateOnly? from, DateOnly? to, Guid? warehouseId,
        CancellationToken cancellationToken)
    {
        var scope = await GetScopeAsync(cancellationToken);
        if (scope is null)
            return Forbid();

        var warehouses = await readService.GetWarehousesAsync(scope, cancellationToken);
        var administered = await GetAdministeredWarehousesAsync(scope, warehouses, cancellationToken);
        if (administered.Count == 0 || (warehouseId.HasValue && !administered.Contains(warehouseId.Value)))
            return Forbid();

        var restricted = new DashboardScope(scope.TenantId, false,
            warehouseId.HasValue ? [warehouseId.Value] : administered.ToArray());

        var preferences = await settings.GetAsync(scope.TenantId, cancellationToken);
        var zone = ResolveZone(preferences?.TimeZone);
        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        var end = to ?? today;
        var start = from ?? new DateOnly(end.Year, end.Month, 1);
        if (start.Year < 2000 || end > today || end < start || end.DayNumber - start.DayNumber > 365)
            return BadRequest(new { title = "Choose a valid date range of at most 366 days ending today or earlier." });
        if (!TryBoundary(start, zone, out var fromUtc) || !TryBoundary(end.AddDays(1), zone, out var toUtc))
            return BadRequest(new { title = "Date range has an invalid local time boundary." });

        Response.Headers.CacheControl = "no-store";
        return Ok(await sender.Send(new GetWarehouseOperationsQuery(restricted, fromUtc, toUtc, now), cancellationToken));
    }

    [HttpGet("finance")]
    public async Task<IActionResult> Finance(DateOnly? from, DateOnly? to, Guid? warehouseId,
        [FromServices] ProfitabilityReportService profitability,
        [FromServices] IFinanceDashboardDetailsReader detailsReader,
        CancellationToken cancellationToken)
    {
        var scope = await GetScopeAsync(cancellationToken);
        if (scope is null || !scope.TenantWide ||
            !await accessService.HasPermissionAsync(TenantPermission.ViewMargins, cancellationToken) ||
            !await accessService.HasPermissionAsync(TenantPermission.ViewCosts, cancellationToken))
            return Forbid();

        if (warehouseId.HasValue)
        {
            var warehouses = await readService.GetWarehousesAsync(scope, cancellationToken);
            if (!warehouses.Any(warehouse => warehouse.Id == warehouseId.Value))
                return Forbid();
        }

        var preferences = await settings.GetAsync(scope.TenantId, cancellationToken);
        var zone = ResolveZone(preferences?.TimeZone);
        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        var end = to ?? today;
        var start = from ?? new DateOnly(end.Year, end.Month, 1);
        if (start.Year < 2000 || end > today || end < start || end.DayNumber - start.DayNumber > 365)
            return BadRequest(new { title = "Choose a valid date range of at most 366 days ending today or earlier." });
        if (!TryBoundary(start, zone, out var fromUtc) || !TryBoundary(end.AddDays(1), zone, out var toUtc))
            return BadRequest(new { title = "Date range has an invalid local time boundary." });

        var lines = await profitability.GetAsync(new SearchProfitabilityQuery(fromUtc, toUtc, warehouseId, null), cancellationToken);
        var summaries = lines.Where(line => line.CollectionStatus != "Void").GroupBy(line => line.Sale.Currency)
            .Select(group => FinanceDashboardAggregator.Summarize(group.Key, group)).OrderBy(row => row.Currency).ToArray();
        var breakdowns = FinanceDashboardAggregator.BreakDown(lines);
        FinanceCashSummary[] cash = [];
        FinancePayableSummary[] payables = [];
        FinanceSupplierBalance[] suppliers = [];
        var excluded = 0;
        FinanceCashBreakdown[] cashBreakdowns = [];
        FinanceAgeingRow[] payableAge = [];
        FinanceInvoiceAttention[] supplierAttention = [];

        // Supplier costs and outgoing payments are tenant-wide. Never present
        // them as warehouse-specific figures.
        if (!warehouseId.HasValue)
        {
            var flow = await sender.Send(new SearchCashFlowQuery(fromUtc, toUtc, PageSize: 10), cancellationToken);
            cash = flow.Summaries.Select(row => new FinanceCashSummary(row.Currency, row.Received, row.Paid)).ToArray();
            excluded = flow.ExcludedPaymentCount;
            cashBreakdowns = (flow.Breakdowns ?? []).Select(row => new FinanceCashBreakdown(
                row.Currency, row.Category, row.Method, row.Amount, row.Count)).ToArray();
            var invoices = await sender.Send(new SearchSupplierInvoicesQuery(null, null), cancellationToken);
            var outstanding = invoices.Where(invoice => (int)invoice.Status != 4 && invoice.OutstandingAmount > 0).ToArray();
            payables = outstanding.GroupBy(invoice => invoice.Currency)
                .Select(group => new FinancePayableSummary(group.Key, group.Sum(invoice => invoice.OutstandingAmount), group.Count())).ToArray();
            suppliers = outstanding.GroupBy(invoice => new { invoice.SupplierId, invoice.Currency })
                .Select(group => new FinanceSupplierBalance(group.Key.SupplierId, group.Key.Currency,
                    group.Sum(invoice => invoice.OutstandingAmount))).ToArray();
            payableAge = outstanding.GroupBy(invoice => new { invoice.Currency, Bucket = InvoiceAge(invoice.InvoiceDateUtc, now) })
                .Select(group => new FinanceAgeingRow(group.Key.Currency, group.Key.Bucket,
                    group.Sum(invoice => invoice.OutstandingAmount), group.LongCount())).ToArray();
            supplierAttention = outstanding.GroupBy(invoice => invoice.Currency)
                .SelectMany(group => group.OrderBy(invoice => invoice.InvoiceDateUtc).ThenBy(invoice => invoice.Id).Take(25))
                .Select(invoice => new FinanceInvoiceAttention(invoice.Id, invoice.InvoiceNumber,
                    invoice.SupplierId.ToString(), invoice.Currency, invoice.OutstandingAmount, null, invoice.InvoiceDateUtc)).ToArray();
        }

        Response.Headers.CacheControl = "no-store";
        var details = await detailsReader.GetAsync(scope.TenantId, warehouseId, now,
            suppliers.Select(row => row.SupplierId).Distinct().ToArray(),
            lines.Where(line => line.Sale.ShipmentId.HasValue).Select(line => line.Sale.ShipmentId!.Value).Distinct().ToArray(),
            cancellationToken);
        var supplierNames = details.SupplierNames.ToDictionary(row => row.Id.ToString(), row => row.Name);
        details = details with
        {
            PayableInvoiceAge = payableAge,
            SupplierInvoices = supplierAttention.Select(invoice => invoice with
            {
                PartnerName = supplierNames.GetValueOrDefault(invoice.PartnerName, invoice.PartnerName)
            }).ToArray()
        };
        return Ok(new DashboardFinance(now, summaries, breakdowns, cash, payables, suppliers, excluded,
            !warehouseId.HasValue, details, cashBreakdowns));
    }

    public static string InvoiceAge(DateTimeOffset invoiceDate, DateTimeOffset asOf)
    {
        var days = (asOf - invoiceDate).TotalDays;
        return days < 0 ? "Future invoice date" : days <= 30 ? "0–30 days" :
            days <= 60 ? "31–60 days" : days <= 90 ? "61–90 days" : "Over 90 days";
    }

    private async Task<IReadOnlyList<Guid>> GetAdministeredWarehousesAsync(DashboardScope scope,
        IReadOnlyList<DashboardWarehouse> warehouses, CancellationToken cancellationToken)
    {
        // Tenant-wide operational administrators already have their own dashboard.
        // Permit explicit warehouse views for them, but never grant finance-only
        // or viewer roles access merely because they have tenant-wide read.
        if (await CanViewOperationsAsync(scope, cancellationToken))
            return warehouses.Select(warehouse => warehouse.Id).ToArray();

        var administered = new List<Guid>();
        foreach (var warehouse in warehouses)
            if (await accessService.CanAdminWarehouseAsync(warehouse.Id, cancellationToken))
                administered.Add(warehouse.Id);
        return administered;
    }

    private async Task<bool> CanViewOperationsAsync(DashboardScope scope, CancellationToken cancellationToken) =>
        scope.TenantWide && await accessService.HasPermissionAsync(TenantPermission.ManageOperations, cancellationToken)
            && await accessService.HasPermissionAsync(TenantPermission.ViewCustomerInvoices, cancellationToken);

    private async Task<DashboardScope?> GetScopeAsync(CancellationToken cancellationToken)
    {
        if (!tenantContext.HasTenant || !await accessService.HasTenantAccessAsync(cancellationToken))
            return null;

        // Viewer/warehouse-user dashboards remain operational only. Financial
        // collections are restricted to the existing invoice permission or
        // warehouses where the user has administrative authority.
        var tenantWide = await accessService.HasTenantWideReadAsync(cancellationToken);
        var assigned = await accessService.GetAssignedWarehouseIdsAsync(cancellationToken);
        return new DashboardScope(tenantContext.TenantId, tenantWide, assigned.ToArray());
    }

    private async Task<bool> CanViewCollectionsAsync(DashboardScope scope, CancellationToken cancellationToken)
    {
        if (await accessService.HasPermissionAsync(TenantPermission.ViewCustomerInvoices, cancellationToken))
            return true;
        if (scope.TenantWide || scope.IsEmpty)
            return false;

        // A mixed WarehouseUser/WarehouseAdmin assignment must not expose
        // collections from the non-administered warehouse.
        foreach (var warehouse in scope.WarehouseIds)
            if (!await accessService.CanAdminWarehouseAsync(warehouse, cancellationToken))
                return false;
        return true;
    }

    private static TimeZoneInfo ResolveZone(string? id) =>
        !string.IsNullOrWhiteSpace(id) && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone)
            ? zone : TimeZoneInfo.Utc;

    private static bool TryBoundary(DateOnly date, TimeZoneInfo zone, out DateTimeOffset boundary)
    {
        var local = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(local))
        {
            boundary = default;
            return false;
        }
        boundary = new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
        return true;
    }
}

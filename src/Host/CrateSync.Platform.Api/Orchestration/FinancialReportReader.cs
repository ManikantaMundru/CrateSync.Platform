using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.Finance.Application.Profitability;
using CrateSync.Platform.Finance.Application.Payables.SearchSupplierInvoices;
using CrateSync.Platform.InboundLogistics.Application.Shipments.SearchShipments;
using CrateSync.Platform.InboundLogistics.Application.Shipments.Costing;
using CrateSync.Platform.Reports.Application.RunReport;
using CrateSync.Platform.Reports.Infrastructure.Read;
using CrateSync.Platform.BuildingBlocks.Application.Persistence;
using Dapper;
using MediatR;

namespace CrateSync.Platform.Api.Orchestration;

public sealed class FinancialReportReader(
    ReportReader fallback,
    ProfitabilityReportService profitability,
    ISender sender,
    ISqlConnectionFactory connectionFactory,
    ITenantContext tenant) : IReportReader
{
    public async Task<ReportResult> RunAsync(
        ReportDefinition report, ReportFilter filter, CancellationToken cancellationToken)
    {
        if (!tenant.HasTenant || tenant.TenantId != filter.TenantId)
            throw new UnauthorizedAccessException("Report tenant context mismatch.");

        object?[][] rows;
        if (report.Id.StartsWith("profitability-", StringComparison.Ordinal))
        {
            var lines = await profitability.GetAsync(
                new SearchProfitabilityQuery(filter.FromUtc!.Value, filter.ToUtc!.Value,
                    filter.WarehouseId, null), cancellationToken);
            if (lines.Count > ReportReader.MaximumRows)
                throw new ReportLimitException();
            var dimension = report.Id["profitability-".Length..];
            var groups = FinanceDashboardAggregator.BreakDown(lines)
                .Where(group => group.Dimension == dimension);
            var shipmentNames = dimension == "shipment"
                ? await ShipmentNamesAsync(filter.TenantId, cancellationToken)
                : new Dictionary<Guid, string>();
            rows = groups.Select(group =>
            {
                var summary = group.Summary;
                var complete = summary.UncostedLines == 0 && summary.UnreconciledLines == 0;
                var name = Guid.TryParse(group.Key, out var id) &&
                    shipmentNames.TryGetValue(id, out var label) ? label : group.Name;
                return new object?[] { name, summary.Currency, summary.NetRevenue,
                    complete ? summary.KnownCostOfGoods : null, summary.GrossProfit,
                    summary.MarginPercent, summary.CollectedGrossProfit,
                    summary.UncostedLines, summary.UnreconciledLines };
            }).ToArray();
        }
        else if (report.Id == "supplier-payables")
        {
            var invoices = await sender.Send(new SearchSupplierInvoicesQuery(null, null), cancellationToken);
            var outstanding = invoices.Where(invoice => (int)invoice.Status != 4 && invoice.OutstandingAmount > 0).ToArray();
            if (outstanding.Length > ReportReader.MaximumRows)
                throw new ReportLimitException();

            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var suppliers = (await connection.QueryAsync<NameRow>(new CommandDefinition(
                "SELECT Id, Name FROM partners.Suppliers WHERE TenantId = @TenantId;",
                new { filter.TenantId }, cancellationToken: cancellationToken)))
                .ToDictionary(row => row.Id, row => row.Name);
            var shipments = await ShipmentNamesAsync(filter.TenantId, cancellationToken);
            rows = outstanding.OrderBy(invoice => invoice.InvoiceDateUtc).ThenBy(invoice => invoice.Id)
                .Select(invoice => new object?[] {
                    suppliers.GetValueOrDefault(invoice.SupplierId, invoice.SupplierId.ToString()),
                    invoice.InvoiceNumber,
                    shipments.GetValueOrDefault(invoice.ShipmentId, invoice.ShipmentId.ToString()),
                    invoice.InvoiceDateUtc, invoice.Currency, invoice.TotalAmount,
                    invoice.AmountPaid, invoice.OutstandingAmount }).ToArray();
        }
        else if (report.Id == "shipment-landed-cost")
        {
            var shipments = await sender.Send(new SearchShipmentsQuery(null, null, null), cancellationToken);
            if (shipments.Count > 1000)
                throw new ReportLimitException("Shipment costing report exceeds 1,000 shipments.");

            var result = new List<object?[]>();
            foreach (var shipment in shipments.OrderBy(item => item.TrackingNumber))
            {
                var cost = await sender.Send(new GetShipmentCostingQuery(shipment.Id), cancellationToken);
                var name = string.IsNullOrWhiteSpace(shipment.ContainerNumber)
                    ? shipment.TrackingNumber : shipment.ContainerNumber;
                if (cost.IsFailure)
                {
                    result.Add([name, shipment.OriginCountry, "Unavailable", null, null, null, null,
                        "Shipment costing unavailable."]);
                    continue;
                }

                var value = cost.Value;
                result.Add([name, shipment.OriginCountry, value.Status, value.Currency,
                    value.TotalPurchaseCost, value.TotalExpenses,
                    value.IsComplete ? value.TotalLandedCost : null,
                    string.Join("; ", value.Warnings)]);
            }
            rows = result.ToArray();
        }
        else
        {
            return await fallback.RunAsync(report, filter, cancellationToken);
        }

        if (rows.Length > ReportReader.MaximumRows)
            throw new ReportLimitException();
        if (!string.IsNullOrWhiteSpace(filter.Search))
            rows = rows.Where(row => row.Any(value => value is string text &&
                text.Contains(filter.Search, StringComparison.OrdinalIgnoreCase))).ToArray();

        return new ReportResult(report, filter.AsOfUtc, rows, ReportTotals.Calculate(report, rows));
    }

    private async Task<Dictionary<Guid, string>> ShipmentNamesAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<NameRow>(new CommandDefinition("""
            SELECT Id, COALESCE(NULLIF(ContainerNumber, ''), TrackingNumber) AS Name
            FROM logistics.InboundShipments WHERE TenantId = @TenantId;
            """, new { TenantId = tenantId }, cancellationToken: cancellationToken)))
            .ToDictionary(row => row.Id, row => row.Name);
    }

    private sealed record NameRow(Guid Id, string Name);
}

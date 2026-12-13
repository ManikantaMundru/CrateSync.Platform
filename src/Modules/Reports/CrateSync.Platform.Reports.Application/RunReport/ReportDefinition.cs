namespace CrateSync.Platform.Reports.Application.RunReport;

public sealed record ReportColumn(string Key, string Label, string Type);

public sealed record ReportDefinition(
    string Id, string Title, string Category, string Description,
    bool RequiresFinance, bool UsesDateRange, bool UsesWarehouse,
    IReadOnlyList<ReportColumn> Columns);

public static class ReportCatalogue
{
    private static ReportColumn Text(string key, string label) => new(key, label, "text");
    private static ReportColumn Number(string key, string label) => new(key, label, "number");
    private static ReportColumn Date(string key, string label) => new(key, label, "datetime");

    public static IReadOnlyList<ReportDefinition> All { get; } =
    [
        new("stock-on-hand", "Stock on hand", "Inventory",
            "Current positive or reserved stock by warehouse and batch.", false, false, true,
            [Text("Warehouse", "Warehouse"), Text("Product", "Product"), Text("Variety", "Variety"),
             Text("Origin", "Origin"), Text("Batch", "Batch"), Number("PackWeight", "Pack weight (kg)"),
             Number("OnHand", "On hand"), Number("Reserved", "Reserved"), Number("Available", "Available")]),
        new("stock-ageing", "Stock ageing", "Inventory",
            "Current available stock aged from original receipt; unknown receipt dates remain unknown.", false, false, true,
            [Text("Warehouse", "Warehouse"), Text("Product", "Product"), Text("Variety", "Variety"),
             Text("Origin", "Origin"), Text("Batch", "Batch"), Date("ReceivedUtc", "Original receipt (UTC)"),
             Number("AgeDays", "Age (days)"), Text("AgeBucket", "Age band"), Number("Available", "Available")]),
        new("sales-register", "Fulfilled sales register", "Sales",
            "Fulfilled order lines in the selected UTC period; gross sales before credits.", false, true, true,
            [Date("FulfilledUtc", "Fulfilled (UTC)"), Text("OrderNumber", "Order"), Text("Customer", "Customer"),
             Text("Warehouse", "Warehouse"), Text("Product", "Product"), Text("Variety", "Variety"),
             Text("Origin", "Origin"), Text("Batch", "Batch"), Number("Quantity", "Quantity"),
             Number("UnitPrice", "Unit price"), Text("Currency", "Currency"), Number("GrossSales", "Gross sales")]),
        new("daily-sales", "Daily sales summary", "Sales",
            "Fulfilled sales by UTC day and currency, before credits.", false, true, true,
            [Date("SalesDay", "Sales day (UTC)"), Text("Currency", "Currency"),
             Number("Orders", "Orders"), Number("Quantity", "Quantity"), Number("GrossSales", "Gross sales")]),
        new("customer-sales", "Customer sales analysis", "Sales",
            "Fulfilled sales by customer and currency, before credits.", false, true, true,
            [Text("Customer", "Customer"), Text("Currency", "Currency"), Number("Orders", "Orders"),
             Number("Quantity", "Quantity"), Number("GrossSales", "Gross sales")]),
        new("shipment-tracking", "Inbound shipment tracking", "Logistics",
            "Shipments created in the selected period, including current clearance and receipt status.", false, true, false,
            [Text("Tracking", "Tracking"), Text("Container", "Container"), Text("Supplier", "Supplier"),
             Text("Origin", "Origin"), Text("Status", "Status"), Text("Customs", "Customs"),
             Date("ExpectedArrival", "Expected arrival (UTC)"), Date("Arrived", "Arrived (UTC)"),
             Number("Expected", "Expected crates"), Number("Received", "Received crates")]),
        new("receipt-discrepancies", "Shipment receipt discrepancies", "Logistics",
            "Completed warehouse receipts with damaged or missing crates, by receipt date.", false, true, true,
            [Date("ReceivedUtc", "Received (UTC)"), Text("Tracking", "Tracking"), Text("Warehouse", "Warehouse"),
             Text("Product", "Product"), Text("Variety", "Variety"), Text("Batch", "Batch"),
             Number("Allocated", "Allocated"), Number("Accepted", "Accepted"),
             Number("Damaged", "Damaged"), Number("Missing", "Missing")]),
        new("stock-movements", "Stock movement register", "Inventory",
            "Inventory ledger changes during the period; transfer legs are separate entries.", false, true, true,
            [Date("OccurredUtc", "Occurred (UTC)"), Text("Warehouse", "Warehouse"), Text("Product", "Product"),
             Text("Variety", "Variety"), Text("Origin", "Origin"), Text("Batch", "Batch"), Text("Movement", "Movement"),
             Number("OnHandChange", "On hand change"), Number("ReservedChange", "Reserved change"),
             Number("OnHandAfter", "On hand after"), Number("ReservedAfter", "Reserved after")]),
        new("warehouse-transfers", "Warehouse transfer register", "Inventory",
            "Transfers created during the period, with current receipt outcomes; warehouse matches either endpoint.", false, true, true,
            [Date("CreatedUtc", "Created (UTC)"), Text("Source", "Source warehouse"), Text("Destination", "Destination warehouse"),
             Text("Product", "Product"), Text("Variety", "Variety"), Text("Origin", "Origin"), Text("Batch", "Batch"),
             Text("Status", "Status"), Number("Quantity", "Transfer quantity"), Number("Accepted", "Accepted"),
             Number("Damaged", "Damaged"), Number("Missing", "Missing")]),
        new("receivables-ageing", "Customer receivables ageing", "Finance",
            "Current positive balances grouped by customer, currency and due-date age.", true, false, false,
            [Text("Customer", "Customer"), Text("Currency", "Currency"), Text("AgeBucket", "Due-date band"),
             Number("Invoices", "Invoices"), Number("Outstanding", "Outstanding")]),
        new("customer-collections", "Customer collections and refunds", "Finance",
            "Valid customer receipts and refunds in the selected UTC period.", true, true, false,
            [Date("PaidUtc", "Transaction (UTC)"), Text("InvoiceNumber", "Invoice"), Text("Customer", "Customer"),
             Text("Direction", "Transaction type"), Text("Currency", "Currency"), Number("Receipts", "Receipts"),
             Number("Refunds", "Refunds"), Number("NetCollections", "Net collections")]),
        new("supplier-payables", "Supplier outstanding payments", "Finance",
            "Current outstanding non-void supplier invoices.", true, false, false,
            [Text("Supplier", "Supplier"), Text("InvoiceNumber", "Invoice"), Text("Shipment", "Shipment"),
             Date("InvoiceDateUtc", "Invoice date (UTC)"), Text("Currency", "Currency"),
             Number("Invoiced", "Invoiced"), Number("Payments", "Payments"), Number("Outstanding", "Outstanding")]),
        new("shipment-landed-cost", "Shipment landed cost analysis", "Finance",
            "Current shipment costing, with incomplete costs explicitly identified.", true, false, false,
            [Text("Shipment", "Shipment"), Text("Origin", "Origin"), Text("Status", "Costing status"),
             Text("Currency", "Currency"), Number("PurchaseCost", "Purchase cost"),
             Number("Expenses", "Expenses"), Number("LandedCost", "Complete landed cost"), Text("Warnings", "Warnings")]),
        Profit("product"),
        Profit("customer"),
        Profit("warehouse"),
        Profit("shipment"),
        new("receivables", "Customer receivables", "Finance",
            "Current positive invoice balances net of credits, payments and refunds; not a historical balance.", true, false, false,
            [Text("InvoiceNumber", "Invoice"), Text("Customer", "Customer"), Date("InvoiceDateUtc", "Invoice date (UTC)"),
             Date("DueAtUtc", "Due (UTC)"), Text("Currency", "Currency"), Number("Invoiced", "Invoiced"),
             Number("Credits", "Credits"), Number("Payments", "Payments"), Number("Refunds", "Refunds"),
             Number("Outstanding", "Outstanding"), Number("OverdueDays", "Overdue days")])
    ];

    private static ReportDefinition Profit(string dimension) =>
        new($"profitability-{dimension}", $"Profitability by {dimension}", "Finance",
            "Fulfilled sales net of credits, using existing landed-cost and reconciliation rules. Incomplete profit is withheld.",
            true, true, true,
            [Text("Group", "Group"), Text("Currency", "Currency"), Number("Revenue", "Net revenue"),
             Number("CostOfGoods", "Complete cost of goods"), Number("GrossProfit", "Complete gross profit"),
             Number("Margin", "Gross margin (%)"), Number("CollectedProfit", "Known collected profit"),
             Number("Incomplete", "Uncosted lines"), Number("Unreconciled", "Unreconciled lines")]);

    public static ReportDefinition? Find(string id) => All.SingleOrDefault(report => report.Id == id);
}

public sealed record ReportFilter(Guid TenantId, Guid? WarehouseId, DateTimeOffset? FromUtc,
    DateTimeOffset? ToUtc, DateTimeOffset AsOfUtc, string? Search = null);

public sealed record ReportResult(
    ReportDefinition Report, DateTimeOffset AsOfUtc, IReadOnlyList<object?[]> Rows, IReadOnlyList<ReportTotal>? Totals = null);

public sealed record ReportTotal(string Label, string? Currency, decimal Value);

public interface IReportReader
{
    Task<ReportResult> RunAsync(ReportDefinition report, ReportFilter filter, CancellationToken cancellationToken);
}

public interface IReportWorkbook
{
    byte[] Create(ReportResult result, ReportFilter filter);
}

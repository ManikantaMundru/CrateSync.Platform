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
        new("receivables", "Customer receivables", "Finance",
            "Current positive invoice balances net of credits, payments and refunds; not a historical balance.", true, false, false,
            [Text("InvoiceNumber", "Invoice"), Text("Customer", "Customer"), Date("InvoiceDateUtc", "Invoice date (UTC)"),
             Date("DueAtUtc", "Due (UTC)"), Text("Currency", "Currency"), Number("Invoiced", "Invoiced"),
             Number("Credits", "Credits"), Number("Payments", "Payments"), Number("Refunds", "Refunds"),
             Number("Outstanding", "Outstanding"), Number("OverdueDays", "Overdue days")])
    ];

    public static ReportDefinition? Find(string id) => All.SingleOrDefault(report => report.Id == id);
}

public sealed record ReportFilter(Guid TenantId, Guid? WarehouseId, DateTimeOffset? FromUtc,
    DateTimeOffset? ToUtc, DateTimeOffset AsOfUtc);

public sealed record ReportResult(
    ReportDefinition Report, DateTimeOffset AsOfUtc, IReadOnlyList<object?[]> Rows);

public interface IReportReader
{
    Task<ReportResult> RunAsync(ReportDefinition report, ReportFilter filter, CancellationToken cancellationToken);
}

public interface IReportWorkbook
{
    byte[] Create(ReportResult result, ReportFilter filter);
}

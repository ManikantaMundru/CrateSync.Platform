namespace CrateSync.Platform.Dashboard.Contracts;

public sealed record FinanceProfitSummary(string Currency, decimal NetRevenue, decimal CostedRevenue,
    decimal KnownCostOfGoods, decimal KnownGrossProfit, decimal? GrossProfit, decimal? MarginPercent,
    decimal CollectedGrossProfit, decimal PendingCollectionProfit, decimal UnclassifiedProfit,
    int LineCount, int UncostedLines, int UnreconciledLines);

public sealed record FinanceProfitBreakdown(string Dimension, string Key, string Name, FinanceProfitSummary Summary);
public sealed record FinanceCashSummary(string Currency, decimal Received, decimal Paid)
{
    public decimal NetMovement => Received - Paid;
}
public sealed record FinancePayableSummary(string Currency, decimal Outstanding, int InvoiceCount);
public sealed record FinanceSupplierBalance(Guid SupplierId, string Currency, decimal Outstanding);
public sealed record DashboardFinance(DateTimeOffset AsOfUtc,
    IReadOnlyList<FinanceProfitSummary> Profitability,
    IReadOnlyList<FinanceProfitBreakdown> Breakdowns,
    IReadOnlyList<FinanceCashSummary> CashFlow,
    IReadOnlyList<FinancePayableSummary> Payables,
    IReadOnlyList<FinanceSupplierBalance> Suppliers,
    int ExcludedCashPayments, bool IncludesTenantWideFinance,
    FinanceDashboardDetails? Details = null,
    IReadOnlyList<FinanceCashBreakdown>? CashBreakdowns = null);

public sealed record FinanceCashBreakdown(string Currency, string Category, string Method, decimal Amount, int Count);
public sealed record FinanceAgeingRow(string Currency, string Bucket, decimal Amount, long InvoiceCount);
public sealed record FinancePartnerBalance(Guid Id, string Name, string Currency, decimal Outstanding, decimal Overdue, decimal RefundLiability);
public sealed record FinanceInvoiceAttention(Guid Id, string InvoiceNumber, string PartnerName, string Currency,
    decimal Outstanding, DateTimeOffset? DueAtUtc, DateTimeOffset InvoiceDateUtc);
public sealed record FinanceName(Guid Id, string Name);
public sealed record FinanceDashboardDetails(
    IReadOnlyList<FinanceAgeingRow> ReceivableAgeing,
    IReadOnlyList<FinancePartnerBalance> Customers,
    IReadOnlyList<FinanceInvoiceAttention> CustomerInvoices,
    IReadOnlyList<FinanceName> SupplierNames,
    IReadOnlyList<FinanceName> ShipmentNames,
    IReadOnlyList<FinanceAgeingRow> PayableInvoiceAge,
    IReadOnlyList<FinanceInvoiceAttention> SupplierInvoices);

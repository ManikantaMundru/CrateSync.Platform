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
    int ExcludedCashPayments, bool IncludesTenantWideFinance);

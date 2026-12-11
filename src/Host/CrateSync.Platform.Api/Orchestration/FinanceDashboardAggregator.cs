using CrateSync.Platform.Dashboard.Contracts;
using CrateSync.Platform.Finance.Application.Profitability;

namespace CrateSync.Platform.Api.Orchestration;

public static class FinanceDashboardAggregator
{
    public static FinanceProfitSummary Summarize(string currency, IEnumerable<ProfitabilityLine> source)
    {
        // Void invoices do not represent active commercial revenue. Missing invoices
        // remain visible as unreconciled fulfilments rather than silently disappearing.
        var lines = source.Where(line => line.CollectionStatus != "Void").ToArray();
        var costed = lines.Where(line => line.CostOfGoods.HasValue && line.GrossProfit.HasValue).ToArray();
        var revenue = lines.Sum(line => line.Revenue);
        var profit = costed.Sum(line => line.GrossProfit!.Value);
        var incomplete = lines.Length - costed.Length;
        var unreconciled = lines.Count(line => line.CollectionStatus is "MissingInvoice" or "ReconciliationRequired");
        var complete = incomplete == 0 && unreconciled == 0;
        var collected = costed.Where(line => line.CollectionStatus == "Paid").Sum(line => line.GrossProfit!.Value);
        var pending = costed.Where(line => line.CollectionStatus is "Pending" or "Partial").Sum(line => line.GrossProfit!.Value);

        return new(currency, revenue, costed.Sum(line => line.Revenue), costed.Sum(line => line.CostOfGoods!.Value),
            profit, complete ? profit : null,
            complete && revenue > 0 ? decimal.Round(profit / revenue * 100, 2) : null,
            collected, pending, profit - collected - pending, lines.Length, incomplete, unreconciled);
    }

    public static IReadOnlyList<FinanceProfitBreakdown> BreakDown(IEnumerable<ProfitabilityLine> source)
    {
        var lines = source.Where(line => line.CollectionStatus != "Void").ToArray();
        var results = new List<FinanceProfitBreakdown>();
        Add("product", line => (line.Sale.ProductName, line.Sale.ProductName));
        Add("warehouse", line => (line.Sale.WarehouseId.ToString(), line.Sale.WarehouseName));
        Add("customer", line => (line.Sale.CustomerId.ToString(), line.Sale.CustomerName));
        Add("shipment", line => (line.Sale.ShipmentId?.ToString() ?? "unknown",
            line.Sale.ShipmentId?.ToString() ?? "Unverified shipment"));
        return results;

        void Add(string dimension, Func<ProfitabilityLine, (string Key, string Name)> selector)
        {
            foreach (var group in lines.GroupBy(line => (line.Sale.Currency, selector(line).Key)))
            {
                results.Add(new(dimension, group.Key.Key, selector(group.First()).Name,
                    Summarize(group.Key.Currency, group)));
            }
        }
    }
}

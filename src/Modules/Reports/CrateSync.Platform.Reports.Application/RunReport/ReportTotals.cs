namespace CrateSync.Platform.Reports.Application.RunReport;

public static class ReportTotals
{
    public static IReadOnlyList<ReportTotal> Calculate(ReportDefinition report, IReadOnlyList<object?[]> rows)
    {
        string[] keys = report.Id switch
        {
            "stock-on-hand" => ["OnHand", "Reserved", "Available"],
            "stock-ageing" => ["Available"],
            "sales-register" or "daily-sales" or "customer-sales" => ["Quantity", "GrossSales"],
            "shipment-tracking" => ["Expected", "Received"],
            "receipt-discrepancies" => ["Allocated", "Accepted", "Damaged", "Missing"],
            "stock-movements" => ["OnHandChange", "ReservedChange"],
            "warehouse-transfers" => ["Quantity", "Accepted", "Damaged", "Missing"],
            "receivables-ageing" => ["Invoices", "Outstanding"],
            "customer-collections" => ["Receipts", "Refunds", "NetCollections"],
            "supplier-payables" => ["Invoiced", "Payments", "Outstanding"],
            "shipment-landed-cost" => ["PurchaseCost", "Expenses", "LandedCost"],
            _ when report.Id.StartsWith("profitability-", StringComparison.Ordinal) =>
                ["Revenue", "CostOfGoods", "GrossProfit", "CollectedProfit", "Incomplete", "Unreconciled"],
            "receivables" => ["Invoiced", "Credits", "Payments", "Refunds", "Outstanding"],
            _ => []
        };

        var columns = report.Columns.ToArray();
        var currencyIndex = Array.FindIndex(columns, column => column.Key == "Currency");
        var totals = new List<ReportTotal>();
        foreach (var key in keys)
        {
            var index = Array.FindIndex(columns, column => column.Key == key);
            if (index < 0)
                continue;

            var money = key is "GrossSales" or "Invoiced" or "Credits" or "Payments" or "Refunds" or "Outstanding" or "Receipts" or "NetCollections"
                or "PurchaseCost" or "Expenses" or "LandedCost" or "Revenue"
                or "CostOfGoods" or "GrossProfit" or "CollectedProfit";
            if (report.Id == "shipment-landed-cost" && (key is "LandedCost" or "PurchaseCost")
                && rows.Any(row => row[index] is null))
                continue;

            var groups = rows.GroupBy(row => money && currencyIndex >= 0
                ? row[currencyIndex] as string ?? "Unknown" : null);

            foreach (var group in groups.OrderBy(group => group.Key))
            {
                // A partial total must never be presented as complete.
                if ((key is "CostOfGoods" or "GrossProfit" or "LandedCost" or "PurchaseCost")
                    && group.Any(row => row[index] is null))
                    continue;
                if (money && (group.Key is null or "Unknown" or ""))
                    continue;
                var values = group.Select(row => row[index]).Where(value => value is not null).ToArray();
                if (values.Length == 0)
                    continue;

                totals.Add(new ReportTotal(columns[index].Label, group.Key,
                    values.Sum(value => Convert.ToDecimal(value, System.Globalization.CultureInfo.InvariantCulture))));
            }
        }
        return totals;
    }
}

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

            var money = key is "GrossSales" or "Invoiced" or "Credits" or "Payments" or "Refunds" or "Outstanding";
            var groups = rows.GroupBy(row => money && currencyIndex >= 0
                ? row[currencyIndex] as string ?? "Unknown" : null);

            foreach (var group in groups.OrderBy(group => group.Key))
            {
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

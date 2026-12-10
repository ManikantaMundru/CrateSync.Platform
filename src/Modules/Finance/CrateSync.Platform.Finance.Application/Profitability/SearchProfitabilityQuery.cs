using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.BuildingBlocks.Application.Queries;

namespace CrateSync.Platform.Finance.Application.Profitability;

public sealed record SearchProfitabilityQuery(
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    Guid? WarehouseId,
    Guid? CustomerId,
    string DateBasis = "Sales"
) : IQuery<IReadOnlyCollection<ProfitabilitySale>>;
public sealed record ProfitabilitySale(
    Guid LineId,
    Guid OrderId,
    string OrderNumber,
    DateTimeOffset FulfilledAtUtc,
    Guid CustomerId,
    string CustomerName,
    Guid WarehouseId,
    string WarehouseName,
    Guid ProductVarietyId,
    string ProductName,
    string VarietyName,
    Guid BatchId,
    string? BatchCode,
    Guid? ShipmentId,
    int Quantity,
    decimal UnitPrice,
    string Currency,
    Guid? InvoiceId,
    string? InvoiceNumber,
    int? InvoiceStatus,
    string? InvoiceCurrency,
    decimal? InvoiceTotal,
    decimal AmountPaid,
    decimal PaidInPeriod,
    DateTimeOffset? FullyPaidAtUtc,
    decimal OrderTotal,
    decimal InvoiceCredits,
    decimal LineCredits,
    int RestockedQuantity,
    decimal NetInvoiceTotal,
    decimal AmountRefunded = 0,
    decimal RefundedInPeriod = 0
);
public sealed record ProfitabilityLine(
    ProfitabilitySale Sale,
    decimal Revenue,
    decimal? LandedCostPerPackage,
    decimal? CostOfGoods,
    decimal? GrossProfit,
    decimal? GrossMarginPercent,
    string? PendingReason
)
{
    public string CollectionStatus => ProfitabilityCalculator.CollectionStatus(Sale);
    public decimal? CollectedGrossProfit => CollectionStatus == "Paid" ? GrossProfit : CollectionStatus == "ReconciliationRequired" ? null : 0m;
    public decimal? PendingCollectionProfit => CollectionStatus is "Pending" or "Partial" ? GrossProfit : CollectionStatus == "Paid" ? 0m : null;
}
public interface IProfitabilityReadService
{
    Task<IReadOnlyCollection<ProfitabilitySale>> SearchAsync(Guid tenantId, SearchProfitabilityQuery query, CancellationToken cancellationToken);
}
internal sealed class SearchProfitabilityQueryHandler(IProfitabilityReadService readService, ITenantContext tenant) : IQueryHandler<SearchProfitabilityQuery, IReadOnlyCollection<ProfitabilitySale>>
{
    public Task<IReadOnlyCollection<ProfitabilitySale>> Handle(SearchProfitabilityQuery request, CancellationToken cancellationToken) =>
        readService.SearchAsync(tenant.TenantId, request, cancellationToken);
}
public static class ProfitabilityCalculator
{
    public static string CollectionStatus(ProfitabilitySale sale)
    {
        if (!sale.InvoiceId.HasValue)
            return "MissingInvoice";
        if (sale.InvoiceStatus == 4)
            return "Void";
        if (sale.InvoiceTotal is null || sale.InvoiceTotal <= 0 || sale.InvoiceTotal != sale.OrderTotal ||
            !string.Equals(sale.Currency, sale.InvoiceCurrency, StringComparison.OrdinalIgnoreCase) ||
            sale.AmountPaid < 0
                || sale.InvoiceCredits < 0
                || sale.NetInvoiceTotal < 0
                || sale.AmountPaid > sale.InvoiceTotal
                || sale.AmountRefunded < 0
                || sale.AmountRefunded > sale.AmountPaid
                || sale.NetInvoiceTotal != sale.InvoiceTotal - sale.InvoiceCredits)
            return "ReconciliationRequired";
        if (sale.InvoiceStatus == 3 && sale.AmountPaid - sale.AmountRefunded >= sale.NetInvoiceTotal && sale.FullyPaidAtUtc.HasValue)
            return "Paid";
        if (sale.InvoiceStatus == 1 && sale.AmountPaid == 0)
            return "Pending";
        if (sale.InvoiceStatus == 2 && sale.AmountPaid > 0 && sale.AmountPaid < sale.NetInvoiceTotal)
            return "Partial";
        return "ReconciliationRequired";
    }

    public static ProfitabilityLine Calculate(ProfitabilitySale sale, decimal? costPerPackage, string? costCurrency, string? pendingReason)
    {
        var revenue = sale.Quantity * sale.UnitPrice - sale.LineCredits;
        if (sale.RestockedQuantity < 0
            || sale.RestockedQuantity > sale.Quantity
            || revenue < 0)
            pendingReason = "Credit note requires reconciliation.";
        if (pendingReason is null && !costPerPackage.HasValue)
            pendingReason = "Landed cost unavailable.";
        if (pendingReason is null && !string.Equals(sale.Currency, costCurrency, StringComparison.OrdinalIgnoreCase))
            pendingReason = "Sales and costing currencies differ; conversion is not configured.";
        if (pendingReason is not null)
            return new(sale, revenue, null, null, null, null, pendingReason);
        var cost = decimal.Round((sale.Quantity - sale.RestockedQuantity) * costPerPackage!.Value, 2, MidpointRounding.AwayFromZero);
        var profit = revenue - cost;
        return new(
            sale,
            revenue,
            costPerPackage,
            cost,
            profit,
            revenue == 0 ? null : decimal.Round(profit / revenue * 100, 2, MidpointRounding.AwayFromZero),
            null
        );
    }
}

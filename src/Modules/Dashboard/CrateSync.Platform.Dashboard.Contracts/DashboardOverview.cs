namespace CrateSync.Platform.Dashboard.Contracts;

public sealed record DashboardWarehouse(Guid Id, string Name);
public sealed record DashboardCapabilities(
    bool TenantWide, bool CanViewCollections, bool CanViewFinancialPerformance,
    IReadOnlyList<DashboardWarehouse> Warehouses, string TimeZone, string? BaseCurrency, bool CanViewOperations = false, IReadOnlyList<Guid>? AdministeredWarehouseIds = null);

public sealed record DashboardOrderCounts(long Fulfilled, long AwaitingDispatch, long Dispatched, long MissingInvoices);
public sealed record DashboardStock(long OnHand, long Reserved, long Available);
public sealed record DashboardCurrencySummary(
    string Currency, decimal GrossSales, decimal GrossCollections,
    decimal RefundsPaid, decimal Outstanding, decimal Overdue, decimal RefundLiability)
{
    public decimal NetCollections => GrossCollections - RefundsPaid;
}
public sealed record DashboardOverview(
    DateTimeOffset AsOfUtc, DateOnly From, DateOnly To, DashboardOrderCounts Orders,
    DashboardStock Stock, IReadOnlyList<DashboardCurrencySummary> Currencies);

public sealed record DashboardScope(Guid TenantId, bool TenantWide, Guid[] WarehouseIds)
{
    public bool IsEmpty => !TenantWide && WarehouseIds.Length == 0;
    public bool Includes(Guid warehouseId) => TenantWide || WarehouseIds.Contains(warehouseId);

    public DashboardScope Restrict(Guid warehouseId) =>
        Includes(warehouseId)
            ? new(TenantId, false, [warehouseId])
            : throw new UnauthorizedAccessException("Warehouse is outside the dashboard scope.");
}

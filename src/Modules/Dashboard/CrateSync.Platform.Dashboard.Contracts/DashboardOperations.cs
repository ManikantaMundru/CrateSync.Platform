namespace CrateSync.Platform.Dashboard.Contracts;

public sealed record DashboardTrendPoint(DateOnly Day, string Currency, decimal GrossSales, decimal NetCollections);
public sealed record DashboardPerformanceRow(Guid Id, string Name, string Currency, decimal GrossSales,
    decimal NetCollections, long Packages, long Orders);
public sealed record DashboardShipmentStatus(int Status, long Count);
public sealed record DashboardArrival(Guid Id, string TrackingNumber, string? ContainerNumber,
    string OriginCountry, DateTimeOffset ExpectedArrivalAtUtc, bool Overdue);
public sealed record DashboardOperations(DateTimeOffset AsOfUtc,
    IReadOnlyList<DashboardTrendPoint> Trend,
    IReadOnlyList<DashboardPerformanceRow> Warehouses,
    IReadOnlyList<DashboardPerformanceRow> Products,
    IReadOnlyList<DashboardPerformanceRow> Customers,
    IReadOnlyList<DashboardShipmentStatus> Shipments,
    IReadOnlyList<DashboardArrival> Arrivals,
    long OverdueArrivals, long ShipmentsWithDiscrepancies,
    bool IncludesTenantLogistics);

namespace CrateSync.Platform.Dashboard.Contracts;

public sealed record WarehousePaymentMethod(string Currency, string Method, decimal Amount, long Count);
public sealed record WarehouseStockAge(string Bucket, long Packages);
public sealed record WarehouseAgeingBatch(Guid Id, Guid WarehouseId, string WarehouseName,
    string ProductName, string VarietyName, string OriginCountry, string? BatchCode,
    long Available, DateTimeOffset? OriginalReceivedAtUtc);
public sealed record WarehouseOutstandingInvoice(Guid InvoiceId, Guid SalesOrderId, string InvoiceNumber,
    string CustomerName, string Currency, decimal Outstanding, DateTimeOffset? DueAtUtc);
public sealed record WarehouseDelivery(Guid Id, Guid ShipmentId, string WarehouseName, string TrackingNumber,
    string? ContainerNumber, int Status, long AllocatedPackages);
public sealed record WarehouseDeliveryCount(int Status, long Count);

public sealed record DashboardWarehouseOperations(DateTimeOffset AsOfUtc,
    IReadOnlyList<WarehousePaymentMethod> PaymentMethods,
    IReadOnlyList<WarehouseStockAge> StockAge,
    IReadOnlyList<WarehouseAgeingBatch> AgeingBatches,
    IReadOnlyList<WarehouseOutstandingInvoice> OutstandingInvoices,
    IReadOnlyList<WarehouseDeliveryCount> DeliveryCounts,
    IReadOnlyList<WarehouseDelivery> Deliveries);

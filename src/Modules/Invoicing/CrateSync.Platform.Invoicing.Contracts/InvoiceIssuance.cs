namespace CrateSync.Platform.Invoicing.Contracts;

public sealed record IssueInvoiceLine(Guid ProductVarietyId, int Quantity, decimal PackSize, decimal UnitPrice);

public sealed record IssueInvoiceRequest(
    Guid TenantId, Guid CustomerId, Guid SalesOrderId, string Currency,
    DateTimeOffset InvoiceDateUtc, DateTimeOffset? DueAtUtc,
    bool Sequential, string Prefix, string NumberFormat, string SnapshotJson,
    IReadOnlyList<IssueInvoiceLine> Lines);

public sealed record IssuedInvoiceLine(Guid Id, Guid ProductVarietyId, int Quantity, decimal PackSize, decimal UnitPrice);

public sealed record IssuedInvoice(
    Guid Id, Guid TenantId, Guid CustomerId, Guid SalesOrderId, string InvoiceNumber,
    string Currency, DateTimeOffset InvoiceDateUtc, DateTimeOffset? DueAtUtc,
    string? SnapshotJson, IReadOnlyList<IssuedInvoiceLine> Lines);

public interface IInvoiceIssuanceService
{
    Task<IssuedInvoice?> FindAsync(Guid tenantId, Guid salesOrderId, CancellationToken cancellationToken);
    Task<IssuedInvoice> IssueAsync(IssueInvoiceRequest request, CancellationToken cancellationToken);
}

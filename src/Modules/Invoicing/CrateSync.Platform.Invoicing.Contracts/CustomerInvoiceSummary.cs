namespace CrateSync.Platform.Invoicing.Contracts;

public sealed record CustomerInvoiceSummary(
    Guid InvoiceId,
    Guid TenantId,
    Guid CustomerId,
    Guid SalesOrderId,
    string InvoiceNumber,
    string Currency,
    string Status,
    decimal TotalAmount,
    DateTimeOffset IssuedAtUtc,
    DateTimeOffset? DueAtUtc);

public interface ICustomerInvoiceProvider
{
    Task<CustomerInvoiceSummary?> GetBySalesOrderIdAsync(
        Guid tenantId, Guid salesOrderId, CancellationToken cancellationToken = default);
}

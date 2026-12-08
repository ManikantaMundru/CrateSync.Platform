namespace CrateSync.Platform.Finance.Contracts;

public sealed record SalesInvoiceSummary(
    Guid InvoiceId,
    Guid SalesOrderId,
    string InvoiceNumber,
    string Currency,
    string Status,
    decimal TotalAmount,
    decimal AmountPaid,
    decimal CreditedAmount,
    decimal OutstandingAmount,
    DateTimeOffset InvoiceDateUtc,
    DateTimeOffset? DueAtUtc);

public sealed record SalesCustomerPayment(
    Guid Id, decimal Amount, string Reference, DateTimeOffset PaidAtUtc,
    string? Method, Guid? RecordedBy, DateTimeOffset? RecordedAtUtc);

public sealed record SalesInvoicePdf(string FileName, byte[] Content);

/// <summary>
/// Customer-facing invoice access. The host must authorize the tenant and order
/// before calling this contract. No costs, margins or internal payment notes are exposed.
/// </summary>
public interface ISalesInvoiceProvider
{
    bool IsPdfConfigured { get; }

    Task<SalesInvoiceSummary?> GetAsync(
        Guid tenantId,
        Guid salesOrderId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SalesCustomerPayment>> GetPaymentsAsync(
        Guid tenantId, Guid salesOrderId, CancellationToken cancellationToken = default);

    Task<SalesInvoicePdf?> GetPdfAsync(
        Guid tenantId,
        Guid salesOrderId,
        CancellationToken cancellationToken = default);
}

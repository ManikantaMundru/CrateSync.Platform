namespace CrateSync.Platform.Finance.Contracts;

public sealed record InvoicePreparationLine(Guid ProductVarietyId, int Quantity, decimal PackSize, decimal UnitPrice);
public sealed record InvoicePreparationRequest(
    Guid TenantId, Guid CustomerId, Guid SalesOrderId, string Currency,
    DateTimeOffset InvoiceDateUtc, IReadOnlyList<InvoicePreparationLine> Lines);
public sealed record InvoicePreparation(
    bool SequentialInvoices, string Prefix, string NumberFormat, DateTimeOffset? DueAtUtc,
    string SnapshotJson);

public sealed record FinanceInvoiceLine(Guid Id, Guid ProductVarietyId, int Quantity, decimal PackSize, decimal UnitPrice);
public sealed record FinanceInvoiceRegistration(
    Guid InvoiceId, Guid TenantId, Guid CustomerId, Guid SalesOrderId,
    string InvoiceNumber, string Currency, DateTimeOffset InvoiceDateUtc,
    DateTimeOffset? DueAtUtc, string? SnapshotJson, IReadOnlyList<FinanceInvoiceLine> Lines);

/// <summary>Temporary bridge until financial receivables are independent of commercial documents.</summary>
public interface IInvoiceIssuanceCompatibility
{
    Task<InvoicePreparation> PrepareAsync(InvoicePreparationRequest request, CancellationToken cancellationToken);
    Task RegisterAsync(FinanceInvoiceRegistration invoice, CancellationToken cancellationToken);
}

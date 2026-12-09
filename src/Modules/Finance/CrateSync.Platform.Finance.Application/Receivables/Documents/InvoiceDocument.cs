using CrateSync.Platform.Documents.Abstractions;

namespace CrateSync.Platform.Finance.Application.Receivables.Documents;

public sealed record InvoiceParty(
    string Name,
    string? Address,
    string? Identifier,
    string? TaxNumber,
    string? Email,
    string? Phone);

public sealed record InvoiceDocumentLine(
    Guid ProductVarietyId,
    string Description,
    int Quantity,
    decimal PackSize,
    decimal UnitPrice,
    decimal LineTotal);

public sealed record InvoiceDocumentSnapshot(
    int Version,
    InvoiceParty Seller,
    InvoiceParty Customer,
    string? BrandColour,
    byte[]? Logo,
    string? BankDetails,
    string? PaymentInstructions,
    string? Footer,
    string? DateFormat,
    string? TimeZone,
    IReadOnlyList<InvoiceDocumentLine> Lines);

public sealed record InvoiceDocument(
    string InvoiceNumber,
    DateTimeOffset InvoiceDateUtc,
    DateTimeOffset? DueAtUtc,
    string OrderReference,
    string Currency,
    string Status,
    decimal Total,
    decimal Credits,
    decimal Paid,
    decimal Outstanding,
    decimal RefundLiability,
    bool IsLegacyReconstruction,
    DateTimeOffset BalanceAsOfUtc,
    InvoiceDocumentSnapshot Snapshot, decimal AmountRefunded = 0);

public interface IInvoiceDocumentService
{
    Task<InvoiceDocument?> GetAsync(Guid tenantId, Guid invoiceId, CancellationToken cancellationToken);
}

public interface IInvoicePdfRenderer : IDocumentRenderer<InvoiceDocument>
{
}

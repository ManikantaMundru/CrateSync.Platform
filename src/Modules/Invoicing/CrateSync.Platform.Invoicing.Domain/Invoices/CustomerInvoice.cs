using CrateSync.Platform.BuildingBlocks.Domain;

namespace CrateSync.Platform.Invoicing.Domain.Invoices;

/// <summary>
/// Issued commercial document. Payment settlement and refunds are not part of this aggregate.
/// The live Finance workflow is not switched to this aggregate until the migration phase.
/// </summary>
public sealed class CustomerInvoice : AggregateRoot<InvoiceId>
{
    private readonly List<InvoiceLine> _lines = [];

    private CustomerInvoice()
    {
    }

    private CustomerInvoice(InvoiceId id, Guid tenantId, Guid customerId, Guid salesOrderId,
        string invoiceNumber, string currency, DateTimeOffset issuedAtUtc, DateTimeOffset? dueAtUtc,
        string? documentSnapshotJson) : base(id)
    {
        TenantId = tenantId;
        CustomerId = customerId;
        SalesOrderId = salesOrderId;
        InvoiceNumber = invoiceNumber;
        Currency = currency;
        IssuedAtUtc = issuedAtUtc;
        DueAtUtc = dueAtUtc;
        DocumentSnapshotJson = documentSnapshotJson;
        Status = CommercialInvoiceStatus.Issued;
    }

    public Guid TenantId { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid SalesOrderId { get; private set; }
    public string InvoiceNumber { get; private set; } = null!;
    public string Currency { get; private set; } = null!;
    public DateTimeOffset IssuedAtUtc { get; private set; }
    public DateTimeOffset? DueAtUtc { get; private set; }
    public CommercialInvoiceStatus Status { get; private set; }
    public DateTimeOffset? VoidAtUtc { get; private set; }
    public string? DocumentSnapshotJson { get; private set; }

    public IReadOnlyCollection<InvoiceLine> Lines => _lines.AsReadOnly();
    public decimal TotalAmount => _lines.Sum(line => line.LineTotal);

    public static CustomerInvoice Issue(
        Guid tenantId, Guid customerId, Guid salesOrderId, string invoiceNumber,
        string currency, DateTimeOffset issuedAtUtc, DateTimeOffset? dueAtUtc,
        IEnumerable<InvoiceLineData> lines, string documentSnapshotJson)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(documentSnapshotJson);
        return Create(InvoiceId.New(), tenantId, customerId, salesOrderId, invoiceNumber,
            currency, issuedAtUtc, dueAtUtc, lines, documentSnapshotJson);
    }

    // Preserves original document and line IDs when historical data is migrated.
    // Legacy documents may not have a captured snapshot.
    public static CustomerInvoice RestoreIssued(
        InvoiceId id, Guid tenantId, Guid customerId, Guid salesOrderId, string invoiceNumber,
        string currency, DateTimeOffset issuedAtUtc, DateTimeOffset? dueAtUtc,
        IEnumerable<InvoiceLineData> lines, string? documentSnapshotJson,
        DateTimeOffset? voidAtUtc = null)
    {
        var invoice = Create(id, tenantId, customerId, salesOrderId, invoiceNumber,
            currency, issuedAtUtc, dueAtUtc, lines, documentSnapshotJson);
        if (voidAtUtc.HasValue)
        {
            invoice.Status = CommercialInvoiceStatus.Void;
            invoice.VoidAtUtc = voidAtUtc;
        }

        return invoice;
    }

    private static CustomerInvoice Create(
        InvoiceId id, Guid tenantId, Guid customerId, Guid salesOrderId, string invoiceNumber,
        string currency, DateTimeOffset issuedAtUtc, DateTimeOffset? dueAtUtc,
        IEnumerable<InvoiceLineData> lines, string? documentSnapshotJson)
    {
        if (id.Value == Guid.Empty || tenantId == Guid.Empty || customerId == Guid.Empty || salesOrderId == Guid.Empty)
            throw new ArgumentException("Invoice, tenant, customer and sales order identifiers are required.");

        ArgumentException.ThrowIfNullOrWhiteSpace(invoiceNumber);
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);
        ArgumentNullException.ThrowIfNull(lines);

        invoiceNumber = invoiceNumber.Trim();
        currency = currency.Trim().ToUpperInvariant();
        if (invoiceNumber.Length > 80)
            throw new ArgumentException("Invoice number cannot exceed 80 characters.", nameof(invoiceNumber));
        if (currency.Length != 3 || !currency.All(char.IsAsciiLetterUpper))
            throw new ArgumentException("Currency must be a three-letter code.", nameof(currency));
        if (dueAtUtc < issuedAtUtc)
            throw new ArgumentException("Due date cannot precede the invoice date.", nameof(dueAtUtc));

        var invoice = new CustomerInvoice(id, tenantId, customerId, salesOrderId,
            invoiceNumber, currency, issuedAtUtc.ToUniversalTime(), dueAtUtc?.ToUniversalTime(),
            documentSnapshotJson);

        foreach (var line in lines)
        {
            if (invoice._lines.Any(existing => existing.Id == line.Id))
                throw new InvalidOperationException("Invoice line IDs must be unique.");
            invoice._lines.Add(new InvoiceLine(line.Id, line.ProductVarietyId,
                line.Quantity, line.PackSize, line.UnitPrice));
        }

        if (invoice._lines.Count == 0)
            throw new InvalidOperationException("An invoice must contain at least one line.");

        return invoice;
    }
}

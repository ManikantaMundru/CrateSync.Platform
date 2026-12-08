using CrateSync.Platform.BuildingBlocks.Domain;
using CrateSync.Platform.Finance.Domain.Common;
using CrateSync.Platform.Finance.Domain.Receivables.Events;

namespace CrateSync.Platform.Finance.Domain.Receivables;

public sealed class CustomerInvoice : AggregateRoot<CustomerInvoiceId>
{
    private readonly List<CustomerInvoiceLine> _lines = [];
    private readonly List<CustomerPayment> _payments = [];
    private readonly List<CustomerCreditNote> _creditNotes = [];

    private CustomerInvoice()
    {
        InvoiceNumber = null!;
        Currency = null!;
    }

    private CustomerInvoice(
        CustomerInvoiceId id,
        Guid tenantId,
        Guid customerId,
        Guid salesOrderId,
        string invoiceNumber,
        Currency currency,
        DateTimeOffset invoiceDateUtc,
        DateTimeOffset createdAtUtc)
        : base(id)
    {
        TenantId = tenantId;
        CustomerId = customerId;
        SalesOrderId = salesOrderId;
        InvoiceNumber = NormalizeInvoiceNumber(invoiceNumber);
        Currency = currency;
        InvoiceDateUtc = invoiceDateUtc;
        Status = InvoiceStatus.Pending;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = createdAtUtc;
    }

    public string? DocumentSnapshotJson { get; private set; }

    public Guid TenantId { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid SalesOrderId { get; private set; }
    public string InvoiceNumber { get; private set; }
    public Currency Currency { get; private set; }
    public DateTimeOffset InvoiceDateUtc { get; private set; }
    public DateTimeOffset? DueAtUtc { get; private set; }
    public InvoiceStatus Status { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public DateTimeOffset? VoidAtUtc { get; private set; }

    public IReadOnlyCollection<CustomerInvoiceLine> Lines => _lines.AsReadOnly();
    public IReadOnlyCollection<CustomerPayment> Payments => _payments.AsReadOnly();

    public IReadOnlyCollection<CustomerCreditNote> CreditNotes => _creditNotes.AsReadOnly();
    public decimal CreditedAmount => _creditNotes.Sum(x => x.Amount);
    public decimal NetAmount => TotalAmount - CreditedAmount;
    public decimal RefundLiability => Math.Max(0, AmountPaid - NetAmount);
    public decimal TotalAmount => _lines.Sum(x => x.LineTotal);
    public decimal AmountPaid => _payments.Sum(x => x.Amount.Amount);
    public decimal OutstandingAmount => Math.Max(0, NetAmount - AmountPaid);

    public static CustomerInvoice Create(
        Guid tenantId,
        Guid customerId,
        Guid salesOrderId,
        string invoiceNumber,
        Currency currency,
        IEnumerable<CustomerInvoiceLineSnapshot> lines,
        DateTimeOffset invoiceDateUtc,
        DateTimeOffset createdAtUtc, int? paymentTermsDays = null)
    {
        if (tenantId == Guid.Empty)
            throw new ArgumentException("Tenant ID is required.", nameof(tenantId));
        if (customerId == Guid.Empty)
            throw new ArgumentException("Customer ID is required.", nameof(customerId));
        if (salesOrderId == Guid.Empty)
            throw new ArgumentException("Sales order ID is required.", nameof(salesOrderId));

        var invoice = new CustomerInvoice(
            CustomerInvoiceId.New(),
            tenantId,
            customerId,
            salesOrderId,
            invoiceNumber,
            currency,
            invoiceDateUtc,
            createdAtUtc);

        invoice.DueAtUtc = paymentTermsDays.HasValue ? invoiceDateUtc.AddDays(paymentTermsDays.Value) : null;

        foreach (var line in lines)
        {
            if (!string.Equals(line.Currency, currency.Code, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("All invoice lines must use the invoice currency.");

            invoice._lines.Add(new CustomerInvoiceLine(
                CustomerInvoiceLineId.New(),
                line.ProductVarietyId,
                line.Quantity,
                line.PackSize,
                new Money(line.UnitPrice, currency)));
        }

        if (invoice._lines.Count == 0)
            throw new InvalidOperationException("Customer invoice must contain at least one line.");

        invoice.RaiseDomainEvent(new CustomerInvoiceCreatedDomainEvent(
            invoice.Id,
            tenantId,
            customerId,
            salesOrderId,
            invoice.TotalAmount,
            currency.Code,
            createdAtUtc));

        return invoice;
    }

    public static CustomerInvoice RegisterIssuedDocument(
        CustomerInvoiceId id, Guid tenantId, Guid customerId, Guid salesOrderId,
        string invoiceNumber, Currency currency, DateTimeOffset invoiceDateUtc,
        DateTimeOffset createdAtUtc, DateTimeOffset? dueAtUtc,
        IEnumerable<(CustomerInvoiceLineId Id, Guid ProductVarietyId, int Quantity, decimal PackSize, decimal UnitPrice)> lines,
        string? snapshotJson)
    {
        if (tenantId == Guid.Empty || customerId == Guid.Empty || salesOrderId == Guid.Empty)
            throw new ArgumentException("Invoice owner and order identifiers are required.");

        var invoice = new CustomerInvoice(id, tenantId, customerId, salesOrderId,
            invoiceNumber, currency, invoiceDateUtc, createdAtUtc)
        {
            DueAtUtc = dueAtUtc
        };

        foreach (var line in lines)
        {
            invoice._lines.Add(new CustomerInvoiceLine(line.Id, line.ProductVarietyId,
                line.Quantity, line.PackSize, new Money(line.UnitPrice, currency)));
        }

        if (invoice._lines.Count == 0)
            throw new InvalidOperationException("Customer invoice must contain at least one line.");

        if (snapshotJson is not null)
            invoice.CaptureDocumentSnapshot(snapshotJson);

        return invoice;
    }

    public void CaptureDocumentSnapshot(string snapshotJson)
    {
        if (DocumentSnapshotJson is not null)
            throw new InvalidOperationException("Invoice document snapshot is already captured.");
        if (string.IsNullOrWhiteSpace(snapshotJson))
            throw new ArgumentException("Document snapshot is required.", nameof(snapshotJson));

        DocumentSnapshotJson = snapshotJson;
    }

    public CustomerPayment RecordPayment(
        decimal amount,
        string reference,
        DateTimeOffset paidAtUtc, string? method = null, string? notes = null, Guid? recordedBy = null, DateTimeOffset? recordedAtUtc = null)
    {
        if (Status == InvoiceStatus.Void)
            throw new InvalidOperationException("A void invoice cannot accept payments.");

        if (Status == InvoiceStatus.Paid)
            throw new InvalidOperationException("A paid invoice cannot accept additional payments.");

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Payment must be greater than zero.");

        if (decimal.Round(amount, 2) != amount)
            throw new InvalidOperationException("Payment must have at most two decimal places.");
        if (string.IsNullOrWhiteSpace(reference)
            || reference.Trim().Length > 100)
            throw new InvalidOperationException("A valid payment reference is required.");
        if (_payments.Any(p => string.Equals(
            p.Reference,
            reference.Trim(),
            StringComparison.OrdinalIgnoreCase
        )))
            throw new InvalidOperationException("Payment reference already recorded for this invoice.");
        if (method is not null
            && method is not ("Cash" or "BankTransfer" or "UPI" or "Cheque" or "Other"))
            throw new InvalidOperationException("Invalid payment method.");
        if (notes?.Length > 500)
            throw new InvalidOperationException("Notes cannot exceed 500 characters.");
        if (amount > OutstandingAmount)
            throw new InvalidOperationException("Payment exceeds the outstanding invoice amount.");

        var payment = new CustomerPayment(
            CustomerPaymentId.New(),
            new Money(amount, Currency),
            reference,
            paidAtUtc, method, notes, recordedBy, recordedAtUtc);

        _payments.Add(payment);
        UpdatedAtUtc = recordedAtUtc ?? paidAtUtc;

        RecalculateStatus();

        RaiseDomainEvent(new CustomerPaymentRecordedDomainEvent(
            Id,
            payment.Id,
            TenantId,
            amount,
            Currency.Code,
            paidAtUtc));

        if (Status == InvoiceStatus.Paid)
        {
            RaiseDomainEvent(new CustomerInvoicePaidDomainEvent(
                Id,
                TenantId,
                paidAtUtc));
        }

        return payment;
    }

    public void IssueCreditNote(CustomerCreditNote note, int originalQuantity, decimal originalLineTotal)
    {
        if (Status == InvoiceStatus.Void)
            throw new InvalidOperationException("A void invoice cannot be credited.");
        if (_creditNotes.Any(x => string.Equals(x.Reference, note.Reference, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Credit note reference already used on this invoice.");
        var previous = _creditNotes.Where(x => x.SalesOrderLineId == note.SalesOrderLineId).ToArray();
        if (note.ReturnedQuantity > originalQuantity - previous.Sum(x => x.ReturnedQuantity) ||
            note.Amount > originalLineTotal - previous.Sum(x => x.Amount) || note.Amount > NetAmount)
            throw new InvalidOperationException("Credit exceeds the remaining original sale quantity or value.");
        _creditNotes.Add(note);
        UpdatedAtUtc = note.IssuedAtUtc;
        RecalculateStatus();
    }

    public void Void(DateTimeOffset occurredAtUtc)
    {
        if (Status == InvoiceStatus.Void)
            return;

        if (_payments.Count > 0 || _creditNotes.Count > 0)
            throw new InvalidOperationException("An invoice with recorded payments cannot be voided.");

        Status = InvoiceStatus.Void;
        VoidAtUtc = occurredAtUtc;
        UpdatedAtUtc = occurredAtUtc;
    }

    private void RecalculateStatus()
    {
        if (NetAmount <= AmountPaid)
        {
            Status = InvoiceStatus.Paid;
            return;
        }
        Status = AmountPaid switch
        {
            <= 0 => InvoiceStatus.Pending,
            var paid when paid < NetAmount => InvoiceStatus.Partial,
            _ => InvoiceStatus.Paid
        };
    }

    private static string NormalizeInvoiceNumber(string invoiceNumber)
    {
        if (string.IsNullOrWhiteSpace(invoiceNumber))
            throw new ArgumentException("Invoice number is required.", nameof(invoiceNumber));

        invoiceNumber = invoiceNumber.Trim();

        if (invoiceNumber.Length > 80)
            throw new ArgumentException("Invoice number cannot exceed 80 characters.", nameof(invoiceNumber));

        return invoiceNumber;
    }
}

public sealed record CustomerInvoiceLineSnapshot(
    Guid ProductVarietyId,
    int Quantity,
    decimal PackSize,
    decimal UnitPrice,
    string Currency);

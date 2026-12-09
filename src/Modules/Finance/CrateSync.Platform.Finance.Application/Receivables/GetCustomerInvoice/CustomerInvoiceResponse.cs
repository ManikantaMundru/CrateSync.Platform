namespace CrateSync.Platform.Finance.Application.Receivables.GetCustomerInvoice;

public sealed record CustomerInvoiceResponse(
    Guid Id,
    Guid CustomerId,
    Guid SalesOrderId,
    string InvoiceNumber,
    string Currency,
    string Status,
    decimal TotalAmount,
    decimal AmountPaid,
    decimal OutstandingAmount,
    DateTimeOffset InvoiceDateUtc,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    IReadOnlyCollection<CustomerInvoiceLineResponse> Lines,
    IReadOnlyCollection<CustomerPaymentResponse> Payments,
    decimal CreditedAmount, decimal NetAmount, decimal RefundLiability,
    IReadOnlyCollection<CustomerCreditNoteResponse> CreditNotes,
    IReadOnlyCollection<CreditEligibleLine> CreditEligibleLines,
    decimal AmountRefunded = 0, IReadOnlyCollection<CustomerRefundResponse>? Refunds = null);

public sealed record CustomerRefundResponse(Guid Id, decimal Amount, string Currency, string Reference,
    string Method, string? Notes, Guid RecordedBy, DateTimeOffset RefundedAtUtc, DateTimeOffset RecordedAtUtc);

public sealed record CustomerCreditNoteResponse(
    Guid Id,
    Guid SalesOrderLineId,
    int ReturnedQuantity,
    int RestockedQuantity,
    decimal Amount,
    string Reason,
    string Reference,
    Guid IssuedBy,
    DateTimeOffset IssuedAtUtc,
    string? DocumentNumber = null
);
public sealed record CreditEligibleLine(
    Guid Id,
    string ProductName,
    string VarietyName,
    string? BatchCode,
    int Quantity,
    decimal UnitPrice,
    int ReturnedQuantity,
    decimal CreditedAmount
);

public sealed record CustomerInvoiceLineResponse(
    Guid Id,
    Guid ProductVarietyId,
    int Quantity,
    decimal PackSize,
    decimal UnitPrice,
    decimal LineTotal);

public sealed record CustomerPaymentResponse(
    Guid Id,
    decimal Amount,
    string Reference,
    DateTimeOffset PaidAtUtc, string? Method = null, string? Notes = null, Guid? RecordedBy = null, DateTimeOffset? RecordedAtUtc = null);

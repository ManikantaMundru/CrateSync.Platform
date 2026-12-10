using CrateSync.Platform.Finance.Domain.Common;

namespace CrateSync.Platform.Finance.Domain.Receivables;

/// <summary>Financial settlement rules independent of commercial document generation.</summary>
public readonly record struct ReceivableSettlement(decimal OriginalAmount, decimal CreditedAmount, decimal AmountPaid, decimal AmountRefunded = 0)
{
    public decimal NetCollected => AmountPaid - AmountRefunded;
    public decimal NetAmount => OriginalAmount - CreditedAmount;
    public decimal OutstandingAmount => Math.Max(0, NetAmount - NetCollected);
    public decimal RefundLiability => Math.Max(0, NetCollected - NetAmount);

    public InvoiceStatus Status => NetAmount <= NetCollected
        ? InvoiceStatus.Paid
        : NetCollected <= 0 ? InvoiceStatus.Pending : InvoiceStatus.Partial;
}

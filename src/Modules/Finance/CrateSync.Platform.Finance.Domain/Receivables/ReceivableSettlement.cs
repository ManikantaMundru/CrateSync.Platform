using CrateSync.Platform.Finance.Domain.Common;

namespace CrateSync.Platform.Finance.Domain.Receivables;

/// <summary>Financial settlement rules independent of commercial document generation.</summary>
public readonly record struct ReceivableSettlement(decimal OriginalAmount, decimal CreditedAmount, decimal AmountPaid)
{
    public decimal NetAmount => OriginalAmount - CreditedAmount;
    public decimal OutstandingAmount => Math.Max(0, NetAmount - AmountPaid);
    public decimal RefundLiability => Math.Max(0, AmountPaid - NetAmount);

    public InvoiceStatus Status => NetAmount <= AmountPaid
        ? InvoiceStatus.Paid
        : AmountPaid <= 0 ? InvoiceStatus.Pending : InvoiceStatus.Partial;
}

namespace CrateSync.Platform.Finance.Domain.Receivables;

public sealed class CustomerRefund
{
    private CustomerRefund()
    {
    }

    internal CustomerRefund(decimal amount, string currency, string reference, string method,
        string? notes, Guid recordedBy, DateTimeOffset refundedAtUtc, DateTimeOffset recordedAtUtc)
    {
        Id = Guid.NewGuid();
        Amount = amount;
        Currency = currency;
        Reference = reference;
        Method = method;
        Notes = notes;
        RecordedBy = recordedBy;
        RefundedAtUtc = refundedAtUtc;
        RecordedAtUtc = recordedAtUtc;
    }

    public Guid Id { get; private set; }
    public decimal Amount { get; private set; }
    public string Currency { get; private set; } = null!;
    public string Reference { get; private set; } = null!;
    public string Method { get; private set; } = null!;
    public string? Notes { get; private set; }
    public Guid RecordedBy { get; private set; }
    public DateTimeOffset RefundedAtUtc { get; private set; }
    public DateTimeOffset RecordedAtUtc { get; private set; }
}

using CrateSync.Platform.BuildingBlocks.Domain;
using CrateSync.Platform.Finance.Domain.Common;

namespace CrateSync.Platform.Finance.Domain.Receivables;

public sealed class CustomerPayment : Entity<CustomerPaymentId>
{
    private CustomerPayment()
    {
        Amount = null!;
        Reference = null!;
    }

    internal CustomerPayment(
        CustomerPaymentId id,
        Money amount,
        string reference,
        DateTimeOffset paidAtUtc, string? method = null, string? notes = null, Guid? recordedBy = null, DateTimeOffset? recordedAtUtc = null)
        : base(id)
    {
        if (amount.Amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Payment must be greater than zero.");

        if (string.IsNullOrWhiteSpace(reference))
            throw new ArgumentException("Payment reference is required.", nameof(reference));

        Amount = amount;
        Reference = reference.Trim();
        PaidAtUtc = paidAtUtc;
        Method = method;
        Notes = notes;
        RecordedBy = recordedBy;
        RecordedAtUtc = recordedAtUtc;
    }

    public Money Amount { get; private set; }
    public string Reference { get; private set; }
    public string? Method { get; private set; }
    public string? Notes { get; private set; }
    public Guid? RecordedBy { get; private set; }
    public DateTimeOffset? RecordedAtUtc { get; private set; }
    public DateTimeOffset PaidAtUtc { get; private set; }
}

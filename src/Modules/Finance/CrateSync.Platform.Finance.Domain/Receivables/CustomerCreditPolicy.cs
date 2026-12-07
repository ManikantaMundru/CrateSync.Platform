namespace CrateSync.Platform.Finance.Domain.Receivables;

public sealed class CustomerCreditPolicy
{
    private CustomerCreditPolicy() { }
    public Guid TenantId { get; private set; }
    public Guid CustomerId { get; private set; }
    public string Currency { get; private set; } = null!;
    public decimal? CreditLimit { get; private set; }
    public int PaymentTermsDays { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public Guid UpdatedBy { get; private set; }

    public CustomerCreditPolicy(Guid tenantId, Guid customerId, string currency, decimal? creditLimit, int paymentTermsDays, DateTimeOffset updatedAtUtc, Guid updatedBy)
    {
        TenantId = tenantId;
        CustomerId = customerId;
        Currency = currency;
        Update(creditLimit, paymentTermsDays, updatedAtUtc, updatedBy);
    }

    public void Update(decimal? creditLimit, int paymentTermsDays, DateTimeOffset updatedAtUtc, Guid updatedBy)
    {
        if (creditLimit is < 0 or > 9999999999999999.99m || (creditLimit.HasValue && decimal.Round(creditLimit.Value,2) != creditLimit.Value))
            throw new ArgumentOutOfRangeException(nameof(creditLimit));
        if (paymentTermsDays is < 0 or > 365) throw new ArgumentOutOfRangeException(nameof(paymentTermsDays));
        CreditLimit = creditLimit;
        PaymentTermsDays = paymentTermsDays;
        UpdatedAtUtc = updatedAtUtc;
        UpdatedBy = updatedBy;
    }
}

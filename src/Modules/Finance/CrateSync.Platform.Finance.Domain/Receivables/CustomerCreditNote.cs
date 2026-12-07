namespace CrateSync.Platform.Finance.Domain.Receivables;

public sealed class CustomerCreditNote
{
    private CustomerCreditNote() { }
    public Guid Id
    {
        get;
        private set;
    }
    public Guid SalesOrderLineId
    {
        get;
        private set;
    }
    public int ReturnedQuantity
    {
        get;
        private set;
    }
    public int RestockedQuantity
    {
        get;
        private set;
    }
    public decimal Amount
    {
        get;
        private set;
    }
    public string Reason
    {
        get;
        private set;
    } = null!;
    public string Reference
    {
        get;
        private set;
    } = null!;
    public Guid IssuedBy
    {
        get;
        private set;
    }
    public DateTimeOffset IssuedAtUtc
    {
        get;
        private set;
    }

    public CustomerCreditNote(
        Guid salesOrderLineId,
        int returnedQuantity,
        decimal amount,
        string reason,
        string reference,
        Guid issuedBy,
        DateTimeOffset issuedAtUtc,
        int restockedQuantity = 0
    )
    {
        if (salesOrderLineId == Guid.Empty
            || issuedBy == Guid.Empty
            || returnedQuantity < 0
            || restockedQuantity < 0
            || restockedQuantity > returnedQuantity
            ||
            amount <= 0 || decimal.Round(amount, 2) != amount ||
            string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500 ||
            string.IsNullOrWhiteSpace(reference) || reference.Trim().Length > 100)
            throw new InvalidOperationException("Invalid credit note details.");
        Id = Guid.NewGuid();
        SalesOrderLineId = salesOrderLineId;
        ReturnedQuantity = returnedQuantity;
        RestockedQuantity = restockedQuantity;
        Amount = amount;
        Reason = reason.Trim();
        Reference = reference.Trim();
        IssuedBy = issuedBy;
        IssuedAtUtc = issuedAtUtc;
    }
}
